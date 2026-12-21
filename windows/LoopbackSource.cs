using System;
using System.Runtime.InteropServices;

namespace MicLink
{
    // Keep every WASAPI call (including Release) on the session's capture thread.
    sealed partial class LoopbackSource : IDisposable
    {
        [ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Enumerator {}
        [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IDevices
        {
            void EnumAudioEndpoints(int flow,int mask,out IntPtr collection);
            void GetDefaultAudioEndpoint(int flow,int role,out IDevice device);
            void GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id,out IDevice device);
        }
        [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IDevice
        {
            void Activate(ref Guid iid,uint context,IntPtr options,[MarshalAs(UnmanagedType.IUnknown)] out object obj);
            void OpenPropertyStore(int access,out IntPtr store);
            void GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
        }
        [ComImport,Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IClient
        {
            void Initialize(int mode,int flags,long duration,long periodicity,IntPtr format,IntPtr session);
            void GetBufferSize(out uint frames);
            void GetStreamLatency(out long latency);
            void GetCurrentPadding(out uint padding);
            void IsFormatSupported(int mode,IntPtr fmt,out IntPtr closest);
            void GetMixFormat(out IntPtr format);
            void GetDevicePeriod(out long normal,out long minimum);
            void Start();
            void Stop();
            void Reset();
            void SetEventHandle(IntPtr handle);
            void GetService(ref Guid iid,[MarshalAs(UnmanagedType.IUnknown)] out object obj);
        }
        [ComImport,Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ICapture
        {
            void GetBuffer(out IntPtr data,out int count,out int flags,IntPtr position,IntPtr time);
            void ReleaseBuffer(int count);
            void GetNextPacketSize(out int frames);
        }

        public static string DefaultId()
        {
            IDevices devices=null;
            IDevice device=null;
            try
            {
                devices=(IDevices)new Enumerator();
                devices.GetDefaultAudioEndpoint(0,1,out device);
                string id;device.GetId(out id);return id;
            }
            catch(COMException) {return null;}
            finally {Release(device);Release(devices);}
        }

        IClient client;
        ICapture capture;
        bool started;
        readonly StereoConverter convert;
        byte[] data=new byte[32768];

        public LoopbackSource(Endpoint source)
        {
            IDevices devices=null;
            IDevice device=null;
            IntPtr format=IntPtr.Zero;
            try
            {
                devices=(IDevices)new Enumerator();
                devices.GetDevice(source.DeviceId,out device);
                object obj;
                Guid audio=typeof(IClient).GUID;
                device.Activate(ref audio,23,IntPtr.Zero,out obj);
                client=(IClient)obj;
                client.GetMixFormat(out format);
                int tag=(ushort)Marshal.ReadInt16(format);
                int channels=Marshal.ReadInt16(format,2), rate=Marshal.ReadInt32(format,4);
                int bits=Marshal.ReadInt16(format,14);
                if(tag==0xfffe) tag=Marshal.ReadInt32(format,24);
                convert=new StereoConverter(tag,channels,rate,bits);
                // Shared mode, AUDCLNT_STREAMFLAGS_LOOPBACK, 80ms endpoint buffer.
                client.Initialize(0,0x20000,800000,0,format,IntPtr.Zero);
                Guid reader=typeof(ICapture).GUID;
                client.GetService(ref reader,out obj);
                capture=(ICapture)obj;
                client.Start();
                started=true;
            }
            catch { Dispose();throw; }
            finally
            {
                if(format!=IntPtr.Zero) Marshal.FreeCoTaskMem(format);
                Release(device);Release(devices);
            }
        }

        public bool Pump(Action<byte[],int> emit)
        {
            int count,flags;
            capture.GetNextPacketSize(out count);
            if(count==0) return false;
            IntPtr samples;
            capture.GetBuffer(out samples,out count,out flags,IntPtr.Zero,IntPtr.Zero);
            try
            {
                int n=count*convert.Stride;
                if(n>data.Length) data=new byte[n];
                if((flags&2)!=0) Array.Clear(data,0,n);
                else if(n!=0) Marshal.Copy(samples,data,0,n);
            }
            finally {capture.ReleaseBuffer(count);}
            // Never hold a WASAPI buffer during a network write.
            convert.Push(data,count,emit);
            return true;
        }
        static void Release(object obj) {if(obj!=null) Marshal.ReleaseComObject(obj);}
        public void Dispose()
        {
            if(started) try {client.Stop();} catch(COMException) {}
            started=false;
            Release(capture);capture=null;
            Release(client);client=null;
        }
    }

    // Convert common shared mix formats into framed 48 kHz stereo PCM16.
    // Carry interpolation phase and partial frames across WASAPI packet boundaries.
    sealed class StereoConverter
    {
        public readonly int Stride;
        readonly int channels,bytes,rate;
        readonly bool floating;
        readonly byte[] frame=new byte[1921];
        int offset=1,peak,phase;
        float lastLeft,lastRight;
        bool first=true;
        public StereoConverter(int tag,int channels,int rate,int bits)
        {
            if(channels<1 || channels>32 || rate<8000 || rate>384000 ||
               !(tag==3 && bits==32 || tag==1 && (bits==16 || bits==24 || bits==32)))
                throw new NotSupportedException("请将播放设备设置为 48 kHz 立体声");
            this.channels=channels;this.rate=rate;
            bytes=bits/8;Stride=bytes*channels;floating=tag==3;
            frame[0]=5;
        }
        float Sample(byte[] p,int i)
        {
            if(floating) return BitConverter.ToSingle(p,i);
            if(bytes==2) return BitConverter.ToInt16(p,i)/32768f;
            if(bytes==4) return BitConverter.ToInt32(p,i)/2147483648f;
            return ((p[i]<<8)|(p[i+1]<<16)|(p[i+2]<<24))/2147483648f;
        }
        void Put(float value)
        {
            int sample=(int)(Math.Max(-1f,Math.Min(1f,value))*32767);
            peak=Math.Max(peak,Math.Abs(sample));
            frame[offset++]=(byte)sample;frame[offset++]=(byte)(sample>>8);
        }
        public void Push(byte[] data,int count,Action<byte[],int> emit)
        {
            for(int i=0;i<count*Stride;i+=Stride)
            {
                float left=Sample(data,i),right=channels>1?Sample(data,i+bytes):left;
                if(channels>2)
                {
                    // Standard Windows 5.1/7.1 order. Include center dialogue, omit LFE.
                    float center=Sample(data,i+2*bytes)*.7071f;
                    left+=center;right+=center;
                    for(int c=4;c<channels;c++)
                        if((c&1)==0) left+=Sample(data,i+c*bytes)*.5f;
                        else right+=Sample(data,i+c*bytes)*.5f;
                    left*=.6f;right*=.6f;
                }
                if(first) {lastLeft=left;lastRight=right;first=false;}
                while(phase<48000)
                {
                    float t=phase/48000f;
                    Put(lastLeft+(left-lastLeft)*t);
                    Put(lastRight+(right-lastRight)*t);
                    if(offset==frame.Length)
                    {
                        emit(frame,peak);
                        offset=1;peak=0;
                    }
                    phase+=rate;
                }
                phase-=48000;lastLeft=left;lastRight=right;
            }
        }
    }
}
