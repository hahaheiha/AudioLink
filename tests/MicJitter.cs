using System;
using System.Diagnostics;
using System.Threading;

namespace MicLink
{
    // Feed the Windows output stage the same 10 ms frames the TLS reader delivers.
    // Only use a virtual cable. Measure missing audio inside the tone, excluding
    // leading and trailing silence. The caller must have exclusive use of the cable.
    static class MicJitter
    {
        static int Main()
        {
            var cable=WaveSink.Devices().Find(d=>d.Cable && d.DeviceId!=null);
            if(cable==null) throw new Exception("Need VB-CABLE");
            int failures=0;
            WebRtcApm.WarmUp();
            foreach(int batch in new[]{1,12})
                if(!Measure(cable,batch,false)) failures++;
            if(!Measure(cable,12,true)) failures++;
            if(!ReferenceSignal(cable)) failures++;
            return failures;
        }

        // Exercise the same WASAPI stereo-to-mono reference used by AEC, but
        // only against our synthetic cable signal, never the physical desktop.
        static bool ReferenceSignal(Endpoint cable)
        {
            var frame=new byte[WaveSink.FrameBytes];
            for(int i=0;i<480;i++)
            {
                short sample=(short)(3000*Math.Sin(i*Math.PI/24));
                frame[2*i]=(byte)sample;
                frame[2*i+1]=(byte)(sample>>8);
            }
            int hits=0;
            using(var reference=new EchoReference(cable))
            using(var tone=new WaveSink(cable.Id))
            {
                for(int i=0;i<100;i++)
                {
                    if(i<80) tone.Write(frame);
                    Thread.Sleep(10);
                    var signal=reference.Next();
                    if(signal!=null && Array.Exists(signal,x=>Math.Abs(x)>.005f)) hits++;
                }
            }
            Console.WriteLine("Echo reference on VB-CABLE: "+hits+" active frames");
            return hits>35;
        }

        static bool Measure(Endpoint cable,int batch,bool enhanced)
        {
            const int total=300;
            int maxLateMs=0,drops=0,frames=0,quiet=0,gaps=0,missing=0;
            var tone=new byte[WaveSink.FrameBytes];
            for(int i=0;i<480;i++)
            {
                int value=(int)(3000*Math.Sin(i*Math.PI/24));
                tone[2*i]=(byte)value;
                tone[2*i+1]=(byte)(value>>8);
            }
            Action<byte[],int> check=(packet,peak)=>{
                if(peak<100)
                {
                    if(frames>0) quiet++;
                    return;
                }
                if(quiet>0) {gaps++;missing+=quiet;quiet=0;}
                frames++;
            };
            var options=new SpeechOptions(enhanced,true,1,true,false);
            var processed=new byte[tone.Length];
            using(var speech=new Speech(cable,null))
            using(var capture=new LoopbackSource(cable))
            using(var sink=new WaveSink(cable.Id))
            {
                var clock=Stopwatch.StartNew();
                int sent=0;
                while(clock.ElapsedMilliseconds<total*10+500)
                {
                    while(sent<total && clock.ElapsedMilliseconds>=sent*10)
                    {
                        maxLateMs=Math.Max(maxLateMs,(int)clock.ElapsedMilliseconds-sent*10);
                        for(int i=0;i<batch;i++)
                        {
                            tone.CopyTo(processed,0);
                            speech.Process(processed,options,false);
                            if(speech.Warning!="") throw new Exception(speech.Warning);
                            if(!sink.Write(processed)) drops++;
                        }
                        sent+=batch;
                    }
                    for(int i=0;i<16 && capture.Pump(check);i++) {}
                    Thread.Sleep(1);
                }
            }
            Console.WriteLine((enhanced?"Enhanced ":"Dry ")+"VB-CABLE batch {0} ms, sent {1}, dropped {2}, audible frames {3}, internal gaps {4}, silent {5} ms, max feeder lag {6} ms",
                batch*10,total,drops,frames,gaps,missing*10,maxLateMs);
            return drops==0 && frames>=total-5 && missing<=5;
        }
    }
}
