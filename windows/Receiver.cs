using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace MicLink
{
    sealed class DisconnectNotice
    {
        public readonly string Peer;
        public readonly TimeSpan Duration;
        public readonly DateTime EndedAt;

        public DisconnectNotice(string peer,TimeSpan duration,DateTime endedAt)
        {
            Peer=peer;
            Duration=duration;
            EndedAt=endedAt;
        }

        public static string FormatDuration(TimeSpan span)
        {
            return String.Format(System.Globalization.CultureInfo.InvariantCulture,
                "{0:00}:{1:00}:{2:00}",(long)span.TotalHours,span.Minutes,span.Seconds);
        }

        public string Summary
        {
            get {return Lang.T("本次时长 ")+FormatDuration(Duration)+Lang.T("   ·   断开时间 ")+
                EndedAt.ToString("yyyy-MM-dd HH:mm:ss",System.Globalization.CultureInfo.InvariantCulture);}
        }
    }

    sealed class Receiver : IDisposable
    {
        public const int Mic=1, Speaker=2, Duplex=3;
        public volatile int Mode=Mic;
        public bool HasMic { get {return (Mode&Mic)!=0;} }
        public bool HasSpeaker { get {return (Mode&Speaker)!=0;} }
        public volatile Endpoint Source;
        public volatile int SpeakerLevel,SpeakerFrames;
        public volatile bool SpeakerMuted=false;
        readonly LocalPlayback localPlayback=new LocalPlayback();
        public bool MuteLocal {get; private set;}
        public bool RestoreLocal {get; private set;}
        public volatile string LocalWarning="";
        readonly System.Diagnostics.Stopwatch sessionClock=new System.Diagnostics.Stopwatch();
        public TimeSpan Elapsed {get {lock(gate) return sessionClock.Elapsed;}}
        Endpoint approvedSource,approvedOutput;
        int approvedMode;
#if TEST
        public const int Port=44961;
#else
        public const int Port=43961;
#endif
        readonly object gate=new object();
        readonly Dictionary<string,DateTime> phones=new Dictionary<string,DateTime>();
#if TEST
        static readonly IPAddress BindAddress=IPAddress.Loopback;
#else
        static readonly IPAddress BindAddress=IPAddress.Any;
#endif
        readonly TcpListener listener=new TcpListener(BindAddress,Port);
        readonly X509Certificate2 cert;
        UdpClient discovery;
        volatile bool closing;
        int clients;
        string trusted, blocked, pending, current;
        DateTime expires;
        public volatile string Peer="", Code="", Error="", MicProfile="";
        readonly ConcurrentQueue<DisconnectNotice> disconnected=new ConcurrentQueue<DisconnectNotice>();
        public bool TryGetDisconnect(out DisconnectNotice notice) {return disconnected.TryDequeue(out notice);}
        public volatile bool Streaming, Muted=false;
        public volatile int Level, Frames, Drops, MaxGapMs;
        public volatile SpeechOptions Enhancement=SpeechOptions.Default;
        public volatile string SpeechWarning="";
        // Only a duplex peer which advertised V2 may receive control bytes.
        const byte ReadyEcho=8,EchoOff=8,EchoOn=9,EchoFailed=10;
        public volatile bool PhoneControl,PhoneActive,PhoneFailed,SystemVoice;
        public string EchoNotice
        {
            get
            {
                if(!Streaming) return "";
                if(!HasMic) return "仅扬声器模式无需回声消除。";
                if(SystemVoice) return "通话语音由手机系统管理回声消除。";
                if(PhoneControl) return PhoneFailed?"手机回声消除不可用，未消除回声。":
                    PhoneActive?"手机正在消除回声":"正在等待手机启用回声消除…";
                return Mode==Duplex?"旧版手机由电脑消除回声，建议更新手机端。":"";
            }
        }
        public volatile Endpoint Output;
        public bool Discoverable { get {return discovery!=null;} }
        public bool CanResume { get {lock(gate) return trusted!=null && expires>DateTime.UtcNow;} }
        public string[] Phones()
        {
            lock(gate)
            {
                var names=new List<string>(phones.Keys);
                foreach(string name in names) if(phones[name]<DateTime.UtcNow) phones.Remove(name);
                return new List<string>(phones.Keys).ToArray();
            }
        }
        public static string[] Addresses()
        {
            var names=new List<string>();
            foreach(var n in NetworkInterface.GetAllNetworkInterfaces())
            {
                if(n.OperationalStatus!=OperationalStatus.Up || n.NetworkInterfaceType==NetworkInterfaceType.Loopback) continue;
                foreach(var a in n.GetIPProperties().UnicastAddresses)
                    if(a.Address.AddressFamily==AddressFamily.InterNetwork && !a.Address.ToString().StartsWith("169.254.")) names.Add(a.Address.ToString());
            }
            return names.ToArray();
        }
        public Receiver()
        {
            MuteLocal=RestoreLocal=true;
            using(var key=RSA.Create(2048))
            {
                var req=new CertificateRequest("CN=AudioLink",key,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
                using(var generated=req.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1),DateTimeOffset.UtcNow.AddYears(1)))
                    cert=new X509Certificate2(generated.Export(X509ContentType.Pfx));
            }
            listener.Start(8);
            ThreadPool.QueueUserWorkItem(Accept);
            try
            {
                discovery=new UdpClient(new IPEndPoint(BindAddress,Port));
                discovery.EnableBroadcast=true;
                ThreadPool.QueueUserWorkItem(Discover);
            }
            catch(SocketException) { discovery=null; }
        }
        static string Clean(string value)
        {
            var builder=new StringBuilder();
            foreach(char c in value)
                if((char.IsLetterOrDigit(c)||" _.-()".IndexOf(c)>=0) && builder.Length<32) builder.Append(c);
            return builder.Length>0 ? builder.ToString() : "Android";
        }
        void Discover(object unused)
        {
            var remote=new IPEndPoint(IPAddress.Any,0);
            byte[] reply=Encoding.UTF8.GetBytes("ML1 PC "+Environment.MachineName);
            while(!closing)
            {
                try
                {
                    byte[] packet=discovery.Receive(ref remote);
                    if(packet.Length<10||packet.Length>160) continue;
                    string query=Encoding.UTF8.GetString(packet);
                    if(!query.StartsWith("ML1 FIND ",StringComparison.Ordinal)) continue;
                    string phone=Clean(query.Substring(9))+"  ·  "+remote.Address;
                    lock(gate) if(phones.Count<100 || phones.ContainsKey(phone)) phones[phone]=DateTime.UtcNow.AddSeconds(10);
                    discovery.Send(reply,reply.Length,remote);
                }
                catch(ObjectDisposedException) { break; }
                catch(SocketException) { if(!closing) Thread.Sleep(100); }
            }
        }
        public void Search()
        {
            if(discovery==null) return;
            var data=Encoding.ASCII.GetBytes("ML1 SEARCH");
            foreach(var n in NetworkInterface.GetAllNetworkInterfaces())
            {
                if(n.OperationalStatus!=OperationalStatus.Up || n.NetworkInterfaceType==NetworkInterfaceType.Loopback) continue;
                foreach(var a in n.GetIPProperties().UnicastAddresses)
                {
                    if(a.Address.AddressFamily!=AddressFamily.InterNetwork || a.IPv4Mask==null) continue;
                    var ip=a.Address.GetAddressBytes();
                    var mask=a.IPv4Mask.GetAddressBytes();
                    if(mask[3]>=254) continue;
                    for(int i=0;i<4;i++) ip[i]|=(byte)~mask[i];
                    try {discovery.Send(data,data.Length,new IPEndPoint(new IPAddress(ip),Port+1));}
                    catch(SocketException) {}
                }
            }
        }
        void Accept(object unused)
        {
            while(!closing)
            {
                try
                {
                    var client=listener.AcceptTcpClient();
                    if(Interlocked.Increment(ref clients)>8) {client.Close(); Interlocked.Decrement(ref clients);continue;}
                    ThreadPool.QueueUserWorkItem(Handle,client);
                }
                catch(ObjectDisposedException) {break;}
                catch(InvalidOperationException) {break;}
                catch(SocketException) {if(!closing) Thread.Sleep(100);}
            }
        }
        public static string RouteError(int mode,Endpoint output,Endpoint source)
        {
            if((mode&Mic)!=0 && output==null) return "请选择麦克风输出设备";
            if((mode&Speaker)!=0 && (source==null || String.IsNullOrEmpty(source.DeviceId))) return "请选择要共享的电脑播放设备";
            if(mode==Duplex && (source.Same(output) || (source.VirtualCable && output.VirtualCable)))
                return "请为两个方向选择不同设备，避免声音回传";
            return "";
        }
        public bool Allow(string displayedCode,Endpoint selection=null,Endpoint source=null,int displayedMode=0,
                          bool? muteLocal=null,bool? restoreLocal=null)
        {
            lock(gate)
            {
                if(pending==null || Code=="" || Code!=displayedCode || (displayedMode!=0 && displayedMode!=Mode) ||
                   RouteError(Mode,selection??Output,source??Source)!="") return false;
                approvedOutput=Output=selection??Output;
                approvedSource=Source=source??Source;
                approvedMode=Mode;
                if(HasSpeaker)
                {
                    MuteLocal=muteLocal??MuteLocal;
                    RestoreLocal=restoreLocal??RestoreLocal;
                }
                trusted=pending;
                expires=DateTime.UtcNow.AddMinutes(2);
                Code="";
                return true;
            }
        }
        public void SetLocalOptions(bool mute,bool restore)
        {
            lock(gate)
            {
                MuteLocal=mute;
                RestoreLocal=restore;
                if(Streaming && HasSpeaker && trusted!=null && !closing)
                {
                    if(mute)
                    {
                        LocalWarning="";
                        StartLocalMute();
                    }
                    else EndLocalMute(true);
                }
            }
        }
        void StartLocalMute()
        {
            if(!MuteLocal) return;
            try {localPlayback.Start(approvedSource);}
            catch(Exception)
            {
                EndLocalMute(true);
                LocalWarning="电脑静音失败，请检查所选设备的音量设置";
                MuteLocal=false;
            }
        }
        void EndLocalMute(bool restore)
        {
            try {localPlayback.End(restore);}
            catch(Exception) {LocalWarning="未能恢复原设备的音量，请检查 Windows 声音设置";}
        }
        public void Disconnect(string displayedCode=null)
        {
            lock(gate)
            {
                if(displayedCode!=null && Code!=displayedCode) return;
                blocked=current??trusted;
                trusted=null;
                Code="";
                EndLocalMute(RestoreLocal);
            }
        }
        static void ReadAll(Stream s,byte[] data)
        {
            for(int off=0;off<data.Length;)
            {
                int n=s.Read(data,off,data.Length-off);
                if(n<=0) throw new EndOfStreamException();
                off+=n;
            }
        }
        string PairCode(byte[] token)
        {
            using(var sha=SHA256.Create())
            {
                byte[] raw=cert.RawData;
                // Bind the requested direction to the displayed code while keeping
                // microphone-only sessions interoperable with 1.1.
                var all=new byte[raw.Length+token.Length+(Mode==Mic?0:1)];
                raw.CopyTo(all,0);
                if(Mode!=Mic) all[raw.Length]=(byte)Mode;
                token.CopyTo(all,all.Length-token.Length);
                var hash=sha.ComputeHash(all);
                return ((hash[0]*65536+hash[1]*256+hash[2])%1000000).ToString("D6");
            }
        }
        void Handle(object state)
        {
            bool owner=false;
            using(var tcp=(TcpClient)state)
            try
            {
                tcp.NoDelay=true;
                tcp.ReceiveTimeout=5000;
                tcp.SendTimeout=3000;
                using(var ssl=new SslStream(tcp.GetStream(),false))
                {
                    ssl.AuthenticateAsServer(cert,false,SslProtocols.Tls12,false);
                    int mode=ssl.ReadByte();
                    if(mode<Mic || mode>Duplex) return;
                    var nonce=new byte[32];
                    ReadAll(ssl,nonce);
                    string token=Convert.ToBase64String(nonce);
                    int length=ssl.ReadByte();
                    if(length<=0 || length>128) return;
                    var name=new byte[length];ReadAll(ssl,name);
                    bool resume;
                    lock(gate)
                    {
                        if(closing || token==blocked) {ssl.WriteByte(3); return;}
                        if(current!=null) {ssl.WriteByte(4); return;}
                        if(token==trusted && approvedMode!=mode) {ssl.WriteByte(3);return;}
                        resume=token==trusted && DateTime.UtcNow<expires;
                        Mode=mode;
                        current=token;
                        owner=true;
                        Error="";
                        LocalWarning="";
                        Peer=Clean(Encoding.UTF8.GetString(name))+"  ·  "+((IPEndPoint)tcp.Client.RemoteEndPoint).Address;
                        if(!resume)
                        {
                            trusted=null;
                            pending=token;
                            Code=PairCode(nonce);
                        }
                    }
                    if(!resume)
                    {
                        ssl.WriteByte(1);
                        // The phone acknowledges the request. Only the desktop grants access.
                        var response=new byte[1];
                        var read=ssl.BeginRead(response,0,1,null,null);
                        var timeout=System.Diagnostics.Stopwatch.StartNew();
                        bool confirmed=false;
                        while(!closing)
                        {
                            if(!confirmed && read.IsCompleted)
                            {
                                if(ssl.EndRead(read)!=1 || response[0]!=1) return;
                                confirmed=true;
                            }
                            if(confirmed && tcp.Client.Poll(0,SelectMode.SelectRead) && tcp.Available==0) return;
                            bool reject;
                            lock(gate)
                            {
                                if(confirmed && trusted==token) break;
                                reject=blocked==token;
                            }
                            if(reject || timeout.ElapsedMilliseconds>45000) {ssl.WriteByte(3);return;}
                            Thread.Sleep(75);
                        }
                    }
                    lock(gate)
                    {
                        pending=null;
                        if(trusted!=token || closing || approvedMode!=mode) {ssl.WriteByte(3);return;}
                    }
                    try
                    {
                        Endpoint target=HasMic ? WaveSink.Devices().Find(d=>d.Same(approvedOutput)) : null;
                        if(HasMic && target==null) throw new InvalidOperationException("麦克风输出设备已断开");
                        using(var capture=HasSpeaker?new LoopbackSource(approvedSource):null)
                        using(var sink=HasMic?new WaveSink(target.Id):null)
                        {
                            Frames=Drops=MaxGapMs=SpeakerFrames=0;
                            lock(gate)
                            {
                                if(closing || trusted!=token) {ssl.WriteByte(3);return;}
                                if(HasSpeaker && MuteLocal)
                                {
                                    StartLocalMute();
                                    if(!MuteLocal)
                                    {
                                        trusted=null;
                                        ssl.WriteByte(6);
                                        return;
                                    }
                                }
                                sessionClock.Restart();
                                Streaming=true;
                            }
                            // Version 1.3 phones offer a profile byte after opening the mic.
                            // Older peers use the original ready message and send PCM directly.
                            if(HasMic && length>=2 && name[length-2]==0 && name[length-1]==1)
                            {
                                bool v2=mode==Duplex && length>=4 && name[length-4]==0 && name[length-3]==2;
                                ssl.WriteByte(v2?ReadyEcho:(byte)7);
                                int profile=ssl.ReadByte();
                                if(profile<0 || profile>2) return;
                                SystemVoice=profile==1;
                                PhoneControl=v2 && !SystemVoice;
                                MicProfile=profile==1?"通话语音":profile==2?"普通麦克风（通话音源不可用）":"普通麦克风";
                            }
                            else ssl.WriteByte(2);
                            if(capture==null) Receive(ssl,token,sink,true);
                            else Share(tcp,ssl,token,sink,capture);
                        }
                    }
                    catch(Exception e)
                    {
                        if(!(e is System.Runtime.InteropServices.COMException || e is InvalidOperationException || e is NotSupportedException)) throw;
                        Error="音频设备不可用，请刷新后重连";
                        Disconnect();
                        ssl.WriteByte(6);
                    }
                }
            }
            catch(IOException) {}
            catch(SocketException) {}
            catch(AuthenticationException) {}
            catch(ObjectDisposedException) {}
            catch(Exception ex) { if(owner) Error=ex.Message; }
            finally
            {
                if(owner) lock(gate)
                {
                    DisconnectNotice notice=null;
                    if(Streaming)
                    {
                        sessionClock.Stop();
                        notice=new DisconnectNotice(Peer,sessionClock.Elapsed,DateTime.Now);
                        expires=DateTime.UtcNow.AddMinutes(2);
                    }
                    else trusted=null;
                    EndLocalMute(RestoreLocal);
                    SpeechWarning="";
                    PhoneControl=PhoneActive=PhoneFailed=SystemVoice=false;
                    Streaming=false;Level=SpeakerLevel=0;MicProfile="";Peer="";Code="";pending=current=null;
                    if(notice!=null) disconnected.Enqueue(notice);
                }
                Interlocked.Decrement(ref clients);
            }
        }
        bool Authorized(string token)
        {
            lock(gate) return !closing && trusted==token;
        }
        void Receive(SslStream ssl,string token,WaveSink sink,bool sendAcks)
        {
            var frame=new byte[WaveSink.FrameBytes];
            var arrival=System.Diagnostics.Stopwatch.StartNew();
            long previous=-1;
            using(var speech=sink==null?null:new Speech(approvedOutput,approvedSource,!PhoneControl && !SystemVoice))
            while(!closing)
            {
                int type=ssl.ReadByte();
                if(type==0)
                {
                    lock(gate) {blocked=token;trusted=null;}
                    return;
                }
                if(type==2 && sink==null) continue;
                if(PhoneControl && (type==EchoOn || type==EchoOff || type==EchoFailed))
                {
                    PhoneActive=type==EchoOn;
                    PhoneFailed=type==EchoFailed;
                    continue;
                }
                if(type!=1 || sink==null) return;
                ReadAll(ssl,frame);
                // Time fully received mic frames. Do not include pairing or capture startup.
                long now=arrival.ElapsedMilliseconds;
                if(previous>=0 && now-previous>MaxGapMs) MaxGapMs=(int)(now-previous);
                previous=now;
                if(!Authorized(token)) {if(sendAcks) ssl.WriteByte(3);return;}
                int peak=0;
                for(int k=0;k<frame.Length;k+=2)
                {
                    int value=(short)(frame[k]|(frame[k+1]<<8));
                    peak=Math.Max(peak,Math.Abs(value));
                }
                Level=peak;
                speech.Process(frame,Enhancement,Muted);
                var fx=Enhancement;
                SpeechWarning=speech.Warning!=""?speech.Warning:
                    fx.Enabled && fx.Echo && PhoneFailed?"手机回声消除不可用，未消除回声。":"";
                if(!sink.Write(frame)) Drops++;
                if(++Frames%25==0 && sendAcks) ssl.WriteByte(2);
            }
        }
        void Share(TcpClient tcp,SslStream ssl,string token,WaveSink sink,LoopbackSource capture)
        {
            // Exactly one reader and one writer per SslStream. The downlink serves
            // as its own heartbeat. Idle WASAPI endpoints produce no packets.
            var reader=Task.Run(()=>Receive(ssl,token,sink,false));
            var clock=System.Diagnostics.Stopwatch.StartNew();
            Action<byte[],int> send=delegate(byte[] packet,int peak)
            {
                if(!Authorized(token) || reader.IsCompleted) return;
                if(SpeakerMuted) Array.Clear(packet,1,packet.Length-1);
                SpeakerLevel=SpeakerMuted?0:peak;
                ssl.Write(packet,0,packet.Length);
                SpeakerFrames++;
                clock.Restart();
            };
            try
            {
                bool requested=false;
                while(!reader.IsCompleted && Authorized(token))
                {
                    // The downlink writer also handles changes during playback silence.
                    var fx=Enhancement;
                    bool want=PhoneControl && fx.Enabled && fx.Echo;
                    if(requested!=want)
                    {
                        ssl.WriteByte(want?EchoOn:EchoOff);
                        requested=want;
                    }
                    if(!capture.Pump(send)) Thread.Sleep(3);
                    if(clock.ElapsedMilliseconds>200)
                    {
                        SpeakerLevel=0;
                        ssl.WriteByte(2);
                        clock.Restart();
                    }
                }
                if(!Authorized(token)) ssl.WriteByte(3);
            }
            finally
            {
                // Restore before waiting for a blocked TLS read. On Windows shutting
                // down Receive alone can leave an outstanding read waiting for timeout.
                lock(gate) EndLocalMute(RestoreLocal);
                if(!reader.IsCompleted)
                {
                    if(!Authorized(token)) tcp.Close();
                    else try {tcp.Client.Shutdown(SocketShutdown.Receive);} catch(SocketException) {}
                }
                try {reader.GetAwaiter().GetResult();}
                catch(IOException) {}
                catch(ObjectDisposedException) {}
            }
        }
        public void Dispose()
        {
            closing=true;
            Disconnect();
            listener.Stop();
            if(discovery!=null) discovery.Close();
            cert.Dispose();
        }
    }
}
