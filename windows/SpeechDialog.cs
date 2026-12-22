using System;
using System.Drawing;
using System.Windows.Forms;

namespace MicLink
{
    sealed class SpeechDialog : ScaledForm
    {
        readonly Receiver server;
        readonly CheckBox master,noise,gain,echo;
        readonly RadioButton low,medium,high;
        readonly Label hint,notice;
        readonly Timer timer=new Timer();
        bool syncing;
        static readonly Color Blue=Color.FromArgb(33,90,225),Gray=Color.FromArgb(86,102,125);

        public SpeechDialog(Receiver receiver,Icon icon)
        {
            server=receiver;
            var options=server.Enhancement;
            Text="AudioLink  ·  语音增强";
            Icon=icon;
            ClientSize=new Size(478,496);
            StartPosition=FormStartPosition.CenterParent;
            ShowInTaskbar=MinimizeBox=false;
            ForeColor=Color.FromArgb(20,36,58);
            master=Toggle("启用语音增强",20,options.Enabled,19);
            Note("推荐手机使用普通麦克风，避免重复处理。",54,38);
            noise=Toggle("降噪",104,options.Noise,16);
            low=Strength("低",52,97,options.Level==0);
            medium=Strength("中（推荐）",158,166,options.Level==1);
            high=Strength("高",342,98,options.Level==2);
            hint=Note("",178,48);
            gain=Toggle("自动增益",232,options.Gain,16);
            Note("自动平衡说话音量，限制过大的声音。",263,36);
            echo=Toggle("回声消除",306,options.Echo,16);
            Note("戴耳机时建议关闭。普通麦克风下，双向传音由手机处理，仅用麦克风由电脑处理。",338,48);
            notice=Note("",385,42);
            var done=new Button {Text="完成",Bounds=new Rectangle(342,436,108,39),Font=Face(15,true),
                FlatStyle=FlatStyle.Flat,DialogResult=DialogResult.OK,Cursor=Cursors.Hand,
                BackColor=Blue,ForeColor=Color.White,UseVisualStyleBackColor=false};
            done.FlatAppearance.BorderSize=0;
            Controls.Add(done);
            AcceptButton=CancelButton=done;
            Controls.Add(new Label {Text="更改即时生效",Bounds=new Rectangle(28,441,306,30),
                Font=Face(14,false),ForeColor=Gray,TextAlign=ContentAlignment.MiddleLeft});
            CaptureCaptions();
            foreach(var box in new[]{master,noise,gain,echo}) box.CheckedChanged+=Changed;
            foreach(var button in new[]{low,medium,high})
                button.CheckedChanged+=delegate {if(button.Checked) Changed(button,EventArgs.Empty);};
            Sync();
            timer.Tick+=delegate {UpdateNotice();};
            timer.Start();
        }

        CheckBox Toggle(string text,int y,bool value,int size)
        {
            var b=new CheckBox {Text=text,Bounds=new Rectangle(28,y,426,31),Checked=value,
                Cursor=Cursors.Hand,Font=Face(size,true)};
            Controls.Add(b);
            return b;
        }
        RadioButton Strength(string text,int x,int w,bool selected)
        {
            var b=new RadioButton {Text=text,Bounds=new Rectangle(x,141,w,30),Checked=selected,
                Cursor=Cursors.Hand,Font=Face(15,false)};
            Controls.Add(b);
            return b;
        }
        Label Note(string text,int y,int height)
        {
            var l=new Label {Text=text,Bounds=new Rectangle(49,y,402,height),Font=Face(14,false),
                ForeColor=Gray,UseMnemonic=false,AutoEllipsis=true};
            Controls.Add(l);
            return l;
        }
        void Changed(object sender,EventArgs e)
        {
            if(syncing) return;
            syncing=true;
            try
            {
                if(!noise.Checked && !gain.Checked && !echo.Checked)
                {
                    if(sender==master && master.Checked) noise.Checked=gain.Checked=true;
                    else master.Checked=false;
                }
                if(master.Checked && !server.Enhancement.Enabled) WebRtcApm.WarmUp();
                server.Enhancement=new SpeechOptions(master.Checked,noise.Checked,low.Checked?0:high.Checked?2:1,
                    gain.Checked,echo.Checked);
                Sync();
            }
            finally {syncing=false;}
        }
        void Sync()
        {
            noise.Enabled=gain.Enabled=echo.Enabled=master.Checked;
            low.Enabled=medium.Enabled=high.Enabled=master.Checked && noise.Checked;
            hint.Text=Lang.T(low.Checked?"自动跟踪底噪。轻度降噪，优先保留轻声和尾音。":
                high.Checked?"自动跟踪底噪。适合较嘈杂的环境，轻声可能被削弱。":
                "自动跟踪底噪。日常通话和游戏建议用中档。");
            UpdateNotice();
        }
        void UpdateNotice()
        {
            string warning=server.SpeechWarning;
            string route=server.EchoNotice;
            if(master.Checked && echo.Checked && server.Streaming && server.HasMic &&
                !server.PhoneControl && !server.SystemVoice && !SpeechOptions.CanReference(server.Output,server.Source))
                warning="回声消除不可用，请检查电脑播放设备。";
            notice.ForeColor=warning==""?Blue:Color.FromArgb(170,76,20);
            notice.Text=!master.Checked?"":warning!=""?Lang.T(warning):
                !echo.Checked?Lang.T("仅处理手机麦克风"):
                route!=""?Lang.T(route):!server.Streaming?Lang.T("连接后自动选择回声消除位置。"):
                Lang.T("参考设备 · ")+server.Source;
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing) timer.Dispose();
            base.Dispose(disposing);
        }
    }
}
