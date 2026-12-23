using System;
using System.Diagnostics;

namespace MicLink
{
    static class SpeechTest
    {
        static void Expect(bool ok,string text)
        {
            if(!ok) throw new Exception(text);
        }
        static double Measure(int noise,bool gain,bool echo)
        {
            var random=new Random(721);
            var history=new float[8][];
            var pcm=new byte[960];
            double before=0,after=0;
            using(var filter=new WebRtcApm(noise>=0,Math.Max(0,noise),gain,echo))
            {
                for(int n=0;n<500;n++)
                {
                    // A known 80 ms delayed copy of synthetic broadband playback.
                    var render=new float[480];
                    for(int i=0;i<480;i++)
                    {
                        render[i]=(float)(random.NextDouble()-.5)*.2f;
                        short sample=echo && n>=8?(short)(history[n%8][i]*15000):
                            gain?(short)(Math.Sin(i*Math.PI/40)*1400):(short)((random.NextDouble()-.5)*3000);
                        pcm[2*i]=(byte)sample;pcm[2*i+1]=(byte)(sample>>8);
                        if(n>=300) before+=sample*sample;
                    }
                    if(echo) filter.Render(render);
                    history[n%8]=render;
                    filter.Capture(pcm);
                    if(n>=300) for(int i=0;i<480;i++)
                    {
                        int sample=BitConverter.ToInt16(pcm,2*i);
                        after+=(double)sample*sample;
                    }
                }
            }
            return 10*Math.Log10(after/before);
        }
        sealed class SimulatedSpeaker : IRenderReference
        {
            public bool Closed;
            public float[] Next() {return null;}
            public void Dispose() {Closed=true;}
        }
        static void Switching(Endpoint cable,Endpoint realtek)
        {
            var halo=new Endpoint(2,"Halo Soundbar","halo");
            var devices=new System.Collections.Generic.List<Endpoint>{cable,realtek,halo};
            var auto=new SpeechOptions(true,true,1,true,true);
            var selected=auto.Resolve(cable,devices,realtek.DeviceId);
            var pcm=new byte[960];
            Endpoint active=null;
            SimulatedSpeaker current=null;
            int opens=0;
            using(var speech=new Speech(cable,true,device=>{
                if(current!=null) Expect(current.Closed,"Previous reference not released");
                opens++;active=device;return current=new SimulatedSpeaker();
            }))
            {
                speech.Process(pcm,selected,false);
                Expect(active==realtek && speech.Warning=="","Default reference");
                selected=selected.Resolve(cable,devices,"HALO");
                speech.Process(pcm,selected,false);
                Expect(active==halo && opens==2 && speech.Warning=="","Live default switch");
                speech.Process(pcm,selected.Resolve(cable,devices,"halo"),false);
                Expect(opens==2,"Unexpected DSP reset");
                var pin=new SpeechOptions(true,true,1,true,true,realtek.DeviceId).Resolve(cable,devices,"halo");
                speech.Process(pcm,pin,false);
                Expect(active==realtek && opens==3 && speech.Warning=="","Manual override");
                devices.Remove(realtek);
                pin=pin.Resolve(cable,devices,"halo");
                speech.Process(pcm,pin,false);
                Expect(pin.Reference==null && current.Closed && speech.Warning!="","Missing pinned device");
                devices.Add(new Endpoint(7,"Reconnected",realtek.DeviceId));
                speech.Process(pcm,pin.Resolve(cable,devices,"halo"),false);
                Expect(active.Id==7 && opens==4 && speech.Warning=="","Pinned endpoint restored by stable ID");
                Expect(auto.Resolve(cable,devices,cable.DeviceId).Reference==null,"Virtual feedback guard");
            }
            Expect(current.Closed,"Reference leak");
            Console.WriteLine("Simulated Realtek / Halo switch, manual override, unplug and reconnect OK");
        }
        static int Main()
        {
            try
            {
                var raw=new byte[960];
                new Random(26).NextBytes(raw);
                var pcm=(byte[])raw.Clone();
                var defaults=SpeechOptions.Default;
                var live=new SpeechOptions(true,true,1,true,false);
                var noReference=new SpeechOptions(true,false,1,false,true);
                var cable=new Endpoint(0,"CABLE Input","cable");
                var speakers=new Endpoint(1,"Speakers","speakers");
                Expect(!SpeechOptions.CanReference(cable,cable) && !SpeechOptions.CanReference(speakers,speakers)
                    && SpeechOptions.CanReference(cable,speakers),"Echo route guard");
                WebRtcApm.WarmUp();
                Switching(cable,speakers);
                using(var pipeline=new Speech(cable))
                {
                    pipeline.Process(pcm,defaults,false);
                    Expect(Convert.ToBase64String(pcm)==Convert.ToBase64String(raw),"Raw path");
                    pipeline.Process(pcm,noReference,false);
                    Expect(pipeline.Warning!="" && Convert.ToBase64String(pcm)==Convert.ToBase64String(raw),"No reference fallback");
                    pipeline.Process(pcm,live,false);
                    Expect(pipeline.Warning=="" && Convert.ToBase64String(pcm)!=Convert.ToBase64String(raw),"Enable live");
                    pipeline.Process(pcm,live,true);
                    Expect(Array.TrueForAll(pcm,x=>x==0),"Mute must output silence");
                    raw.CopyTo(pcm,0);
                    pipeline.Process(pcm,defaults,false);
                    Expect(Convert.ToBase64String(pcm)==Convert.ToBase64String(raw),"Return to dry PCM");
                }
                using(var remote=new Speech(cable,false))
                {
                    raw.CopyTo(pcm,0);
                    remote.Process(pcm,new SpeechOptions(true,false,1,false,true),false);
                    Expect(remote.Warning=="" && Convert.ToBase64String(pcm)==Convert.ToBase64String(raw),"No second AEC on PC");
                    remote.Process(pcm,new SpeechOptions(true,true,1,true,true),false);
                    Expect(remote.Warning=="" && Convert.ToBase64String(pcm)!=Convert.ToBase64String(raw),"Keep PC noise and gain");
                }
                double low=Measure(0,false,false),mid=Measure(1,false,false),high=Measure(2,false,false);
                double agc=Measure(-1,true,false),aec=Measure(-1,false,true);
                Console.WriteLine("Noise {0:F1}/{1:F1}/{2:F1} dB; AGC {3:F1} dB; simulated echo {4:F1} dB",low,mid,high,agc,aec);
                Expect(high<mid && mid<low && low<-1 && agc>1 && aec<-6,"Unexpected response");
                using(var all=new WebRtcApm(true,1,true,true))
                {
                    var reference=new float[480];
                    var sw=Stopwatch.StartNew();
                    for(int i=0;i<1000;i++)
                    {
                        raw.CopyTo(pcm,0);
                        all.Render(reference);
                        all.Capture(pcm);
                    }
                    Console.WriteLine("All effects: {0:F3} ms per 10 ms frame",sw.Elapsed.TotalMilliseconds/1000);
                }
                return 0;
            }
            catch(Exception e) {Console.Error.WriteLine(e);return 1;}
        }
    }
}
