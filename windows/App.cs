using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Reflection;

[assembly: AssemblyTitle("AudioLink")]
[assembly: AssemblyProduct("AudioLink")]
[assembly: AssemblyVersion("1.8.3.0")]
[assembly: AssemblyFileVersion("1.8.3.0")]

namespace MicLink
{
    sealed class App : ScaledForm
    {
        static readonly Color Ink=Color.FromArgb(20,36,58), Gray=Color.FromArgb(86,102,125),
            Blue=Color.FromArgb(33,90,225), Green=Color.FromArgb(84,230,188);
        readonly Receiver server;
        readonly ComboBox language=new ComboBox();
        readonly ComboBox devices=new ComboBox();
        readonly ComboBox sources=new ComboBox();
        readonly PlaybackOptions playback;
        readonly Label localHint;
        readonly Timer timer=new Timer();
        readonly Label status,peer,route,phones,addresses,details;
        readonly Button stop,mute,refresh,quietSpeaker,speechButton;
        readonly string speechFile;
        readonly UsbBridge usb;
        readonly UsbSettings usbSettings;
        readonly CheckBox direct=new CheckBox();
        readonly Label usbStatus;
        bool missingAdb;
        readonly System.Diagnostics.Stopwatch echoPoll=new System.Diagnostics.Stopwatch();
        readonly NotifyIcon tray=new NotifyIcon();
        readonly ContextMenuStrip trayMenu=new ContextMenuStrip();
        readonly ToolStripMenuItem trayMute=new ToolStripMenuItem("静音");
        readonly ToolStripMenuItem traySpeaker=new ToolStripMenuItem("暂停共享声音");
        readonly ToolStripMenuItem trayStop=new ToolStripMenuItem("断开连接");
        PairPrompt request;
        readonly ClosePreference closing;
        bool exiting,asking;
        readonly System.Diagnostics.Stopwatch noticeAge=new System.Diagnostics.Stopwatch();
        DisconnectNotice lastDisconnect;
#if TEST
        internal bool SilentPreview;
        internal int NoticeCount;
#else
        const bool SilentPreview=false;
#endif
        readonly Panel meter,speakerMeter;
        double level,speakerLevel;
        int ticks;
        bool awake;
        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        static extern uint SetThreadExecutionState(uint flags);

