using System;
using System.Threading;

namespace MicLink
{
    static class Speaker
    {
        static int Main()
        {
            try
            {
                var devices=WaveSink.Devices();
                var def=LoopbackSource.DefaultId();
                foreach(var d in devices) Console.WriteLine((def==d.DeviceId?"* ":"  ")+d+" key="+(d.DeviceId!=null));
                var cable=devices.Find(d=>d.Cable);
                if(cable==null || String.IsNullOrEmpty(cable.DeviceId)) throw new Exception("Test requires VB-CABLE");
                int frames=0,hits=0;
                using(var input=new LoopbackSource(cable))
                using(var tone=new WaveSink(cable.Id))
                {
                    var test=new byte[960];
                    for(int i=0;i<480;i++)
                    {
                        int v=(int)(2500*Math.Sin(i*Math.PI/24));
                        test[2*i]=(byte)v;test[2*i+1]=(byte)(v>>8);
                    }
                    Action<byte[],int> check=(packet,peak)=>{
                        if(packet.Length!=1921 || packet[0]!=5) throw new Exception("Invalid packet");
                        double real=0,imaginary=0;
                        for(int k=0;k<480;k++)
                        {
                            short value=BitConverter.ToInt16(packet,1+k*4);
                            real+=value*Math.Cos(k*Math.PI/24);
                            imaginary+=value*Math.Sin(k*Math.PI/24);
                        }
                        if(Math.Sqrt(real*real+imaginary*imaginary)/240>100) hits++;
                        frames++;
                    };
                    for(int n=0;n<130;n++)
                    {
                        if(n<100) tone.Write(test);
                        Thread.Sleep(10);
                        for(int j=0;j<16 && input.Pump(check);j++) {}
                    }
                }
                Console.WriteLine("WASAPI VB-CABLE frames "+frames+"; 1 kHz detected in "+hits);
                if(hits<40) throw new Exception("Signal not found");
                foreach(int rate in new int[]{44100,48000,96000})
                {
                    var convert=new StereoConverter(3,2,rate,32);
                    byte[] samples=new byte[rate*8];
                    for(int n=0;n<rate;n++)
                    {
                        Buffer.BlockCopy(BitConverter.GetBytes(.25f),0,samples,n*8,4);
                        Buffer.BlockCopy(BitConverter.GetBytes(-.25f),0,samples,n*8+4,4);
                    }
                    int total=0;
                    Action<byte[],int> accept=(b,p)=>{
                        if(BitConverter.ToInt16(b,1)!=8191 || BitConverter.ToInt16(b,3)!=-8191) throw new Exception("Stereo mismatch");
                        total++;
                    };
                    convert.Push(samples,257,accept);
                    convert.Push(samples,rate-257,accept);
                    if(total!=100) throw new Exception("Invalid resample length");
                }
                Console.WriteLine("44.1/48/96 kHz stereo conversion OK");
                return 0;
            }
            catch(Exception e) {Console.Error.WriteLine(e);return 1;}
        }
    }
}
