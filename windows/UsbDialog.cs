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
        readonly UsbBridge bridge;
        readonly Receiver server;
        readonly string settings;
        readonly Label address,status,location;
        readonly Button toggle,browse;
        string path;

        internal static string Saved(string file)
        {
            try {return File.ReadAllText(file).Trim();}
            catch(IOException) {return null;}
            catch(UnauthorizedAccessException) {return null;}
        }

        Label Line(string text,int top,int height,bool heading=false)
        {
            var label=new Label {Text=text,Bounds=new Rectangle(26,top,520,height),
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

        public UsbDialog(UsbBridge usb,Receiver receiver,string file)
        {
            bridge=usb;server=receiver;settings=file;path=usb.PathName;
            Text="USB 连接";
            ClientSize=new Size(572,454);
            ShowInTaskbar=false;
            StartPosition=FormStartPosition.CenterParent;
            Line("USB 网络共享",18,30,true);
            Line("手机开启 USB 网络共享，在「USB 共享」中选择电脑，或输入下方 IP。电脑上网可能消耗手机套餐流量。",52,48);
            address=Line("",104,42);
            address.ForeColor=Blue;
            Line("USB 调试 (ADB)",165,30,true);
            Line("手机开启 USB 调试，仅授权可信电脑。启用 ADB 后，在手机「USB 调试」中连接。无需共享网络。",199,48);
            location=Line("",254,42);
            browse=ActionAt("选择 adb.exe",26,305,146,Choose);
            var link=new LinkLabel {Bounds=new Rectangle(186,305,360,36),Font=Face(14,false),
                Text="下载 Android SDK Platform-Tools",TextAlign=ContentAlignment.MiddleLeft,LinkColor=Blue};
            link.LinkClicked+=delegate {
                const string url="https://developer.android.com/tools/releases/platform-tools";
                try {Process.Start(url);} catch(System.ComponentModel.Win32Exception) {MessageBox.Show(this,url);}
            };
            Controls.Add(link);
            status=Line("",348,38);
            status.ForeColor=Blue;
            toggle=ActionAt("",26,394,146,Toggle);
            toggle.BackColor=Blue;toggle.ForeColor=Color.White;
            Line("关闭此窗口后，ADB 会保持到退出应用。",394,36).Bounds=new Rectangle(186,394,360,36);
            CaptureCaptions();
            Sync();
        }
        void Choose(object sender,EventArgs e)
        {
            using(var picker=new OpenFileDialog {Filter="Android Debug Bridge|adb.exe",FileName="adb.exe",RestoreDirectory=true})
                if(picker.ShowDialog(this)==DialogResult.OK &&
                    String.Equals(Path.GetFileName(picker.FileName),"adb.exe",StringComparison.OrdinalIgnoreCase))
                {path=picker.FileName;Sync();}
        }
        void Toggle(object sender,EventArgs e)
        {
            if(bridge.Enabled)
            {
                if(server.Transport==Receiver.UsbAdb) server.Disconnect();
                bridge.Stop();
            }
            else if(File.Exists(path))
            {
                try {Directory.CreateDirectory(Path.GetDirectoryName(settings));File.WriteAllText(settings,path);}
                catch(IOException) {}
                catch(UnauthorizedAccessException) {}
                bridge.Start(path);
            }
            Sync();
        }
        internal void Sync()
        {
            var ips=Receiver.Addresses(true);
            address.Text=ips.Length==0?Lang.T("暂未识别 USB 网卡，请在手机上搜索电脑。"):"USB IPv4   ·   "+String.Join("   /   ",ips);
            bool enabled=bridge.Enabled, found=File.Exists(path);
            location.Text=found?path:Lang.T("请选择官方 Platform-Tools 解压目录中的 adb.exe。");
            toggle.Enabled=enabled || found;
            toggle.Text=Lang.T(enabled?"停止 ADB":"启用 ADB");
            browse.Enabled=!enabled;
            status.Text=Lang.T(bridge.Status);
        }
    }
}
