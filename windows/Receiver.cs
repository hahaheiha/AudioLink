using System;
using System.Collections.Generic;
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

namespace MicLink
{
    sealed class Receiver : IDisposable
    {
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
        public volatile string Peer="", Code="", Error="";
        public volatile bool Streaming, Muted=false;
        public volatile int Level, Frames, Drops;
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
            using(var key=RSA.Create(2048))
            {
                var req=new CertificateRequest("CN=MicLink",key,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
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
        public bool Allow(string displayedCode,Endpoint selection=null)
        {
            lock(gate)
            {
                if(pending==null || Code=="" || Code!=displayedCode || (selection??Output)==null) return false;
                Output=selection??Output;
                trusted=pending;
                expires=DateTime.UtcNow.AddMinutes(2);
                Code="";
                return true;
            }
        }
        public void Disconnect(string displayedCode=null)
        {
            lock(gate)
            {
                if(displayedCode!=null && Code!=displayedCode) return;
                blocked=current??trusted;
                trusted=null;
                Code="";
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
                var all=new byte[raw.Length+token.Length];
                raw.CopyTo(all,0);token.CopyTo(all,raw.Length);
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
                    if(ssl.ReadByte()!=1) return;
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
                        resume=token==trusted && DateTime.UtcNow<expires;
                        current=token;
                        owner=true;
                        Error="";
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
                        if(trusted!=token || closing || Output==null) {ssl.WriteByte(3);return;}
                    }
                    using(var sink=new WaveSink(Output.Id))
                    {
                        Frames=Drops=0;
                        Streaming=true;
                        ssl.WriteByte(2);
                        var frame=new byte[WaveSink.FrameBytes];
                        while(!closing)
                        {
                            int type=ssl.ReadByte();
                            if(type==0)
                            {
                                lock(gate) {blocked=token;trusted=null;}
                                return;
                            }
                            if(type!=1) return;
                            ReadAll(ssl,frame);
                            lock(gate) if(token!=trusted) {ssl.WriteByte(3);return;}
                            int peak=0;
                            for(int k=0;k<frame.Length;k+=2)
                            {
                                int value=(short)(frame[k]|(frame[k+1]<<8));
                                peak=Math.Max(peak,Math.Abs(value));
                            }
                            Level=peak;
                            if(Muted) Array.Clear(frame,0,frame.Length);
                            if(!sink.Write(frame)) Drops++;
                            if(++Frames%25==0) ssl.WriteByte(2);
                        }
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
                    if(Streaming) expires=DateTime.UtcNow.AddMinutes(2);
                    else trusted=null;
                    Streaming=false;Level=0;Peer="";Code="";pending=current=null;
                }
                Interlocked.Decrement(ref clients);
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
