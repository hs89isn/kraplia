using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Kraplia
{
    /// Комбінації клавіш у вигляді рядка «Ctrl+Alt+Q» (клавіша — назва з переліку Keys). Порожній рядок — вимкнено.
    static class Hotkeys
    {
        public const uint ALT = 1, CTRL = 2, SHIFT = 4, WIN = 8;

        // комбінації, які Крапля вже використовує
        static readonly string[] Own = { "Ctrl+Alt+T", "Ctrl+Alt+I", "Ctrl+Alt+Space", "Alt+Space", "Ctrl+Alt+S" };

        [DllImport("user32.dll")] static extern short GetKeyState(int vk);

        public static bool WinDown { get { return (GetKeyState(0x5B) & 0x8000) != 0 || (GetKeyState(0x5C) & 0x8000) != 0; } }

        public static bool Parse(string s, out uint mods, out Keys key)
        {
            mods = 0; key = Keys.None;
            if (string.IsNullOrEmpty(s)) return false;
            foreach (var part in s.Split('+'))
            {
                string p = part.Trim();
                if (p == "Ctrl") mods |= CTRL;
                else if (p == "Alt") mods |= ALT;
                else if (p == "Shift") mods |= SHIFT;
                else if (p == "Win") mods |= WIN;
                else
                {
                    try { key = (Keys)Enum.Parse(typeof(Keys), p, true); }
                    catch { return false; }
                }
            }
            return key != Keys.None && (mods & (CTRL | ALT | WIN)) != 0;
        }

        public static string Make(uint mods, Keys key)
        {
            string s = "";
            if ((mods & CTRL) != 0) s += "Ctrl+";
            if ((mods & ALT) != 0) s += "Alt+";
            if ((mods & SHIFT) != 0) s += "Shift+";
            if ((mods & WIN) != 0) s += "Win+";
            return s + key.ToString();
        }

        /// Поки людина міняє одну комбінацію — усі інші, вже зайняті Краплею.
        public static System.Collections.Generic.List<string> Taken;

        public static bool IsOwn(string s)
        {
            foreach (var o in Taken != null ? Taken.ToArray() : Own) if (string.Equals(o, s, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// Для показу людині: «Ctrl + Alt + Q», цифри без «D», Esc замість Escape тощо.
        public static string Display(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var parts = s.Split('+');
            for (int i = 0; i < parts.Length; i++) parts[i] = KeyName(parts[i].Trim());
            return string.Join(" + ", parts);
        }

        static string KeyName(string k)
        {
            if (k.Length == 2 && k[0] == 'D' && char.IsDigit(k[1])) return k.Substring(1);
            if (k.StartsWith("NumPad")) return "Num " + k.Substring(6);
            switch (k)
            {
                case "Escape": return "Esc";
                case "Return": return "Enter";
                case "Back": return "Backspace";
                case "Next": return "PgDn";
                case "Prior": return "PgUp";
                case "Oemtilde": return "`";
                case "OemMinus": return "-";
                case "Oemplus": return "=";
                case "Oemcomma": return ",";
                case "OemPeriod": return ".";
                case "OemQuestion": return "/";
                case "OemOpenBrackets": return "[";
                case "Oem6": return "]";
                case "Oem1": return ";";
                case "Oem7": return "'";
                case "Oem5": return "\\";
            }
            return k;
        }
    }

    /// Поле, у якому натискають комбінацію клавіш. Backspace або Delete — вимкнути.
    class HotkeyBox : TextBox
    {
        public string Value = "";
        public Label Message;
        public event Action Changed;

        public HotkeyBox()
        {
            ReadOnly = true; ShortcutsEnabled = false; Cursor = Cursors.Hand; TextAlign = HorizontalAlignment.Center;
        }

        public void SetValue(string v)
        {
            Value = v ?? "";
            Text = Value.Length > 0 ? Hotkeys.Display(Value) : L.T("вимкнено");
        }

        void Say(string s) { if (Message != null) Message.Text = s; }

        protected override bool IsInputKey(Keys keyData)
        {
            Keys k = keyData & Keys.KeyCode;
            bool plain = (keyData & Keys.Modifiers) == 0;
            if (plain && (k == Keys.Escape || k == Keys.Enter || k == Keys.Tab)) return false; // діалог: Esc, Enter, Tab
            return true;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (msg.Msg != 0x0100 && msg.Msg != 0x0104) return base.ProcessCmdKey(ref msg, keyData); // WM_KEYDOWN / WM_SYSKEYDOWN
            Keys key = keyData & Keys.KeyCode;
            bool plain = (keyData & Keys.Modifiers) == 0 && !Hotkeys.WinDown;
            if (plain && (key == Keys.Escape || key == Keys.Enter || key == Keys.Tab)) return base.ProcessCmdKey(ref msg, keyData);
            // самі модифікатори — ще чекаємо основну клавішу
            if (key == Keys.ControlKey || key == Keys.Menu || key == Keys.ShiftKey || key == Keys.LWin || key == Keys.RWin) return true;
            if (plain && (key == Keys.Back || key == Keys.Delete))
            {
                SetValue(""); Say("");
                if (Changed != null) Changed();
                return true;
            }
            uint mods = 0;
            if ((keyData & Keys.Control) != 0) mods |= Hotkeys.CTRL;
            if ((keyData & Keys.Alt) != 0) mods |= Hotkeys.ALT;
            if ((keyData & Keys.Shift) != 0) mods |= Hotkeys.SHIFT;
            if (Hotkeys.WinDown) mods |= Hotkeys.WIN;
            if ((mods & (Hotkeys.CTRL | Hotkeys.ALT | Hotkeys.WIN)) == 0) { Say(L.T("Потрібна клавіша Ctrl, Alt або Win")); return true; }
            string v = Hotkeys.Make(mods, key);
            if (Hotkeys.IsOwn(v)) { Say(L.T("Ця комбінація вже є в Краплі")); return true; }
            SetValue(v); Say("");
            if (Changed != null) Changed();
            return true;
        }
    }

    /// Невелике вікно «Закрити Краплю: натисніть нову комбінацію».
    class HotkeyDialog : Form
    {
        public string Result;
        readonly float dpi;

        int P(int v) { return (int)Math.Round(v * dpi / 96f); }

        public HotkeyDialog(string current)
        {
            using (var g = Graphics.FromHwnd(IntPtr.Zero)) dpi = g.DpiX;
            Color bg = Theme.Hex("#1C1C1E"), card = Theme.Hex("#2C2C2E"), fg = Color.White, sub = Theme.Hex("#9A9AA2"), accent = Theme.Hex("#0A84FF");
            Text = L.T("Закрити Краплю");
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen; TopMost = true; ShowInTaskbar = false;
            BackColor = bg; ForeColor = fg; Font = new Font("Segoe UI", 10f);
            ClientSize = new Size(P(380), P(178));

            var title = new Label { Text = L.T("Натисніть нову комбінацію клавіш"), AutoSize = true, Location = new Point(P(20), P(16)), ForeColor = sub };
            var box = new HotkeyBox { BackColor = card, ForeColor = fg, BorderStyle = BorderStyle.FixedSingle, Font = new Font("Segoe UI", 13f) };
            box.Bounds = new Rectangle(P(20), P(44), P(340), P(34));
            box.SetValue(current);
            var msg = new Label { AutoSize = true, Location = new Point(P(20), P(88)), ForeColor = Theme.Hex("#FF9F0A") };
            box.Message = msg;

            Button off = Btn(L.T("Вимкнути"), card, P(20)), cancel = Btn(L.T("Скасувати"), card, P(140)), save = Btn(L.T("Зберегти"), accent, P(260));
            off.Click += delegate { Result = ""; DialogResult = DialogResult.OK; };
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; };
            save.Click += delegate { Result = box.Value; DialogResult = DialogResult.OK; };
            AcceptButton = save; CancelButton = cancel;

            Controls.Add(title); Controls.Add(box); Controls.Add(msg); Controls.Add(off); Controls.Add(cancel); Controls.Add(save);
            Shown += delegate { Activate(); box.Focus(); };
        }

        Button Btn(string text, Color back, int x)
        {
            var b = new Button { Text = text, FlatStyle = FlatStyle.Flat, BackColor = back, ForeColor = Color.White, Cursor = Cursors.Hand,
                                 Bounds = new Rectangle(x, P(126), P(100), P(36)), UseVisualStyleBackColor = false };
            b.FlatAppearance.BorderSize = 0;
            return b;
        }
    }
}

namespace Kraplia
{
    /// Відкриває вікна-діалоги (вибір кольору, клавіші) завжди поверх усього.
    /// Інакше діалог міг сховатися за іншими вікнами, а острів тим часом не реагував на кліки й «дзенькав».
    static class FrontDialog
    {
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetForegroundWindow(System.IntPtr h);

        static System.Windows.Forms.Form MakeOwner()
        {
            var o = new System.Windows.Forms.Form
            {
                FormBorderStyle = System.Windows.Forms.FormBorderStyle.None, ShowInTaskbar = false, TopMost = true, Opacity = 0,
                StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen, Size = new System.Drawing.Size(1, 1)
            };
            o.Show();
            SetForegroundWindow(o.Handle);
            o.Activate();
            return o;
        }

        public static System.Windows.Forms.DialogResult Show(System.Windows.Forms.CommonDialog d)
        {
            using (var o = MakeOwner()) return d.ShowDialog(o);
        }

        public static System.Windows.Forms.DialogResult Show(System.Windows.Forms.Form f)
        {
            using (var o = MakeOwner()) { f.TopMost = true; return f.ShowDialog(o); }
        }
    }
}
