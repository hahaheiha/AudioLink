using System;
using System.Drawing;
using System.Windows.Forms;

namespace MicLink
{
    sealed class PairPrompt : ScaledForm
    {
        public readonly string Code;
        readonly Receiver receiver;
        readonly ComboBox outputs=new ComboBox();
        readonly ComboBox sources=new ComboBox();
        readonly PlaybackOptions playback;
        readonly int mode;
        readonly Button accept;
        readonly Label prompt;
        readonly DateTime started=DateTime.UtcNow;
        bool resolved;

        public PairPrompt(Receiver server,string code,string phone,Icon icon,Action selected)
        {
            receiver=server;
            Code=code;
            Text="AudioLink  ·  连接请求";
            Icon=icon;
            mode=server.Mode;
            bool mic=server.HasMic,speaker=server.HasSpeaker;
            int extra=mode==Receiver.Duplex?75:0;
            int optionsHeight=speaker?38:0;
            ClientSize=new Size(456,384+extra+optionsHeight);
            MinimizeBox=false;
            TopMost=true;
            var ink=Color.FromArgb(20,36,58);
            var gray=Color.FromArgb(77,96,122);
            var blue=Color.FromArgb(33,90,225);
            Caption(!speaker?"接收手机麦克风？":mic?"允许双向传音？":"向手机共享电脑声音？",26,17,402,39,22,ink,true);
            Caption(phone,27,58,401,29,15,gray,false);
            var digits=Caption(code,28,100,400,64,32,Color.FromArgb(84,230,188),true);
            digits.BackColor=ink;
            digits.TextAlign=ContentAlignment.MiddleCenter;
            prompt=Caption("",27,248+extra+optionsHeight,405,39,14,gray,false);
            var devices=WaveSink.Devices();
            if(mic) Selector(outputs,devices,server.Output,175,"手机麦克风  →  电脑输出");
            if(speaker)
            {
                Selector(sources,devices.FindAll(d=>d.DeviceId!=null),server.Source,175+extra,"共享此设备的所有声音  →  手机");
                playback=new PlaybackOptions(this,28,248+extra,400,server,null);
            }
            var reject=Choice("拒绝",28,144,Color.FromArgb(228,236,252),blue);
            reject.Click+=delegate {Close();};
            CancelButton=reject;
            accept=Choice("允许连接",184,244,blue,Color.White);
            accept.Click+=delegate
            {
                if(receiver.Allow(Code,outputs.SelectedItem as Endpoint,sources.SelectedItem as Endpoint,mode,
                    playback!=null && playback.Mute,playback!=null && playback.Restore)) selected();
                Dismiss();
            };
            outputs.SelectedIndexChanged+=delegate {UpdateTime();};
            sources.SelectedIndexChanged+=delegate {UpdateTime();};
            CaptureCaptions();
            UpdateTime();
            // A newly opened request must not accept a stray Enter key.
            ActiveControl=reject;
        }
        void Selector(ComboBox box,System.Collections.Generic.List<Endpoint> list,Endpoint current,int y,string label)
        {
            Caption(label,27,y,405,27,14,Color.FromArgb(20,36,58),true);
            box.Bounds=new Rectangle(28,y+31,400,35);
            box.Font=Face(15,false);
            box.DropDownStyle=ComboBoxStyle.DropDownList;
            Controls.Add(box);
            box.Items.AddRange(list.ToArray());
            if(current!=null) box.SelectedIndex=list.FindIndex(d=>d.Same(current));
        }

        Label Caption(string text,int x,int y,int w,int h,int size,Color color,bool bold)
        {
            var label=new Label {Bounds=new Rectangle(x,y,w,h),Text=text,Font=Face(size,bold),
                ForeColor=color,TextAlign=ContentAlignment.MiddleLeft,UseMnemonic=false,AutoEllipsis=true};
            Controls.Add(label);
            return label;
        }
        Button Choice(string text,int x,int w,Color background,Color foreground)
        {
            var button=new Button {Bounds=new Rectangle(x,ClientSize.Height-78,w,49),Text=text,Font=Face(15,true),
                BackColor=background,ForeColor=foreground,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand};
            button.FlatAppearance.BorderSize=0;
            Controls.Add(button);
            return button;
        }
        public void UpdateTime()
        {
            string error=Receiver.RouteError(mode,outputs.SelectedItem as Endpoint,sources.SelectedItem as Endpoint);
            bool physical=LocalPlayback.Supported(sources.SelectedItem as Endpoint);
            if(playback!=null) playback.Enable(physical);
            accept.Enabled=error=="";
            int left=Math.Max(0,45-(int)(DateTime.UtcNow-started).TotalSeconds);
            string hint=physical && playback!=null && playback.Mute && !playback.Restore?
                "断开后电脑将保持静音":"核对手机配对码后允许连接";
            prompt.Text=accept.Enabled?Lang.T(hint)+"   ·   "+left+Lang.T(" 秒"):Lang.T(error);
        }
        public void Dismiss() {resolved=true;Close();}
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if(!resolved) receiver.Disconnect(Code);
            base.OnFormClosing(e);
        }
    }
}
