using System;
using System.Net;
using System.Net.Sockets;
using System.Net.Security;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Threading;

namespace MicLink
{
    static class Loopback
    {
        static void Expect(bool ok,string why) { if(!ok) throw new Exception(why); }
        static void Main(string[] args)
        {
            try { Run(args); }
            catch(Exception ex) { Console.Error.WriteLine(ex); Environment.ExitCode=1; }
        }
        static int ExpectedEnhancedPeak(byte[] packet)
        {
            var pcm=new byte[WaveSink.FrameBytes];
            using(var apm=new WebRtcApm(true,1,true,false))
            {
                for(int i=0;i<50;i++)
                {
                    Buffer.BlockCopy(packet,1,pcm,0,pcm.Length);
                    apm.Capture(pcm);
                }
            }
            int peak=0;
            for(int k=0;k<pcm.Length;k+=2)
                peak=Math.Max(peak,Math.Abs((int)BitConverter.ToInt16(pcm,k)));
            return peak;
        }
        static void Run(string[] args)
        {
            var example=new DisconnectNotice("Phone",new TimeSpan(1,2,3,4),new DateTime(2026,12,21,9,8,7));
            Expect(example.Summary=="本次时长 26:03:04   ·   断开时间 2026-12-21 09:08:07","Long session display");
            Expect(DisconnectNotice.FormatDuration(TimeSpan.Zero)=="00:00:00","Short session display");
            var devices=WaveSink.Devices();
            foreach(var d in devices) Console.WriteLine(d.Id+" "+d.Name);
            var outDev=devices.Find(d=>d.Steam);
            if(outDev==null) outDev=devices.Find(d=>d.Cable);
            Expect(outDev!=null,"Test uses a virtual device only");
            using(var pc=new Receiver())
            using(var udp=new UdpClient(0))
            {
                pc.Output=outDev;
                udp.Client.ReceiveTimeout=2000;
                var query=System.Text.Encoding.UTF8.GetBytes("AL2 FIND TestPhone");
                udp.Send(query,query.Length,new IPEndPoint(IPAddress.Loopback,Receiver.Port));
                IPEndPoint end=null;
                Expect(System.Text.Encoding.UTF8.GetString(udp.Receive(ref end)).StartsWith("AL2 PC ") && pc.Phones().Length==1,"LAN discovery");
                Console.WriteLine("Discovery OK");
                using(var foreign=new TcpClient("127.0.0.1",Receiver.Port))
                using(var invalid=new SslStream(foreign.GetStream(),false,(s,c,h,e)=>true))
                {
                    foreign.ReceiveTimeout=3000;
                    invalid.AuthenticateAsClient("MicLink",null,SslProtocols.Tls12,false);
                    invalid.Write(new byte[]{1,0,0},0,3);
                    Expect(invalid.ReadByte()==11 && pc.Code=="" && pc.Peer=="" && !pc.Streaming,
                        "Unexpected pairing or streaming on protocol mismatch");
                }
                Console.WriteLine("Protocol mismatch rejected before pairing");
                using(var client=new TcpClient("127.0.0.1",Receiver.Port))
                using(var test=new SslStream(client.GetStream(),false,(s,c,h,e)=>true))
                {
                    client.ReceiveTimeout=3000;
                    test.AuthenticateAsClient("MicLink",null,SslProtocols.Tls12,false);
                    test.Write(System.Text.Encoding.ASCII.GetBytes(Receiver.Protocol));
                    test.WriteByte(Receiver.Mic|(int)Transport.Direct);
                    test.Write(new byte[32],0,32);test.WriteByte(1);test.WriteByte(65);
                    Expect(test.ReadByte()==3 && pc.Code=="","Direct disabled");
                }
                Console.WriteLine("Disabled USB direct blocked before pairing");
                WebRtcApm.WarmUp();
                var token=new byte[32];using(var rng=RandomNumberGenerator.Create()) rng.GetBytes(token);
                for(int pass=0;pass<4;pass++)
                {
                    if(pass==3) using(var rng=RandomNumberGenerator.Create()) rng.GetBytes(token);
                    var attempt=System.Diagnostics.Stopwatch.StartNew();
                    DateTime beforeEnd=DateTime.MinValue;
                    TimeSpan beforeDuration=TimeSpan.Zero;
                    using(var tcp=new TcpClient("127.0.0.1",Receiver.Port))
                    using(var ssl=new SslStream(tcp.GetStream(),false,(s,c,h,e)=>true))
                    {
                        tcp.ReceiveTimeout=4000;
                        tcp.NoDelay=true;
                        ssl.AuthenticateAsClient("MicLink",null,SslProtocols.Tls12,false);
                        ssl.Write(System.Text.Encoding.ASCII.GetBytes(Receiver.Protocol));
                        byte request=(byte)(Receiver.Mic|(int)(pass==3?Transport.Tether:Transport.Lan));
                        ssl.WriteByte(request);ssl.Write(token,0,32);ssl.WriteByte(1);ssl.WriteByte(65);
                        int reply=ssl.ReadByte();
                        if(pass==2) {Expect(reply==3,"Revoked token");continue;}
                        if(pass==0 || pass==3)
                        {
                            Expect(reply==1 && !pc.Streaming,"Permission required");
                            var raw=ssl.RemoteCertificate.GetRawCertData();
                            var data=new byte[raw.Length+33];raw.CopyTo(data,0);
                            Expect(pc.Route==(pass==3?Transport.Tether:Transport.Lan),"Transport");
                            data[raw.Length]=request;token.CopyTo(data,raw.Length+1);
                            var hash=SHA256.Create().ComputeHash(data);
                            string code=((hash[0]*65536+hash[1]*256+hash[2])%1000000).ToString("D6");
                            Expect(code==pc.Code,"Authentication code");
                            pc.Allow(code);ssl.WriteByte(1);reply=ssl.ReadByte();
                        }
                        Expect(reply==2,"Cannot start "+pc.Error);
                        ssl.WriteByte(0); // Standard mic profile, also on reconnect.
                        Expect(pc.MaxGapMs==0 && pc.Drops==0,"Fresh session counters");
                        var frame=new byte[961];
                        frame[0]=1;
                        for(int k=0;k<480;k++)
                        {
                            int sample=(int)(1500*Math.Sin(2*Math.PI*1000*k/48000));
                            frame[2*k+1]=(byte)sample;frame[2*k+2]=(byte)(sample>>8);
                        }
                        int enhanced=ExpectedEnhancedPeak(frame);
                        Expect(enhanced!=1500,"Need distinct processed and raw levels");
                        for(int j=1;j<=100;j++)
                        {
                            if(j==1 || j==51)
                                pc.Enhancement=new SpeechOptions(j==1,true,1,true,false);
                            ssl.Write(frame,0,frame.Length);
                            if(j%25==0) Expect(ssl.ReadByte()==2,"Missing heartbeat");
                            if(j==50) Expect(pc.Level==enhanced,"Mic meter must match processed PCM");
                            // On reconnect simulate delivery in ten-frame batches.
                            if(pass!=1) Thread.Sleep(10);
                            else if(j%10==0) Thread.Sleep(100);
                        }
                        Expect(pc.SpeechWarning=="","Enhanced receiver failed");
                        Expect(pc.Level==1500 && pc.Frames==100,"Raw PCM after bypass");
                        Console.WriteLine("Mic meter enhanced "+enhanced+", bypass "+pc.Level);
                        if(pass==1) Expect(pc.MaxGapMs>=80 && pc.Drops==0,"Burst delivery");
                        Console.WriteLine("Stream pass "+pass+" OK, drops "+pc.Drops+", max gap "+pc.MaxGapMs+" ms");
                        beforeEnd=DateTime.Now;
                        beforeDuration=pc.Elapsed;
                        if(pass==1)
                        {
                            pc.Disconnect();ssl.Write(frame,0,frame.Length);
                            Expect(ssl.ReadByte()==3,"Disconnect");
                        }
                        if(pass==3) ssl.WriteByte(0);
                    }
                    Expect(SpinWait.SpinUntil(()=>pc.Peer=="",2500),"Peer cleanup");
                    DisconnectNotice notice=null;
                    Expect(SpinWait.SpinUntil(()=>pc.TryGetDisconnect(out notice),1000) && notice.Peer.StartsWith("A  ·  "),"Disconnect notice");
                    Expect(notice.EndedAt.Kind==DateTimeKind.Local && notice.EndedAt>=beforeEnd && notice.EndedAt<=DateTime.Now,"Local end time");
                    Expect(beforeDuration.TotalMilliseconds>=900 && notice.Duration>=beforeDuration && notice.Duration<=attempt.Elapsed,"Per-session duration");
                    Console.WriteLine(notice.Summary);
                    Expect(!pc.TryGetDisconnect(out notice),"Duplicate notice");
                    if(pass==0)
                    {
                        foreach(byte change in new byte[]{Receiver.Duplex,Receiver.Mic|(int)Transport.Direct,Receiver.Mic|(int)Transport.Tether})
                        using(var client=new TcpClient("127.0.0.1",Receiver.Port))
                        using(var test=new SslStream(client.GetStream(),false,(s,c,h,e)=>true))
                        {
                            client.ReceiveTimeout=3000;
                            test.AuthenticateAsClient("MicLink",null,SslProtocols.Tls12,false);
                            test.Write(System.Text.Encoding.ASCII.GetBytes(Receiver.Protocol));
                            test.WriteByte(change);test.Write(token,0,32);test.WriteByte(1);test.WriteByte(65);
                            Expect(test.ReadByte()==3 && !pc.Streaming,"Cannot change mode or transport on resume");
                        }
                    }
                    if(pass==3) Expect(!pc.CanResume,"Phone stopped intentionally");
                }
                Console.WriteLine("Pairing, audio, reconnect and revocation OK");
            }
        }
    }
}
