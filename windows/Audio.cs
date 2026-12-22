using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace MicLink
{
    sealed class Endpoint
    {
        public readonly int Id;
        public readonly string Name;
        public readonly string DeviceId;
        public Endpoint(int id, string name,string key) { Id = id; Name = name; DeviceId=key; }
        public bool Steam { get { return Name.IndexOf("Steam Streaming Mic", StringComparison.OrdinalIgnoreCase) >= 0; } }
        public bool Cable { get { return Name.StartsWith("CABLE Input", StringComparison.OrdinalIgnoreCase) ||
            (Name.IndexOf("VB-Audio Virtual",StringComparison.OrdinalIgnoreCase)>=0 && !Name.StartsWith("CABLE In 16",StringComparison.OrdinalIgnoreCase)); } }
        public bool VirtualCable { get {return Cable || Name.StartsWith("CABLE In 16",StringComparison.OrdinalIgnoreCase);} }
        public override string ToString() { return Steam ? "Steam Streaming Microphone" : Cable ? "CABLE Input (VB-Audio Virtual Cable)" : Name; }
        public bool Same(Endpoint other)
        {
            return other!=null && (DeviceId!=null ? String.Equals(DeviceId,other.DeviceId,StringComparison.OrdinalIgnoreCase) :
                Id==other.Id && Name==other.Name);
        }
    }

    // winmm retains both pointers until WHDR_DONE. Keep a bounded pool of 10 ms buffers.
    sealed class WaveSink : IDisposable
    {
        const string Lib = "winmm.dll";
        public const int FrameBytes = 960;
        [StructLayout(LayoutKind.Sequential, Pack=2)]
        struct Format
        {
            public ushort tag, channels;
            public uint rate, bytes;
            public ushort align, bits, extra;
        }
        [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
        struct Caps
        {
            public ushort mid, pid;
            public uint version;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst=32)] public string name;
            public uint formats;
            public ushort channels, reserved;
            public uint support;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct Header
        {
            public IntPtr data;
            public uint length, recorded;
            public IntPtr user;
            public uint flags, loops;
            public IntPtr next, reserved;
        }
        [DllImport(Lib)] static extern int waveOutGetNumDevs();
        [DllImport(Lib)] static extern int waveOutMessage(IntPtr id,int message,IntPtr param,IntPtr length);
        // DRV_QUERYFUNCTIONINSTANCEID maps WinMM indices to stable WASAPI endpoint IDs.
        static string GetKey(int id)
        {
            var size=Marshal.AllocHGlobal(4);
            try
            {
                if(waveOutMessage(new IntPtr(id),0x812,size,IntPtr.Zero)!=0) return null;
                int n=Marshal.ReadInt32(size);
                if(n<4 || n>65536) return null;
                var buffer=Marshal.AllocHGlobal(n);
                try {return waveOutMessage(new IntPtr(id),0x811,buffer,new IntPtr(n))==0?Marshal.PtrToStringUni(buffer):null;}
                finally {Marshal.FreeHGlobal(buffer);}
            }
            finally {Marshal.FreeHGlobal(size);}
        }
        [DllImport(Lib)] static extern int waveOutGetDevCapsW(IntPtr id, out Caps caps, int size);
        [DllImport(Lib)] static extern int waveOutOpen(out IntPtr h, int id, ref Format fmt, IntPtr cb, IntPtr instance, int flags);
        [DllImport(Lib)] static extern int waveOutPrepareHeader(IntPtr h, IntPtr header, int size);
        [DllImport(Lib)] static extern int waveOutWrite(IntPtr h, IntPtr header, int size);
        [DllImport(Lib)] static extern int waveOutReset(IntPtr h);
        [DllImport(Lib)] static extern int waveOutUnprepareHeader(IntPtr h, IntPtr header, int size);
        [DllImport(Lib)] static extern int waveOutClose(IntPtr h);

        public static List<Endpoint> Devices()
        {
            var list = new List<Endpoint>();
            for (int i=0; i<waveOutGetNumDevs(); i++)
            {
                Caps c;
                if (waveOutGetDevCapsW(new IntPtr(i),out c,Marshal.SizeOf(typeof(Caps)))==0)
                    list.Add(new Endpoint(i,c.name,GetKey(i)));
            }
            return list;
        }

        static readonly int Size = Marshal.SizeOf(typeof(Header));
        static readonly int Flags = Marshal.OffsetOf(typeof(Header),"flags").ToInt32();
        // Reserve capacity for bursts (e.g. a sleeping Wi-Fi radio). Capacity
        // limits backlog; only the 40 ms lead is added to normal playback.
        const int LeadFrames=4;
        // Two back-to-back 120 ms batches plus the lead and WinMM completion lag.
        readonly IntPtr[] pool = new IntPtr[32];
        bool primed;
        IntPtr handle;
        int index;

        static void Check(int result)
        {
            if (result!=0) throw new InvalidOperationException("音频设备不可用，请重新选择输出（"+result+"）");
        }
        public WaveSink(int device)
        {
            var fmt = new Format {tag=1, channels=1, rate=48000, bytes=96000, align=2, bits=16};
            Check(waveOutOpen(out handle,device,ref fmt,IntPtr.Zero,IntPtr.Zero,0));
            try
            {
                for(int i=0;i<pool.Length;i++)
                {
                    var p=pool[i]=Marshal.AllocHGlobal(Size+FrameBytes);
                    Marshal.StructureToPtr(new Header {data=IntPtr.Add(p,Size),length=FrameBytes},p,false);
                    Check(waveOutPrepareHeader(handle,p,Size));
                }
            }
            catch { Dispose(); throw; }
        }
        public bool Write(byte[] frame)
        {
            // Start with a short silence cushion, so the first real frame is
            // queued even when the network delivers multiple frames at once.
            if(!primed)
            {
                var silence=new byte[FrameBytes];
                for(int i=0;i<LeadFrames;i++) Submit(silence);
                primed=true;
            }
            return Submit(frame);
        }
        bool Submit(byte[] frame)
        {
            IntPtr p=pool[index];
            if ((Marshal.ReadInt32(p,Flags)&16)!=0) return false;
            Marshal.Copy(frame,0,IntPtr.Add(p,Size),FrameBytes);
            Check(waveOutWrite(handle,p,Size));
            index=(index+1)%pool.Length;
            return true;
        }
        public void Dispose()
        {
            if(handle==IntPtr.Zero) return;
            waveOutReset(handle);
            foreach(var p in pool)
                if(p!=IntPtr.Zero && waveOutUnprepareHeader(handle,p,Size)==0) Marshal.FreeHGlobal(p);
            waveOutClose(handle);
            handle=IntPtr.Zero;
        }
    }
}
