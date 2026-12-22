using System;
using System.IO;

namespace MicLink
{
    // Published as one immutable snapshot. Only the receive thread touches APM.
    sealed class SpeechOptions
    {
        public static readonly SpeechOptions Default=new SpeechOptions(false,true,1,true,false);
        public readonly bool Enabled,Noise,Gain,Echo;
        public readonly int Level;
        public SpeechOptions(bool enabled,bool noise,int level,bool gain,bool echo)
        {
            Enabled=enabled && (noise || gain || echo);
            Noise=noise;Level=level>=0 && level<=2?level:1;Gain=gain;Echo=echo;
        }
        public static SpeechOptions Load(string file)
        {
            try
            {
                var s=File.ReadAllText(file).Trim().Split(',');
                int level;
                if(s.Length!=5 || !Int32.TryParse(s[2],out level) || level<0 || level>2) return Default;
                for(int i=0;i<5;i++) if(i!=2 && s[i]!="0" && s[i]!="1") return Default;
                return new SpeechOptions(s[0]=="1",s[1]=="1",level,s[3]=="1",s[4]=="1");
            }
            catch(IOException) {return Default;}
            catch(UnauthorizedAccessException) {return Default;}
        }
        public bool Save(string file)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllText(file,String.Join(",",Enabled?1:0,Noise?1:0,Level,Gain?1:0,Echo?1:0));
                return true;
            }
            catch(IOException) {return false;}
            catch(UnauthorizedAccessException) {return false;}
        }
        public static bool CanReference(Endpoint output,Endpoint source)
        {
            return source!=null && !String.IsNullOrEmpty(source.DeviceId) && !source.VirtualCable &&
                !source.Steam && !source.Same(output);
        }
    }

    // Only the selected local playback device is used as the echo reference.
    // Keep a bounded FIFO of mono render frames for the 10 ms mic clock.
    sealed class EchoReference : IDisposable
    {
        readonly LoopbackSource input;
        readonly float[][] frames=new float[12][];
        readonly Action<byte[],int> enqueue;
        int head,count;
        public EchoReference(Endpoint source)
        {
            for(int i=0;i<frames.Length;i++) frames[i]=new float[480];
            enqueue=Push;
            input=new LoopbackSource(source);
        }
        void Push(byte[] packet,int peak)
        {
            if(count==frames.Length) {head=(head+1)%frames.Length;count--;}
            var frame=frames[(head+count++)%frames.Length];
            for(int i=0;i<480;i++)
            {
                int k=1+i*4;
                int l=(short)(packet[k]|packet[k+1]<<8);
                int r=(short)(packet[k+2]|packet[k+3]<<8);
                frame[i]=(l+r)/65536f;
            }
        }
        public float[] Next()
        {
            for(int n=0;n<12 && input.Pump(enqueue);n++) {}
            if(count==0) return null;
            var result=frames[head];
            head=(head+1)%frames.Length;count--;
            return result;
        }
        public void Dispose() {input.Dispose();}
    }

    sealed class Speech : IDisposable
    {
        readonly Endpoint output,source;
        readonly bool localEcho;
        WebRtcApm apm;
        SpeechOptions current;
        EchoReference reference;
        public string Warning {get;private set;}
        public Speech(Endpoint output,Endpoint source,bool localEcho=true)
        {
            this.output=output;this.source=source;this.localEcho=localEcho;Warning="";
        }

        static bool TryReference(Endpoint output,Endpoint source,out EchoReference reference)
        {
            reference=null;
            if(!SpeechOptions.CanReference(output,source)) return false;
            try {reference=new EchoReference(source);return true;}
            catch(Exception) {return false;}
        }
        void Configure(SpeechOptions options,bool skipEcho)
        {
            Release();
            current=options;
            Warning="";
            if(!options.Enabled) return;
            if(localEcho && options.Echo && (skipEcho || !TryReference(output,source,out reference)))
                Warning="回声消除不可用，请检查电脑播放设备。";
            if(options.Noise || options.Gain || reference!=null)
                apm=new WebRtcApm(options.Noise,options.Level,options.Gain,reference!=null);
        }

        public void Process(byte[] pcm,SpeechOptions options,bool muted)
        {
            // Discard any delayed speech on mute. Never pass pre-mute samples on resume.
            if(muted) {Array.Clear(pcm,0,pcm.Length);options=SpeechOptions.Default;}
            try
            {
                if(current!=options) Configure(options,false);
                if(apm==null) return;
                if(reference!=null)
                {
                    try {apm.Render(reference.Next());}
                    catch(Exception) {Configure(options,true);}
                }
                if(apm!=null) apm.Capture(pcm);
            }
            catch(Exception)
            {
                // Fail open to the original PCM. Retry only after a settings change.
                Release();
                current=options;
                Warning="语音增强不可用，已使用原声。";
            }
        }
        void Release()
        {
            if(reference!=null) {reference.Dispose();reference=null;}
            if(apm!=null) {apm.Dispose();apm=null;}
        }
        public void Dispose() {Release();}
    }
}
