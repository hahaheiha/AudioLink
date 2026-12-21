using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace MicLink
{
    // All design coordinates and font sizes are specified at 96 DPI. Scale from
    // that immutable layout on every monitor change, avoiding rounding drift.
    class ScaledForm : Form
    {
        [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr window);
        readonly Dictionary<Control,Rectangle> bounds=new Dictionary<Control,Rectangle>();
        readonly Dictionary<Control,Font> fonts=new Dictionary<Control,Font>();
        Size design;
        protected float ScaleFactor=1;
        public ScaledForm()
        {
            AutoScaleMode=AutoScaleMode.None;
            DoubleBuffered=true;
            MaximizeBox=false;
            FormBorderStyle=FormBorderStyle.FixedSingle;
            StartPosition=FormStartPosition.CenterScreen;
            BackColor=Color.FromArgb(246,248,253);
        }
        // Capture static captions once. Leave device names and live status alone.
        readonly Dictionary<Control,string> captions=new Dictionary<Control,string>();
        protected void CaptureCaptions()
        {
            foreach(Control control in Controls)
                if(!(control is ComboBox) && control.Text.Length>0) captions[control]=control.Text;
            captions[this]=Text;
            ApplyLanguage();
        }
        internal void ApplyLanguage()
        {
            foreach(var entry in captions) entry.Key.Text=Lang.T(entry.Value);
        }

        protected static Font Face(float px,bool bold)
        {
            return new Font("Microsoft YaHei UI",px,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
        }
        protected override void OnLoad(EventArgs e)
        {
            design=ClientSize;
            foreach(Control c in Controls)
            {
                bounds[c]=c.Bounds;
                fonts[c]=c.Font;
            }
            uint dpi;
            try {dpi=GetDpiForWindow(Handle);}
            catch(EntryPointNotFoundException) {using(var g=CreateGraphics()) dpi=(uint)g.DpiX;}
            ApplyDpi((int)dpi);
            if(StartPosition==FormStartPosition.CenterScreen) CenterToScreen();
            else if(StartPosition==FormStartPosition.CenterParent && Owner!=null) CenterToParent();
            base.OnLoad(e);
        }
        internal void ApplyDpi(int dpi)
        {
            if(design.IsEmpty || dpi<=0) return;
            ScaleFactor=dpi/96f;
            SuspendLayout();
            ClientSize=Size.Round(new SizeF(design.Width*ScaleFactor,design.Height*ScaleFactor));
            foreach(var item in bounds)
            {
                var c=item.Key;
                var r=item.Value;
                var f=fonts[c];
                if(f.Unit==GraphicsUnit.Pixel)
                {
                    var old=c.Font;
                    c.Font=new Font(f.FontFamily,f.Size*ScaleFactor,f.Style,GraphicsUnit.Pixel);
                    if(old!=f && old!=c.Font) old.Dispose();
                }
                c.Bounds=Rectangle.Round(new RectangleF(r.X*ScaleFactor,r.Y*ScaleFactor,
                    r.Width*ScaleFactor,r.Height*ScaleFactor));
            }
            ResumeLayout(true);
            Invalidate(true);
        }
        protected override void WndProc(ref Message message)
        {
            const int WM_DPICHANGED=0x02e0;
            if(message.Msg==WM_DPICHANGED && !design.IsEmpty)
            {
                var origin=(Point)Marshal.PtrToStructure(message.LParam,typeof(Point));
                ApplyDpi(message.WParam.ToInt32()&0xffff);
                Location=origin;
                message.Result=IntPtr.Zero;
                return;
            }
            base.WndProc(ref message);
        }
    }
}
