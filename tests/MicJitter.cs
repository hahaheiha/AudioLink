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
            foreach(int batch in new[]{1,12})
                if(!Measure(cable,batch)) failures++;
            return failures;
        }

        static bool Measure(Endpoint cable,int batch)
        {
            const int total=300;
            int drops=0,frames=0,quiet=0,gaps=0,missing=0;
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
            using(var capture=new LoopbackSource(cable))
            using(var sink=new WaveSink(cable.Id))
            {
                var clock=Stopwatch.StartNew();
                int sent=0;
                while(clock.ElapsedMilliseconds<total*10+500)
                {
                    while(sent<total && clock.ElapsedMilliseconds>=sent*10)
                    {
                        for(int i=0;i<batch;i++)
                            if(!sink.Write(tone)) drops++;
                        sent+=batch;
                    }
                    for(int i=0;i<16 && capture.Pump(check);i++) {}
                    Thread.Sleep(1);
                }
            }
            Console.WriteLine("VB-CABLE batch {0} ms, sent {1}, dropped {2}, audible frames {3}, internal gaps {4}, silent {5} ms",
                batch*10,total,drops,frames,gaps,missing*10);
            return drops==0 && frames>=total-5 && missing<=5;
        }
    }
}
