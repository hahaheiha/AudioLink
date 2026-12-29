using System;
using System.Diagnostics;
using System.Threading;

namespace MicLink
{
    static class Interop
    {
        static int Main(string[] args)
        {
            foreach(Transport transport in new[]{Transport.Lan,Transport.Direct})
            using(var pc=new Receiver())
            {
                pc.SetDirect(transport==Transport.Direct);
                pc.Output=WaveSink.Devices().Find(d=>d.Steam || d.Cable);
                if(pc.Output==null) {Console.Error.WriteLine("Virtual output required");return 2;}
                var options=new ProcessStartInfo(args[0],"-cp build/test io.miclink.ClientTest "+Receiver.Port+" "+transport.ToString().ToUpperInvariant())
                {UseShellExecute=false,RedirectStandardOutput=true};
                using(var test=Process.Start(options))
                {
                    string code=test.StandardOutput.ReadLine();
                    if(String.IsNullOrEmpty(code) || code!=pc.Code || pc.Route!=transport ||
                       pc.Peer!="JvmPhone  ·  "+(transport==Transport.Lan?"127.0.0.1":"USB"))
                        throw new Exception("Pairing failed");
                    Thread.Sleep(500);
                    if(pc.Streaming || pc.Allow("wrong") || !pc.Allow(code)) throw new Exception("Approval guard failed");
                    if(!SpinWait.SpinUntil(()=>pc.Frames>=75,7000)) throw new Exception("no frames "+pc.Error);
                    if(pc.Level!=1370) throw new Exception("Invalid level");
                    if(pc.MicProfile!="通话语音") throw new Exception("Voice profile");
                    pc.Muted=true;
                    if(!SpinWait.SpinUntil(()=>!pc.Streaming,4000)) throw new Exception("no simulated interruption");
                    if(!SpinWait.SpinUntil(()=>pc.Streaming && pc.Frames>=55,7000)) throw new Exception("reconnect failed");
                    if(pc.MicProfile!="普通麦克风（通话音源不可用）") throw new Exception("Fallback profile");
                    if(transport==Transport.Direct) pc.SetDirect(false);
                    else pc.Disconnect();
                    if(!test.WaitForExit(8000) || test.ExitCode!=0) throw new Exception("disconnect failed");
                    Console.WriteLine("Android Java transport + Windows TLS, matching codes, PCM, heartbeat, reconnect, stop OK");
                }
            }
            return 0;
        }
    }
}