        [STAThread] static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try
            {
                Lang.Load(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "AudioLink","language.txt"));
                using(var receiver=new Receiver())
                using(var form=new App(receiver))
                    Application.Run(form);
            }
            catch(System.Net.Sockets.SocketException ex)
            {
                MessageBox.Show(ex.ErrorCode==10048?Lang.T("TCP 端口 43961 已被占用。请检查系统托盘是否已有 AudioLink 运行。如果旧版已退出且用过 USB 直连，请在没有其他调试任务时重启 ADB 服务。"):ex.Message,
                    Lang.T("AudioLink 无法启动"),MessageBoxButtons.OK,MessageBoxIcon.Information);
            }
            catch(Exception e) { MessageBox.Show(e.Message,Lang.T("AudioLink 启动失败"),MessageBoxButtons.OK,MessageBoxIcon.Error); }
        }

        Label TextAt(string text,int x,int y,int w,int h,int size,Color color,bool bold=false)
        {
            var l=new Label {Text=text,Bounds=new Rectangle(x,y,w,h),AutoEllipsis=true,UseMnemonic=false,
                Font=Face(size,bold),ForeColor=color,BackColor=y>=80 && y<254?Ink:BackColor,TextAlign=ContentAlignment.MiddleLeft};
            Controls.Add(l);
            return l;
        }
        Button ActionAt(string text,int x,int y,int w,int h,bool primary,EventHandler action)
        {
            var b=new Button {Text=text,Bounds=new Rectangle(x,y,w,h),FlatStyle=FlatStyle.Flat,
                BackColor=primary?Blue:Color.FromArgb(230,237,252),ForeColor=primary?Color.White:Blue,
                Font=Face(14,true),Cursor=Cursors.Hand,UseVisualStyleBackColor=false};
            b.FlatAppearance.BorderSize=0;
            b.Click+=action;Controls.Add(b);return b;
        }
        public App(Receiver r,string preferenceFile=null)
        {
            server=r;
            closing=new ClosePreference(preferenceFile??System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"AudioLink","close-action.txt"));
            speechFile=preferenceFile==null?System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"AudioLink","speech.txt"):preferenceFile+".speech";
            usbSettings=new UsbSettings(preferenceFile==null?System.IO.Path.Combine(
                System.IO.Path.GetDirectoryName(speechFile),"usb.txt"):preferenceFile+".usb");
            usb=new UsbBridge(()=>server.Streaming && server.Route==Transport.Direct);
            server.Enhancement=SpeechOptions.Load(speechFile);
            if(server.Enhancement.Enabled) WebRtcApm.WarmUp();
            ClientSize=new Size(588,666);
            Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            SetupTray();
            TextAt("AudioLink",30,16,180,45,28,Ink,true);
            TextAt("局域网  /  USB",204,24,216,30,15,Gray).TextAlign=ContentAlignment.MiddleRight;
            language.Bounds=new Rectangle(440,26,118,33);
            language.Font=Face(15,false);
            language.DropDownStyle=ComboBoxStyle.DropDownList;
            language.AccessibleName="语言 / Language";
            language.Items.AddRange(new object[]{Lang.T("跟随系统"),"简体中文","English"});
            language.SelectedIndex=Lang.Choice;
            language.SelectionChangeCommitted+=delegate {ChangeLanguage(language.SelectedIndex);};
            Controls.Add(language);
            status=TextAt("",48,93,490,42,24,Color.White,true);
            peer=TextAt("",49,132,490,24,14,Color.FromArgb(191,207,230));
            meter=MakeMeter("手机麦克风",160,Green,()=>level);
            speakerMeter=MakeMeter("电脑声音",189,Color.FromArgb(119,180,255),()=>speakerLevel);
            details=TextAt("",48,218,493,24,13,Color.FromArgb(175,196,223));
            TextAt("手机麦克风  →  电脑输出",30,264,277,31,16,Ink,true);
            speechButton=ActionAt("",313,264,143,32,false,delegate {ShowSpeech();});
            refresh=ActionAt("刷新设备",466,264,92,32,false,delegate { LoadDevices(); });
            devices.Bounds=new Rectangle(30,303,528,36);
            devices.Font=Face(16,false);devices.DropDownStyle=ComboBoxStyle.DropDownList;
            devices.SelectedIndexChanged+=delegate
            {
                Endpoint d=devices.SelectedItem as Endpoint;
                server.Output=d;
                UpdateRoute();
            };
            Controls.Add(devices);
            route=TextAt("",30,333,531,26,13,Gray);
            TextAt("电脑播放设备  →  手机扬声器",30,366,520,31,16,Ink,true);
            sources.Bounds=new Rectangle(30,404,528,36);
            sources.Font=Face(16,false);sources.DropDownStyle=ComboBoxStyle.DropDownList;
            sources.SelectedIndexChanged+=delegate {server.Source=sources.SelectedItem as Endpoint;};
            Controls.Add(sources);
            playback=new PlaybackOptions(this,30,436,528,server,server.SetLocalOptions);
            localHint=TextAt("",30,465,530,25,13,Gray);
            TextAt("局域网连接",30,498,94,33,16,Ink,true);
            ActionAt("搜索手机",466,498,92,32,false,delegate { server.Search(); phones.Text=Lang.T("正在搜索…"); ticks=0; });
            phones=TextAt("",130,498,330,33,13,Gray);
            addresses=TextAt("",30,531,530,25,13,Gray);
            direct.Text="USB 直连";
            direct.Bounds=new Rectangle(30,559,130,32);
            direct.ForeColor=Ink;direct.Font=Face(15,true);direct.Cursor=Cursors.Hand;
            Controls.Add(direct);
            usbStatus=TextAt("",164,559,394,32,13,Gray);
            if(usbSettings.Enabled)
            {
                // Only restore the saved executable. A new path requires an explicit toggle.
                if(UsbSettings.Valid(usbSettings.PathName))
                {
                    EnableDirect(usbSettings.PathName);
                }
                else missingAdb=true;
            }
            direct.Click+=delegate {ToggleDirect();};
            mute=ActionAt("麦克风静音",30,598,165,43,true,delegate { ToggleMute(); });
            quietSpeaker=ActionAt("暂停共享声音",208,598,173,43,true,delegate { ToggleSpeaker(); });
            stop=ActionAt("断开",394,598,164,43,false,delegate { server.Disconnect();UpdateView(); });
            CaptureCaptions();
            LoadDevices();
            RefreshLanguage();
            timer.Tick+=delegate {UpdateView();};
            timer.Start();
        }
        internal void ShowSpeech()
        {
            if(asking) return;
            asking=true;
            try
            {
                using(var dialog=new SpeechDialog(server,Icon))
                {
#if TEST
                    if(SilentPreview) dialog.Opacity=0;
#endif
                    dialog.ShowDialog(this);
                }
                if(!server.Enhancement.Save(speechFile))
                    MessageBox.Show(Lang.T("无法保存语音增强设置。"),"AudioLink",MessageBoxButtons.OK,MessageBoxIcon.Warning);
            }
            finally {asking=false;}
            UpdateView();
        }
        void UpdateRoute()
        {
            var d=server.Output;
            route.Text=Lang.T(d==null?"仅作扬声器无需此项。使用麦克风时可安装 VB-CABLE。":
                d.Steam?"通话软件的麦克风请选择 Steam Streaming Microphone。":
                d.Cable?"通话软件的麦克风请选择 CABLE Output。":
                "当前为直接试听，建议戴耳机以免产生回声。");
        }
        internal void ChangeLanguage(int choice)
        {
            if(!Lang.Save(choice))
                MessageBox.Show(Lang.T("无法保存语言选择。"),"AudioLink",MessageBoxButtons.OK,MessageBoxIcon.Warning);
            RefreshLanguage();
        }
        static void TranslateMenu(ToolStripItemCollection items)
        {
            foreach(ToolStripItem item in items)
            {
                if(item.Tag==null) item.Tag=item.Text;
                item.Text=Lang.T((string)item.Tag);
                var sub=item as ToolStripMenuItem;
                if(sub!=null && sub.HasDropDownItems) TranslateMenu(sub.DropDownItems);
            }
        }
        void EnableDirect(string path)
        {
            usb.Start(path);
            server.SetDirect(usb.Enabled);
            direct.Checked=usb.Enabled;
            missingAdb=!usb.Enabled;
        }

        void ToggleDirect()
        {
            string path=usbSettings.PathName;
            if(direct.Checked)
            {
                path=UsbSettings.Find(path);
                if(path==null)
                {
                    using(var setup=new UsbDialog())
                    {
                        if(setup.ShowDialog(this)==DialogResult.OK) path=setup.SelectedPath;
                    }
                }
                if(path!=null) EnableDirect(path);
                else {direct.Checked=false;missingAdb=true;path=usbSettings.PathName;}
            }
            else
            {
                server.SetDirect(false);
                usb.Stop();
            }
            if(!usbSettings.Save(direct.Checked,path))
                MessageBox.Show(this,Lang.T("无法保存 USB 直连设置。"),Text);
            RefreshUsb();
        }

        void RefreshUsb()
        {
            bool stopping=!direct.Checked && usb.Enabled;
            direct.Enabled=!stopping;
            bool ready=direct.Checked && usb.Ready;
            usbStatus.ForeColor=ready?Color.FromArgb(16,126,94):Gray;
            usbStatus.Text=missingAdb?Lang.T("未找到调试工具，勾选后可设置。"):
                stopping?Lang.T("正在断开…"):
                ready && !String.IsNullOrEmpty(usb.Model)?Lang.T("已检测到 ")+usb.Model:Lang.T(usb.Status);
        }

        void RefreshLanguage()
        {
            ApplyLanguage();
            Text="AudioLink 1.8.3  ·  "+Lang.T("局域网与 USB 传音");
            language.Items[0]=Lang.T("跟随系统");
            language.SelectedIndex=Lang.Choice;
            TranslateMenu(trayMenu.Items);
            if(request!=null && !request.IsDisposed) request.ApplyLanguage();
            UpdateRoute();
            ticks=0;
            UpdateView();
        }

        Panel MakeMeter(string title,int y,Color color,Func<double> value)
        {
            TextAt(title,49,y,94,25,13,color,true);
            var meter=new Panel {Bounds=new Rectangle(147,y+6,392,14),BackColor=Ink};
            Controls.Add(meter);
            meter.Paint+=delegate(object sender,PaintEventArgs e)
            {
                int count=49;
                float step=(float)meter.Width/count;
                using(var empty=new SolidBrush(Color.FromArgb(49,69,95)))
                using(var good=new SolidBrush(color))
                    for(int i=0;i<count;i++)
                        e.Graphics.FillRectangle(i>=count*value() ? (Brush)empty : i>=45 ? Brushes.Orange : good,
                            i*step,0,step*.68f,meter.Height);
            };
            return meter;
        }
        void SetupTray()
        {
            tray.Icon=Icon;
            tray.ContextMenuStrip=trayMenu;
            trayMenu.Items.Add("打开 AudioLink",null,delegate { RestoreWindow(); });
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add(trayMute);
            trayMenu.Items.Add(traySpeaker);
            traySpeaker.Click+=delegate {ToggleSpeaker();};
            trayMenu.Items.Add(trayStop);
            trayMute.Click+=delegate {ToggleMute();};
            trayStop.Click+=delegate {server.Disconnect();UpdateView();};
            trayMenu.Items.Add(new ToolStripSeparator());
            var closeMenu=new ToolStripMenuItem("关闭窗口时");
            AddChoice(closeMenu,"每次询问",CloseAction.Ask);
            AddChoice(closeMenu,"退出应用",CloseAction.Exit);
            AddChoice(closeMenu,"最小化到系统托盘",CloseAction.Tray);
            trayMenu.Items.Add(closeMenu);
            trayMenu.Items.Add("退出 AudioLink",null,delegate { ExitProgram(); });
            tray.MouseClick+=delegate(object sender,MouseEventArgs e) { if(e.Button==MouseButtons.Left) RestoreWindow(); };
            tray.BalloonTipClicked+=delegate { RestoreWindow(); };
            tray.Visible=true;
        }
        void AddChoice(ToolStripMenuItem menu,string text,CloseAction action)
        {
            var item=new ToolStripMenuItem(text);
            item.Click+=delegate {SaveChoice(action);};
            menu.DropDownOpening+=delegate {item.Checked=closing.Action==action;};
            menu.DropDownItems.Add(item);
        }
        void SaveChoice(CloseAction action)
        {
            if(!closing.Save(action))
                MessageBox.Show(Lang.T("无法保存关闭偏好，请检查本地应用数据文件夹的写入权限。"),"AudioLink",
                    MessageBoxButtons.OK,MessageBoxIcon.Warning);
        }
        void ToggleMute()
        {
            if(server.Streaming) server.Muted=!server.Muted;
            UpdateView();
        }
        void ToggleSpeaker()
        {
            if(server.Streaming && server.HasSpeaker) server.SpeakerMuted=!server.SpeakerMuted;
            UpdateView();
        }
        internal void RestoreWindow()
        {
            Show();
            WindowState=FormWindowState.Normal;
            Activate();
            if(request!=null && !request.IsDisposed) request.Activate();
        }
        internal void ExitProgram()
        {
            exiting=true;
            server.Disconnect();
            Close();
        }
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if(!exiting && e.CloseReason==CloseReason.UserClosing)
            {
                var action=closing.Action;
                if(action==CloseAction.Ask && !asking)
                {
                    asking=true;
                    try
                    {
                        using(var dialog=new ClosePrompt(Icon))
                        {
#if TEST
                            if(SilentPreview) dialog.Opacity=0;
#endif
                            if(dialog.ShowDialog(this)==DialogResult.OK)
                            {
                                action=dialog.Choice;
                                if(dialog.Remember) SaveChoice(action);
                            }
                        }
                    }
                    finally {asking=false;}
                }
                e.Cancel=action!=CloseAction.Exit;
                if(action==CloseAction.Tray) Hide();
                if(action==CloseAction.Exit) {exiting=true;server.Disconnect();}
            }
            base.OnFormClosing(e);
        }
        void UpdateRequest(string code,string name)
        {
            if(request!=null && (request.IsDisposed || request.Code!=code))
            {
                if(!request.IsDisposed) request.Dismiss();
                request=null;
            }
            if(code=="" || exiting || asking) return;
            if(request==null)
            {
                request=new PairPrompt(server,code,name,Icon,LoadDevices);
                // An unowned window can accept a request even when the main form is hidden.
#if TEST
                if(SilentPreview) {request.Opacity=0;request.ShowInTaskbar=false;request.TopMost=false;}
#endif
                request.Show();
                request.Activate();
            }
            request.UpdateTime();
        }
        void LoadDevices()
        {
            var old=server.Output;
            var source=server.Source;
            var list=WaveSink.Devices();
            devices.Items.Clear();
            devices.Items.AddRange(list.ToArray());
            int index=list.FindIndex(d=>d.Same(old));
            if(index<0) index=list.FindIndex(d=>d.Cable);
            if(index<0) index=list.FindIndex(d=>d.Steam);
            devices.SelectedIndex=index;
            if(index<0) {server.Output=null;UpdateRoute();}
            list.RemoveAll(d=>String.IsNullOrEmpty(d.DeviceId));
            string key=LoopbackSource.DefaultId();
            server.Enhancement=server.Enhancement.Resolve(server.Output,list,key);
            sources.Items.Clear();
            sources.Items.AddRange(list.ToArray());
            int shared=list.FindIndex(d=>d.Same(source));
            if(shared<0) shared=list.FindIndex(d=>String.Equals(key,d.DeviceId,StringComparison.OrdinalIgnoreCase));
            sources.SelectedIndex=shared;
            if(shared<0) server.Source=null;
        }
        void UpdateView()
        {
            DisconnectNotice ended;
            while(server.TryGetDisconnect(out ended))
            {
                lastDisconnect=ended;
                noticeAge.Restart();
#if TEST
                NoticeCount++;
#endif
                if(!SilentPreview) tray.ShowBalloonTip(3500,Lang.T("AudioLink · 连接已断开"),
                    ended.Summary+Environment.NewLine+ended.Peer,ToolTipIcon.Info);
            }
            bool live=server.Streaming;
            // Resolve playback devices on the UI thread, never on the 10 ms PCM path.
            // The timer also runs while minimized. A changed ID publishes a fresh
            // snapshot, which the mic reader picks up on the next frame.
            var fx=server.Enhancement;
            if(!live || !server.UsesPcEcho || !fx.Enabled || !fx.Echo) echoPoll.Reset();
            else if(!echoPoll.IsRunning || echoPoll.ElapsedMilliseconds>=1000)
            {
                echoPoll.Restart();
                server.Enhancement=fx.Resolve(server.Output,WaveSink.Devices(),LoopbackSource.DefaultId());
            }
            if(awake!=live)
            {
                // Keep the PC working while streaming, without keeping its display lit.
                SetThreadExecutionState(live?0x80000001u:0x80000000u);
                awake=live;
            }
            string name=server.Peer;
            string lastCode=server.Code;
            UpdateRequest(lastCode,name);
            bool pairing=lastCode!="";
            bool idle=name=="";
            if(lastDisconnect!=null && (!idle || noticeAge.ElapsedMilliseconds>=8000))
                lastDisconnect=null;
            bool quiet=server.Muted;
            bool reconnect=idle && server.CanResume;
            status.Text=live?(server.Mode==Receiver.Duplex?Lang.T("正在双向传音"):server.HasSpeaker?
                (server.SpeakerMuted?Lang.T("已暂停共享"):Lang.T("正在向手机播放")):(quiet?Lang.T("麦克风已静音"):Lang.T("正在接收麦克风"))) :
                pairing?Lang.T("收到连接请求"): reconnect?Lang.T("等待手机重连"):idle?Lang.T("等待手机连接"):Lang.T("正在建立连接");
            string tooltip="AudioLink · "+status.Text;
            if(tray.Text!=tooltip) tray.Text=tooltip;
            string profile=live?Lang.T(server.MicProfile):"";
            peer.Text=server.Error!=""?Lang.T(server.Error):idle?
                (lastDisconnect!=null?lastDisconnect.Peer+Lang.T(" 已断开"):Lang.T("打开手机上的 AudioLink，选择这台电脑。")):
                (profile==""?name:profile+"   ·   "+name);
            speechButton.Text=Lang.T(!server.Enhancement.Enabled?"语音增强 · 关":
                server.SpeechWarning!=""?"语音增强 · 检查":"语音增强 · 开");
            speechButton.BackColor=server.Enhancement.Enabled?Blue:Color.FromArgb(230,237,252);
            speechButton.ForeColor=server.Enhancement.Enabled?Color.White:Blue;
            devices.Enabled=sources.Enabled=refresh.Enabled=idle && !reconnect;
            bool local=LocalPlayback.Supported(server.Source);
            playback.Sync(server);
            playback.Enable(local && (devices.Enabled || (live && server.HasSpeaker)));
            localHint.Text=server.LocalWarning!=""?Lang.T(server.LocalWarning):
                !local?Lang.T("仅对选中的实体播放设备执行自动静音。"):
                !server.MuteLocal?Lang.T("电脑保留原有音量，声音同时发送到手机。"):
                !server.RestoreLocal?Lang.T("断开后电脑将保持静音，需手动恢复。"):
                Lang.T("仅手机播放。断开或退出时，恢复所选设备原来的音量与静音状态。");
            localHint.ForeColor=server.LocalWarning!="" || (local && server.MuteLocal && !server.RestoreLocal)?
                Color.FromArgb(173,74,21):Gray;
            trayMute.Enabled=mute.Enabled=live && server.HasMic;
            traySpeaker.Enabled=quietSpeaker.Enabled=live && server.HasSpeaker;
            mute.BackColor=mute.Enabled?Blue:Color.FromArgb(230,237,252);
            quietSpeaker.BackColor=quietSpeaker.Enabled?Blue:Color.FromArgb(230,237,252);
            trayMute.Text=mute.Text=quiet?Lang.T("开启麦克风"):Lang.T("麦克风静音");
            traySpeaker.Text=quietSpeaker.Text=server.SpeakerMuted?Lang.T("恢复共享声音"):Lang.T("暂停共享声音");
            trayStop.Enabled=stop.Enabled=(!idle && !pairing) || reconnect;
            trayStop.Text=stop.Text=reconnect?Lang.T("取消重连"):Lang.T("断开连接");
            timer.Interval=Visible?50:200;
            if(!Visible) return;
            level=live && !quiet?Math.Max(level*.82,Math.Max(0,1+20*Math.Log10(Math.Max(1,server.Level)/32768.0)/54)):0;
            meter.Invalidate();
            speakerLevel=live && !server.SpeakerMuted?Math.Max(speakerLevel*.82,Math.Max(0,1+20*Math.Log10(Math.Max(1,server.SpeakerLevel)/32768.0)/54)):0;
            speakerMeter.Invalidate();
            if(lastDisconnect!=null) details.Text=lastDisconnect.Summary;
            else if(live && server.HasMic)
                details.Text="48 kHz · 16 bit · TLS · "+DisconnectNotice.FormatDuration(server.Elapsed)+
                    " · "+Lang.T("最大间隔 ")+(server.Frames<2?"—":server.MaxGapMs+" ms")+
                    " · "+Lang.T("输出丢帧 ")+server.Drops;
            else details.Text=Lang.T("48 kHz    /    16 bit    ·    TLS 加密   ")+(live?
                "   "+DisconnectNotice.FormatDuration(server.Elapsed)+"   ·   "+Lang.T("立体声播放"):"");
            if(ticks++%20==0)
            {
                RefreshUsb();
                string[] seen=server.Phones();
                bool tether=live && server.Route==Transport.Tether;
                phones.ForeColor=tether?Color.FromArgb(159,80,12):Gray;
                phones.Text=tether?Lang.T("USB 共享中，电脑上网可能消耗手机流量。"):
                    live && server.Route!=Transport.Direct?name:!server.Discoverable?Lang.T("自动发现不可用，请在手机上输入电脑 IP。"):
                    seen.Length==0?Lang.T("支持局域网和 USB 网络共享"):seen[0]+(seen.Length>1?Lang.T("  等 ")+seen.Length+Lang.T(" 台"):"");
                addresses.Text=Environment.MachineName+"   ·   "+string.Join("   /   ",Receiver.Addresses());
            }
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            float s=ClientSize.Width/588f;
            using(var path=new GraphicsPath())
            using(var brush=new SolidBrush(Ink))
            {
                path.AddArc(30*s,77*s,28*s,28*s,180,90);path.AddArc(530*s,77*s,28*s,28*s,270,90);
                path.AddArc(530*s,226*s,28*s,28*s,0,90);path.AddArc(30*s,226*s,28*s,28*s,90,90);
                path.CloseFigure();e.Graphics.FillPath(brush,path);
            }
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing)
            {
                timer.Dispose();
                if(usb!=null) usb.Dispose();
                if(request!=null && !request.IsDisposed) request.Dismiss();
                tray.Visible=false;
                tray.Dispose();
                trayMenu.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
