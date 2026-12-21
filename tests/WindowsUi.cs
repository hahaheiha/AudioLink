using System;
using System.Drawing;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Net.Sockets;
using System.Net.Security;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Windows.Forms;

namespace MicLink
{
    static class WindowsUi
    {
        static void Await(Func<bool> ready,string reason)
        {
            var clock=Stopwatch.StartNew();
            while(!ready())
            {
                Application.DoEvents();
                if(clock.ElapsedMilliseconds>5000) throw new Exception(reason);
                Thread.Sleep(10);
            }
        }
        static void Snap(ScaledForm form,string name)
        {
            foreach(int dpi in new[]{96,120,144,192,120})
            {
                form.ApplyDpi(dpi);
                Application.DoEvents();
                foreach(Control c in form.Controls)
                {
                    if(!form.ClientRectangle.Contains(c.Bounds)) throw new Exception("Bounds: "+c.Text);
                    if(c is Button && c.GetPreferredSize(Size.Empty).Width>c.Width+4)
                        throw new Exception("Button width: "+c.Text);
                }
                using(var bmp=new Bitmap(form.Width,form.Height))
                {
                    form.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size));
                    bmp.Save("build/"+name+"-"+dpi+".png");
                }
            }
        }
        [STAThread] static int Main()
        {
            try { Test(); return 0; }
            catch(Exception e) { Console.Error.WriteLine(e);return 1; }
        }
        static void Test()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using(var pc=new Receiver())
            using(var form=new App(pc) {SilentPreview=true,Opacity=0,ShowInTaskbar=false})
            {
                form.Show();
                Application.DoEvents();
                Console.WriteLine("Native window client size "+form.ClientSize);
                if(pc.Output==null || !(pc.Output.Steam || pc.Output.Cable)) throw new Exception("Virtual device required");
                var checks=form.Controls.OfType<CheckBox>().ToArray();
                if(checks.Length!=2 || checks.Any(b=>!b.Checked)) throw new Exception("Local playback defaults");
                if(checks.All(b=>b.Enabled))
                {
                    checks[0].Checked=false;
                    if(pc.MuteLocal || checks[1].Enabled) throw new Exception("Mirror settings");
                    checks[0].Checked=true;
                    if(!pc.MuteLocal || !checks[1].Enabled) throw new Exception("Restore settings");
                }
                Snap(form,"main");
                form.Close();
                if(form.IsDisposed || form.Visible) throw new Exception("Close-to-tray failed");
                for(int pass=0;pass<4;pass++)
                using(var tcp=new TcpClient("127.0.0.1",Receiver.Port))
                using(var ssl=new SslStream(tcp.GetStream(),false,(s,c,h,e)=>true))
                {
                    tcp.ReceiveTimeout=3000;
                    ssl.AuthenticateAsClient("MicLink",null,SslProtocols.Tls12,false);
                    var nonce=new byte[32];
                    using(var rng=RandomNumberGenerator.Create()) rng.GetBytes(nonce);
                    byte[] label=System.Text.Encoding.ASCII.GetBytes("Android Phone");
                    ssl.WriteByte((byte)(pass==3?1:pass+1));ssl.Write(nonce,0,nonce.Length);
                    ssl.WriteByte((byte)label.Length);ssl.Write(label,0,label.Length);
                    if(ssl.ReadByte()!=1) throw new Exception("Expected pairing");
                    ssl.WriteByte(1);
                    Await(()=>Application.OpenForms.OfType<PairPrompt>().Any(),"No prompt in tray");
                    var prompt=Application.OpenForms.OfType<PairPrompt>().Single();
                    if(pc.Streaming || prompt.Code!=pc.Code) throw new Exception("Unexpected permission");
                    if(pass<3)
                    {
                        var options=prompt.Controls.OfType<CheckBox>().ToArray();
                        if(options.Length!=(pass==0?0:2) || options.Any(b=>!b.Checked))
                            throw new Exception("Pairing options not scoped to speaker mode");
                        Snap(prompt,new[]{"request","speaker","duplex"}[pass]);
                        if(options.Length>0) options[0].Checked=false;
                        prompt.Close();
                        if(ssl.ReadByte()!=3) throw new Exception("X must reject");
                        if(!pc.MuteLocal) throw new Exception("Rejected changes applied");
                        Await(()=>pc.Peer=="","Rejection cleanup");
                        continue;
                    }
                    prompt.Controls.OfType<Button>().Single(b=>b.Text=="允许连接").PerformClick();
                    if(ssl.ReadByte()!=2 || !pc.Streaming || form.Visible) throw new Exception("Single approval failed");
                    form.RestoreWindow();
                    Application.DoEvents();
                    if(!form.Visible) throw new Exception("Restore failed");
                    var packet=new byte[961];packet[0]=1;
                    for(int j=0;j<50;j++)
                    {
                        if(j==25) form.Close();
                        ssl.Write(packet,0,packet.Length);
                        Application.DoEvents();
                        Thread.Sleep(10);
                        if(j%25==24 && ssl.ReadByte()!=2) throw new Exception("Heartbeat lost");
                    }
                    if(!pc.Streaming || pc.Frames!=50 || form.Visible) throw new Exception("Stream interrupted");
                    form.ExitProgram();
                    if(!form.IsDisposed) throw new Exception("Exit failed");
                }
            }
            Console.WriteLine("DPI 100/125/150/200%, tray approval, reject, restore, streaming while hidden, exit OK");
        }
    }
}
