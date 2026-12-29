using System;
using System.Diagnostics;
using System.Threading;

namespace MicLink
{
    static class Downlink
    {
        static int Main(string[] args)
        {
            try
            {
                using(var pc=new Receiver())
                {
                    pc.SetDirect(true);
                    var devices=WaveSink.Devices();
                    var cable=devices.Find(d=>d.Cable);
                    var other=devices.Find(d=>!d.VirtualCable && !d.Name.Contains("Hands-Free"));
                    if(cable==null || other==null) throw new Exception("Need VB-CABLE and a distinct playback endpoint");
                    if(Receiver.RouteError(3,cable,cable)=="") throw new Exception("Feedback guard");
                    if(Receiver.RouteError(3,cable,devices.Find(d=>!d.Cable && d.VirtualCable))=="") throw new Exception("16ch feedback guard");
                    foreach(int mode in new int[]{Receiver.Speaker,Receiver.Duplex})
                    {
                        pc.Output=null;
                        pc.Source=null;
                        pc.Muted=true; // No test sound may reach the physical playback device.
                        pc.SpeakerMuted=false;
                        var options=new ProcessStartInfo(args[0],"-cp build/test io.miclink.ListeningClient "+Receiver.Port+" "+mode)
                            {UseShellExecute=false,RedirectStandardOutput=true};
                        using(var phone=Process.Start(options))
                        {
                            string code=phone.StandardOutput.ReadLine();
                            if(code==null || code!=pc.Code || pc.Mode!=mode || pc.Route!=Transport.Direct) throw new Exception("Pairing");
                            Thread.Sleep(300);
                            if(pc.Streaming || pc.Allow(code)) throw new Exception("No capture before approval");
                            if(!pc.Allow(code,mode==Receiver.Duplex?other:null,cable)) throw new Exception("Approval");
                            if(!SpinWait.SpinUntil(()=>pc.Streaming,4000)) throw new Exception("Not streaming "+pc.Error);
                            if(mode==Receiver.Speaker)
                            {
                                if(!SpinWait.SpinUntil(()=>!pc.Streaming,2500) ||
                                   !SpinWait.SpinUntil(()=>pc.Streaming,4500)) throw new Exception("Speaker reconnect");
                                Thread.Sleep(5100);
                                if(!pc.Streaming) throw new Exception("Idle timeout");
                                Console.WriteLine("Speaker reconnect + 5.1s idle heartbeats OK");
                            }
                            if(mode==Receiver.Duplex)
                            {
                                var enabled=new SpeechOptions(true,false,1,false,true);
                                if(!SpinWait.SpinUntil(()=>pc.UsesPhoneEcho && pc.Frames>2,2000) || pc.PhoneActive)
                                    throw new Exception("Expected duplex with echo off");
                                pc.Enhancement=enabled;
                                if(!SpinWait.SpinUntil(()=>pc.PhoneActive,2000) || pc.SpeechWarning!="")
                                    throw new Exception("Phone echo start");
                                pc.Enhancement=SpeechOptions.Default;
                                if(!SpinWait.SpinUntil(()=>!pc.PhoneActive,2000)) throw new Exception("Phone echo stop");
                                pc.Enhancement=enabled;
                                if(!SpinWait.SpinUntil(()=>pc.PhoneFailed && pc.SpeechWarning!="",2000))
                                    throw new Exception("Missing phone echo failure");
                                pc.Enhancement=SpeechOptions.Default;
                                if(!SpinWait.SpinUntil(()=>!pc.PhoneFailed && pc.SpeechWarning=="",2000))
                                    throw new Exception("Failed echo state persisted");
                                pc.Enhancement=enabled;
                                if(!SpinWait.SpinUntil(()=>pc.PhoneActive,2000)) throw new Exception("Phone echo retry");
                                Console.WriteLine("Duplex echo control, live on/off, error and recovery OK");
                            }
                            using(var sink=new WaveSink(cable.Id))
                            {
                                var frame=new byte[960];
                                for(int i=0;i<480;i++)
                                {
                                    int v=(int)(2000*Math.Sin(i*Math.PI/24));
                                    frame[2*i]=(byte)v;frame[2*i+1]=(byte)(v>>8);
                                }
                                for(int i=0;i<120;i++)
                                {
                                    if(i==50) pc.SpeakerMuted=true;
                                    if(i==90) pc.SpeakerMuted=false;
                                    sink.Write(frame);
                                    Thread.Sleep(10);
                                }
                            }
                            if(mode==Receiver.Duplex && (pc.MicProfile!="普通麦克风" || pc.Frames<55)) throw new Exception("No mic uplink");
                            if(mode==Receiver.Duplex && pc.Level!=0) throw new Exception("Muted mic meter must be silent");
                            if(mode==Receiver.Speaker && pc.Frames!=0) throw new Exception("Unexpected mic");
                            pc.Disconnect();
                            if(!phone.WaitForExit(9000)) throw new Exception("phone timeout");
                            Console.WriteLine(phone.StandardOutput.ReadToEnd());
                            if(phone.ExitCode!=0 || !SpinWait.SpinUntil(()=>pc.Peer=="",3000))
                                throw new Exception("Disconnect failed "+pc.Error);
                        }
                    }
                }
                Console.WriteLine("Java stereo downlink & duplex with real VB-CABLE loopback, mute, stop, authorization OK");
                return 0;
            }
            catch(Exception ex) { Console.Error.WriteLine(ex);return 1; }
        }
    }
}
