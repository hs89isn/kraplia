using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

namespace Kraplia
{
    /// Знімок екрана з малюванням: виділіть область і малюйте прямо на ній —
    /// олівець, стрілка, рамка, маркер, «сховати зайве» (пікселі), текст. Enter / Ctrl+C — скопіювати, Ctrl+S — зберегти.
    class SnipForm : Form
    {
        enum Tool { Pen, Arrow, Box, Marker, Hide, Text }

        class Mark
        {
            public Tool T; public Color C; public string Text;
            public readonly List<PointF> P = new List<PointF>();
        }

        class Btn { public RectangleF R; public Action Click; public string Tip; }

        static readonly Color[] Palette = { Theme.Hex("#FF3B30"), Theme.Hex("#FFD60A"), Theme.Hex("#30D158"), Theme.Hex("#0A84FF"), Color.White, Theme.Hex("#1C1C1E") };
        static int lastTool = (int)Tool.Arrow, lastColor = 0;

        readonly Bitmap shot, dim;
        readonly float k;                       // масштаб інтерфейсу (DPI)
        Rectangle sel; bool hasSel, selecting; Point anchor;
        Tool tool; Color color;
        readonly List<Mark> marks = new List<Mark>();
        Mark cur;
        readonly List<Btn> btns = new List<Btn>();
        string hoverTip; Point mouse;
        TextBox typing; PointF typingAt;
        readonly Font fUi, fIcon, fText;

        /// Повідомлення для острова: «скопійовано», «збережено…».
        public Action<string> Done;
        public string Hint;                 // свій підказ замість стандартного
        public Action<Bitmap> Pick;         // режим «лише вибрати область» (текст з екрана)

        public SnipForm(bool fullScreen)
        {
            var vs = SystemInformation.VirtualScreen;
            shot = new Bitmap(vs.Width, vs.Height, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(shot)) g.CopyFromScreen(vs.Location, Point.Empty, vs.Size);
            dim = new Bitmap(shot);
            using (var g = Graphics.FromImage(dim))
            using (var b = new SolidBrush(Color.FromArgb(120, 0, 0, 0)))
                g.FillRectangle(b, 0, 0, dim.Width, dim.Height);

            using (var g = Graphics.FromHwnd(IntPtr.Zero)) k = g.DpiX / 96f;
            fUi = new Font("Segoe UI", 12f * k, FontStyle.Regular, GraphicsUnit.Pixel);
            fIcon = new Font("Segoe MDL2 Assets", 14f * k, FontStyle.Regular, GraphicsUnit.Pixel);
            fText = new Font("Segoe UI Semibold", 22f * k, FontStyle.Regular, GraphicsUnit.Pixel);

            tool = (Tool)lastTool; color = Palette[lastColor];
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            Bounds = vs;
            TopMost = true;
            ShowInTaskbar = false;
            KeyPreview = true;
            DoubleBuffered = true;
            Cursor = Cursors.Cross;
            Text = "Kraplia";

            if (fullScreen)
            {
                var p = Screen.PrimaryScreen.Bounds;
                sel = new Rectangle(p.X - vs.X, p.Y - vs.Y, p.Width, p.Height);
                hasSel = true;
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Native.SetForegroundWindow(Handle);
            Activate();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            base.OnFormClosed(e);
            shot.Dispose(); dim.Dispose(); fUi.Dispose(); fIcon.Dispose(); fText.Dispose();
        }

        // ───────────── миша ─────────────
        protected override void OnMouseDown(MouseEventArgs e)
        {
            CommitText();
            if (e.Button == MouseButtons.Right)
            {
                if (hasSel && marks.Count == 0) { hasSel = false; Invalidate(); }
                else if (!hasSel) Close();
                return;
            }
            if (e.Button != MouseButtons.Left) return;
            foreach (var b in btns) if (b.R.Contains(e.Location)) { b.Click(); Invalidate(); return; }
            if (hasSel && sel.Contains(e.Location))
            {
                if (tool == Tool.Text) { StartText(e.Location); return; }
                cur = new Mark { T = tool, C = color };
                cur.P.Add(e.Location); cur.P.Add(e.Location);
                return;
            }
            if (hasSel && marks.Count > 0) return;  // уже малювали — область не скидаємо випадково
            selecting = true; hasSel = false; anchor = e.Location; sel = new Rectangle(e.Location, Size.Empty);
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            mouse = e.Location;
            if (selecting)
            {
                sel = Rectangle.FromLTRB(Math.Min(anchor.X, e.X), Math.Min(anchor.Y, e.Y), Math.Max(anchor.X, e.X), Math.Max(anchor.Y, e.Y));
                Invalidate();
                return;
            }
            if (cur != null)
            {
                var p = new PointF(Math.Max(sel.Left, Math.Min(sel.Right, e.X)), Math.Max(sel.Top, Math.Min(sel.Bottom, e.Y)));
                if (cur.T == Tool.Pen || cur.T == Tool.Marker) cur.P.Add(p); else cur.P[1] = p;
                Invalidate();
                return;
            }
            string tip = null;
            foreach (var b in btns) if (b.R.Contains(e.Location)) tip = b.Tip;
            bool overBtn = tip != null || Over(e.Location);
            Cursor = overBtn ? Cursors.Hand : (hasSel && sel.Contains(e.Location) && tool == Tool.Text ? Cursors.IBeam : Cursors.Cross);
            if (tip != hoverTip) { hoverTip = tip; Invalidate(); }
        }

        bool Over(Point p) { foreach (var b in btns) if (b.R.Contains(p)) return true; return false; }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (selecting)
            {
                selecting = false;
                hasSel = sel.Width >= 6 && sel.Height >= 6;
                if (hasSel && Pick != null)
                {
                    var crop = shot.Clone(sel, PixelFormat.Format32bppArgb);
                    var pick = Pick; Pick = null;
                    Close();
                    pick(crop);
                    return;
                }
                Invalidate();
                return;
            }
            if (cur != null)
            {
                var a = cur.P[0]; var b = cur.P[cur.P.Count - 1];
                bool tiny = Math.Abs(a.X - b.X) < 3 && Math.Abs(a.Y - b.Y) < 3 && cur.P.Count < 4;
                if (!tiny || cur.T == Tool.Pen || cur.T == Tool.Marker) marks.Add(cur);
                cur = null;
                Invalidate();
            }
        }

