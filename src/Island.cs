using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Media;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace Kraplia
{
    class Zone
    {
        public RectangleF R;
        public string Id;
        public Action Click;
        public Action<float, float> Down, Drag;
        public float S = 1, X0, Y0;   // вкладка намальована зі своїм масштабом і зсувом
        public Action<int> Wheel;
    }

    class Clip { public string Text; public DateTime At; }

    /// Головне вікно — «крапля» вгорі екрана. Малюється вручну через шар із прозорістю (UpdateLayeredWindow),
    /// тому не потребує важких фреймворків і тримає мінімум пам'яті.
    partial class Island : Form
    {
        readonly Settings S = Settings.Load();
        Theme T;
        readonly MediaService media = new MediaService();
        readonly LyricsService lyrics = new LyricsService();
        readonly WeatherService weather = new WeatherService();
        readonly VolumeService vol = new VolumeService();
        readonly SysInfo sys = new SysInfo();
        readonly VolumeService mic = new VolumeService(1);
        readonly GpuMeter gpu = new GpuMeter();
        readonly FpsMonitor fpsMon = new FpsMonitor();

        public const float PAD = 14, EXP_W = 620, EXP_H = 368;
        const float PILL_H = 34;                                   // пілюля накреслена під 34 px
        float PS { get { return gameMode && S.GameSmall ? 0.68f : 1f; } }
        float PILL { get { return PILL_H * PS; } }
        float PILL_W { get { return S.BarWidth == 0 ? 200 : S.BarWidth == 2 ? 330 : 250; } }
        const float SIDE = 135;     // запас з боків вікна: бульбашка дзвінка, «тягнеться до курсора»
        const float SNOW_H = 120;   // висота вікна, коли падає сніг
        const float AI_MAX = 640;   // найбільша висота панелі з чатом ШІ
        // вкладка «ШІ»: чат Claude / Gemini прямо в острові
        WebChat chat;
        AiChatForm ai;
        /// Висота розгорнутої панелі: для чату — вища, але не більша за екран.
        float ExpH
        {
            get
            {
                if (searchMode) return 310;
                if (tab == 0) return Math.Max(150, HomeHeight());
                if (tab == 1 || tab == 2 || tab == 3 || tab == 7) return 316;
                if (tab >= 4 && tab <= 6) return 346;
                if (tab == SHELF_TAB) return 340;
                if (tab != 8) return EXP_H;
                float scr = Screen.PrimaryScreen.WorkingArea.Height / scale - TopGap - 24;
                return Math.Max(EXP_H, Math.Min(AI_MAX, scr));
            }
        }
        float originX = PAD + SIDE;
        float OX { get { return originX; } }

        // ігровий режим: FPS · ЦП · ГП
        bool gameMode; int gamePid; float gameFps = -1;
        // дзвінок: хтось пише з мікрофона
        string micApp; DateTime micSince; float bubbleT, bubbleV; bool micMuted;
        // бульбашка нового завантаження ліворуч від пілюлі
        string dlName, dlSize; Bitmap dlIcon; DateTime dlUntil = DateTime.MinValue; float dlT, dlV;
        bool DlActive { get { return dlName != null && DateTime.Now < dlUntil; } }
        // «живий» острів тягнеться до курсора
        float stretchX, stretchV, pullW, pullH;
        // пошук (Alt+Space)
        bool searchMode; string searchQ = ""; int searchSel; readonly List<SearchItem> results = new List<SearchItem>();
        // сніг
        readonly List<float[]> flakes = new List<float[]>(); bool snowing;
        // історія навантаження для віджета
        public readonly float[] cpuHist = new float[60], gpuHist = new float[60]; public int histPos;
        int lookPage;
        int wifiState = -1, btState = -1; bool darkCache;
        float TopGap { get { return NotchOn ? 0 : 10; } }
        float scale = 1;

        // геометрія (у логічних пікселях) і пружинна анімація
        float cw = 250, ch = 34, vw, vh;
        bool expanded, pinned;
        int tab;
        DateTime lastTick = DateTime.Now, hoverStart = DateTime.MinValue, leaveStart = DateTime.MinValue;

        // буфер малювання
        IntPtr memDC, hBmp, oldBmp, bits;
        Bitmap buf; Graphics bg; int bufW, bufH;
        int winX, winY;
        bool shownNow = true, hiddenFs, userHidden;

        // взаємодія
        readonly List<Zone> zones = new List<Zone>();
        string hoverId;
        Zone dragZone;

        // «живі активності» у пілюлі
        string actIcon, actText, actSub; float actBar = -1; Color actColor; Image actArt; DateTime actUntil;
        bool ActActive { get { return DateTime.Now < actUntil; } }

        // буфер обміну
        readonly List<Clip> clips = new List<Clip>();
        bool ignoreClip; int clipScroll;

        // нотатки
        string notes = "";
        bool notesDirty; DateTime notesChanged;
        string NotesPath { get { return Path.Combine(Settings.Dir, "notes.txt"); } }

        // таймер / секундомір
        bool tmRun, swMode, swRun, alarm;
        double tmTotal = 300, tmLeft = 300, swAcc;
        DateTime tmEnd, swStart, alarmStart; int alarmBeeps;

        // опитування
        DateTime lastFast, lastSlow, trimAt = DateTime.Now.AddSeconds(6), lastTopmost;
        float lastVol = -1; bool lastMute; string lastLang; int lastCaps = -1; PowerLineStatus lastPower = PowerLineStatus.Unknown;
        bool lowBatteryShown; DateTime volQuietUntil;
        long ownMem; double diskFree, diskTotal; DateTime lastDisk;

        // вікно введення тексту (нотатки, місто)
        InputOverlay overlay;
        bool editingCity, dialogOpen;
        string cityStatus;

        NotifyIcon tray;
        System.Windows.Forms.Timer timer;
        Graphics mg; Bitmap mgBmp;
        readonly System.Random rnd = new System.Random();

        readonly bool shotMode;

        public Island(int openTab = -1, string langOverride = null, bool shotMode = false)
        {
            this.shotMode = shotMode;
            L.Set(langOverride ?? (S.Lang.Length > 0 ? S.Lang : L.SystemCode()));
            if (openTab >= 0 && openTab < TabNames.Length) { tab = openTab; expanded = true; pinned = true; }
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Text = Ipc.WindowTitle;
            T = S.CurrentTheme;
            mgBmp = new Bitmap(1, 1);
            mg = Graphics.FromImage(mgBmp);
            InitDraw();

            try { if (File.Exists(NotesPath)) notes = File.ReadAllText(NotesPath); } catch { }

            overlay = new InputOverlay();
            if (!shotMode && S.Layout < 2) { S.Layout = 2; S.Theme = 0; T = S.CurrentTheme; S.Save(); }
            overlay.Box.TextChanged += delegate
            {
                if (searchMode) { searchQ = overlay.Box.Text; BuildResults(); }
                else if (tab == TAB_APPS) { appQ = overlay.Box.Text; appRow = 0; }
                else if (tab == 3 && !editingCity) { notes = overlay.Box.Text; notesDirty = true; notesChanged = DateTime.Now; }
            };
            overlay.Commit = s =>
            {
                if (searchMode) RunResult(searchSel);
                else if (tab == TAB_APPS) { var l = MenuApps(); if (l.Count > 0 && appQ.Trim().Length > 0) LaunchApp(l[0].Value); }
                else if (tab == TAB_TASKS) AddTodo(s);
                else CommitCity(s);
            };
            overlay.Cancel = delegate { if (searchMode) CloseSearch(); else if (tab == TAB_APPS || tab == TAB_TASKS) overlay.Box.Text = ""; else { editingCity = false; overlay.Hide(); } };
            overlay.Nav = d => { if (searchMode && results.Count > 0) searchSel = (searchSel + d + results.Count) % results.Count; };
            overlay.Deactivate += delegate { if (searchMode) BeginInvoke(new Action(CloseSearch)); };
            if (S.GameMode && FpsMonitor.IsAdmin && !shotMode) fpsMon.Start();
            if (S.CursorPack > 0) ApplyCursor();
            if (S.Widgets && !shotMode) ThreadPool.QueueUserWorkItem(delegate { Thread.Sleep(800); try { BeginInvoke(new Action(UpdateWidgets)); } catch { } });

            media.TrackChanged += m => { try { BeginInvoke(new Action(() => OnTrack(m))); } catch { } };
            if (!shotMode) media.Start();
            weather.Refresh(S);
            if (!shotMode) SetupTray();

            timer = new System.Windows.Forms.Timer();
            timer.Interval = 15;
            timer.Tick += delegate { Tick(); };
            timer.Start();
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= Native.WS_EX_LAYERED | Native.WS_EX_TOOLWINDOW | Native.WS_EX_TOPMOST | Native.WS_EX_NOACTIVATE;
                return cp;
            }
        }

        protected override bool ShowWithoutActivation { get { return true; } }
        protected override void OnPaint(PaintEventArgs e) { }
        protected override void OnPaintBackground(PaintEventArgs e) { }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            overlay.Owner = this;
            UpdateScale();
            Native.AddClipboardFormatListener(Handle);
            if (!shotMode)
            {
                InitDrop();
                InitDownloads();
                RegisterHotkeys();
                // якщо Windows закриє Краплю для оновлення (Restart Manager), вона сама запустить її знову
                try { Native.RegisterApplicationRestart("", 1 | 2 | 8); } catch { } // не після збою, зависання чи перезавантаження
            }
        }

        bool quitKeyOk = true;

        void RegisterHotkeys()
        {
            const uint NOREPEAT = 0x4000;
            UnregisterAllKeys();
            RegisterActionKeys();
            // клавіші, щоб закрити Краплю (обирають у майстрі або в налаштуваннях)
            uint mods; Keys key;
            quitKeyOk = true;
            if (Hotkeys.Parse(S.QuitHotkey, out mods, out key))
            {
                quitKeyOk = Native.RegisterHotKey(Handle, 5, mods | NOREPEAT, (uint)key);
                if (!quitKeyOk) Log.Write("quit hotkey " + S.QuitHotkey + " is taken by another app");
            }
        }

        void ChangeQuitHotkey()
        {
            if (expanded) Collapse();
            // поки вікно відкрите, наші гарячі клавіші не перехоплюють натискання
            UnregisterAllKeys();
            var taken = new List<string>();
            foreach (var o in HkActions()) taken.Add(KeyOf(o));
            Hotkeys.Taken = taken;
            try
            {
                using (var d = new HotkeyDialog(S.QuitHotkey))
                    if (FrontDialog.Show(d) == DialogResult.OK) { S.QuitHotkey = d.Result ?? ""; S.Save(); }
            }
            finally { Hotkeys.Taken = null; RegisterHotkeys(); BuildTrayMenu(); }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_MOUSEACTIVATE) { m.Result = (IntPtr)Native.MA_NOACTIVATE; return; }
            // Windows просить закритися (вихід із системи, вимкнення або оновлення програми) — записуємо, хто й чому
            if (m.Msg == 0x0011) Log.Write("Windows asks to close (WM_QUERYENDSESSION, flags 0x" + m.LParam.ToInt64().ToString("X") + ")");
            if (m.Msg == 0x0016 && m.WParam != IntPtr.Zero) Log.Write("session ending (WM_ENDSESSION, flags 0x" + m.LParam.ToInt64().ToString("X") + ")");
            if (m.Msg == Native.WM_CLIPBOARDUPDATE) { OnClipboard(); return; }
            if (m.Msg == 0x0233) { OnDropFiles(m.WParam); return; } // WM_DROPFILES: файли кинули на острів
            if (m.Msg == Native.WM_HOTKEY)
            {
                int id = m.WParam.ToInt32();
                if (id == 5) { Log.Write("quit by hotkey " + S.QuitHotkey); ExitApp(); }
                else RunHotkey(id);
                return;
            }
            if (m.Msg == 0x004A) // WM_COPYDATA: сповіщення від Claude Code та інших програм
            {
                try
                {
                    var cds = (Ipc.COPYDATASTRUCT)Marshal.PtrToStructure(m.LParam, typeof(Ipc.COPYDATASTRUCT));
                    if (cds.dwData == (IntPtr)0x4B52)
                    {
                        var parts = Marshal.PtrToStringUni(cds.lpData).Split('\x1F');
                        string title = parts[0], text = parts.Length > 1 ? parts[1] : "", sub = parts.Length > 2 ? parts[2] : "", kind = parts.Length > 3 ? parts[3] : "";
                        Notify(title, text, sub, kind);
                    }
                }
                catch { }
                m.Result = (IntPtr)1;
                return;
            }
            base.WndProc(ref m);
        }

        void UpdateScale()
        {
            IntPtr dc = Native.GetDC(IntPtr.Zero);
            float dpi = Native.GetDeviceCaps(dc, 88) / 96f;
            Native.ReleaseDC(IntPtr.Zero, dc);
            if (dpi <= 0) dpi = 1;
            scale = dpi * S.UserScale;
            FreeBuffer();
            glyphCache.Clear();
        }

        // ───────────────────────────── головний цикл ─────────────────────────────
        void Tick()
        {
            var now = DateTime.Now;
            float dt = (float)Math.Min(0.05, (now - lastTick).TotalSeconds);
            lastTick = now;

            if ((now - lastFast).TotalMilliseconds >= 200) { lastFast = now; PollFast(now); }
            if ((now - lastSlow).TotalMilliseconds >= 1000) { lastSlow = now; PollSlow(now); }

            bool hidden = userHidden || hiddenFs || SnipOpen;
            if (hidden != !shownNow)
            {
                shownNow = !hidden;
                Native.ShowWindow(Handle, shownNow ? 4 : 0);
                if (!shownNow) { Collapse(); }
            }
            if (!shownNow) { timer.Interval = 500; return; }

            HoverLogic(now);
            StretchLogic(dt);
            UpdateSnow(dt);
            UpdateFestive(dt);
            UpdatePulse(dt);

            float tw = expanded ? EXP_W : PillTargetWidth() + pullW + pulse * 16;
            float th = expanded ? ExpH : PILL + pullH + pulse * 4;
            // «рідка» пружина: ширина й висота мають різну жорсткість
            vw += (240 * (tw - cw) - 22 * vw) * dt; cw += vw * dt;
            vh += (200 * (th - ch) - 23 * vh) * dt; ch += vh * dt;
            bool anim = Math.Abs(tw - cw) > 0.3f || Math.Abs(vw) > 0.5f || Math.Abs(th - ch) > 0.3f || Math.Abs(vh) > 0.5f;
            if (!anim) { cw = tw; ch = th; vw = vh = 0; }
            // бульбашка дзвінка
            float bt = micApp != null && !expanded && !gameMode ? 1 : 0;
            bubbleV += (260 * (bt - bubbleT) - 24 * bubbleV) * dt; bubbleT += bubbleV * dt;
            if (Math.Abs(bt - bubbleT) < 0.003f && Math.Abs(bubbleV) < 0.01f) { bubbleT = bt; bubbleV = 0; }
            else anim = true;
            // бульбашка завантаження: у будь-якому режимі, поруч із музикою, часом чи показниками гри
            float dg = DlActive && !expanded && !userHidden ? 1 : 0;
            dlV += (230 * (dg - dlT) - 22 * dlV) * dt; dlT += dlV * dt;
            if (Math.Abs(dg - dlT) < 0.003f && Math.Abs(dlV) < 0.01f) { dlT = dg; dlV = 0; }
            else anim = true;
            if (Math.Abs(stretchV) > 0.3f || pullW > 0.2f) anim = true;

            UpdateOverlay();
            UpdateChat();
            UpdateTranslator();
            Render();

            var m = media.Info;
            bool live = alarm || ActActive || (m.HasSession && m.Playing) || (EyesShown && !expanded) || tmRun || swRun || micApp != null || dlT > 0;
            timer.Interval = anim || dragZone != null ? 15 : snowing || (Festive && beat > 0.02f) || PulseOn || GlowOn ? 40 : expanded ? 80 : live ? 70 : (S.Seconds || SlotUses(SL_CLOCKS) ? 250 : 500);
        }

        void PollFast(DateTime now)
        {
            // гучність
            float v = vol.Level; bool mute = vol.Muted;
            if (lastVol >= 0 && (Math.Abs(v - lastVol) > 0.004f || mute != lastMute) && now > volQuietUntil && !expanded)
                ShowVolume(v, mute);
            lastVol = v; lastMute = mute;

            // розкладка клавіатури
            try
            {
                var fg = Native.GetForegroundWindow();
                if (fg != overlay.Handle)
                {
                    int lid = Native.GetKeyboardLayout(Native.GetWindowThreadProcessId(fg, IntPtr.Zero)).ToInt32() & 0xFFFF;
                    if (lid != 0)
                    {
                        var c = new CultureInfo(lid);
                        string code = c.TwoLetterISOLanguageName.ToUpperInvariant();
                        if (lastLang != null && code != lastLang)
                        {
                            string nat = c.NativeName; int br = nat.IndexOf(" (", StringComparison.Ordinal); if (br > 0) nat = nat.Substring(0, br);
                            Activity("", code, WeatherService.Cap(nat), -1, T.Accent, 1300);
                        }
                        lastLang = code;
                    }
                }
            }
            catch { }

            int caps = Native.GetKeyState(0x14) & 1;
            if (lastCaps >= 0 && caps != lastCaps) Activity("", caps == 1 ? L.T("Caps Lock увімкнено") : L.T("Caps Lock вимкнено"), null, -1, T.Accent, 1200);
            lastCaps = caps;

            // таймер
            if (tmRun && (tmEnd - now).TotalSeconds <= 0)
            {
                tmRun = false; tmLeft = tmTotal; alarm = true; alarmStart = now; alarmBeeps = 0;
                if (!pinned) Collapse();
            }
            if (alarm)
            {
                if ((now - alarmStart).TotalSeconds >= alarmBeeps * 2 && alarmBeeps < 6) { alarmBeeps++; SystemSounds.Exclamation.Play(); }
                if ((now - alarmStart).TotalSeconds > 60) alarm = false;
            }

            if (notesDirty && (now - notesChanged).TotalSeconds > 1.2) SaveNotes();
        }

        void PollSlow(DateTime now)
        {
            if (!shotMode) Rescue.Check(Handle, Bounds.Contains(Cursor.Position));
            sys.UpdateCpuRam();
            if (!shotMode) CheckDownloads(now);
            CheckUpdatesTick(now);
            bool needGpu = gameMode || WOn(0) || SlotUses(SL_GPU) || (expanded && (tab == 5 || tab == TAB_STATS));
            if (needGpu) gpu.Update();
            cpuHist[histPos] = sys.Cpu; gpuHist[histPos] = Math.Max(0, gpu.Value); histPos = (histPos + 1) % cpuHist.Length;
            WidgetsTick(now);

            // дзвінок: програма, яка зараз пише з мікрофона
            string ma = MicWatch.ActiveApp();
            if (ma != null && micApp == null) micSince = now;
            micApp = ma;
            if (ma != null) micMuted = mic.Muted;
            media.Fast = expanded || media.Info.Playing;
            PanelTick(now);
            if (expanded && (tab == 5 || tab == TAB_STATS))
            {
                sys.UpdateNet();
                try { using (var p = Process.GetCurrentProcess()) ownMem = p.WorkingSet64; } catch { }
                if ((now - lastDisk).TotalSeconds > 10)
                {
                    lastDisk = now;
                    try
                    {
                        var d = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory));
                        diskFree = d.AvailableFreeSpace / 1073741824.0; diskTotal = d.TotalSize / 1073741824.0;
                    }
                    catch { }
                }
            }

            // живлення
            var ps = SystemInformation.PowerStatus;
            if (ps.BatteryChargeStatus != BatteryChargeStatus.NoSystemBattery)
            {
                int pct = (int)Math.Round(ps.BatteryLifePercent * 100);
                if (lastPower != PowerLineStatus.Unknown && ps.PowerLineStatus != lastPower)
                    Activity(ps.PowerLineStatus == PowerLineStatus.Online ? "" : "",
                        ps.PowerLineStatus == PowerLineStatus.Online ? L.T("Заряджання") : L.T("Від батареї"), pct + "%", ps.BatteryLifePercent,
                        ps.PowerLineStatus == PowerLineStatus.Online ? Theme.Hex("#30D158") : T.Accent, 2200);
                if (pct <= 15 && ps.PowerLineStatus != PowerLineStatus.Online && !lowBatteryShown)
                { lowBatteryShown = true; Activity("", L.T("Низький заряд"), pct + "%", ps.BatteryLifePercent, Theme.Hex("#FF453A"), 4000); }
                if (pct > 20) lowBatteryShown = false;
                lastPower = ps.PowerLineStatus;
            }

            // повноекранні програми: у грі — FPS · ЦП · ГП, у фільмі — ховаємося
            bool fs = IsFullscreenForeground();
            gameMode = S.GameMode && IsGameWindow();  // гра — навіть у вікні; інші програми — ніколи
            if (gameMode)
            {
                fpsMon.Sample();
                gameFps = fpsMon.Running ? fpsMon.FpsOf(gamePid) : -1;
                if (expanded) Collapse();
            }
            hiddenFs = fs && S.HideFullscreen && !gameMode && micApp == null && !DlActive;  // під час дзвінка не ховаємося

            // тримаємося поверх інших вікон
            if ((now - lastTopmost).TotalSeconds > 3 && shownNow)
            {
                lastTopmost = now;
                Native.SetWindowPos(Handle, Native.HWND_TOPMOST, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
            }

            if ((now - weather.LastFetch).TotalMinutes > 20) weather.Refresh(S);

            // звільняємо пам'ять, коли острів згорнуто
            if (now > trimAt && !expanded) { trimAt = now.AddMinutes(10); Native.TrimMemory(); }
        }

        bool IsFullscreenForeground()
        {
            var fg = Native.GetForegroundWindow();
            if (fg == IntPtr.Zero || fg == Handle || fg == overlay.Handle || (chat != null && fg == chat.Handle) || (ai != null && fg == ai.Handle) || (trPane != null && fg == trPane.Handle) || fg == Native.GetShellWindow() || fg == Native.GetDesktopWindow()) return false;
            string cls = Native.ClassOf(fg);
            if (cls == "WorkerW" || cls == "Progman" || cls == "Shell_TrayWnd") return false;
            Native.RECT r;
            if (!Native.GetWindowRect(fg, out r)) return false;
            var scr = Screen.PrimaryScreen.Bounds;
            return r.Left <= scr.Left && r.Top <= scr.Top && r.Right >= scr.Right && r.Bottom >= scr.Bottom;
        }

        void HoverLogic(DateTime now)
        {
            var cp = Cursor.Position;
            var shape = new RectangleF(winX + OX * scale - 2, winY + OY * scale - 2, cw * scale + 4, ch * scale + 4);
            if (NotchOn) shape.Y = winY;
            bool inside = shape.Contains(cp.X, cp.Y);
            if (!expanded)
            {
                if (inside && !S.ClickToOpen && !alarm && !gameMode)
                {
                    if (hoverStart == DateTime.MinValue) hoverStart = now;
                    else if ((now - hoverStart).TotalMilliseconds > 160)
                    {
                        Expand();
                        if (Control.MouseButtons == MouseButtons.Left) SetTab(SHELF_TAB);  // тягнуть файл на острів
                    }
                }
                else hoverStart = DateTime.MinValue;
            }
            else if (!pinned)
            {
                bool keep = inside || (overlay.Visible && overlay.ContainsFocus) || dragZone != null || dialogOpen || searchMode || (chat != null && chat.IsForeground) || (ai != null && ai.IsForeground) || (trPane != null && trPane.IsForeground);
                if (keep) leaveStart = DateTime.MinValue;
                else if (leaveStart == DateTime.MinValue) leaveStart = now;
                else if ((now - leaveStart).TotalMilliseconds > 450) Collapse();
            }
        }

        void Expand()
        {
            if (expanded || alarm) return;
            expanded = true; leaveStart = DateTime.MinValue; hoverStart = DateTime.MinValue;
            media.Fast = true;
            trimAt = DateTime.MaxValue;
            if (tab == 5 || tab == TAB_STATS) { sys.UpdateNet(); }
            PanelOpen(tab);
            if (DlActive) { SetTab(SHELF_TAB); dlUntil = DateTime.MinValue; }
        }

        void Collapse()
        {
            if (!expanded) return;
            expanded = false; pinned = false; hoverId = null; dragZone = null;
            editingCity = false; searchMode = false; lookPage = 0;
            if (overlay.Visible) overlay.Hide();
            if (chat != null) chat.HideChat();
            if (ai != null) ai.HideChat();
            if (trPane != null) trPane.HidePane();
            homeEdit = false;
            if (notesDirty) SaveNotes();
            trimAt = DateTime.Now.AddSeconds(3);
        }

        void SetTab(int t)
        {
            editingCity = false;
            if (overlay.Visible && t != tab) overlay.Hide();
            if (t == 4) { t = TAB_TASKS; taskView = 2; }   // таймер і «Система» переїхали
            else if (t == 5) t = TAB_STATS;
            tab = t; clipScroll = 0; lookPage = 0; appQ = ""; appRow = 0; screenScroll = 0;
            PanelOpen(t);
            if (t == 5) { sys.UpdateNet(); lastDisk = DateTime.MinValue; lastSlow = DateTime.MinValue; RefreshToggles(); }
        }

        void ToggleHidden() { userHidden = !userHidden; }

        // ───────────────────────────── активності ─────────────────────────────
        void Activity(string icon, string text, string sub, float bar, Color color, int ms)
        {
            actIcon = icon; actText = text; actSub = sub; actBar = bar; actColor = color; actArt = null; actKind = null;
            actUntil = DateTime.Now.AddMilliseconds(ms);
        }

        void ShowVolume(float v, bool mute)
        {
            string ic = mute ? "" : v < 0.01 ? "" : v < 0.34 ? "" : v < 0.67 ? "" : "";
            Activity(ic, L.T("Гучність"), mute ? L.T("вимк.") : ((int)Math.Round(v * 100)) + "%", mute ? 0 : v, T.Accent, 1400);
        }

        void OnTrack(MediaInfo m)
        {
            if (S.Lyrics) lyrics.Load(m);
            string app = m.App;
            ThreadPool.QueueUserWorkItem(delegate { AppIcons.For(app); });
            if (!expanded && m.Playing)
            {
                Activity("", m.Title, m.Artist.Length > 0 ? m.Artist : null, -1, T.Accent, 3500);
                actArt = m.Art;
            }
        }

        // ───────────────────────────── буфер обміну ─────────────────────────────
        void OnClipboard()
        {
            if (ignoreClip) { ignoreClip = false; return; }
            for (int attempt = 0; attempt < 3; attempt++)
            {
                try
                {
                    if (Clipboard.ContainsText())
                    {
                        string t = Clipboard.GetText();
                        if (string.IsNullOrWhiteSpace(t)) return;
                        if (t.Length > 4000) t = t.Substring(0, 4000);
                        clips.RemoveAll(c => c.Text == t);
                        clips.Insert(0, new Clip { Text = t, At = DateTime.Now });
                        if (clips.Count > 30) clips.RemoveAt(clips.Count - 1);
                        if (!expanded) Activity("", L.T("Скопійовано"), Short(t, 26), -1, T.Accent, 1300);
                    }
                    else if (Clipboard.ContainsImage() || Clipboard.ContainsData(DataFormats.Bitmap))
                    {
                        if (!expanded && DateTime.Now > quietClipUntil) Activity("", L.T("Скопійовано зображення"), null, -1, T.Accent, 1300);
                    }
                    else if (Clipboard.ContainsFileDropList())
                    {
                        int n = Clipboard.GetFileDropList().Count;
                        if (!expanded) Activity("", L.T("Скопійовано файлів: ") + n, null, -1, T.Accent, 1300);
                    }
                    return;
                }
                catch { Thread.Sleep(40); }
            }
        }

        void CopyBack(Clip c)
        {
            try { ignoreClip = true; Clipboard.SetText(c.Text); } catch { ignoreClip = false; }
            clips.Remove(c); clips.Insert(0, c);
            c.At = DateTime.Now;
        }

        static string Short(string s, int n)
        {
            s = s.Replace("\r", " ").Replace("\n", " ").Replace("\t", " ").Trim();
            while (s.Contains("  ")) s = s.Replace("  ", " ");
            return s.Length > n ? s.Substring(0, n - 1) + "…" : s;
        }

        void SaveNotes()
        {
            notesDirty = false;
            try { File.WriteAllText(NotesPath, notes); } catch { }
        }

        // ───────────────────────────── таймер ─────────────────────────────
        double TimerRemaining { get { return tmRun ? Math.Max(0, (tmEnd - DateTime.Now).TotalSeconds) : tmLeft; } }
        double SwElapsed { get { return swAcc + (swRun ? (DateTime.Now - swStart).TotalSeconds : 0); } }

        void TimerStartPause()
        {
            if (swMode)
            {
                if (swRun) { swAcc = SwElapsed; swRun = false; }
                else { swStart = DateTime.Now; swRun = true; }
                return;
            }
            if (tmRun) { tmLeft = TimerRemaining; tmRun = false; }
            else { if (tmLeft <= 0) tmLeft = tmTotal; tmEnd = DateTime.Now.AddSeconds(tmLeft); tmRun = true; }
        }

        void TimerReset()
        {
            if (swMode) { swRun = false; swAcc = 0; return; }
            tmRun = false; tmLeft = tmTotal;
        }

        void TimerPreset(int minutes)
        {
            tmTotal = minutes * 60; tmLeft = tmTotal;
            tmEnd = DateTime.Now.AddSeconds(tmLeft); tmRun = true;
        }

        void TimerAdd(int sec)
        {
            if (tmRun) { tmEnd = tmEnd.AddSeconds(sec); tmTotal += sec; }
            else { tmLeft += sec; tmTotal = Math.Max(tmTotal, tmLeft); }
        }

        static string Clock(double sec, bool hundredths = false)
        {
            if (sec < 0) sec = 0;
            int s = (int)Math.Floor(sec);
            string r = s >= 3600 ? (s / 3600) + ":" + ((s / 60) % 60).ToString("00") + ":" + (s % 60).ToString("00")
                                 : (s / 60).ToString("00") + ":" + (s % 60).ToString("00");
            if (hundredths && s < 3600) r += "," + ((int)((sec - s) * 100)).ToString("00");
            return r;
        }

        // ───────────────────────────── введення тексту ─────────────────────────────
        void UpdateOverlay()
        {
            float p = (ch - PILL) / (ExpH - PILL);
            bool want = expanded && p > 0.97f && Math.Abs(cw - EXP_W) < 1 && (searchMode || (tab == 3 && !searchMode) || (tab == 6 && editingCity && lookPage == 0) || tab == TAB_APPS || (tab == TAB_TASKS && TaskInput));
            if (want)
            {
                bool field = !searchMode && (tab == TAB_APPS || tab == TAB_TASKS);
                float fk = field ? DK : tab == 6 && !searchMode ? OLD : 1;
                RectangleF r = searchMode ? new RectangleF(48, 14, 500, 26) : tab == 3 ? new RectangleF(26, 92, 568, 200) : new RectangleF(41 * OLD + OLD_X, 271 * OLD + OLD_Y, 120 * OLD, 24 * OLD);
                if (field) r = tab == TAB_APPS ? new RectangleF(48 * DK, 59 * DK, 560 * DK, 28 * DK) : new RectangleF(250 * DK, 60 * DK, 424 * DK, 28 * DK);
                int x = (int)(winX + (OX + r.X) * scale), y = (int)(winY + (OY + r.Y) * scale);
                int w = (int)(r.Width * scale), h = (int)(r.Height * scale);
                if (!overlay.Visible)
                {
                    var back = Theme.Mix(T.Bg1, T.Light ? Color.Black : Color.White, T.Light ? 0.05f : 0.09f);
                    if (searchMode) back = Theme.Mix(T.Bg1, T.Bg2, 0.5f);
                    overlay.Setup(!searchMode && tab == 3, scale * fk, back, T.Fg);
                    overlay.Box.Text = searchMode ? searchQ : tab == 3 ? notes : tab == TAB_APPS ? appQ : tab == TAB_TASKS ? "" : S.City;
                    overlay.Bounds = new Rectangle(x, y, w, h);
                    overlay.Show();
                    if (tab != 3) SendCue(overlay.Box.Handle, 0x1501, (IntPtr)1, !field ? "" : tab == TAB_APPS ? L.T("Знайти програму") :
                        taskView == 0 ? L.T("Нове завдання: купити хліб 18:30") : taskView == 4 ? L.T("Відпустка 01.07") : L.T("Подзвонити завтра 9:00"));
                    if (searchMode) { Native.SetForegroundWindow(overlay.Handle); overlay.Activate(); overlay.Box.Focus(); overlay.Box.SelectionStart = overlay.Box.TextLength; }
                    else if (tab == 6) { overlay.Activate(); overlay.Box.Focus(); overlay.Box.SelectAll(); }
                    else { overlay.Box.SelectionStart = overlay.Box.TextLength; }
                }
                else if (overlay.Left != x || overlay.Top != y) overlay.Location = new Point(x, y);
            }
            else if (overlay.Visible) overlay.Hide();
        }

        /// Вікно чату лежить точно над областю чату на вкладці «ШІ», коли панель повністю розгорнута.
        void UpdateChat()
        {
            bool open = !shotMode && shownNow && expanded && tab == 8 && !searchMode
                        && Math.Abs(cw - EXP_W) < 1 && Math.Abs(ch - ExpH) < 1;
            Rectangle sr = Rectangle.Empty;
            if (open)
            {
                RectangleF r = ChatRect;
                sr = new Rectangle((int)Math.Round(winX + (OX + r.X) * scale), (int)Math.Round(winY + (OY + r.Y) * scale),
                                   (int)Math.Round(r.Width * scale), (int)Math.Round(r.Height * scale));
            }
            if (open && S.AiView > 0 && WebChat.Available)
            {
                if (chat == null) { chat = new WebChat(); chat.Owner = this; }
                chat.ShowAt(sr, S.AiView == 2 ? 1 : 0, (int)(16 * scale), Theme.Mix(T.Bg1, T.Bg2, 0.5f));
            }
            else if (chat != null && chat.Visible) chat.HideChat();
            if (open && S.AiView == 0)
            {
                if (ai == null) { ai = new AiChatForm(); ai.Owner = this; }
                ai.ShowAt(sr, (int)(16 * scale), scale, T);
                if (pendingAiKey >= 0) { ai.OpenKey(pendingAiKey); pendingAiKey = -1; ai.FocusInput(); }
                else if (pendingAiFocus) { pendingAiFocus = false; ai.FocusInput(); }
            }
            else if (ai != null && ai.Visible) ai.HideChat();
        }

        RectangleF ChatRect { get { return new RectangleF(14, 94, EXP_W - 28, ExpH - 108); } }

        /// Відкриває острів одразу на чаті: 0 — за ключем, 1 — Claude, 2 — Gemini.
        void OpenChat(int k)
        {
            userHidden = false;
            S.AiView = k; S.Save();
            if (searchMode) CloseSearch();
            SetTab(8);
            if (!expanded) Expand();
            pinned = true;
        }

        void CommitCity(string name)
        {
            editingCity = false;
            overlay.Hide();
            name = (name ?? "").Trim();
            if (name.Length == 0) return;
            cityStatus = L.T("Шукаю…");
            ThreadPool.QueueUserWorkItem(delegate
            {
                bool ok = false;
                try { ok = WeatherService.Geocode(name, S); } catch { }
                try
                {
                    BeginInvoke(new Action(() =>
                    {
                        cityStatus = ok ? null : L.T("Місто не знайдено");
                        if (ok) { S.Save(); weather.Data = null; weather.Refresh(S); }
                    }));
                }
                catch { }
            });
        }

        // ───────────────────────────── миша ─────────────────────────────
        PointF ToLogical(Point p) { return new PointF(p.X / scale - OX, p.Y / scale - OY); }

        Zone HitZone(PointF l)
        {
            for (int i = zones.Count - 1; i >= 0; i--) if (zones[i].R.Contains(l)) return zones[i];
            return null;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            var l = ToLogical(e.Location);
            if (dragZone != null) { dragZone.Drag((l.X - dragZone.X0) / dragZone.S, (l.Y - dragZone.Y0) / dragZone.S); return; }
            var z = HitZone(l);
            string id = z == null ? null : z.Id;
            if (id != hoverId) { hoverId = id; Cursor = z != null ? Cursors.Hand : Cursors.Default; }
        }

        protected override void OnMouseLeave(EventArgs e) { hoverId = null; }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            var l = ToLogical(e.Location);
            if (alarm) { alarm = false; return; }
            if (!expanded)
            {
                if (l.X < -2 && dlT > 0.5f) { OpenDownloadBubble(); return; } // клік по бульбашці завантаження
                if (l.X > cw + 2 && bubbleT > 0.5f) { micMuted = FlipMic(); return; } // клік по бульбашці дзвінка
                if (e.Button == MouseButtons.Right) { ShowTrayMenu(); return; }
                if (e.Button == MouseButtons.Middle) { media.Toggle(); return; }
                Expand();
                if (S.ClickToOpen) pinned = false;
                return;
            }
            var z = HitZone(l);
            if (z == null) return;
            if (e.Button == MouseButtons.Right && z.Id != null && z.Id.StartsWith("clip"))
            {
                // правий клік — видалити запис
                int idx;
                if (int.TryParse(z.Id.Substring(4), out idx) && idx < clips.Count) clips.RemoveAt(idx);
                return;
            }
            if (e.Button == MouseButtons.Right && z.Id != null && z.Id.StartsWith("shelf") && z.Id != "shelfclear")
            {
                int si;
                if (int.TryParse(z.Id.Substring(5), out si)) ShelfMenu(si);
                return;
            }
            if (e.Button == MouseButtons.Right && z.Id != null && z.Id.StartsWith("app") && z.Id != "appadd")
            {
                int ai;
                if (int.TryParse(z.Id.Substring(3), out ai)) AppMenu(ai);
                return;
            }
            if (e.Button != MouseButtons.Left) return;
            float zx = (l.X - z.X0) / z.S, zy = (l.Y - z.Y0) / z.S;
            if (z.Down != null) z.Down(zx, zy);
            if (z.Drag != null) { dragZone = z; z.Drag(zx, zy); }
            if (z.Click != null) z.Click();
        }

        protected override void OnMouseUp(MouseEventArgs e) { dragZone = null; ShelfMouseUp(); }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            int d = Math.Sign(e.Delta);
            if (expanded)
            {
                var z = HitZone(ToLogical(e.Location));
                if (z != null && z.Wheel != null) { z.Wheel(d); return; }
                if (PanelWheel(d)) return;
                if (tab == 2) { clipScroll = Math.Max(0, Math.Min(Math.Max(0, clips.Count - 5), clipScroll - d)); return; }
            }
            ChangeVolume(d * 0.02f);
        }

        void ChangeVolume(float delta)
        {
            float v = Math.Max(0, Math.Min(1, vol.Level + delta));
            vol.Level = v;
            if (vol.Muted && delta > 0) vol.Muted = false;
            lastVol = v;
            if (!expanded) ShowVolume(v, vol.Muted);
        }

        // ───────────────────────────── теми, трей ─────────────────────────────
        void ApplyTheme()
        {
            T = S.CurrentTheme;
            S.Save();
            if (overlay.Visible) overlay.Hide();
            BuildTrayMenu();
        }

        void SetLanguage(int i)
        {
            S.Lang = L.Codes[i];
            L.Set(S.Lang);
            S.Save();
            if (tray != null) tray.Text = L.T("Крапля — острів для Windows");
            BuildTrayMenu();
            if (overlay.Visible) { editingCity = false; overlay.Hide(); }
            weather.Refresh(S); // назви днів тижня
        }

        void CycleTheme()
        {
            S.Theme = (S.Theme + 1) % Theme.Presets.Length;
            ApplyTheme();
            Activity("", L.T("Тема: ") + L.T(T.Name), null, -1, T.Accent, 1300);
        }

        void PickColor(bool background)
        {
            dialogOpen = true;
            try
            {
                using (var cd = new ColorDialog())
                {
                    cd.FullOpen = true;
                    cd.Color = Color.FromArgb(background ? S.CustomBg : S.CustomAccent);
                    if (FrontDialog.Show(cd) == DialogResult.OK)
                    {
                        if (S.Theme >= 0)
                        {
                            // стартуємо «свою» тему від поточної
                            S.CustomBg = T.Bg1.ToArgb(); S.CustomAccent = T.Accent.ToArgb();
                        }
                        if (background) S.CustomBg = cd.Color.ToArgb(); else S.CustomAccent = cd.Color.ToArgb();
                        S.Theme = -1;
                        ApplyTheme();
                    }
                }
            }
            finally { dialogOpen = false; leaveStart = DateTime.MinValue; }
        }

        void SetupTray()
        {
            tray = new NotifyIcon();
            tray.Text = L.T("Крапля — острів для Windows");
            tray.Icon = MakeTrayIcon();
            tray.Visible = true;
            tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) { userHidden = false; Expand(); pinned = true; } };
            BuildTrayMenu();
        }

        void BuildTrayMenu()
        {
            if (tray == null) return;
            var old = tray.ContextMenu;
            var menu = new ContextMenu();
            menu.MenuItems.Add(L.T("Відкрити острів"), delegate { userHidden = false; Expand(); pinned = true; });
            menu.MenuItems.Add(userHidden ? L.T("Показати острів") : L.T("Сховати острів  (Ctrl+Alt+I)"), delegate { ToggleHidden(); BuildTrayMenu(); });
            var themes = new MenuItem(L.T("Тема  (Ctrl+Alt+T)"));
            for (int i = 0; i < Theme.Presets.Length; i++)
            {
                int k = i;
                var mi = new MenuItem(L.T(Theme.Presets[i].Name), delegate { S.Theme = k; ApplyTheme(); });
                mi.RadioCheck = true; mi.Checked = S.Theme == i;
                themes.MenuItems.Add(mi);
            }
            menu.MenuItems.Add(themes);
            var langs = new MenuItem(L.T("Мова інтерфейсу") + "  /  Language");
            for (int i = 0; i < L.Codes.Length; i++)
            {
                int k = i;
                var mi = new MenuItem(L.Names[i], delegate { SetLanguage(k); });
                mi.RadioCheck = true; mi.Checked = L.Cur == i;
                langs.MenuItems.Add(mi);
            }
            menu.MenuItems.Add(langs);
            menu.MenuItems.Add(L.T("Налаштування…"), delegate { OpenSettingsWindow(0); });
            menu.MenuItems.Add(L.T("Перевірити оновлення"), delegate { CheckUpdates(true); });
            menu.MenuItems.Add(L.T("Пошук") + "  (Alt+Space)", delegate { userHidden = false; OpenSearch(); });
            menu.MenuItems.Add(L.T("Перекладач"), delegate { OpenTranslator(); });
            var wi = new MenuItem(L.T("Віджети на робочому столі"), delegate { S.Widgets = !S.Widgets; S.Save(); UpdateWidgets(); BuildTrayMenu(); });
            wi.Checked = S.Widgets;
            menu.MenuItems.Add(wi);
            menu.MenuItems.Add(L.T("Чат із ШІ"), delegate { OpenChat(0); });
            menu.MenuItems.Add("Claude", delegate { OpenChat(1); });
            menu.MenuItems.Add("Gemini", delegate { OpenChat(2); });
            menu.MenuItems.Add(L.T("Підключити Claude Code"), delegate { ConnectClaude(); });
            if (!FpsMonitor.IsAdmin) menu.MenuItems.Add(L.T("Увімкнути FPS (перезапуск від адміністратора)"), delegate { RestartAsAdmin(); });
            var auto = new MenuItem(L.T("Запускати разом з Windows"), delegate { Settings.Autostart = !Settings.Autostart; autoCache = Settings.Autostart; BuildTrayMenu(); });
            auto.Checked = Settings.Autostart;
            menu.MenuItems.Add(auto);
            menu.MenuItems.Add(L.T("Папка з налаштуваннями"), delegate { try { Process.Start(Settings.Dir); } catch { } });
            menu.MenuItems.Add("-");
            menu.MenuItems.Add(L.T("Клавіші, щоб закрити Краплю") + "…", delegate { ChangeQuitHotkey(); });
            menu.MenuItems.Add(L.T("Вийти") + (S.QuitHotkey.Length > 0 ? "  (" + Hotkeys.Display(S.QuitHotkey) + ")" : ""), delegate { Log.Write("quit from the tray menu"); ExitApp(); });
            tray.ContextMenu = menu;
            if (old != null) old.Dispose();
        }

        void ShowTrayMenu()
        {
            BuildTrayMenu();
            var mi = typeof(NotifyIcon).GetMethod("ShowContextMenu", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (mi != null) mi.Invoke(tray, null);
        }

        Icon MakeTrayIcon()
        {
            using (var b = new Bitmap(32, 32, PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(b))
                {
                    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    using (var p = RR(new RectangleF(1, 9, 30, 14), 7))
                    using (var br = new SolidBrush(Color.FromArgb(18, 18, 22))) g.FillPath(br, p);
                    using (var p = RR(new RectangleF(1, 9, 30, 14), 7))
                    using (var pn = new Pen(Color.FromArgb(200, 255, 255, 255), 1.4f)) g.DrawPath(pn, p);
                    using (var br = new SolidBrush(Theme.Hex("#0A84FF"))) g.FillEllipse(br, 5, 13, 6, 6);
                    using (var br = new SolidBrush(Color.White)) g.FillRectangle(br, 14, 15, 12, 2);
                }
                return Icon.FromHandle(b.GetHicon());
            }
        }

        void ExitApp()
        {
            SaveNotes();
            screen.Save();
            S.Save();
            try { Native.RemoveClipboardFormatListener(Handle); UnregisterAllKeys(); } catch { }
            try { fpsMon.Stop(); } catch { }
            foreach (var w in dws) w.Close();
            CursorPacks.Restore();
            tray.Visible = false;
            tray.Dispose();
            Application.Exit();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            Log.Write("closing: " + e.CloseReason);
            SaveNotes();
            try { fpsMon.Stop(); } catch { }
            if (tray != null) tray.Visible = false;
            base.OnFormClosing(e);
        }

        // ───────────────────────────── буфер малювання ─────────────────────────────
        void EnsureBuffer()
        {
            int w = (int)Math.Ceiling((EXP_W + (PAD + SIDE) * 2 + 24 + 640) * scale) + 4;
            int h = (int)Math.Ceiling((Math.Max(AI_MAX + 8, SNOW_H) + PAD) * scale) + 4;
            if (buf != null && bufW == w && bufH == h) return;
            FreeBuffer();
            var bi = new Native.BITMAPINFOHEADER();
            bi.biSize = Marshal.SizeOf(typeof(Native.BITMAPINFOHEADER));
            bi.biWidth = w; bi.biHeight = -h; bi.biPlanes = 1; bi.biBitCount = 32;
            IntPtr sdc = Native.GetDC(IntPtr.Zero);
            memDC = Native.CreateCompatibleDC(sdc);
            hBmp = Native.CreateDIBSection(sdc, ref bi, 0, out bits, IntPtr.Zero, 0);
            Native.ReleaseDC(IntPtr.Zero, sdc);
            oldBmp = Native.SelectObject(memDC, hBmp);
            buf = new Bitmap(w, h, w * 4, PixelFormat.Format32bppPArgb, bits);
            bg = Graphics.FromImage(buf);
            bufW = w; bufH = h;
        }

        void FreeBuffer()
        {
            if (bg != null) { bg.Dispose(); bg = null; }
            if (buf != null) { buf.Dispose(); buf = null; }
            if (memDC != IntPtr.Zero) { Native.SelectObject(memDC, oldBmp); Native.DeleteDC(memDC); memDC = IntPtr.Zero; }
            if (hBmp != IntPtr.Zero) { Native.DeleteObject(hBmp); hBmp = IntPtr.Zero; }
        }

        void Render()
        {
            EnsureBuffer();
            int w = Math.Min(bufW, (int)Math.Ceiling((cw + (PAD + SIDE) * 2 + Math.Abs(stretchX) * 2 + DlExtra() * 2) * scale));
            int h = Math.Min(bufH, (int)Math.Ceiling((Math.Max(ch + TopGap + PAD, snowing ? SNOW_H : 0)) * scale));
            if (w % 2 == 1) w++;
            var g = bg;
            g.ResetTransform();
            g.ResetClip();
            g.SetClip(new Rectangle(0, 0, w, h));
            g.Clear(Color.Transparent);
            g.ResetClip();
            if (snowing) DrawSnow(g, w, h);
            float ox = (w / scale - cw) / 2 + stretchX;   // острів по центру вікна (+ зсув до курсора)
            originX = ox;
            oy = AtBottom ? h / scale - ch - TopGap : TopGap;
            g.TranslateTransform(ox * scale, oy * scale);
            g.ScaleTransform(scale, scale);
            zones.Clear();
            DrawIsland(g);
            if (bubbleT > 0.02f) InPill(g, DrawCallBubble);
            if (dlT > 0.02f) InPill(g, DrawDlBubble);
            g.Flush(System.Drawing.Drawing2D.FlushIntention.Sync);

            Place(w, h);
            var dst = new Native.POINT(winX, winY);
            var sz = new Native.SIZE(w, h);
            var src = new Native.POINT(0, 0);
            var bl = new Native.BLENDFUNCTION { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = 255, AlphaFormat = 1 };
            IntPtr sdc = Native.GetDC(IntPtr.Zero);
            Native.UpdateLayeredWindow(Handle, sdc, ref dst, ref sz, memDC, ref src, 0, ref bl, Native.ULW_ALPHA);
            Native.ReleaseDC(IntPtr.Zero, sdc);
        }

        /// Режим «--shots папка»: малює всі вкладки й теми у PNG без показу вікна (для README і перевірки).
        public void Shots(string dir)
        {
            Directory.CreateDirectory(dir);
            scale = 1;
            var until = DateTime.Now.AddSeconds(3);
            while (DateTime.Now < until) { Thread.Sleep(100); sys.UpdateCpuRam(); }
            // демо-трек і власний демо-текст, щоб на знімках не було чужого контенту
            bool uk = L.Cur == 0;
            media.Info = new MediaInfo { HasSession = true, Playing = true, Title = uk ? "Крапля світла" : "A Drop of Light", Artist = uk ? "Демо" : "Demo",
                                         PosSec = 78, DurSec = 214, PosStampUtc = DateTime.UtcNow };
            lyrics.SetDemo(new double[] { 58, 63, 68, 73, 77, 82, 87, 92, 97, 102 }, uk
                ? new[] { "Ранок стукає у шибку", "Чайник тихо гомонить", "Ми ловили теплий вітер", "Що над містом пролетить",
                          "Крапля світла на долоні", "Як маленька таємниця", "Хай цей день іде повільно", "Хай нам більше не болить", "Крапля світла", "♪" }
                : new[] { "Morning knocking on the window", "Kettle humming soft and low", "We were chasing summer breezes", "Over rooftops, nice and slow",
                          "A drop of light in my hand", "Like a secret only we know", "Let the day go slow and easy", "Let the worries come and go", "A drop of light", "♪" });
            Thread.Sleep(2500);
            lastVol = vol.Level; lastMute = vol.Muted;
            lastLang = "UK";
            ownMem = 6 * 1048576; diskFree = 120; diskTotal = 476;
            if (clips.Count == 0)
            {
                clips.Add(new Clip { Text = "https://github.com/", At = DateTime.Now.AddMinutes(-2) });
                clips.Add(new Clip { Text = L.Cur == 0 ? "Зустріч о 15:00 у кав'ярні на Подолі" : "Meeting at 3 pm at the coffee shop", At = DateTime.Now.AddMinutes(-14) });
                clips.Add(new Clip { Text = "npm run build && npm run deploy", At = DateTime.Now.AddHours(-1) });
            }
            if (notes.Length == 0) notes = L.Cur == 0 ? "Купити: молоко, хліб, каву\nПодзвонити мамі ☎\nДоробити презентацію до п'ятниці"
                                                      : "Buy: milk, bread, coffee\nCall mom ☎\nFinish the slides by Friday";
            if (L.Cur != 0 && S.City == "Київ") S.City = "Kyiv";  // лише для знімків, не зберігається
            int saveTheme = S.Theme; S.Theme = 3; T = S.CurrentTheme;
            int saveSnow = S.Snow; S.Snow = 2;  // на звичайних знімках — без новорічного режиму  // знімки завжди в темі «Океан», як у README
            shelfLoaded = true; AiApi.NoFile = true;
            PanelDemo();
            string trPage = Path.Combine(dir, "_translator.png");
            if (File.Exists(trPage)) shotTr = Image.FromFile(trPage);
            for (int t = 0; t <= TAB_TR; t++) Shot(Path.Combine(dir, "tab" + t + ".png"), true, t);
            Shot(Path.Combine(dir, "pill.png"), false, 0);
            ShotsExtra(dir);
            for (int i = 0; i < Theme.Presets.Length; i++)
            {
                S.Theme = i; T = S.CurrentTheme;
                Shot(Path.Combine(dir, "theme" + i + ".png"), true, 0);
            }
            S.Theme = saveTheme; T = S.CurrentTheme;
            S.Snow = saveSnow;
        }

        void Shot(string path, bool exp, int t)
        {
            expanded = exp; tab = t;
            cw = exp ? EXP_W : PillTargetWidth(); ch = exp ? ExpH : PILL;
            int w = (int)Math.Ceiling((cw + PAD * 2) * scale), h = (int)Math.Ceiling((ch + TopGap + PAD) * scale);
            using (var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb))
            using (var g = Graphics.FromImage(bmp))
            {
                using (var lg = new System.Drawing.Drawing2D.LinearGradientBrush(new Rectangle(0, 0, w, h), Color.FromArgb(255, 58, 96, 150), Color.FromArgb(255, 150, 110, 160), 20f))
                    g.FillRectangle(lg, 0, 0, w, h);
                g.TranslateTransform(PAD * scale, TopGap * scale);
                g.ScaleTransform(scale, scale);
                zones.Clear();
                DrawIsland(g);
                bmp.Save(path, ImageFormat.Png);
            }
        }

        float Measure(string s, Font f)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            return mg.MeasureString(s, f, PointF.Empty, sfL).Width;
        }
    }

    /// Маленьке вікно для введення тексту (нотатки, місто) поверх острова.
    class InputOverlay : Form
    {
        public readonly TextBox Box = new TextBox();
        public Action<string> Commit;
        public Action Cancel;
        public Action<int> Nav;
        bool single;

        public InputOverlay()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            Box.BorderStyle = BorderStyle.None;
            Box.Dock = DockStyle.Fill;
            Controls.Add(Box);
            Box.KeyDown += (s, e) =>
            {
                if (e.Control && e.KeyCode == Keys.A) { Box.SelectAll(); e.SuppressKeyPress = true; }
                if (single && e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; if (Commit != null) Commit(Box.Text); }
                if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; if (single && Cancel != null) Cancel(); }
                if (single && Nav != null && (e.KeyCode == Keys.Up || e.KeyCode == Keys.Down)) { e.SuppressKeyPress = true; e.Handled = true; Nav(e.KeyCode == Keys.Up ? -1 : 1); }
            };
        }

        public void Setup(bool multiline, float scale, Color back, Color fore)
        {
            single = !multiline;
            Box.Multiline = multiline;
            Box.AcceptsReturn = multiline;
            Box.WordWrap = true;
            Box.ScrollBars = ScrollBars.None;
            var old = Box.Font;
            Box.Font = new Font("Segoe UI", (multiline ? 14f : 13f) * scale, GraphicsUnit.Pixel);
            if (old != null && old != Control.DefaultFont) old.Dispose();
            BackColor = Box.BackColor = back;
            Box.ForeColor = fore;
            Padding = multiline ? new Padding(0) : new Padding((int)(6 * scale), (int)(5 * scale), (int)(6 * scale), 0);
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get { var cp = base.CreateParams; cp.ExStyle |= Native.WS_EX_TOOLWINDOW; return cp; }
        }
    }
}
