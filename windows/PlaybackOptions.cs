using System;
using System.Drawing;
using System.Windows.Forms;

namespace MicLink
{
    // The main form and the independent tray pairing dialog have separate copies.
    // Only approving a request applies the dialog's choices.
    sealed class PlaybackOptions
    {
        readonly CheckBox mute,restore;
        bool syncing;
        public bool Mute { get {return mute.Checked;} }
        public bool Restore { get {return restore.Checked;} }

        public PlaybackOptions(Form owner,int x,int y,int width,Receiver server,Action<bool,bool> changed)
        {
            int first=width>450?222:157;
            mute=Add(owner,x,y,first,"串流时静音电脑");
            restore=Add(owner,x+first,y,width-first,"断开后恢复音量和静音状态");
            Sync(server);
            EventHandler update=delegate
            {
                if(syncing) return;
                restore.Enabled=mute.Enabled && Mute;
                if(changed!=null) changed(Mute,Restore);
            };
            mute.CheckedChanged+=update;
            restore.CheckedChanged+=update;
        }
        static CheckBox Add(Form form,int x,int y,int width,string label)
        {
            var box=new CheckBox {Text=label,Bounds=new Rectangle(x,y,width,30),Cursor=Cursors.Hand,
                Font=new Font("Microsoft YaHei UI",14,FontStyle.Regular,GraphicsUnit.Pixel),
                ForeColor=Color.FromArgb(20,36,58),BackColor=form.BackColor,AutoSize=false};
            form.Controls.Add(box);
            return box;
        }
        public void Sync(Receiver server)
        {
            syncing=true;
            mute.Checked=server.MuteLocal;
            restore.Checked=server.RestoreLocal;
            syncing=false;
        }
        public void Enable(bool enabled)
        {
            mute.Enabled=enabled;
            restore.Enabled=enabled && Mute;
        }
    }
}