        // ───────────── текст ─────────────
        void StartText(Point p)
        {
            typingAt = p;
            typing = new TextBox
            {
                BorderStyle = BorderStyle.None, Font = fText, ForeColor = color,
                BackColor = Theme.IsLight(color) ? Color.FromArgb(40, 40, 44) : Color.FromArgb(240, 240, 244),
                Location = new Point(p.X, p.Y - (int)(4 * k)), Width = (int)Math.Max(120 * k, Math.Min(sel.Right - p.X, 420 * k))
            };
            typing.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; CommitText(); }
            };
            Controls.Add(typing);
            typing.Focus();
        }

        void CommitText()
        {
            if (typing == null) return;
            var t = typing.Text.Trim();
            if (t.Length > 0) { var m = new Mark { T = Tool.Text, C = typing.ForeColor, Text = t }; m.P.Add(typingAt); marks.Add(m); }
            Controls.Remove(typing); typing.Dispose(); typing = null;
            Focus();
            Invalidate();
        }

        // ───────────── клавіші ─────────────
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (typing != null)
            {
                if (keyData == Keys.Escape) { typing.Text = ""; CommitText(); return true; }
                return base.ProcessCmdKey(ref msg, keyData);
            }
            switch (keyData)
            {
                case Keys.Escape: Close(); return true;
                case Keys.Enter:
                case Keys.Control | Keys.C: Finish(false); return true;
                case Keys.Control | Keys.S: Finish(true); return true;
                case Keys.Control | Keys.Z: Undo(); return true;
                case Keys.D1: case Keys.D2: case Keys.D3: case Keys.D4: case Keys.D5: case Keys.D6:
                    SetTool((Tool)(keyData - Keys.D1)); return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        void SetTool(Tool t) { tool = t; lastTool = (int)t; Invalidate(); }
        void Undo() { if (marks.Count > 0) { marks.RemoveAt(marks.Count - 1); Invalidate(); } }

        void Finish(bool save)
        {
            CommitText();
            if (!hasSel) return;
            using (var bmp = new Bitmap(sel.Width, sel.Height, PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    g.DrawImage(shot, new Rectangle(0, 0, sel.Width, sel.Height), sel, GraphicsUnit.Pixel);
                    g.TranslateTransform(-sel.X, -sel.Y);
                    DrawMarks(g);
                }
                string msg = L.T("Знімок скопійовано");
                try { Clipboard.SetImage(bmp); } catch { msg = null; }
                if (save)
                {
                    try
                    {
                        string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Kraplia");
                        Directory.CreateDirectory(dir);
                        string path = Path.Combine(dir, L.T("Знімок") + " " + DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss") + ".png");
                        bmp.Save(path, ImageFormat.Png);
                        msg = L.T("Знімок збережено в «Зображення»");
                    }
                    catch (Exception ex) { Log.Write("snip save failed: " + ex.Message); }
                }
                if (Done != null && msg != null) Done(msg);
            }
            Close();
        }

        // ───────────── малювання ─────────────
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.DrawImageUnscaled(dim, 0, 0);
            if (selecting || hasSel)
            {
                g.DrawImage(shot, sel, sel, GraphicsUnit.Pixel);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                var st = g.Save();
                g.SetClip(sel);
                DrawMarks(g);
                if (cur != null) DrawMark(g, cur);
                g.Restore(st);
                using (var p = new Pen(Color.White, 1.5f * k)) g.DrawRectangle(p, sel);
                string size = sel.Width + " × " + sel.Height;
                var sz = g.MeasureString(size, fUi);
                var lr = new RectangleF(sel.X, sel.Y - sz.Height - 10 * k, sz.Width + 14 * k, sz.Height + 4 * k);
                if (lr.Y < 4) lr.Y = sel.Y + 6 * k;
                Pill(g, lr, Color.FromArgb(200, 20, 20, 24));
                using (var b = new SolidBrush(Color.White)) g.DrawString(size, fUi, b, lr.X + 7 * k, lr.Y + 2 * k);
            }
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (!hasSel && !selecting)
            {
                string hint = Hint ?? L.T("Виділіть область для знімка · Esc — вийти");
                var sz = g.MeasureString(hint, fUi);
                var scr = Screen.PrimaryScreen.Bounds;
                var vs = SystemInformation.VirtualScreen;
                var r = new RectangleF(scr.X - vs.X + (scr.Width - sz.Width) / 2 - 14 * k, scr.Y - vs.Y + 60 * k, sz.Width + 28 * k, sz.Height + 14 * k);
                Pill(g, r, Color.FromArgb(220, 28, 28, 30));
                using (var b = new SolidBrush(Color.White)) g.DrawString(hint, fUi, b, r.X + 14 * k, r.Y + 7 * k);
            }
            btns.Clear();
            if (hasSel && !selecting) DrawToolbar(g);
        }

        static void Pill(Graphics g, RectangleF r, Color c)
        {
            using (var p = RoundRect(r, Math.Min(r.Height / 2, 12)))
            using (var b = new SolidBrush(c)) g.FillPath(b, p);
        }

        static GraphicsPath RoundRect(RectangleF r, float rad)
        {
            var p = new GraphicsPath();
            float d = rad * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        void DrawMarks(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            foreach (var m in marks) DrawMark(g, m);
        }

        void DrawMark(Graphics g, Mark m)
        {
            var a = m.P[0]; var b = m.P[m.P.Count - 1];
            switch (m.T)
            {
                case Tool.Pen:
                case Tool.Marker:
                    if (m.P.Count < 2) return;
                    bool mk = m.T == Tool.Marker;
                    using (var p = new Pen(mk ? Color.FromArgb(110, m.C) : m.C, (mk ? 16 : 3.5f) * k))
                    {
                        p.StartCap = p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round;
                        g.DrawLines(p, m.P.ToArray());
                    }
                    break;
                case Tool.Arrow:
                    using (var p = new Pen(m.C, 4f * k))
                    {
                        p.StartCap = LineCap.Round;
                        p.CustomEndCap = new AdjustableArrowCap(3.2f, 3.6f, true);
                        g.DrawLine(p, a, b);
                    }
                    break;
                case Tool.Box:
                    using (var p = new Pen(m.C, 3.5f * k))
                    using (var path = RoundRect(Norm(a, b), 4 * k))
                        g.DrawPath(p, path);
                    break;
                case Tool.Hide:
                    var r = Rectangle.Round(Norm(a, b));
                    r.Intersect(new Rectangle(0, 0, shot.Width, shot.Height));
                    if (r.Width < 2 || r.Height < 2) return;
                    int cell = Math.Max(6, (int)(10 * k));
                    using (var small = new Bitmap(Math.Max(1, r.Width / cell), Math.Max(1, r.Height / cell)))
                    {
                        using (var sg = Graphics.FromImage(small))
                        {
                            sg.InterpolationMode = InterpolationMode.HighQualityBilinear;
                            sg.DrawImage(shot, new Rectangle(0, 0, small.Width, small.Height), r, GraphicsUnit.Pixel);
                        }
                        var im = g.InterpolationMode; var pm = g.PixelOffsetMode;
                        g.InterpolationMode = InterpolationMode.NearestNeighbor; g.PixelOffsetMode = PixelOffsetMode.Half;
                        g.DrawImage(small, r);
                        g.InterpolationMode = im; g.PixelOffsetMode = pm;
                    }
                    break;
                case Tool.Text:
                    if (string.IsNullOrEmpty(m.Text)) return;
                    using (var sh = new SolidBrush(Color.FromArgb(140, Theme.IsLight(m.C) ? Color.Black : Color.White)))
                        g.DrawString(m.Text, fText, sh, a.X + 1.5f * k, a.Y + 1.5f * k);
                    using (var tb = new SolidBrush(m.C)) g.DrawString(m.Text, fText, tb, a);
                    break;
            }
        }

        static RectangleF Norm(PointF a, PointF b)
        {
            return RectangleF.FromLTRB(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y));
        }

        void DrawToolbar(Graphics g)
        {
            float s = 34 * k, gap = 4 * k, pad = 6 * k, sep = 10 * k;
            int nTools = 6, nColors = Palette.Length, nActions = 4;
            float w = pad * 2 + (nTools + nColors + nActions) * s + (nTools + nColors + nActions - 3) * gap + sep * 2;
            float h = s + pad * 2;
            var scr = Screen.FromRectangle(RectangleToScreen(sel)).Bounds;
            var vs = SystemInformation.VirtualScreen;
            var area = new RectangleF(scr.X - vs.X, scr.Y - vs.Y, scr.Width, scr.Height);
            float x = sel.X + (sel.Width - w) / 2, y = sel.Bottom + 10 * k;
            if (y + h > area.Bottom - 6 * k) y = sel.Y - h - 10 * k;
            if (y < area.Top + 6 * k) y = sel.Bottom - h - 12 * k;
            x = Math.Max(area.Left + 6 * k, Math.Min(area.Right - w - 6 * k, x));
            var bar = new RectangleF(x, y, w, h);
            Pill(g, bar, Color.FromArgb(240, 28, 28, 30));
            using (var p = new Pen(Color.FromArgb(50, 255, 255, 255), 1))
            using (var path = RoundRect(bar, 12)) g.DrawPath(p, path);

            float cx = x + pad;
            string[] tips = { L.T("Олівець") + " (1)", L.T("Стрілка") + " (2)", L.T("Рамка") + " (3)", L.T("Маркер") + " (4)", L.T("Сховати зайве") + " (5)", L.T("Текст") + " (6)" };
            for (int i = 0; i < nTools; i++)
            {
                var r = new RectangleF(cx, y + pad, s, s);
                var t = (Tool)i;
                bool on = tool == t, hot = r.Contains(mouse);
                if (on) Pill(g, r, Color.FromArgb(255, 10, 132, 255));
                else if (hot) Pill(g, r, Color.FromArgb(50, 255, 255, 255));
                ToolIcon(g, t, r);
                btns.Add(new Btn { R = r, Click = () => SetTool(t), Tip = tips[i] });
                cx += s + gap;
            }
            cx += sep - gap;
            for (int i = 0; i < nColors; i++)
            {
                var r = new RectangleF(cx, y + pad, s, s);
                int ci = i;
                bool on = color.ToArgb() == Palette[i].ToArgb();
                if (on || r.Contains(mouse)) Pill(g, r, Color.FromArgb(on ? 70 : 40, 255, 255, 255));
                float d = 16 * k;
                using (var b = new SolidBrush(Palette[i])) g.FillEllipse(b, r.X + (s - d) / 2, r.Y + (s - d) / 2, d, d);
                using (var p = new Pen(Color.FromArgb(120, 255, 255, 255), 1)) g.DrawEllipse(p, r.X + (s - d) / 2, r.Y + (s - d) / 2, d, d);
                btns.Add(new Btn { R = r, Click = () => { color = Palette[ci]; lastColor = ci; if (typing != null) typing.ForeColor = color; }, Tip = null });
                cx += s + gap;
            }
            cx += sep - gap;
            string[] gl = { "", "", "", "" };
            string[] at = { L.T("Скасувати") + " (Ctrl+Z)", L.T("Зберегти") + " (Ctrl+S)", L.T("Скопіювати") + " (Enter)", L.T("Закрити") + " (Esc)" };
            Action[] act = { Undo, () => Finish(true), () => Finish(false), Close };
            for (int i = 0; i < nActions; i++)
            {
                var r = new RectangleF(cx, y + pad, s, s);
                bool accent = i == 2, hot = r.Contains(mouse);
                if (accent) Pill(g, r, hot ? Color.FromArgb(255, 60, 160, 255) : Color.FromArgb(255, 10, 132, 255));
                else if (hot) Pill(g, r, Color.FromArgb(50, 255, 255, 255));
                using (var b = new SolidBrush(Color.White))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString(gl[i], fIcon, b, r, sf);
                btns.Add(new Btn { R = r, Click = act[i], Tip = at[i] });
                cx += s + gap;
            }

            if (hoverTip != null)
            {
                var sz = g.MeasureString(hoverTip, fUi);
                var tr = new RectangleF(Math.Min(mouse.X, area.Right - sz.Width - 20 * k), bar.Y - sz.Height - 14 * k, sz.Width + 14 * k, sz.Height + 6 * k);
                if (tr.Y < area.Top) tr.Y = bar.Bottom + 6 * k;
                Pill(g, tr, Color.FromArgb(235, 50, 50, 54));
                using (var b = new SolidBrush(Color.White)) g.DrawString(hoverTip, fUi, b, tr.X + 7 * k, tr.Y + 3 * k);
            }
        }

        /// Значки інструментів малюються лініями — однаково на будь-якій Windows.
        void ToolIcon(Graphics g, Tool t, RectangleF r)
        {
            float cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2, u = 7 * k;
            using (var p = new Pen(Color.White, 1.8f * k))
            {
                p.StartCap = p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round;
                switch (t)
                {
                    case Tool.Pen:
                        g.DrawBezier(p, cx - u, cy + u * 0.6f, cx - u * 0.3f, cy - u * 1.2f, cx + u * 0.3f, cy + u * 1.2f, cx + u, cy - u * 0.6f);
                        break;
                    case Tool.Arrow:
                        p.CustomEndCap = new AdjustableArrowCap(3.5f, 3.5f, true);
                        g.DrawLine(p, cx - u, cy + u, cx + u * 0.7f, cy - u * 0.7f);
                        break;
                    case Tool.Box:
                        g.DrawRectangle(p, cx - u, cy - u * 0.75f, u * 2, u * 1.5f);
                        break;
                    case Tool.Marker:
                        using (var mp = new Pen(Color.FromArgb(200, 255, 214, 10), 6 * k)) { mp.StartCap = mp.EndCap = LineCap.Round; g.DrawLine(mp, cx - u * 0.8f, cy + u * 0.4f, cx + u * 0.8f, cy - u * 0.4f); }
                        break;
                    case Tool.Hide:
                        float q = u * 0.9f;
                        using (var b1 = new SolidBrush(Color.White)) using (var b2 = new SolidBrush(Color.FromArgb(110, 255, 255, 255)))
                        {
                            g.FillRectangle(b1, cx - q, cy - q, q, q); g.FillRectangle(b2, cx, cy - q, q, q);
                            g.FillRectangle(b2, cx - q, cy, q, q); g.FillRectangle(b1, cx, cy, q, q);
                        }
                        break;
                    case Tool.Text:
                        using (var f = new Font("Segoe UI Semibold", 16 * k, FontStyle.Regular, GraphicsUnit.Pixel))
                        using (var b = new SolidBrush(Color.White))
                        using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                            g.DrawString("T", f, b, r, sf);
                        break;
                }
            }
        }
    }
}
