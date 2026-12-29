using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace MicLink
{
    sealed class UsbDialog : ScaledForm
    {
        static readonly Color Ink=Color.FromArgb(20,36,58), Blue=Color.FromArgb(33,90,225);
        public string SelectedPath {get;private set;}

        Label Line(string text,int top,int height,bool heading=false)
        {
            var label=new Label {Text=text,Bounds=new Rectangle(26,top,444,height),
                TextAlign=ContentAlignment.MiddleLeft,Font=Face(heading?18:14,heading),
                ForeColor=Ink,UseMnemonic=false,AutoEllipsis=true};
            Controls.Add(label);
            return label;
        }
        Button ActionAt(string text,int x,int y,int width,EventHandler handler)
        {
            var button=new Button {Text=text,Bounds=new Rectangle(x,y,width,36),
                Font=Face(14,true),FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,
                BackColor=Color.FromArgb(230,237,252),ForeColor=Blue};
            button.FlatAppearance.BorderSize=0;
            button.Click+=handler;
            Controls.Add(button);
            return button;
        }

        public UsbDialog()
        {
            Text="设置 USB 直连";
            ClientSize=new Size(496,228);
            ShowInTaskbar=false;
            StartPosition=FormStartPosition.CenterParent;
            Line("未找到 Android 调试工具",18,32,true);
            Line("下载并解压 Google 官方工具包，然后选择其中的 adb.exe。仅在可信电脑上允许手机 USB 调试。",55,62);
            var link=new LinkLabel {Bounds=new Rectangle(26,119,444,30),Font=Face(14,false),
                Text="下载 Android SDK Platform-Tools",TextAlign=ContentAlignment.MiddleLeft,LinkColor=Blue};
            link.LinkClicked+=delegate {
                const string url="https://developer.android.com/tools/releases/platform-tools";
                try {Process.Start(url);} catch(System.ComponentModel.Win32Exception) {MessageBox.Show(this,url);}
            };
            Controls.Add(link);
            CancelButton=ActionAt("取消",26,168,100,delegate {DialogResult=DialogResult.Cancel;});
            ActionAt("重新检测",206,168,110,delegate {
                SelectedPath=UsbSettings.Find(null);
                if(SelectedPath!=null) DialogResult=DialogResult.OK;
                else MessageBox.Show(this,Lang.T("请在解压后的文件夹中选择 adb.exe。"),Text);
            });
            var browse=ActionAt("选择 adb.exe",328,168,142,Choose);
            browse.BackColor=Blue;browse.ForeColor=Color.White;
            AcceptButton=browse;
            CaptureCaptions();
        }
        void Choose(object sender,EventArgs e)
        {
            using(var picker=new OpenFileDialog {Filter="Android Debug Bridge|adb.exe",FileName="adb.exe",RestoreDirectory=true})
            {
                if(picker.ShowDialog(this)!=DialogResult.OK) return;
                if(!UsbSettings.Valid(picker.FileName))
                {
                    MessageBox.Show(this,Lang.T("请在解压后的文件夹中选择 adb.exe。"),Text);
                    return;
                }
                SelectedPath=picker.FileName;
                DialogResult=DialogResult.OK;
            }
        }
    }
}
