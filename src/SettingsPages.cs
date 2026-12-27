using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace Kraplia
{
    // ───────────────────────────── Вікно налаштувань: розділи й рядки ─────────────────────────────
    partial class Island
    {
        SettingsForm settingsWin;
        int pendingAiKey = -1;

        void OpenSettingsWindow(int section)
        {
            if (settingsWin != null && !settingsWin.IsDisposed)
            {
                settingsWin.ShowSection(section);
                if (settingsWin.WindowState == FormWindowState.Minimized) settingsWin.WindowState = FormWindowState.Normal;
                settingsWin.Activate();
                return;
            }
            if (expanded) Collapse();
            settingsWin = new SettingsForm(BuildSettings, PillPreview, () => T.Accent, () => { Log.Write("quit from settings"); ExitApp(); }, section);
            settingsWin.FormClosed += delegate { settingsWin = null; };
            settingsWin.Show();
            settingsWin.Activate();
        }

        /// Згорнутий острів, намальований удвічі більшим, — для живого вигляду у вікні налаштувань.
        Bitmap PillPreview()
        {
            bool e0 = expanded, i0 = interactive, s0 = searchMode;
            int t0 = tab;
            float cw0 = cw, ch0 = ch, a0 = alpha;
            try
            {
                expanded = false; interactive = false; searchMode = false;
                mediaOff = settingsWin != null && settingsWin.Section >= 2 && settingsWin.Section <= 4;
                cw = PillTargetWidth(); ch = PILL;
                const float k = 2;
                int w = (int)Math.Ceiling((cw + PAD * 2) * k), h = (int)Math.Ceiling((ch + TopGap + PAD + 8) * k);
                var bmp = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
                using (var g = Graphics.FromImage(bmp))
                {
                    g.TranslateTransform(PAD * k, (TopGap + 4) * k);
                    g.ScaleTransform(k, k);
                    DrawIsland(g);
                }
                return bmp;
            }
            finally
            {
                mediaOff = false; expanded = e0; interactive = i0; searchMode = s0; tab = t0; cw = cw0; ch = ch0; alpha = a0;
            }
        }

        static string[] Opt(params string[] s) { var r = new string[s.Length]; for (int i = 0; i < s.Length; i++) r[i] = L.T(s[i]); return r; }

        List<SSection> BuildSettings()
        {
            var list = new List<SSection>();

            var gen = new SSection(L.T("Загальне"), "");
            gen.Choice(L.T("Мова"), L.T("Мова всього інтерфейсу Краплі"), () => L.Names, () => Array.IndexOf(L.Codes, L.Code), i => SetLanguage(i));
            gen.Toggle(L.T("Запускати разом з Windows"), null, () => autoCache, v => { Settings.Autostart = v; autoCache = Settings.Autostart; BuildTrayMenu(); });
            gen.Toggle(L.T("Ховати в повноекранних програмах"), L.T("Фільми, презентації й програми на весь екран. В іграх острів показує FPS, якщо ввімкнено ігровий режим."),
                       () => S.HideFullscreen, v => { S.HideFullscreen = v; S.Save(); });
            gen.Toggle(L.T("Відкривати кліком, а не наведенням"), L.T("Острів не розгортатиметься, коли курсор просто проходить повз"),
                       () => S.ClickToOpen, v => { S.ClickToOpen = v; S.Save(); });
            gen.Toggle(L.T("Тягнеться до курсора"), L.T("Острів трохи витягується, як крапля, коли курсор поруч"),
                       () => S.StretchToCursor, v => { S.StretchToCursor = v; S.Save(); });
            gen.Toggle(L.T("Рухається в такт музиці"), L.T("Коли грає музика, острів трохи «дихає» на кожен удар"),
                       () => S.MusicPulse, v => { S.MusicPulse = v; S.Save(); });
            gen.Toggle(L.T("Персонаж «Очі»"), L.T("Очі в пілюлі стежать за курсором і кліпають"), () => S.Eyes, v => { S.Eyes = v; S.Save(); });
            gen.Toggle(L.T("Секунди в годиннику"), null, () => S.Seconds, v => { S.Seconds = v; S.Save(); });
            gen.Toggle(L.T("Погода в пілюлі"), null, () => S.WeatherInPill, v => { S.WeatherInPill = v; S.Save(); });
            list.Add(gen);

            var look = new SSection(L.T("Вигляд"), "");
            look.Choice(L.T("Тема"), L.T("Ctrl + Alt + T перемикає теми по колу"), () =>
            {
                var n = new string[Theme.Presets.Length + 1];
                for (int i = 0; i < Theme.Presets.Length; i++) n[i] = L.T(Theme.Presets[i].Name);
                n[n.Length - 1] = L.T("Своя");
                return n;
            }, () => S.Theme < 0 ? Theme.Presets.Length : S.Theme, i => { S.Theme = i >= Theme.Presets.Length ? -1 : i; ApplyTheme(); });
            look.Choice(L.T("Розмір"), null, () => Opt("Малий", "Звичайний", "Великий"), () => S.SizeMode,
                        i => { S.SizeMode = i; S.Save(); UpdateScale(); if (overlay.Visible) overlay.Hide(); });
            look.Choice(L.T("Прозорість"), null, () => new[] { "100%", "90%", "80%", "70%" }, () => (100 - S.Opacity) / 10,
                        i => { S.Opacity = 100 - i * 10; S.Save(); });
            look.Toggle(L.T("Форма «виріз» (як MacBook)"), L.T("Острів прилягає до верхнього краю екрана"), () => S.Notch, v => { S.Notch = v; S.Save(); });
            look.Toggle(L.T("Віджети на робочому столі"), L.T("Навантаження системи й годинник прямо на робочому столі"), () => S.Widgets, v => { S.Widgets = v; S.Save(); UpdateWidgets(); BuildTrayMenu(); });
            look.Choice(L.T("Місце на екрані"), null, () => Opt(PosNames), () => S.Position, i => { S.Position = i; S.Save(); });
            list.Add(look);
            list.Add(IdleSection());
            list.Add(GlowSection());
            list.Add(CursorSection());

            var home = new SSection(L.T("Головна"), "");
            home.Button(L.T("Блоки головної"), L.T("Музика, програми, знімки, гучність, показники — що показувати і в якому порядку"), L.T("Налаштувати"),
                        () => { OpenTab(0); homeEdit = true; });
            home.Button(L.T("Програми швидкого запуску"), L.T("Правий клік по значку на головній переставляє чи прибирає програму"), L.T("Додати програму"),
                        () => BeginInvoke(new Action(AddApp)));
            home.Button(L.T("Знімок екрана з малюванням"), "Ctrl + Alt + S", L.T("Зробити знімок"), () => BeginInvoke(new Action(() => StartSnip(false))));
            list.Add(home);

            var fest = new SSection(L.T("Свята"), "");
            fest.Choice(L.T("Новорічний режим"), L.T("З острова падає сніг і накопичується на ньому зверху, а знизу висить гірлянда, що блимає в такт музиці. «Авто» — з 15 грудня до 15 січня."),
                        () => Opt("Авто", "Завжди", "Вимкнено"), () => S.Snow, i => { S.Snow = i; S.Save(); });
            list.Add(fest);

            var keys = new SSection(L.T("Клавіші"), "");
            foreach (var act in HkActions())
            {
                var aa = act;
                keys.Hotkey(L.T(act.Name), act.Desc != null ? L.T(act.Desc) : null, () => KeyOf(aa), () => hkFailed.Contains(aa.Id), () => RebindAction(aa));
            }
            keys.Hotkey(L.T("Закрити Краплю"), quitKeyOk ? null : L.T("Ці клавіші зайняті іншою програмою — оберіть інші"), () => S.QuitHotkey, () => !quitKeyOk, () => ChangeQuitHotkey());
            keys.Info(L.T("Як змінити"), L.T("Натисніть на клавіші праворуч і введіть нову комбінацію. Червона рамка — комбінацію вже забрала інша програма."));
            list.Add(keys);

            var ai = new SSection(L.T("ШІ"), "");
            ai.Info(L.T("Чат прямо в острові"), L.T("Вкладка «ШІ» → «Чат». Додайте свій ключ API: для Gemini і Groq він безкоштовний. Ключ зберігається тільки на цьому комп'ютері, зашифрований."));
            AiApi.Load();
            for (int i = 0; i < AiApi.Names.Length; i++)
            {
                int ii = i;
                ai.Button(AiApi.Names[i], AiApi.HasKey(i) ? L.T("ключ додано") + " · " + AiApi.Model(i) : (AiApi.Free[i] ? L.T("безкоштовний ключ") : L.T("платний ключ")),
                          AiApi.HasKey(i) ? L.T("Змінити ключ") : L.T("Додати ключ"), () => OpenAiKey(ii));
            }
            ai.Choice(L.T("Що відкривати на вкладці «ШІ»"), null, () => new[] { L.T("Чат"), "Claude", "Gemini" }, () => S.AiView, i => { S.AiView = i; S.Save(); });
            ai.Button("Claude Code", L.T("Острів скаже, коли Claude Code чекає на вас або закінчив роботу"), L.T("Підключити"), () => ConnectClaude());
            list.Add(ai);

            var wx = new SSection(L.T("Погода"), "");
            wx.Field(L.T("Місто"), cityStatus ?? L.T("Погода й схід/захід сонця для цього міста"), () => S.City, name => { if (name.Trim().Length > 0 && name.Trim() != S.City) CommitCity(name); }, L.T("Назва міста"));
            list.Add(wx);

            var music = new SSection(L.T("Музика"), "");
            music.Toggle(L.T("Текст пісні"), L.T("Завантажувати синхронний текст для пісні, що грає"), () => S.Lyrics, v => { S.Lyrics = v; S.Save(); });
            music.Toggle(L.T("Рядок пісні в пілюлі"), null, () => S.LyricsInPill, v => { S.LyricsInPill = v; S.Save(); });
            list.Add(music);

            var game = new SSection(L.T("Ігри"), "");
            game.Toggle(L.T("Ігровий режим"), L.T("У грі острів показує FPS, навантаження процесора, відеокарти й пам'яті"), () => S.GameMode, v => { S.GameMode = v; S.Save(); });
            game.Choice(L.T("Місце острова у грі"), L.T("Щоб не закривав важливе на екрані"), () =>
            {
                var n = new string[PosNames.Length + 1]; n[0] = L.T("Там само, де завжди");
                for (int i = 0; i < PosNames.Length; i++) n[i + 1] = L.T(PosNames[i]);
                return n;
            }, () => S.GamePos, i => { S.GamePos = i; S.Save(); });
            game.Toggle(L.T("Менший острів у грі"), null, () => S.GameSmall, v => { S.GameSmall = v; S.Save(); });
            if (!FpsMonitor.IsAdmin)
                game.Button(L.T("FPS"), L.T("Щоб рахувати кадри, Крапля має працювати від адміністратора"), L.T("Перезапустити"), () => RestartAsAdmin());
            else game.Info(L.T("FPS"), L.T("Увімкнено: Крапля працює від адміністратора"));
            list.Add(game);

            var sh = new SSection(L.T("Полиця"), "");
            sh.Toggle(L.T("Показувати нові завантаження"), L.T("Коли файл завантажився, острів покаже його назву й розмір, а файл ляже на полицю"),
                      () => S.Downloads, v => { S.Downloads = v; S.Save(); });
            sh.Button(L.T("Файли з телефона"), L.T("Зберігаються в «Завантаження\\Kraplia»"), L.T("Відкрити папку"), () => { try { Process.Start(PhoneLink.InboxDir); } catch { } });
            sh.Button(L.T("Очистити полицю"), L.T("Файли залишаться на місці, зникнуть лише з полиці"), L.T("Очистити"), () => { shelf.Clear(); SaveShelf(); });
            list.Add(sh);

            var about = new SSection(L.T("Про програму"), "");
            about.Info(L.T("Крапля") + " " + Application.ProductVersion, L.T("Острів у стилі Dynamic Island для Windows і Linux"));
            about.Toggle(L.T("Перевіряти оновлення"), L.T("Коли вийде нова версія, з'явиться вікно: оновити одразу в програмі чи відкрити GitHub"),
                         () => S.AutoUpdate, v => { S.AutoUpdate = v; S.Save(); });
            about.Button(L.T("Оновлення"), L.T("Ваша версія") + " " + Updater.Current.ToString(3), L.T("Перевірити зараз"), () => CheckUpdates(true));
            about.Button("GitHub", "github.com/hs89isn/kraplia", L.T("Відкрити"), () => { try { Process.Start("https://github.com/hs89isn/kraplia"); } catch { } });
            about.Button(L.T("Папка з налаштуваннями"), "%APPDATA%\\Kraplia", L.T("Відкрити"), () => { try { Process.Start(Settings.Dir); } catch { } });
            list.Add(about);
            return list;
        }

        void OpenTab(int t)
        {
            userHidden = false;
            if (searchMode) CloseSearch();
            SetTab(t);
            if (!expanded) Expand();
            pinned = true;
        }

        void OpenAiKey(int p)
        {
            AiApi.Provider = p;
            AiApi.Save();
            pendingAiKey = p;
            OpenChat(0);
        }
    }
}
