using System;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Threading;

namespace MicLink
{
    // Explicit opt-in only. Uses silence on the uplink and never saves any PCM.
    static class LocalPlaybackTest
    {
        static void Check(bool ok,string label)
        {
            if(!ok) throw new Exception(label);
        }
        static int Main(string[] args)
        {
            if(args.Length!=1) return 2;
            try
            {
                var devices=WaveSink.Devices();
                var selected=devices.Find(d=>d.Name==args[0]);
                var cable=devices.Find(d=>d.Cable);
                Check(LocalPlayback.Supported(selected) && cable!=null,"Expected physical speaker + VB-CABLE");
                using(var vol=new LoopbackSource.EndpointVolume(selected.DeviceId))
                {
                    bool before=vol.Muted;
                    float level=vol.Level;
                    try
                    {
                        for(int pass=0;pass<5;pass++) Run(selected,cable,vol,pass);
                        Check(Math.Abs(vol.Level-level)<.001,"changed speaker volume");
                    }
                    finally
                    {
                        if(vol.Muted!=before) vol.Muted=before;
                        Console.WriteLine("Original mute="+before+" final mute="+vol.Muted+" volume="+level+" -> "+vol.Level);
                    }
                }
                return 0;
            }
            catch(Exception e){Console.Error.WriteLine(e);return 1;}
        }
        static void Run(Endpoint source,Endpoint cable,LoopbackSource.EndpointVolume vol,int pass)
        {
            bool original=vol.Muted;
            if(pass==3) vol.Muted=true;
            bool start=vol.Muted;
            using(var pc=new Receiver())
            using(var tcp=new TcpClient("127.0.0.1",Receiver.Port))
            using(var ssl=new SslStream(tcp.GetStream(),false,(s,c,h,e)=>true))
            {
                tcp.ReceiveTimeout=3000;
                ssl.AuthenticateAsClient("MicLink",null,SslProtocols.Tls12,false);
                var nonce=new byte[32];
                using(var rng=RandomNumberGenerator.Create()) rng.GetBytes(nonce);
                int mode=pass==1?Receiver.Duplex:Receiver.Speaker;
                ssl.Write(System.Text.Encoding.ASCII.GetBytes(Receiver.Protocol));
                ssl.WriteByte((byte)mode);ssl.Write(nonce,0,32);ssl.WriteByte(1);ssl.WriteByte(65);
                Check(ssl.ReadByte()==1,"request");
                ssl.WriteByte(1);
                Check(vol.Muted==start,"must not mute before approval");
                Check(pc.Allow(pc.Code,cable,source,mode,pass!=2,pass!=4),"approval");
                Check(ssl.ReadByte()==2,"start "+pc.Error);
                if(mode==Receiver.Duplex) ssl.WriteByte(0);
                Check(vol.Muted==(pass!=2 || start),"unexpected mute after approval "+pass);
                if(pass==0)
                {
                    pc.SetLocalOptions(false,true);
                    Check(vol.Muted==start,"live mirror");
                    pc.SetLocalOptions(true,true);
                    Check(vol.Muted,"live mute");
                    ssl.WriteByte(0);
                }
                if(pass==1)
                {
                    // Check the entire path while both directions are open.
                    using(var tone=new WaveSink(source.Id))
                    {
                        var pcm=new byte[960];
                        var uplink=new byte[961];uplink[0]=1;
                        var packet=new byte[1920];
                        for(int k=0;k<480;k++)
                        {
                            int sample=(int)(600*Math.Sin(k*Math.PI/24));
                            pcm[k*2]=(byte)sample;pcm[2*k+1]=(byte)(sample>>8);
                        }
                        int hits=0;
                        var clock=System.Diagnostics.Stopwatch.StartNew();
                        while(clock.ElapsedMilliseconds<1800 && hits<25)
                        {
                            Check(vol.Muted,"endpoint no longer muted");
                            tone.Write(pcm);ssl.Write(uplink,0,uplink.Length);
                            int type=ssl.ReadByte();
                            if(type==2) continue;
                            Check(type==5,"PCM frame");
                            for(int offset=0;offset<packet.Length;)
                            {
                                int count=ssl.Read(packet,offset,packet.Length-offset);
                                Check(count>0,"network closed");
                                offset+=count;
                            }
                            double x=0,y=0;
                            for(int k=0;k<480;k++)
                            {
                                short sample=BitConverter.ToInt16(packet,4*k);
                                x+=sample*Math.Cos(k*Math.PI/24);
                                y+=sample*Math.Sin(k*Math.PI/24);
                            }
                            if(Math.Sqrt(x*x+y*y)/240>10) hits++;
                        }
                        Check(hits>=20 && pc.Frames>0,"muted duplex signal missing");
                        Console.WriteLine("Muted duplex TLS frames with 1kHz="+hits+" mic frames="+pc.Frames);
                    }
                    Thread.Sleep(180);
                    tcp.Close(); // Unexpected loss.
                }
                if(pass==2)
                {
                    pc.SetLocalOptions(true,true);
                    Check(vol.Muted,"exit precondition");
                    pc.Dispose();
                    Check(vol.Muted==start,"exit restoration");
                    Console.WriteLine("Live opt-in and process disposal OK");
                    return;
                }
                if(pass>=3) pc.Disconnect();
                Check(SpinWait.SpinUntil(()=>pc.Peer=="",4000),"peer cleanup");
                Check(vol.Muted==(pass==4 || start),"wrong disconnect state");
                Console.WriteLine("Pass "+pass+" OK");
            }
            if(vol.Muted!=original) vol.Muted=original;
        }
    }
}
