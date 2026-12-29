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
        static void Await(Func<bool> ready,string reason,int timeout=5000)
        {
            var clock=Stopwatch.StartNew();
            while(!ready())
            {
                Application.DoEvents();
                if(clock.ElapsedMilliseconds>timeout) throw new Exception(reason);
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
        [STAThread] static int Main(string[] args)
        {
            try { Test(args.Length==1 && args[0]=="--speech-only"); return 0; }
            catch(Exception e) { Console.Error.WriteLine(e);return 1; }
        }
        static void CloseWith(App form,Action<ClosePrompt> respond)
        {
            Exception failed=null;
            bool prompted=false;
            form.BeginInvoke(new Action(delegate {
                var dialog=Application.OpenForms.OfType<ClosePrompt>().Single();
                prompted=true;
                try {respond(dialog);}
                catch(Exception e) {failed=e;dialog.Close();}
            }));
            form.Close();
            if(failed!=null) throw failed;
            if(!prompted) throw new Exception("Close prompt missing");
        }
        static void CheckSpeech(App form,Receiver server,bool enabled,string suffix)
        {
            Exception failed=null;
            form.BeginInvoke(new Action(delegate {
                var dialog=Application.OpenForms.OfType<SpeechDialog>().Single();
                try
                {
                    var controls=dialog.Controls.OfType<CheckBox>().ToArray();
                    if(controls.Length!=4 || !controls[1].Checked || !controls[2].Checked || controls[3].Checked)
                        throw new Exception("Speech defaults");
                    controls[0].Checked=enabled;
                    if(server.Enhancement.Enabled!=enabled || server.Enhancement.Level!=1)
                        throw new Exception("Master switch");
                    if(enabled)
                    {
                        var levels=dialog.Controls.OfType<RadioButton>().ToArray();
                        levels[2].Checked=true;
                        if(server.Enhancement.Level!=2) throw new Exception("High strength");
                        levels[1].Checked=true;
                        controls[3].Checked=true;
                        if(!server.Enhancement.Echo) throw new Exception("Echo selection");
                        var choice=dialog.Controls.OfType<ComboBox>().Single();
                        if(!choice.Enabled || choice.SelectedIndex!=0) throw new Exception("Expected follow Windows");
                        var shared=server.Source;
                        Snap(dialog,"echo-auto"+suffix);
                        var other=choice.Items.OfType<Endpoint>().FirstOrDefault(d=>!d.Same(shared));
                        if(other!=null)
                        {
                            choice.SelectedItem=other;
                            if(server.Source!=shared || server.Enhancement.ReferenceId!=other.DeviceId ||
                               !other.Same(server.Enhancement.Reference)) throw new Exception("Independent reference");
                            var prefs=System.IO.Path.GetFullPath("build/reference-test.txt");
                            if(!server.Enhancement.Save(prefs) || SpeechOptions.Load(prefs).ReferenceId!=other.DeviceId)
                                throw new Exception("Pinned reference not saved");
                            Snap(dialog,"echo-manual"+suffix);
                            choice.SelectedIndex=0;
                            if(server.Enhancement.ReferenceId!="" || server.Source!=shared) throw new Exception("Clear override");
                        }
                        controls[3].Checked=false;
                        if(choice.Enabled) throw new Exception("Selector while echo disabled");
                    }
                    Snap(dialog,"enhancement"+suffix);
                }
                catch(Exception ex) {failed=ex;}
                finally {dialog.Close();}
            }));
            form.ShowSpeech();
            if(failed!=null) throw failed;
        }
        static void Test(bool speechOnly)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            string path=System.IO.Path.GetFullPath("build/close-"+Guid.NewGuid()+".txt");
            string languageFile=path+".lang";
            Lang.Load(languageFile);
            if(Lang.Choice!=Lang.SystemDefault || !Lang.Save(Lang.Chinese)) throw new Exception("Language defaults");
            using(var pc=new Receiver())
            using(var form=new App(pc,path) {SilentPreview=true,Opacity=0,ShowInTaskbar=false})
            {
                form.Show();
                Application.DoEvents();
                Console.WriteLine("Native window client size "+form.ClientSize);
                if(pc.Output==null || !(pc.Output.Steam || pc.Output.Cable)) throw new Exception("Virtual device required");
                var direct=form.Controls.OfType<CheckBox>().Single(b=>b.Text=="USB 直连");
                if(direct.Checked) throw new Exception("Direct should be off on first launch");
                var checks=form.Controls.OfType<CheckBox>().Where(b=>b!=direct).ToArray();
                if(checks.Length!=2 || checks.Any(b=>!b.Checked)) throw new Exception("Local playback defaults");
                if(checks.All(b=>b.Enabled))
                {
                    checks[0].Checked=false;
                    if(pc.MuteLocal || checks[1].Enabled) throw new Exception("Mirror settings");
                    checks[0].Checked=true;
                    if(!pc.MuteLocal || !checks[1].Enabled) throw new Exception("Restore settings");
                }
                if(pc.Enhancement.Enabled) throw new Exception("Enhancement should be opt-in");
                Snap(form,"main");
                using(var usb=new UsbDialog {Opacity=0}) {usb.Show(form);Snap(usb,"usb");}
                CheckSpeech(form,pc,true,"");
                if(!SpeechOptions.Load(path+".speech").Enabled) throw new Exception("Speech persistence");
                form.ChangeLanguage(Lang.English);
                Lang.Load(languageFile);
                if(!Lang.IsEnglish || !form.Text.Contains("LAN and USB audio") ||
                    !form.Controls.OfType<Button>().Any(b=>b.Text=="Refresh")) throw new Exception("English setting");
                Snap(form,"main-en");
                if(direct.Text!="USB direct") throw new Exception("USB translation");
                using(var usb=new UsbDialog {Opacity=0}) {usb.Show(form);Snap(usb,"usb-en");}
                CheckSpeech(form,pc,true,"-en");
                CheckSpeech(form,pc,false,"-off");
                if(speechOnly)
                {
                    Console.WriteLine("Speech UI, independent reference, persistence, ZH/EN and 4 DPI scales OK");
                    return;
                }
                var heading=form.Controls.OfType<Label>().Single(l=>l.Text.StartsWith("Phone mic  "));
                if(heading.PreferredWidth>heading.Width+2)
                    throw new Exception("Mic heading clipped");
                CloseWith(form,dialog=>{
                    if(!dialog.Controls.OfType<RadioButton>().Any(b=>b.Text=="Exit app")) throw new Exception("English close");
                    Snap(dialog,"close-en");
                    dialog.Close();
                });
                form.ChangeLanguage(Lang.Chinese);
                CloseWith(form,dialog=>{
                    if(dialog.Choice!=CloseAction.Exit || dialog.Remember) throw new Exception("Close defaults");
                    Snap(dialog,"close");
                    dialog.Controls.OfType<CheckBox>().Single().Checked=true;
                    dialog.Close();
                });
                if(!form.Visible || new ClosePreference(path).Action!=CloseAction.Ask) throw new Exception("Cancel failed");
                CloseWith(form,dialog=>{
                    dialog.Controls.OfType<RadioButton>().Single(b=>!b.Checked).Checked=true;
                    dialog.Controls.OfType<CheckBox>().Single().Checked=true;
                    dialog.AcceptButton.PerformClick();
                });
                if(new ClosePreference(path).Action!=CloseAction.Tray) throw new Exception("Tray preference");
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
                    ssl.Write(System.Text.Encoding.ASCII.GetBytes(Receiver.Protocol));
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
                        form.ChangeLanguage(Lang.English);
                        if(!prompt.Controls.OfType<Button>().Any(b=>b.Text=="Allow connection")) throw new Exception("English request");
                        Snap(prompt,new[]{"request-en","speaker-en","duplex-en"}[pass]);
                        form.ChangeLanguage(Lang.Chinese);
                        if(options.Length>0) options[0].Checked=false;
                        prompt.Close();
                        if(ssl.ReadByte()!=3) throw new Exception("X must reject");
                        if(!pc.MuteLocal) throw new Exception("Rejected changes applied");
                        Await(()=>pc.Peer=="","Rejection cleanup");
                        continue;
                    }
                    prompt.Controls.OfType<Button>().Single(b=>b.Text=="允许连接").PerformClick();
                    if(ssl.ReadByte()!=2 || !pc.Streaming || form.Visible) throw new Exception("Single approval failed");
                    ssl.WriteByte(1);
                    form.RestoreWindow();
                    Application.DoEvents();
                    if(!form.Visible) throw new Exception("Restore failed");
                    Await(()=>form.Controls.OfType<Label>().Any(l=>l.Text.StartsWith("通话语音")),"Missing profile");
                    if(!form.Controls.OfType<Label>().Any(l=>l.Text.Contains("输出丢帧 0"))) throw new Exception("Missing mic stats");
                    Snap(form,"voice");
                    var activeOutput=pc.Output;
                    form.ChangeLanguage(Lang.English);
                    if(!pc.Streaming || pc.Output!=activeOutput ||
                        !form.Controls.OfType<Label>().Any(l=>l.Text.StartsWith("Voice call"))) throw new Exception("Language change interrupted audio");
                    if(!form.Controls.OfType<Label>().Any(l=>l.Text.Contains("Output drops 0"))) throw new Exception("Missing English stats");
                    Snap(form,"voice-en");
                    form.ChangeLanguage(Lang.Chinese);
                    var packet=new byte[961];packet[0]=1;
                    for(int j=0;j<50;j++)
                    {
                        if(j==25) form.Close();
                        ssl.Write(packet,0,packet.Length);
                        Application.DoEvents();
                        Thread.Sleep(10);
                        if(j%25==24 && ssl.ReadByte()!=2) throw new Exception("Heartbeat lost");
                    }
                    if(pc.SpeechWarning!="") throw new Exception(pc.SpeechWarning);
                    if(!pc.Streaming || pc.Frames!=50 || form.Visible) throw new Exception("Stream interrupted");
                    if(form.NoticeCount!=0) throw new Exception("False disconnect");
                    ssl.WriteByte(0);
                    Await(()=>form.NoticeCount==1,"Missing disconnect while hidden");
                    form.RestoreWindow();
                    Await(()=>form.Controls.OfType<Label>().Any(l=>l.Text.EndsWith("已断开")),"Missing disconnect status");
                    Await(()=>form.Controls.OfType<Label>().Any(l=>l.Text.StartsWith("本次时长 ") && l.Text.Contains("断开时间 ")),"Missing timing");
                    Snap(form,"disconnected");
                    form.ChangeLanguage(Lang.English);
                    if(!form.Controls.OfType<Label>().Any(l=>l.Text.StartsWith("Duration ") && l.Text.Contains("Disconnected ")))
                        throw new Exception("Disconnect language");
                    Snap(form,"disconnected-en");
                    form.ChangeLanguage(Lang.Chinese);
                    Await(()=>!form.Controls.OfType<Label>().Any(l=>l.Text.StartsWith("本次时长 ") || l.Text.EndsWith("已断开")),
                        "Disconnect notice did not expire",10000);
                    form.ExitProgram();
                    if(!form.IsDisposed) throw new Exception("Exit failed");
                }
            }
            new ClosePreference(path).Save(CloseAction.Ask);
            using(var pc=new Receiver())
            using(var form=new App(pc,path) {SilentPreview=true,Opacity=0,ShowInTaskbar=false})
            {
                form.Show();
                CloseWith(form,dialog=>{
                    dialog.Controls.OfType<CheckBox>().Single().Checked=true;
                    dialog.AcceptButton.PerformClick();
                });
                if(!form.IsDisposed || new ClosePreference(path).Action!=CloseAction.Exit)
                    throw new Exception("Default exit failed");
            }
            System.IO.File.Delete(path+".speech");
            System.IO.File.Delete(languageFile);
            System.IO.File.Delete(path);
            Console.WriteLine("Chinese and English, persistence, switching while pairing and streaming OK");
            Console.WriteLine("Close prompt, cancel, remember, default exit and disconnect notification OK");
            Console.WriteLine("DPI 100/125/150/200%, tray approval, reject, restore, streaming while hidden, exit OK");
        }
    }
}
