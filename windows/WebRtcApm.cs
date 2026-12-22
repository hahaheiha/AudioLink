using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace MicLink
{
    // C ABI in SoundFlow.Extensions.WebRtc.Apm 1.4.2. Resolve only the verified
    // embedded binary, never a similarly named DLL in the working directory.
    static class ApmNative
    {
        [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
        static extern IntPtr LoadLibraryEx(string path, IntPtr file, uint flags);
        [DllImport("kernel32.dll", ExactSpelling=true)]
        static extern IntPtr GetProcAddress(IntPtr module,string name);

        static IntPtr Load()
        {
            var assembly=Assembly.GetExecutingAssembly();
            byte[] bytes;
            using(var gzip=new GZipStream(assembly.GetManifestResourceStream(
                    IntPtr.Size==8?"apm.x64":"apm.x86"),CompressionMode.Decompress))
            using(var data=new MemoryStream())
            {
                gzip.CopyTo(data);
                bytes=data.ToArray();
            }
            using(var sha=SHA256.Create())
            {
                string hash=BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","");
#if TEST
                string root=AppDomain.CurrentDomain.BaseDirectory;
#else
                string root=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
#endif
                string folder=Path.Combine(root,"AudioLink","apm",hash);
                Directory.CreateDirectory(folder);
                string path=Path.Combine(folder,"webrtc-apm.dll");
                if(!File.Exists(path))
                {
                    string temp=Path.Combine(folder,Guid.NewGuid().ToString("N")+".tmp");
                    File.WriteAllBytes(temp,bytes);
                    try {File.Move(temp,path);}
                    catch(IOException) {File.Delete(temp);if(!File.Exists(path)) throw;}
                }
                using(var file=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read))
                {
                    if(BitConverter.ToString(sha.ComputeHash(file)).Replace("-","")!=hash)
                        throw new InvalidDataException("Invalid audio module");
                    var module=LoadLibraryEx(path,IntPtr.Zero,0x800); // dependency lookup in System32
                    if(module==IntPtr.Zero) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
                    return module;
                }
            }
        }
        static readonly IntPtr module=Load();
        static T Bind<T>(string suffix) where T:class
        {
            var address=GetProcAddress(module,"webrtc_apm_"+suffix);
            if(address==IntPtr.Zero) throw new EntryPointNotFoundException(suffix);
            return (T)(object)Marshal.GetDelegateForFunctionPointer(address,typeof(T));
        }
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] internal delegate IntPtr Create();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] internal delegate void Destroy(IntPtr ptr);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] internal delegate IntPtr StreamConfig(int rate,UIntPtr channels);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] internal delegate void Switch(IntPtr ptr,int value,int mode);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] internal delegate void Gain(IntPtr config,int enabled,int mode,int target,int gain,int limiter);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] internal delegate int Apply(IntPtr ptr,IntPtr config);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] internal delegate int Init(IntPtr ptr);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] internal delegate void Delay(IntPtr ptr,int ms);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] internal delegate int Process(IntPtr ptr,ref IntPtr src,IntPtr input,IntPtr output,ref IntPtr dst);

        internal static readonly Create New=Bind<Create>("create"),Config=Bind<Create>("config_create");
        internal static readonly Destroy Free=Bind<Destroy>("destroy"),FreeConfig=Bind<Destroy>("config_destroy"),
            FreeStream=Bind<Destroy>("stream_config_destroy");
        internal static readonly StreamConfig Stream=Bind<StreamConfig>("stream_config_create");
        internal static readonly Switch Noise=Bind<Switch>("config_set_noise_suppression"),
            Echo=Bind<Switch>("config_set_echo_canceller");
        internal static readonly Gain AutoGain=Bind<Gain>("config_set_gain_controller1");
        internal static readonly Apply Configure=Bind<Apply>("apply_config");
        internal static readonly Init Initialize=Bind<Init>("initialize");
        internal static readonly Delay SetDelay=Bind<Delay>("set_stream_delay_ms");
        internal static readonly Process Forward=Bind<Process>("process_stream"),Reverse=Bind<Process>("process_reverse_stream");
    }

    // One 48 kHz mono, 10 ms frame per call. Every native handle belongs to
    // the mic reader and is disposed with that session. No per-frame pinning.
    sealed class WebRtcApm : IDisposable
    {
        const int Samples=480;
        IntPtr apm,stream;
        GCHandle pin;
        readonly float[] samples=new float[Samples];
        readonly bool echo;
        // Keep native extraction and first-load latency off the receive thread.
        public static void WarmUp()
        {
            try {using(var probe=new WebRtcApm(true,1,false,false)) {}}
            catch(Exception) {} // Speech reports a failure and preserves raw PCM on use.
        }
        static void Check(int result)
        {
            if(result!=0) throw new InvalidOperationException("APM status "+result);
        }
        public WebRtcApm(bool denoise,int level,bool gain,bool cancelEcho)
        {
            echo=cancelEcho;
            try
            {
                apm=ApmNative.New();
                stream=ApmNative.Stream(48000,(UIntPtr)1);
                if(apm==IntPtr.Zero || stream==IntPtr.Zero) throw new InvalidOperationException();
                IntPtr config=ApmNative.Config();
                if(config==IntPtr.Zero) throw new InvalidOperationException();
                try
                {
                    ApmNative.Noise(config,denoise?1:0,level);
                    ApmNative.Echo(config,echo?1:0,0);
                    // Adaptive digital, 6 dB headroom, 9 dB compression gain, limiter.
                    ApmNative.AutoGain(config,gain?1:0,1,6,9,1);
                    Check(ApmNative.Configure(apm,config));
                    Check(ApmNative.Initialize(apm));
                }
                finally {ApmNative.FreeConfig(config);}
                pin=GCHandle.Alloc(samples,GCHandleType.Pinned);
            }
            catch {Dispose();throw;}
        }
        void Process(ApmNative.Process process)
        {
            IntPtr src=pin.AddrOfPinnedObject(),dst=src;
            Check(process(apm,ref src,stream,stream,ref dst));
        }
        public void Render(float[] reference)
        {
            if(reference==null) Array.Clear(samples,0,Samples);
            else Array.Copy(reference,samples,Samples);
            Process(ApmNative.Reverse);
        }
        public void Capture(byte[] pcm)
        {
            for(int i=0;i<Samples;i++)
                samples[i]=(short)(pcm[2*i]|pcm[2*i+1]<<8)/32768f;
            if(echo) ApmNative.SetDelay(apm,0); // AEC3 estimates acoustic/network delay from render history.
            Process(ApmNative.Forward);
            for(int i=0;i<Samples;i++)
            {
                int v=(int)Math.Round(Math.Max(-32768f,Math.Min(32767f,samples[i]*32768f)));
                pcm[2*i]=(byte)v;
                pcm[2*i+1]=(byte)(v>>8);
            }
        }
        public void Dispose()
        {
            if(pin.IsAllocated) pin.Free();
            if(stream!=IntPtr.Zero) {ApmNative.FreeStream(stream);stream=IntPtr.Zero;}
            if(apm!=IntPtr.Zero) {ApmNative.Free(apm);apm=IntPtr.Zero;}
        }
    }
}
