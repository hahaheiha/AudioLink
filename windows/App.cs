using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace MicLink
{
    sealed class App : ScaledForm
    {
        static readonly Color Ink=Color.FromArgb(20,36,58), Gray=Color.FromArgb(86,102,125),
            Blue=Color.FromArgb(33,90,225), Green=Color.FromArgb(84,230,188);
        readonly Receiver server;
        readonly ComboBox devices=new ComboBox();
        readonly Timer timer=new Timer();
        readonly Label status,peer,route,phones,addresses,details;
        readonly Button stop,mute,refresh;
        readonly NotifyIcon tray=new NotifyIcon();
        readonly ContextMenuStrip trayMenu=new ContextMenuStrip();
        readonly ToolStripMenuItem trayMute=new ToolStripMenuItem("静音");
        readonly ToolStripMenuItem trayStop=new ToolStripMenuItem("断开连接");
        PairPrompt request;
        bool exiting,notified;
#if TEST
        internal bool SilentPreview;
#else
        const bool SilentPreview=false;
#endif
        readonly Panel meter;
        double level;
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
                using(var receiver=new Receiver())
                using(var form=new App(receiver))
                    Application.Run(form);
            }
            catch(System.Net.Sockets.SocketException ex)
            {
                MessageBox.Show(ex.ErrorCode==10048?"端口已被占用。请检查系统托盘，或先退出旧版 MicLink。":ex.Message,
                    "MicLink 无法启动",MessageBoxButtons.OK,MessageBoxIcon.Information);
            }
            catch(Exception e) { MessageBox.Show(e.Message,"MicLink 启动失败",MessageBoxButtons.OK,MessageBoxIcon.Error); }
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
        public App(Receiver r)
        {
            server=r;
            Text="MicLink 1.1  ·  无线麦克风";
            ClientSize=new Size(588,623);
            Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            SetupTray();
            TextAt("MicLink",30,16,180,45,28,Ink,true);
            TextAt("无线麦克风   /   Windows 接收端",318,24,245,30,15,Gray).TextAlign=ContentAlignment.MiddleRight;
            status=TextAt("",48,93,490,42,24,Color.White,true);
            peer=TextAt("",49,136,490,26,14,Color.FromArgb(191,207,230));
            meter=new Panel {Bounds=new Rectangle(50,182,488,28),BackColor=Ink};
            Controls.Add(meter);
            meter.Paint+=delegate(object sender,PaintEventArgs e)
            {
                int count=49;
                float step=(float)meter.Width/count;
                using(var empty=new SolidBrush(Color.FromArgb(49,69,95)))
                using(var good=new SolidBrush(Green))
                    for(int i=0;i<count;i++)
                        e.Graphics.FillRectangle(i>=count*level ? (Brush)empty : i>=45 ? Brushes.Orange : good,
                            i*step,0,step*.68f,meter.Height);
            };
            details=TextAt("",48,214,493,26,13,Color.FromArgb(175,196,223));
            TextAt("音频输出",30,271,240,31,17,Ink,true);
            refresh=ActionAt("刷新设备",466,270,92,32,false,delegate { LoadDevices(); });
            devices.Bounds=new Rectangle(30,313,528,36);
            devices.Font=Face(16,false);devices.DropDownStyle=ComboBoxStyle.DropDownList;
            devices.SelectedIndexChanged+=delegate
            {
                Endpoint d=devices.SelectedItem as Endpoint;
                server.Output=d;
                route.Text=d==null?"请先选择一个输出设备。":
                    d.Steam?"会议软件的麦克风请选择「Steam Streaming Microphone」。":
                    d.Cable?"会议软件的麦克风请选择「CABLE Output」。":
                    "此设备用于试听。请使用耳机，避免扬声器回授。";
            };
            Controls.Add(devices);
            route=TextAt("",30,349,531,30,14,Gray);
            TextAt("局域网设备",30,394,210,33,17,Ink,true);
            ActionAt("搜索手机",466,393,92,32,false,delegate { server.Search(); phones.Text="正在搜索…"; ticks=0; });
            phones=TextAt("",30,431,530,54,14,Ink);
            addresses=TextAt("",30,485,530,28,13,Gray);
            mute=ActionAt("静音",30,536,253,51,true,delegate { ToggleMute(); });
            stop=ActionAt("断开",298,536,260,51,false,delegate { server.Disconnect();UpdateView(); });
            TextAt("关闭窗口后仍在托盘运行，右键托盘图标可退出。",30,592,530,26,13,Gray);
            LoadDevices();
            UpdateView();
            timer.Interval=50;
            timer.Tick+=delegate {UpdateView();};
            timer.Start();
        }
        void SetupTray()
        {
            tray.Icon=Icon;
            tray.ContextMenuStrip=trayMenu;
            trayMenu.Items.Add("打开 MicLink",null,delegate { RestoreWindow(); });
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add(trayMute);
            trayMenu.Items.Add(trayStop);
            trayMute.Click+=delegate {ToggleMute();};
            trayStop.Click+=delegate {server.Disconnect();UpdateView();};
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add("退出 MicLink",null,delegate { ExitProgram(); });
            tray.MouseClick+=delegate(object sender,MouseEventArgs e) { if(e.Button==MouseButtons.Left) RestoreWindow(); };
            tray.BalloonTipClicked+=delegate { RestoreWindow(); };
            tray.Visible=true;
        }
        void ToggleMute()
        {
            if(server.Streaming) server.Muted=!server.Muted;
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
                e.Cancel=true;
                Hide();
                if(!notified && !SilentPreview)
                {
                    notified=true;
                    tray.ShowBalloonTip(2200,"MicLink 仍在运行","单击托盘图标恢复窗口，右键可退出。",ToolTipIcon.Info);
                }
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
            if(code=="" || exiting) return;
            if(request==null)
            {
                request=new PairPrompt(server,code,name,Icon,delegate(Endpoint choice)
                {
                    for(int i=0;i<devices.Items.Count;i++)
                    {
                        Endpoint item=(Endpoint)devices.Items[i];
                        if(item.Id==choice.Id && item.Name==choice.Name) {devices.SelectedIndex=i;return;}
                    }
                    devices.SelectedIndex=devices.Items.Add(choice);
                });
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
            string old=devices.Text;
            var list=WaveSink.Devices();
            devices.Items.Clear();
            devices.Items.AddRange(list.ToArray());
            int index=list.FindIndex(d=>d.Name==old);
            if(index<0) index=list.FindIndex(d=>d.Cable);
            if(index<0) index=list.FindIndex(d=>d.Steam);
            devices.SelectedIndex=index;
            if(index<0) {server.Output=null;route.Text="请选择虚拟音频设备，或用耳机试听。";}
        }
        void UpdateView()
        {
            bool live=server.Streaming;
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
            bool quiet=server.Muted;
            bool reconnect=idle && server.CanResume;
            status.Text=live?(quiet?"接收已静音":"正在接收") : pairing?"收到连接请求": reconnect?"等待手机重连":idle?"等待手机连接":"正在建立连接";
            string tooltip="MicLink · "+status.Text;
            if(tray.Text!=tooltip) tray.Text=tooltip;
            peer.Text=server.Error!=""?server.Error: idle?"打开手机上的 MicLink，选择这台电脑。":name;
            devices.Enabled=refresh.Enabled=idle;
            trayMute.Enabled=mute.Enabled=live;
            mute.BackColor=live?Blue:Color.FromArgb(230,237,252);
            trayMute.Text=mute.Text=quiet?"取消静音":"静音";
            trayStop.Enabled=stop.Enabled=(!idle && !pairing) || reconnect;
            trayStop.Text=stop.Text=reconnect?"取消重连":"断开连接";
            timer.Interval=Visible?50:200;
            if(!Visible) return;
            level=live && !quiet?Math.Max(level*.82,Math.Max(0,1+20*Math.Log10(Math.Max(1,server.Level)/32768.0)/54)):0;
            meter.Invalidate();
            details.Text=live?"48 kHz    /    16 bit    /    单声道        "+TimeSpan.FromSeconds(server.Frames/100).ToString(@"hh\:mm\:ss")+"     ·     丢弃 "+server.Drops+" 帧":
                "48 kHz    /    16 bit    /    单声道     ·     TLS 加密传输";
            if(ticks++%20==0)
            {
                string[] seen=server.Phones();
                phones.Text=live?name:!server.Discoverable?"自动发现不可用，请在手机上输入电脑 IP。":
                    seen.Length==0?"暂未发现手机，请检查两端是否接入同一局域网。":string.Join("\n",seen,0,Math.Min(2,seen.Length))+(seen.Length>2?"  等 "+seen.Length+" 台":"");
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
                if(request!=null && !request.IsDisposed) request.Dismiss();
                tray.Visible=false;
                tray.Dispose();
                trayMenu.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
