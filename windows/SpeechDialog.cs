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
        readonly ComboBox reference=new ComboBox();
        int ticks;
        readonly Timer timer=new Timer();
        bool syncing;
        static readonly Color Blue=Color.FromArgb(33,90,225),Gray=Color.FromArgb(86,102,125);

        public SpeechDialog(Receiver receiver,Icon icon)
        {
            server=receiver;
            var options=server.Enhancement;
            Text="AudioLink  ·  语音增强";
            Icon=icon;
            ClientSize=new Size(478,553);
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
            Note("戴耳机时建议关闭。双向传音由手机处理。",338,28);
            Note("电脑回声参考设备（仅麦克风模式）",370,24);
            reference.Bounds=new Rectangle(49,395,402,32);
            reference.Font=Face(15,false);
            reference.DropDownStyle=ComboBoxStyle.DropDownList;
            reference.AccessibleName=Lang.T("电脑回声参考设备（仅麦克风模式）");
            Controls.Add(reference);
            notice=Note("",433,48);
            var done=new Button {Text="完成",Bounds=new Rectangle(342,493,108,39),Font=Face(15,true),
                FlatStyle=FlatStyle.Flat,DialogResult=DialogResult.OK,Cursor=Cursors.Hand,
                BackColor=Blue,ForeColor=Color.White,UseVisualStyleBackColor=false};
            done.FlatAppearance.BorderSize=0;
            Controls.Add(done);
            AcceptButton=CancelButton=done;
            Controls.Add(new Label {Text="更改即时生效",Bounds=new Rectangle(28,498,306,30),
                Font=Face(14,false),ForeColor=Gray,TextAlign=ContentAlignment.MiddleLeft});
            CaptureCaptions();
            foreach(var box in new[]{master,noise,gain,echo}) box.CheckedChanged+=Changed;
            foreach(var button in new[]{low,medium,high})
                button.CheckedChanged+=delegate {if(button.Checked) Changed(button,EventArgs.Empty);};
            RefreshDevices();
            reference.SelectedIndexChanged+=Changed;
            reference.DropDown+=delegate {RefreshDevices();};
            Sync();
            timer.Interval=250;
            timer.Tick+=delegate {
                if(++ticks%4==0 && !reference.DroppedDown) RefreshDevices();
                UpdateNotice();
            };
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
        void RefreshDevices()
        {
            var devices=WaveSink.Devices();
            devices.RemoveAll(d=>!SpeechOptions.CanReference(server.Output,d));
            var fx=server.Enhancement;
            if(!server.Streaming || (server.UsesPcEcho && fx.Enabled && fx.Echo))
                server.Enhancement=fx=fx.Resolve(server.Output,devices,LoopbackSource.DefaultId());
            int index=devices.FindIndex(d=>String.Equals(d.DeviceId,fx.ReferenceId,StringComparison.OrdinalIgnoreCase));
            bool missing=fx.ReferenceId!="" && index<0;
            int selected=missing?devices.Count+1:index+1;
            bool same=reference.Items.Count==devices.Count+(missing?2:1) && reference.SelectedIndex==selected;
            for(int i=0;same && i<devices.Count;i++)
            {
                var old=reference.Items[i+1] as Endpoint;
                same=devices[i].Same(old) && old.Name==devices[i].Name;
            }
            if(same) return;
            syncing=true;
            reference.BeginUpdate();
            try
            {
                reference.Items.Clear();
                reference.Items.Add(Lang.T("跟随 Windows 默认播放设备"));
                reference.Items.AddRange(devices.ToArray());
                if(missing) reference.Items.Add(Lang.T("已选设备未连接"));
                reference.SelectedIndex=selected;
            }
            finally {reference.EndUpdate();syncing=false;}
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
                var selected=reference.SelectedItem as Endpoint;
                string id=reference.SelectedIndex==0?"":selected==null?server.Enhancement.ReferenceId:selected.DeviceId;
                var fx=new SpeechOptions(master.Checked,noise.Checked,low.Checked?0:high.Checked?2:1,
                    gain.Checked,echo.Checked,id);
                server.Enhancement=fx.Resolve(server.Output,WaveSink.Devices(),LoopbackSource.DefaultId());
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
            var fx=server.Enhancement;
            reference.Enabled=master.Checked && echo.Checked && (!server.Streaming || server.UsesPcEcho);
            if(reference.Enabled && fx.Reference==null) warning="参考设备不可用，请选择实际播放声音的音箱。";
            notice.ForeColor=warning==""?Blue:Color.FromArgb(170,76,20);
            notice.Text=!master.Checked?"":warning!=""?Lang.T(warning):
                !echo.Checked?Lang.T("仅处理手机麦克风"):
                route!=""?Lang.T(route):Lang.T("参考设备 · ")+fx.Reference;
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing) timer.Dispose();
            base.Dispose(disposing);
        }
    }
}
