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
        readonly Button accept;
        readonly Label prompt;
        readonly DateTime started=DateTime.UtcNow;
        bool resolved;

        public PairPrompt(Receiver server,string code,string phone,Icon icon,Action<Endpoint> selected)
        {
            receiver=server;
            Code=code;
            Text="MicLink  ·  连接请求";
            Icon=icon;
            ClientSize=new Size(456,348);
            MinimizeBox=false;
            TopMost=true;
            var ink=Color.FromArgb(20,36,58);
            var gray=Color.FromArgb(77,96,122);
            var blue=Color.FromArgb(33,90,225);
            Caption("允许手机连接？",26,17,402,39,22,ink,true);
            Caption(phone,27,58,401,29,15,gray,false);
            var digits=Caption(code,28,100,400,64,32,Color.FromArgb(84,230,188),true);
            digits.BackColor=ink;
            digits.TextAlign=ContentAlignment.MiddleCenter;
            prompt=Caption("",27,172,405,31,14,gray,false);
            outputs.Bounds=new Rectangle(28,212,400,35);
            outputs.Font=Face(15,false);
            outputs.DropDownStyle=ComboBoxStyle.DropDownList;
            Controls.Add(outputs);
            var devices=WaveSink.Devices();
            outputs.Items.AddRange(devices.ToArray());
            var current=server.Output;
            if(current!=null) outputs.SelectedIndex=devices.FindIndex(d=>d.Id==current.Id && d.Name==current.Name);
            var reject=Choice("拒绝",28,144,Color.FromArgb(228,236,252),blue);
            reject.Click+=delegate {Close();};
            CancelButton=reject;
            accept=Choice("允许连接",184,244,blue,Color.White);
            accept.Click+=delegate
            {
                var endpoint=outputs.SelectedItem as Endpoint;
                if(endpoint==null) return;
                if(receiver.Allow(Code,endpoint)) selected(endpoint);
                Dismiss();
            };
            outputs.SelectedIndexChanged+=delegate {UpdateTime();};
            UpdateTime();
            // A newly opened request must not accept a stray Enter key.
            ActiveControl=reject;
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
            var button=new Button {Bounds=new Rectangle(x,271,w,49),Text=text,Font=Face(15,true),
                BackColor=background,ForeColor=foreground,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand};
            button.FlatAppearance.BorderSize=0;
            Controls.Add(button);
            return button;
        }
        public void UpdateTime()
        {
            accept.Enabled=outputs.SelectedIndex>=0;
            int left=Math.Max(0,45-(int)(DateTime.UtcNow-started).TotalSeconds);
            prompt.Text=accept.Enabled?"核对手机配对码后允许连接   ·   "+left+" 秒":"请先选择音频输出设备";
        }
        public void Dismiss() {resolved=true;Close();}
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if(!resolved) receiver.Disconnect(Code);
            base.OnFormClosing(e);
        }
    }
}
