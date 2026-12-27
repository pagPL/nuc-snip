using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using NucSnip.Core;

namespace NucSnip
{
    /// <summary>Program w zasobniku: skrót, menu projektów i rund, zrzut ➜ edytor ➜ zapis.</summary>
    sealed class TrayApp : ApplicationContext
    {
        readonly string _settingsPath;
        readonly Settings _settings;
        readonly NotifyIcon _icon;
        readonly HotKey _hotkey;
        readonly KeyHook _keys;        // hak klawiatury (Esc w nakładce; Win+Shift+S)
        readonly KeyHook _winShiftS;   // przejęty Win+Shift+S (null = wyłączony w ustawieniach)
        readonly Control _ui = new Control(); // do wywołań z innych wątków
        bool _busy;

        Notebook Notebook => new Notebook(_settings, Native.ScreenshotsFolder());

        public TrayApp()
        {
            _settingsPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, Brand.Id + "-ustawienia.json");
            _settings = Settings.Load(_settingsPath);
            SaveSettings();
            _ui.CreateControl();
            var h = _ui.Handle; // wymusza uchwyt na wątku UI

            _hotkey = new HotKey(_settings.HotkeyCandidates());
            _hotkey.Pressed += Capture;
            // hak zawsze: pilnuje Esc/Enter w nakładce zaznaczania; Win+Shift+S przejmuje tylko, gdy nie zostawiono go Windows
            _keys = new KeyHook { TakeWinShiftS = !_settings.KeepWinShiftS };
            if (!_settings.KeepWinShiftS)
            {
                _winShiftS = _keys;
                _winShiftS.Pressed += () => _ui.BeginInvoke((Action)Capture); // hak musi oddać sterowanie od razu
            }
            _icon = new NotifyIcon { Icon = AppIcon(), Text = Brand.Id + " (" + HotkeyLabel + ")", Visible = true };
            _icon.ContextMenuStrip = new ContextMenuStrip();
            _icon.ContextMenuStrip.Font = Theme.Font(_icon.ContextMenuStrip.Font.SizeInPoints * _icon.ContextMenuStrip.DeviceDpi / 72f * 1.05f);
            _icon.ContextMenuStrip.Opening += (s, e) => { ReloadSettings(); BuildMenu(); };
            _icon.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) Capture(); };
            BuildMenu();

            _ui.BeginInvoke((Action)Editors.Prewarm);   // nowy edytor gotowy w tle

            // start po cichu – komunikat tylko, gdy żaden skrót nie działa
            if (!_hotkey.Registered && !(_winShiftS?.Active ?? false))
                Tip("Wszystkie skróty są zajęte przez inne programy. Zrzut: klik w ikonę. Własny skrót: „Hotkey” w pliku ustawień.", ToolTipIcon.Warning);
        }

        /// <summary>Wywoływane, gdy ktoś uruchomi nuc-snip.exe drugi raz – robimy zrzut.</summary>
        string HotkeyLabel => SystemHotkey.Describe(_winShiftS?.Active ?? false, _hotkey.Registered ? _hotkey.Active : "");
        /// <summary>Jeden (pierwszy) skrót – do dłuższych podpowiedzi.</summary>
        string HotkeyShort => HotkeyLabel.Split(',')[0];

        public void CaptureFromOtherThread() => _ui.BeginInvoke((Action)Capture);

        /// <summary>Wczytuje zmiany z pliku (np. po edycji w Notatniku), zanim cokolwiek nadpisze plik.</summary>
        void ReloadSettings()
        {
            if (_editor != null) return;
            try
            {
                var fresh = Settings.Load(_settingsPath);
                foreach (var f in typeof(Settings).GetFields()) if (!f.IsLiteral && !f.IsInitOnly) f.SetValue(_settings, f.GetValue(fresh));
            }
            catch { }
        }

        void SaveSettings()
        {
            try { Json.Save(_settingsPath, _settings); }
            catch (Exception ex) { Debug.WriteLine(ex); } // np. exe w folderze tylko do odczytu – działamy na domyślnych
        }

        // ---------- menu ----------

        void BuildMenu()
        {
            var m = _icon.ContextMenuStrip;
            m.Items.Clear();
            var nb = Notebook;
            var active = nb.Active;
            m.Items.Add(new ToolStripMenuItem("Zrzut  (" + HotkeyLabel + ")", null, (s, e) => Capture()) { Font = new Font(m.Font, FontStyle.Bold) });
            m.Items.Add("Przeglądaj zrzuty (ostatnie zdjęcie, ← →)", null, (s, e) => OpenLatest());
            m.Items.Add("Czysta kartka (w edytorze Ctrl+N)", null, (s, e) => OpenBlank());
            m.Items.Add("Zrzut za 3 s (żeby otworzyć menu / dymek)", null, (s, e) => Delayed(3));
            if (_last != null) m.Items.Add("Kopiuj ostatni zrzut ponownie", null, (s, e) => CopyLast());
            var recent = Recent.Alive(_settings.RecentSnips);
            if (recent.Count > 0 || DraftStore.Has)
            {
                m.Items.Add("Wróć do ostatniego opisu  (" + HotkeyShort + ", potem Ctrl+Z)", null, (s, e) => RestoreLast());
                var list = new ToolStripMenuItem("Ostatnie opisy");
                if (DraftStore.Has) list.DropDownItems.Add("Niezapisany szkic  (" + DraftStore.Time.Value.ToString("HH:mm") + ")", null, (s, e) => RestoreDraft());
                foreach (var p in recent)
                {
                    var path = p;
                    list.DropDownItems.Add(File.GetLastWriteTime(path).ToString("dd.MM HH:mm") + "  " + Short(Path.GetFileNameWithoutExtension(path)), null, (s, e) => OpenFile(path));
                }
                m.Items.Add(list);
            }
            m.Items.Add(new ToolStripSeparator());

            var proj = new ToolStripMenuItem("Projekt: " + (active?.Name ?? "brak – folder zrzutów"));
            proj.DropDownItems.Add(new ToolStripMenuItem("(bez projektu)", null, (s, e) => SetActive("")) { Checked = active == null });
            foreach (var p in _settings.Projects.Where(p => !p.Archived))
            {
                var name = p.Name;
                proj.DropDownItems.Add(new ToolStripMenuItem(name, null, (s, e) => SetActive(name)) { Checked = active != null && active.Name == name });
            }
            proj.DropDownItems.Add(new ToolStripSeparator());
            proj.DropDownItems.Add("Nowy projekt…", null, (s, e) => NewProject());
            if (active != null)
            {
                proj.DropDownItems.Add("Folder projektu…", null, (s, e) => ChooseProjectFolder(active));
                proj.DropDownItems.Add("Kontekst dla AI…" + (string.IsNullOrWhiteSpace(active.Context) ? "" : "  (" + Short(active.Context) + ")"), null, (s, e) =>
                {
                    var c = Ask.Text(null, "Kontekst – " + active.Name, "Jedna linijka dla modelu AI, np. „repo nuc-portal, strona logowania”:", active.Context);
                    if (c != null) { active.Context = c; SaveSettings(); }
                });
                proj.DropDownItems.Add("Archiwizuj „" + active.Name + "”", null, (s, e) => { active.Archived = true; SetActive(""); });
            }
            m.Items.Add(proj);

            if (active != null)
            {
                m.Items.Add("Nowa runda testów…", null, (s, e) => NewRound(active));
                m.Items.Add("Przekaż rundę agentowi (kopiuj RUNDA.md)", null, (s, e) => HandOver(active, false));
                m.Items.Add("Przekaż rundę – @ścieżka dla agenta AI", null, (s, e) => HandOver(active, true));
                m.Items.Add("Otwórz folder projektu", null, (s, e) => OpenFolder(nb.ProjectFolder(active)));
            }
            m.Items.Add("Otwórz folder zrzutów", null, (s, e) => OpenFolder(nb.ScreenshotsFolder));
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(new ToolStripMenuItem("Porównanie: drugi zrzut obok w otwartym edytorze", null, (s, e) => { _settings.CompareMode = !_settings.CompareMode; SaveSettings(); }) { Checked = _settings.CompareMode });
            m.Items.Add(new ToolStripMenuItem("Prosty edytor (stary wygląd)", null, (s, e) => { _settings.ClassicEditor = !_settings.ClassicEditor; SaveSettings(); }) { Checked = _settings.ClassicEditor });
            m.Items.Add("Folder przeglądania…  (" + Short(BrowseFolder) + ")", null, (s, e) => ChooseBrowseFolder());
            m.Items.Add(new ToolStripMenuItem("Zdjęcia: „Opisz w " + Brand.Id + "” w Eksploratorze", null, (s, e) =>
            {
                try
                {
                    bool on = !ExplorerIntegration; ExplorerIntegration = on;
                    Tip(on ? "Gotowe. Prawy klik na zdjęciu ➜ „Opisz w " + Brand.Id + "”. Żeby Enter / dwuklik otwierał " + Brand.Id + ": prawy klik ➜ Otwórz za pomocą ➜ Wybierz inną aplikację ➜ " + Brand.Id + " ➜ Zawsze."
                           : "Usunięto z Eksploratora.", ToolTipIcon.Info);
                }
                catch (Exception ex) { Tip("Nie udało się: " + ex.Message, ToolTipIcon.Error); }
            }) { Checked = SafeExplorer() });
            m.Items.Add(new ToolStripMenuItem("Uruchamiaj razem z Windows", null, (s, e) =>
            {
                try { Autostart = !Autostart; Tip(Autostart ? Brand.Id + " będzie startował z Windows." : Brand.Id + " nie będzie startował z Windows.", ToolTipIcon.Info); }
                catch (Exception ex) { Tip("Nie udało się: " + ex.Message, ToolTipIcon.Error); }
            }) { Checked = SafeAutostart() });
            m.Items.Add("Ustawienia (plik; skrót zmienia się po ponownym uruchomieniu)", null, (s, e) => { SaveSettings(); Process.Start("notepad.exe", "\"" + _settingsPath + "\""); });
            m.Items.Add("Zakończ", null, (s, e) => ExitThread());
            Theme.Light = _settings.LightTheme;
            MenuLook.Apply(m);
        }

        static string Short(string t) => t.Length > 30 ? t.Substring(0, 29) + "…" : t;

        // ---------- zrzut z opóźnieniem i ponowne kopiowanie ----------

        Snip _last; string _lastPng; OutputMode _lastMode; double _lastDpi;

        // ---------- wróć do ostatniego opisu ----------

        static readonly Draft DraftStore = new Draft(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Brand.Id, "szkic"));

        /// <summary>Zapisany zrzut trafia na listę „Ostatnie opisy”; szkic przestaje być potrzebny.</summary>
        void Remember(string png)
        {
            Recent.Push(_settings.RecentSnips, png);
            DraftStore.Clear();
        }

        /// <summary>Zamknięty bez zapisu (Esc, krzyżyk) – znaczniki i uwagi zostają w szkicu.</summary>
        void KeepDraft(ISnipEditor ed, Grab grab, DateTime taken)
        {
            try
            {
                var snip = ed.BuildSnip();
                if (!Recent.WorthKeeping(snip)) return;
                snip.Taken = taken;
                snip.AppName = grab.Window?.App ?? ""; snip.WindowTitle = grab.Window?.Title ?? "";
                snip.Document = grab.Doc.Document; snip.Location = grab.Doc.Location;
                DraftStore.Save(snip, p => ed.Image.Save(p, System.Drawing.Imaging.ImageFormat.Png));
                Tip("Zamknięto bez zapisu. Uwagi są w szkicu: " + HotkeyShort + ", potem Ctrl+Z.", ToolTipIcon.Info);
            }
            catch (Exception ex) { Debug.WriteLine(ex); }
        }

        /// <summary>Najnowszy opis: szkic albo ostatni zapisany zrzut – ze wszystkimi znacznikami i uwagami.</summary>
        void RestoreLast()
        {
            var recent = Recent.Alive(_settings.RecentSnips);
            DateTime? saved = recent.Count > 0 ? File.GetLastWriteTime(recent[0]) : (DateTime?)null;
            if (Recent.DraftIsNewer(DraftStore.Time, saved)) RestoreDraft();
            else if (recent.Count > 0) OpenFile(recent[0]);
            else Tip("Nie ma jeszcze opisu do przywrócenia.", ToolTipIcon.Info);
        }

        void RestoreDraft()
        {
            if (_busy) { _editor?.Window.Activate(); return; }
            var snip = DraftStore.Load();
            if (snip == null) { Tip("Szkic jest pusty.", ToolTipIcon.Info); return; }
            _busy = true;
            try
            {
                var img = LoadImage(DraftStore.ImagePath).Item1;
                double dpi = snip.Width > 0 && snip.AgentWidth > 0 ? Math.Max(1.0, snip.Width / (double)snip.AgentWidth) : 1.0;
                var win = new Native.WindowInfo { App = snip.AppName, Title = snip.WindowTitle };
                using (var grab = new Grab { Crop = img, Dpi = dpi, Window = win, Doc = new Office.Info { Document = snip.Document, Location = snip.Location } })
                    Edit(grab, snip.Taken, snip);
            }
            catch (Exception ex) { Tip("Błąd: " + ex.Message, ToolTipIcon.Error); }
            finally { _busy = false; _editor = null; }
        }

        void Delayed(int seconds)
        {
            Tip("Zrzut za " + seconds + " s – otwórz teraz menu albo dymek.", ToolTipIcon.Info);
            var t = new Timer { Interval = seconds * 1000 };
            t.Tick += (s, e) => { t.Stop(); t.Dispose(); Capture(); };
            t.Start();
        }

        void CopyLast()
        {
            if (_last == null || !File.Exists(_lastPng)) { Tip("Brak ostatniego zrzutu.", ToolTipIcon.Warning); return; }
            try
            {
                using (var b = new Bitmap(_lastPng))
                {
                    bool two = _last.WithOriginal && File.Exists(EditStore.OriginalPath(_lastPng));
                    if (_lastMode == OutputMode.ClaudeCode) Output.SetClipboard(() => Clipboard.SetText(Prompt.ForClaudeCode(_last, _lastPng, false, two ? EditStore.OriginalPath(_lastPng) : null)));
                    else if (_last.TextOnly && _lastMode == OutputMode.Chat) Output.SetClipboard(() => Clipboard.SetText(Prompt.ForChat(_last)));
                    else if (_lastMode == OutputMode.People)
                        using (var leg = Renderer.WithLegend(b, Prompt.ForChat(_last), Math.Max(1.0, _lastDpi))) Output.CopyForPeople(leg, Prompt.ForChat(_last));
                    else
                        using (var img = Output.ForAgent(b, _last, two ? _lastPng : null, _lastDpi, _settings))
                            Output.CopyImageAndText(img, _lastMode == OutputMode.ImageOnly ? null : Prompt.ForChat(_last, two));
                }
                Tip("Skopiowano ponownie: " + _last.FileName, ToolTipIcon.Info);
            }
            catch (Exception ex) { Tip("Błąd: " + ex.Message, ToolTipIcon.Error); }
        }

        static bool SafeAutostart() { try { return Autostart; } catch { return false; } }

        void SetActive(string name) { _settings.ActiveProject = name; SaveSettings(); }

        void NewProject()
        {
            string name = Ask.Text(null, "Nowy projekt", "Nazwa projektu (zeszytu), np. nuc-portal:");
            if (string.IsNullOrWhiteSpace(name)) return;
            Notebook.AddProject(name);
            SaveSettings();
            Tip("Aktywny projekt: " + name + ". Zrzuty trafią do jego folderu, runda 01.", ToolTipIcon.Info);
        }

        bool ChooseProjectFolder(Project p)
        {
            using (var d = new FolderBrowserDialog { Description = "Gdzie zapisywać zrzuty projektu „" + p.Name + "”?", ShowNewFolderButton = true })
            {
                d.SelectedPath = Notebook.ProjectFolder(p);
                if (d.ShowDialog() != DialogResult.OK) return false;
                p.Folder = d.SelectedPath; SaveSettings();
                return true;
            }
        }

        void NewRound(Project p)
        {
            string goal = Ask.Text(null, "Nowa runda testów – " + p.Name, "Co testujesz w tej rundzie? (może być puste)");
            if (goal == null) return;
            if (MessageBox.Show("Zapisywać tę rundę w innym folderze niż dotąd?\n\nTeraz: " + Notebook.ProjectFolder(p),
                                Brand.Id, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                ChooseProjectFolder(p);
            string f = Notebook.NewRound(p, goal);
            Tip("Nowa runda: " + p.Name + " / " + Path.GetFileName(f), ToolTipIcon.Info);
        }

        void HandOver(Project p, bool claudeCode)
        {
            string md = Notebook.HandOver(p);
            if (md == null) { Tip("Brak zrzutów w bieżącej rundzie.", ToolTipIcon.Warning); return; }
            if (claudeCode)
                Output.SetClipboard(() => Clipboard.SetText("Przeczytaj uwagi z rundy testów i popraw je: @" + md));
            else
            {
                Output.SetClipboard(() => Clipboard.SetText(File.ReadAllText(md, Encoding.UTF8)));
                OpenFolder(Path.GetDirectoryName(md)); // obrazki do przeciągnięcia, gdy opis nie wystarczy
            }
            Tip("Runda przekazana i zamknięta – skopiowano. Następny zrzut otworzy nową rundę.", ToolTipIcon.Info);
        }

        static void OpenFolder(string f)
        {
            Directory.CreateDirectory(f);
            Process.Start("explorer.exe", "\"" + f + "\"");
        }

        void Tip(string text, ToolTipIcon icon) => _icon.ShowBalloonTip(4000, Brand.Id, text, icon);

        // ---------- zrzut ----------

        ISnipEditor _editor;   // otwarty edytor (tryb porównania dokłada do niego kolejny zrzut)

        sealed class Grab : IDisposable
        {
            public Bitmap Crop; public double Dpi; public Native.WindowInfo Window; public bool Browse, Restore;
            public Office.Info Doc = new Office.Info();
            public void Dispose() => Crop?.Dispose();
        }

        /// <summary>Zamrożony ekran ➜ wybór okna/obszaru. null = anulowano.</summary>
        static Grab GrabRegion(IntPtr skip)
        {
            var vs = SystemInformation.VirtualScreen;
            var windows = Native.VisibleWindows(skip);
            using (var screen = new Bitmap(vs.Width, vs.Height))
            {
                using (var g = Graphics.FromImage(screen)) g.CopyFromScreen(vs.Location, Point.Empty, vs.Size);
                Rectangle sel; Native.WindowInfo win; Point[] free;
                using (var ov = new OverlayForm(screen, vs, windows))
                {
                    if (ov.ShowDialog() != DialogResult.OK) return ov.BrowseRequested ? new Grab { Browse = true } : ov.RestoreRequested ? new Grab { Restore = true } : null;
                    sel = ov.Selection; win = ov.Window; free = ov.FreeShape;
                }
                double dpi = Native.ScaleAt(new Point(sel.X + sel.Width / 2 + vs.X, sel.Y + sel.Height / 2 + vs.Y));
                return new Grab { Crop = free != null ? Renderer.CutShape(screen, sel, free) : screen.Clone(sel, screen.PixelFormat), Dpi = dpi, Window = win, Doc = Office.Detect(win) };
            }
        }

        /// <summary>Opis źródła zrzutu; gdy okno nie ma tytułu (pulpit, pasek zadań, menu Start) – zamiennik zamiast pustki.</summary>
        static string Source(Native.WindowInfo win)
        {
            if (win == null) return "pulpit / obszar ekranu";
            string app = string.IsNullOrWhiteSpace(win.App) ? (win.Process ?? "") : win.App;
            if (string.IsNullOrWhiteSpace(win.Title)) return string.IsNullOrWhiteSpace(app) ? "pulpit / obszar ekranu" : app;
            return string.IsNullOrWhiteSpace(app) ? "„" + win.Title + "”" : app + " „" + win.Title + "”";
        }

        void Capture()
        {
            if (_busy)
            {
                if (_editor != null && _settings.CompareMode) CaptureIntoEditor();
                return;
            }
            _busy = true;
            try
            {
                var taken = DateTime.Now;
                Grab grab0 = GrabRegion(IntPtr.Zero);
                if (grab0 != null && grab0.Browse) { _busy = false; OpenLatest(); return; }
                if (grab0 != null && grab0.Restore) { _busy = false; RestoreLast(); return; }
                using (var grab = grab0)
                    if (grab != null) Edit(grab, taken);
            }
            catch (Exception ex)
            {
                Tip("Błąd: " + ex.Message, ToolTipIcon.Error);
            }
            finally { _busy = false; _editor = null; }
        }

        bool _comparing;
        void CaptureIntoEditor()
        {
            if (_comparing) return;
            _comparing = true;
            var ed = _editor;
            try
            {
                ed.HideForCapture(true);        // edytor znika na czas zrzutu, ale zostaje otwarty
                Application.DoEvents();
                System.Threading.Thread.Sleep(200);
                using (var grab = GrabRegion(ed.Window.Handle))
                    if (grab != null && !grab.Browse && !grab.Restore) ed.Append(grab.Crop, Source(grab.Window));
            }
            catch (Exception ex) { Tip("Błąd: " + ex.Message, ToolTipIcon.Error); }
            finally
            {
                ed.HideForCapture(false); ed.Window.Activate(); Native.SetForegroundWindow(ed.Window.Handle);
                _comparing = false;
            }
        }

        /// <param name="draft">przywracany szkic: znaczniki i uwagi wracają do edytora</param>
        /// <param name="blank">czysta kartka zamiast zrzutu</param>
        void Edit(Grab grab, DateTime taken, Snip draft = null, bool blank = false)
        {
            var win = grab.Window;
            using (var ed = Editors.Create(_settings.ClassicEditor, grab.Crop, grab.Dpi, Source(win), _settings, SaveSettings))
            {
                ed.Blank = blank; ed.Cleanup = new Cleanup(Notebook.ScreenshotsFolder);
                if (draft != null) ed.ApplyExisting(draft);
                _editor = ed;
                var result = ed.ShowDialog();
                _editor = null;
                bool ok = result == DialogResult.OK;
                if (ed.NewRequested) _ui.BeginInvoke((Action)OpenBlank);
                var snip = ed.BuildSnip();
                // „Nowy”: to, co już opisane albo narysowane, zapisuje się samo
                if (!ok && !(ed.NewRequested && Recent.WorthKeeping(snip))) { KeepDraft(ed, grab, taken); return; }
                var mode = ok ? ed.Mode : OutputMode.SaveOnly;
                snip.Taken = taken;
                snip.AppName = win?.App ?? "";
                snip.WindowTitle = win?.Title ?? "";
                snip.Document = grab.Doc.Document; snip.Location = grab.Doc.Location;
                Output.Result r;
                try { r = Output.Save(ed.Image, snip, grab.Dpi, mode, _settings, Notebook); }
                catch when (!ok) { KeepDraft(ed, grab, taken); throw; }
                _last = snip; _lastPng = r.PngPath; _lastMode = mode == OutputMode.SaveOnly ? OutputMode.Chat : mode; _lastDpi = grab.Dpi;
                Remember(r.PngPath);
                SaveSettings();
                Tip(r.Message, ToolTipIcon.Info);
            }
        }

        // ---------- czysta kartka ----------

        /// <summary>Biała kartka na schemat; dalej działa jak zwykły zrzut (Enter kopiuje i zapisuje, „+” powiększa).</summary>
        void OpenBlank()
        {
            if (_busy) { _editor?.Window.Activate(); return; }
            _busy = true;
            try
            {
                double dpi = Math.Max(1.0, Native.ScaleAt(Cursor.Position));
                var page = new Bitmap((int)(1200 * dpi), (int)(800 * dpi), System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                using (var g = Graphics.FromImage(page)) g.Clear(Color.White);
                using (var grab = new Grab { Crop = page, Dpi = dpi, Window = new Native.WindowInfo { App = "czysta kartka" } })
                    Edit(grab, DateTime.Now, null, true);
            }
            catch (Exception ex) { Tip("Błąd: " + ex.Message, ToolTipIcon.Error); }
            finally { _busy = false; _editor = null; }
        }

        // ---------- przeglądarka zrzutów ----------

        string BrowseFolder => string.IsNullOrWhiteSpace(_settings.BrowseFolder) ? Notebook.ScreenshotsFolder : _settings.BrowseFolder;

        /// <summary>Wczytuje zdjęcie bez blokowania pliku (telefon/OneDrive mogą go jeszcze zapisywać).</summary>
        /// <summary>Zdjęcie do edytora; nasz zapisany zrzut wraca jako czysty obraz + znaczniki.</summary>
        static Loaded LoadForEdit(string path)
        {
            // nasz zapisany zrzut albo zdjęcie opisane wcześniej (kopia „… opis.png” obok) – wracają znaczniki i uwagi
            string saved = Browse.SavedPng(path, EditStore.Has);
            if (saved != null)
            {
                var snip = EditStore.Load(saved);
                if (snip != null)
                {
                    var clean = LoadImage(EditStore.CleanPath(saved));
                    double dpi = snip.Width > 0 && snip.AgentWidth > 0 ? Math.Max(1.0, snip.Width / (double)snip.AgentWidth) : clean.Item2;
                    return new Loaded { Image = clean.Item1, Dpi = dpi, Existing = snip };
                }
            }
            var img = LoadImage(path);
            return new Loaded { Image = img.Item1, Dpi = img.Item2 };
        }

        static Tuple<Bitmap, double> LoadImage(string path)
        {
            byte[] bytes = File.ReadAllBytes(path);
            using (var ms = new MemoryStream(bytes))
            using (var img = System.Drawing.Image.FromStream(ms))
            {
                var bmp = new Bitmap(img.Width, img.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                using (var g = Graphics.FromImage(bmp)) g.DrawImage(img, 0, 0, img.Width, img.Height);
                return Tuple.Create(bmp, Browse.GuessScale(bmp.Width, bmp.Height));
            }
        }

        /// <summary>Ostatnie zdjęcie z folderu zrzutów (albo folderu telefonu z ustawień).</summary>
        void OpenLatest()
        {
            var files = Browse.Images(BrowseFolder);
            if (files.Count == 0) { OpenBlank(); return; }   // pusty folder (np. po skasowaniu zrzutów)
            OpenFile(files.Last());
        }

        public void OpenFromOtherThread(string path) => _ui.BeginInvoke((Action)(() => OpenFile(path)));

        public void OpenFile(string path)
        {
            if (_busy) { _editor?.Window.Activate(); return; }
            if (!File.Exists(path) || !Browse.IsImage(path)) { Tip("To nie jest zdjęcie: " + path, ToolTipIcon.Warning); return; }
            _busy = true;
            try
            {
                var files = Browse.Images(Path.GetDirectoryName(path));
                int i = files.FindIndex(f => string.Equals(f, path, StringComparison.OrdinalIgnoreCase));
                if (i < 0) { files.Add(path); i = files.Count - 1; }
                var first = LoadForEdit(path);
                using (var ed = Editors.Create(_settings.ClassicEditor, first.Image, first.Dpi, Path.GetFileName(path), _settings, SaveSettings))
                {
                    ed.Cleanup = new Cleanup(Notebook.ScreenshotsFolder);
                    ed.EnableBrowse(files, i, LoadForEdit, () => AutoSave(ed));
                    ed.ApplyExisting(first.Existing);
                    _editor = ed;
                    var result = ed.ShowDialog();
                    _editor = null;
                    if (ed.NewRequested) _ui.BeginInvoke((Action)OpenBlank);
                    if (result == DialogResult.OK)
                    {
                        var r = SaveBrowsed(ed, ed.Mode);
                        Tip(r.Message, ToolTipIcon.Info);
                    }
                    ed.Image?.Dispose();
                }
            }
            catch (Exception ex) { Tip("Błąd: " + ex.Message, ToolTipIcon.Error); }
            finally { _busy = false; _editor = null; }
        }

        /// <summary>Zapis opisu przeglądanego zdjęcia: poprawa zapisanego (nadpisanie) albo nowa kopia „… opis.png” obok.</summary>
        Output.Result SaveBrowsed(ISnipEditor ed, OutputMode mode)
        {
            string file = ed.CurrentFile;
            var snip = ed.BuildSnip();
            Output.Result r;
            if (ed.Existing != null)
            {
                // poprawa zapisanego zrzutu: zostają dane z pierwszego zapisu, nadpisujemy PNG i .md
                var ex = ed.Existing;
                snip.Taken = ex.Taken; snip.AppName = ex.AppName; snip.WindowTitle = ex.WindowTitle;
                snip.Document = ex.Document; snip.Location = ex.Location; snip.Context = string.IsNullOrEmpty(snip.Context) ? ex.Context : snip.Context;
                if (string.IsNullOrEmpty(snip.Project)) snip.Project = ex.Project;
                string target = Browse.SavedPng(file, EditStore.Has) ?? (Browse.IsDescribed(file) ? file : Browse.DescribedPath(file));
                r = Output.Save(ed.Image, snip, ed.Dpi, mode, _settings, Notebook, null, target);
            }
            else
            {
                snip.Taken = File.GetLastWriteTime(file);
                snip.WindowTitle = Path.GetFileName(file);
                snip.Document = file;   // oryginał (np. zrzut z telefonu)
                r = Output.Save(ed.Image, snip, ed.Dpi, mode, _settings, Notebook, file);
            }
            _last = snip; _lastPng = r.PngPath; _lastMode = mode == OutputMode.SaveOnly ? OutputMode.Chat : mode;
            Remember(r.PngPath);
            SaveSettings();
            return r;
        }

        /// <summary>Strzałka do innego zdjęcia: uwagi zapisują się same, bez pytania (wrócisz do nich strzałką).</summary>
        string AutoSave(ISnipEditor ed) => "Zapisano uwagi: " + Path.GetFileName(SaveBrowsed(ed, OutputMode.SaveOnly).PngPath);

        void ChooseBrowseFolder()
        {
            using (var d = new FolderBrowserDialog { Description = "Folder ze zrzutami do przeglądania (np. zrzuty z telefonu w OneDrive)", ShowNewFolderButton = false })
            {
                d.SelectedPath = BrowseFolder;
                if (d.ShowDialog() != DialogResult.OK) return;
                _settings.BrowseFolder = d.SelectedPath; SaveSettings();
                Tip("Przeglądanie: " + d.SelectedPath, ToolTipIcon.Info);
            }
        }

        // ---------- „Otwórz za pomocą” w Eksploratorze ----------

        const string AppKey = @"Software\Classes\Applications\" + Brand.Id + ".exe";
        const string VerbKey = @"Software\Classes\SystemFileAssociations\image\shell\" + Brand.Id;

        static bool ExplorerIntegration
        {
            get { using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(VerbKey + @"\command")) return k?.GetValue("") is string v && v.IndexOf(Application.ExecutablePath, StringComparison.OrdinalIgnoreCase) >= 0; }
            set
            {
                var cu = Microsoft.Win32.Registry.CurrentUser;
                string cmd = "\"" + Application.ExecutablePath + "\" \"%1\"";
                if (value)
                {
                    using (var k = cu.CreateSubKey(AppKey)) k.SetValue("FriendlyAppName", Brand.Id + " – opisz zrzut dla AI");
                    using (var k = cu.CreateSubKey(AppKey + @"\shell\open\command")) k.SetValue("", cmd);
                    using (var k = cu.CreateSubKey(AppKey + @"\SupportedTypes"))
                        foreach (var e in new[] { ".png", ".jpg", ".jpeg", ".bmp" }) k.SetValue(e, "");
                    using (var k = cu.CreateSubKey(VerbKey)) { k.SetValue("", "Opisz w " + Brand.Id); k.SetValue("Icon", Application.ExecutablePath); }
                    using (var k = cu.CreateSubKey(VerbKey + @"\command")) k.SetValue("", cmd);
                }
                else
                {
                    cu.DeleteSubKeyTree(AppKey, false);
                    cu.DeleteSubKeyTree(VerbKey, false);
                }
                Native.ShellChanged();
            }
        }

        static bool SafeExplorer() { try { return ExplorerIntegration; } catch { return false; } }

        // ---------- uruchamianie z Windows ----------

        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        internal static bool Autostart
        {
            get
            {
                using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey))
                    return k?.GetValue(Brand.Id) is string v && v.IndexOf(Application.ExecutablePath, StringComparison.OrdinalIgnoreCase) >= 0;
            }
            set
            {
                using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (value) k.SetValue(Brand.Id, "\"" + Application.ExecutablePath + "\"");
                    else k.DeleteValue(Brand.Id, false);
                }
            }
        }

        /// <summary>Ikona wariantu (wbudowana w exe, z folderu wariantu); zapasowo rysowana.</summary>
        static Icon AppIcon()
        {
            try { var i = Icon.ExtractAssociatedIcon(Application.ExecutablePath); if (i != null) return new Icon(i, SystemInformation.SmallIconSize); } catch { }
            return MakeIcon();
        }

        static Icon MakeIcon()
        {
            using (var b = new Bitmap(32, 32))
            {
                using (var g = Graphics.FromImage(b))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(Color.Transparent);
                    using (var pen = new Pen(Color.FromArgb(31, 111, 235), 3) { DashStyle = DashStyle.Dash }) g.DrawRectangle(pen, 3, 3, 24, 20);
                    using (var br = new SolidBrush(Color.FromArgb(229, 38, 43))) g.FillEllipse(br, 16, 15, 15, 15);
                    using (var f = new Font("Segoe UI", 8f, FontStyle.Bold, GraphicsUnit.Pixel))
                        g.DrawString("1", f, Brushes.White, 20.5f, 16.5f);
                }
                return Icon.FromHandle(b.GetHicon());
            }
        }

        protected override void ExitThreadCore()
        {
            _icon.Visible = false;
            _icon.Dispose();
            _hotkey.Dispose();
            _keys?.Dispose();
            base.ExitThreadCore();
        }
    }
}
