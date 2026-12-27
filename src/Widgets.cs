using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Kraplia
{
    /// Віджет на робочому столі: прозоре вікно під усіма іншими. Ліва кнопка — перетягнути, права — меню.
    class DesktopWidget : Form
    {
        readonly Island owner;
        readonly int kind;
        const float W = 230;
        readonly float size;
        public int Kind { get { return kind; } }
        public bool Dirty;
        bool dragging; Point dragFrom, winFrom;

        public DesktopWidget(Island owner, int kind, int x, int y, int sz)
        {
            this.owner = owner; this.kind = kind;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Text = "Kraplia.Widget";
            size = Island.WSize(sz);
            float s = owner.WidgetScale * size;
            Bounds = new Rectangle(x, y, (int)Math.Ceiling(W * s), (int)Math.Ceiling(Island.WHeights[kind] * s));
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= Native.WS_EX_LAYERED | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE;
                return cp;
            }
        }

        protected override bool ShowWithoutActivation { get { return true; } }
        protected override void OnPaint(PaintEventArgs e) { }
        protected override void OnPaintBackground(PaintEventArgs e) { }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            ToBottom();
            Redraw();
        }

        void ToBottom()
        {
            Native.SetWindowPos(Handle, owner.WidgetsTop ? Native.HWND_TOPMOST : Native.HWND_BOTTOM, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_MOUSEACTIVATE) { m.Result = (IntPtr)Native.MA_NOACTIVATE; return; }
            if (m.Msg == 0x0046 && !dragging && !owner.WidgetsTop) // WM_WINDOWPOSCHANGING: тримаємося під іншими вікнами
            {
                // WINDOWPOS: hwnd, hwndInsertAfter, x, y, cx, cy, flags
                Marshal.WriteIntPtr(m.LParam, IntPtr.Size, Native.HWND_BOTTOM);
                int flagsOff = IntPtr.Size * 2 + 16;
                int flags = Marshal.ReadInt32(m.LParam, flagsOff);
                Marshal.WriteInt32(m.LParam, flagsOff, flags & ~0x0004); // прибираємо SWP_NOZORDER
            }
            base.WndProc(ref m);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right) { owner.WidgetMenu(kind); return; }
            if (e.Button != MouseButtons.Left) return;
            dragging = true; dragFrom = Cursor.Position; winFrom = Location;
            Capture = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (!dragging) return;
            var c = Cursor.Position;
            Location = new Point(winFrom.X + c.X - dragFrom.X, winFrom.Y + c.Y - dragFrom.Y);
            Redraw();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (!dragging) return;
            dragging = false; Capture = false;
            if (Math.Abs(Left - winFrom.X) + Math.Abs(Top - winFrom.Y) < 5)
            {
                Location = winFrom;
                float s = owner.WidgetScale * size;
                owner.WidgetClick(kind, e.X / s, e.Y / s); Dirty = true; Redraw();
            }
            else owner.WidgetMoved(kind, Left, Top);
            ToBottom();
        }

        public void Redraw()
        {
            if (!IsHandleCreated || IsDisposed) return;
            float s = owner.WidgetScale * size;
            int w = Width, h = Height;
            var bi = new Native.BITMAPINFOHEADER();
            bi.biSize = Marshal.SizeOf(typeof(Native.BITMAPINFOHEADER));
            bi.biWidth = w; bi.biHeight = -h; bi.biPlanes = 1; bi.biBitCount = 32;
            IntPtr sdc = Native.GetDC(IntPtr.Zero);
            IntPtr mdc = Native.CreateCompatibleDC(sdc), bits;
            IntPtr hb = Native.CreateDIBSection(sdc, ref bi, 0, out bits, IntPtr.Zero, 0);
            IntPtr old = Native.SelectObject(mdc, hb);
            try
            {
                using (var bmp = new Bitmap(w, h, w * 4, PixelFormat.Format32bppPArgb, bits))
                using (var g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.Transparent);
                    g.ScaleTransform(s, s);
                    owner.PaintWidget(g, kind, w / s, h / s);
                    g.Flush(System.Drawing.Drawing2D.FlushIntention.Sync);
                }
                var dst = new Native.POINT(Left, Top);
                var sz = new Native.SIZE(w, h);
                var src = new Native.POINT(0, 0);
                var bl = new Native.BLENDFUNCTION { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = 255, AlphaFormat = 1 };
                Native.UpdateLayeredWindow(Handle, sdc, ref dst, ref sz, mdc, ref src, 0, ref bl, Native.ULW_ALPHA);
            }
            finally
            {
                Native.SelectObject(mdc, old);
                Native.DeleteObject(hb);
                Native.DeleteDC(mdc);
                Native.ReleaseDC(IntPtr.Zero, sdc);
            }
        }
    }
}
