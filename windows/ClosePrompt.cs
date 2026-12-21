using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace MicLink
{
    enum CloseAction { Ask, Exit, Tray }

    sealed class ClosePreference
    {
        readonly string path;
        public CloseAction Action {get; private set;}

        public ClosePreference(string file)
        {
            path=file;
            try
            {
                string text=File.ReadAllText(path).Trim();
                if(text=="Exit") Action=CloseAction.Exit;
                if(text=="Tray") Action=CloseAction.Tray;
            }
            catch(IOException) {}
            catch(UnauthorizedAccessException) {}
        }

        public bool Save(CloseAction action)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path,action.ToString());
                Action=action;
                return true;
            }
            catch(IOException) {return false;}
            catch(UnauthorizedAccessException) {return false;}
        }
    }

    sealed class ClosePrompt : ScaledForm
    {
        readonly RadioButton tray;
        readonly CheckBox remember;
        internal CloseAction Choice {get {return tray.Checked?CloseAction.Tray:CloseAction.Exit;}}
        internal bool Remember {get {return remember.Checked;}}

        public ClosePrompt(Icon icon)
        {
            Text="关闭 AudioLink";
            Icon=icon;
            ClientSize=new Size(430,300);
            StartPosition=FormStartPosition.CenterParent;
            MinimizeBox=false;
            ShowInTaskbar=false;
            ForeColor=Color.FromArgb(20,36,58);
            Controls.Add(new Label {Text="关闭窗口时",Bounds=new Rectangle(26,18,375,34),Font=Face(21,true)});
            Controls.Add(new RadioButton {Text="退出应用",Checked=true,Bounds=new Rectangle(30,62,365,26),
                Font=Face(16,true),TabIndex=0});
            Hint("断开连接并结束传音。",90);
            tray=new RadioButton {Text="最小化到系统托盘",Bounds=new Rectangle(30,124,365,26),
                Font=Face(16,true),TabIndex=1};
            Controls.Add(tray);
            Hint("保持连接，单击托盘图标可恢复窗口。",152);
            remember=new CheckBox {Text="记住选择，以后不再提示",Bounds=new Rectangle(30,195,370,27),
                Font=Face(14,false),TabIndex=2};
            Controls.Add(remember);
            AcceptButton=Command("确定",298,DialogResult.OK,3);
            CancelButton=Command("取消",184,DialogResult.Cancel,4);
            CaptureCaptions();
        }

        void Hint(string text,int y)
        {
            Controls.Add(new Label {Text=text,Bounds=new Rectangle(50,y,360,25),Font=Face(14,false),
                ForeColor=Color.FromArgb(86,102,125)});
        }

        Button Command(string text,int x,DialogResult result,int index)
        {
            bool primary=result==DialogResult.OK;
            var blue=Color.FromArgb(33,90,225);
            var b=new Button {Text=text,Bounds=new Rectangle(x,240,104,40),Font=Face(15,true),TabIndex=index,
                FlatStyle=FlatStyle.Flat,DialogResult=result,Cursor=Cursors.Hand,UseVisualStyleBackColor=false,
                BackColor=primary?blue:Color.FromArgb(230,237,252),ForeColor=primary?Color.White:blue};
            b.FlatAppearance.BorderSize=0;
            Controls.Add(b);
            return b;
        }
    }
}
