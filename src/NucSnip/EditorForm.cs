using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using NucSnip.Core;

namespace NucSnip
{
    enum OutputMode { Chat, ImageOnly, ClaudeCode, SaveOnly, People }

    /// <summary>Wczytane zdjęcie: obraz, skala i – gdy to nasz zapisany zrzut – jego znaczniki do poprawy.</summary>
    sealed class Loaded
    {
        public Bitmap Image; public double Dpi; public Snip Existing;
    }

    /// <summary>
    /// Edytor po zrzucie: narzędzia u góry, obraz na środku, po prawej projekt, typ, tytuł i lista uwag 1..n.
    /// Enter – zapisz i kopiuj do modelu AI (obraz + tekst), Shift+Enter – sam obraz, Ctrl+Enter – @ścieżka dla agenta AI,
    /// Ctrl+S – tylko zapisz, Ctrl+Z – cofnij, Esc – zamknij bez zapisu.
    /// </summary>
    sealed class EditorForm : Form, ISnipEditor
    {
        readonly Canvas _canvas = new Canvas { Dock = DockStyle.Fill };
        readonly Settings _settings;
        readonly Action _saveSettings;
        readonly Stack<string> _undo = new Stack<string>();
        readonly Stack<string> _redo = new Stack<string>();
        readonly ComboBox _project = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Top, FlatStyle = FlatStyle.Flat };
        readonly ComboBox _kind = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Top, FlatStyle = FlatStyle.Flat };
        readonly TextBox _title = new TextBox { Dock = DockStyle.Top, BorderStyle = BorderStyle.FixedSingle };
        readonly FlowLayoutPanel _notes = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true };
        readonly Label _tokens = new Label { Dock = DockStyle.Bottom, ForeColor = Color.FromArgb(90, 90, 96) };
        readonly Dictionary<AnnotationKind, BarButton> _toolButtons = new Dictionary<AnnotationKind, BarButton>();
        readonly List<ToolStripButton> _colorButtons = new List<ToolStripButton>();
        AgentSize.Size _agent;
        double _dpi;
        List<string> _files; int _index; Func<string, Loaded> _loader; Func<string> _autosave;
        readonly List<string> _parts = new List<string>();
        bool _sideBySide = true;
        bool _ownsImage;
        BarButton _moveButton, _compareButton, _labelsButton;
        readonly List<BarButton> _barButtons = new List<BarButton>();
        Label _hint;
        Segmented _size;
        readonly float _s;            // skala interfejsu (1.0 = 100%, 1.5 = 150%)
        const string NewProject = "+ Nowy projekt…", NoProject = "(bez projektu – folder zrzutów)";

        static readonly Color Accent = Brand.Accent;
        static readonly Color SideBg = Brand.SideBg;
        static readonly Color BarBg = Brand.BarBg;

        public Form Window => this;
        public void HideForCapture(bool hide) => Opacity = hide ? 0 : 1;
        public OutputMode Mode { get; private set; }
        public bool Blank { private get; set; }
        public bool NewRequested { get; private set; }
        public Cleanup Cleanup { private get; set; }   // kasowanie jest tylko w nowym edytorze
        public List<Annotation> Annotations => _canvas.Items;
        public SnipKind Kind => (SnipKind)_kind.SelectedIndex;
        public string SnipTitle => _title.Text.Trim();

        int S(int px) => (int)Math.Round(px * _s);
        Font UiFont(float pt, FontStyle st = FontStyle.Regular) => new Font("Segoe UI", pt * 96f / 72f * _s, st, GraphicsUnit.Pixel);

        public EditorForm(Bitmap image, double dpiScale, string source, Settings settings, Action saveSettings)
        {
            _settings = settings; _saveSettings = saveSettings;
            _dpi = dpiScale;
            _parts.Add(source ?? "");
            _agent = AgentSize.Target(image.Width, image.Height, dpiScale, settings.MaxLongEdge, settings.MaxPixels);
            // Rozmiary liczymy sami ze skali monitora – czytelne napisy i przyciski przy 125/150/200%.
            _s = (float)Math.Max(1.0, Native.ScaleAt(Cursor.Position));
            AutoScaleMode = AutoScaleMode.None;
            Font = UiFont(10.5f);
            Text = Brand.Id + " – " + (string.IsNullOrWhiteSpace(source) ? "zrzut" : source);
            KeyPreview = true;
            BackColor = SideBg;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            StartPosition = FormStartPosition.Manual;
            var wa = Screen.FromPoint(Cursor.Position).WorkingArea;
            Bounds = wa;
            WindowState = FormWindowState.Maximized;   // jak najwięcej miejsca na obraz
            MinimumSize = new Size(S(900), S(560));

            _canvas.Image = image;
            _canvas.Unit = Math.Max(1.0, dpiScale);
            _canvas.BackColor = Brand.CanvasBg;
            _canvas.ColorHex = string.IsNullOrWhiteSpace(settings.LastColor) ? Palette.Red : settings.LastColor;
            _canvas.BeforeChange += Snapshot;
            _canvas.Added += i => { RebuildNotes(); FocusNote(i); };

            BarButton.ShowLabels = !settings.HideLabels;
            var bottom = new Panel { Dock = DockStyle.Bottom, Height = S(36), BackColor = BarBg };
            _hint = new Label { Dock = DockStyle.Fill, BackColor = BarBg, ForeColor = Color.FromArgb(210, 214, 220),
                Font = UiFont(9.5f), TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(S(14), 0, 0, 0), Visible = !settings.HideLabels, AutoEllipsis = true };
            _canvas.MouseUp += (s, e) => UpdateHint();
            bottom.Controls.Add(_hint);
            bottom.Controls.Add(BuildToggles());
            Controls.Add(_canvas);
            Controls.Add(bottom);
            Controls.Add(BuildSidePanel());
            Controls.Add(BuildToolbarHost());
            SetTool(AnnotationKind.Box);
            SetColor(_canvas.ColorHex);
            UpdateTokens();
            UpdateHint();
        }

        // ---------- pasek narzędzi ----------

        /// <summary>Pasek na środku u góry – blisko obrazu, bez sięgania do narożnika.</summary>
        Control BuildToolbarHost()
        {
            var host = new Panel { Dock = DockStyle.Top, Height = S(48), BackColor = BarBg };
            // Logo jest tylko na belce okna (ikona), tu sama nazwa.
            host.Controls.Add(new Label { Text = Brand.Title, ForeColor = Color.White, Font = UiFont(11f, FontStyle.Bold), AutoSize = true, Left = S(12), Top = S(13), BackColor = BarBg });
            var ts = BuildToolbar();
            ts.Dock = DockStyle.None;
            ts.AutoSize = true;
            host.Controls.Add(ts);
            void Center()
            {
                // za wąski ekran: pasek na całą szerokość, żeby działało menu „»” z resztą przycisków
                bool tooWide = ts.GetPreferredSize(Size.Empty).Width > host.ClientSize.Width;
                if (tooWide) { if (ts.Dock != DockStyle.Fill) { ts.AutoSize = false; ts.Dock = DockStyle.Fill; } return; }
                if (ts.Dock != DockStyle.None) { ts.Dock = DockStyle.None; ts.AutoSize = true; }
                ts.Left = Math.Max(0, (host.ClientSize.Width - ts.Width) / 2); ts.Top = Math.Max(0, (host.ClientSize.Height - ts.Height) / 2);
            }
            host.Resize += (s, e) => Center();
            ts.SizeChanged += (s, e) => Center();
            return host;
        }

        ToolStrip BuildToolbar()
        {
            var ts = new ToolStrip
            {
                GripStyle = ToolStripGripStyle.Hidden, Renderer = new BarRenderer(), Font = UiFont(10.5f),
                Padding = new Padding(S(8), S(4), S(8), S(4)), ImageScalingSize = new Size(S(18), S(18)),
                BackColor = BarBg, ForeColor = Color.White, ShowItemToolTips = true,
            };
            BarButton Add(string icon, string label, string key, string tip, Action click, bool toggle = false)
            {
                var b = new BarButton(icon, label, key, _s, toggle) { ToolTipText = tip };
                b.Click += (s, e) => click();
                _barButtons.Add(b); ts.Items.Add(b);
                return b;
            }
            void Tool(AnnotationKind k, string icon, string label, string key, string tip)
                => _toolButtons[k] = Add(icon, label, key, label + " (" + key + ") – " + tip, () => SetTool(k));
            _moveButton = Add("✥", "Przesuń", "V", "Przesuń (V) – złap znacznik i przeciągnij; za rogi i końce zmieniasz kształt. Prawy przycisk przesuwa przy każdym narzędziu.", SetMove);
            Tool(AnnotationKind.Box, "▭", "Ramka", "R", "przeciągnij wokół miejsca. Shift = kwadrat.");
            Tool(AnnotationKind.Arrow, "➜", "Strzałka", "A", "zacznij na wskazanym punkcie, puść tam, gdzie ma stać numer.");
            Tool(AnnotationKind.Step, "①", "Numer", "N", "kliknij – kolejny numer.");
            Tool(AnnotationKind.Bubble, "💬", "Dymek", "B", "zacznij na wskazanym punkcie, puść tam, gdzie ma stać dymek. Tekst wpisz po prawej.");
            Tool(AnnotationKind.Text, "T", "Tekst", "T", "kliknij i wpisz krótki napis po prawej.");
            Tool(AnnotationKind.Blur, "▦", "Rozmyj", "M", "zasłoń hasła i dane osobowe.");
            ts.Items.Add(new ToolStripSeparator { Margin = new Padding(S(6), 0, S(6), 0) });
            foreach (var hex in Palette.All)
            {
                string st = Palette.Status(hex);
                char key = hex == Palette.Red ? 'R' : hex == Palette.Orange ? 'O' : hex == Palette.Green ? 'G' : hex == Palette.Blue ? 'B' : 'K';
                var b = new ToolStripButton(ColorDot(hex, false))
                {
                    DisplayStyle = ToolStripItemDisplayStyle.Image, Tag = hex, Padding = new Padding(S(4)),
                    ToolTipText = Palette.Name(hex) + (st != null ? " = " + st : "") + "  (Alt+" + key + ")",
                };
                b.Click += (s, e) => RecolorSelectedOr(hex);   // tak samo jak Alt+litera: zmienia też zaznaczony znacznik
                _colorButtons.Add(b); ts.Items.Add(b);
            }
            ts.Items.Add(new ToolStripSeparator { Margin = new Padding(S(6), 0, S(6), 0) });
            Add("✂", "Przytnij", "P", "Przytnij do uwag (P) – zostaje tylko obszar wokół znaczników, mniej tokenów", Trim);
            Add("↶", "", "Ctrl+Z", "Cofnij (Ctrl+Z) – działa też podczas pisania uwagi", Undo);
            Add("↷", "", "Ctrl+Y", "Ponów (Ctrl+Y)", Redo);
            return ts;
        }

        /// <summary>Włączniki na dolnym pasku, po prawej (pasek górny zostaje na narzędzia).</summary>
        ToolStrip BuildToggles()
        {
            var ts = new ToolStrip
            {
                GripStyle = ToolStripGripStyle.Hidden, Renderer = new BarRenderer(), Font = UiFont(9.5f), Dock = DockStyle.Right,
                Padding = new Padding(S(4), 0, S(8), 0), BackColor = BarBg, ForeColor = Color.White, ShowItemToolTips = true, AutoSize = true,
                CanOverflow = false,
            };
            BarButton Add(string icon, string label, string key, string tip, Action click, bool toggle = false)
            {
                var b = new BarButton(icon, label, key, _s, toggle) { ToolTipText = tip, AlwaysLabel = true };
                b.Click += (s, e) => click();
                _barButtons.Add(b); ts.Items.Add(b);
                return b;
            }
            BarButton status = null, labels = null;
            status = Add("●", "Status", "", "Kolor = status: czerwony = do poprawy, pomarańczowy = do sprawdzenia, zielony = OK (trafia do opisu dla AI)",
                () => { _settings.ColorStatus = !_settings.ColorStatus; status.Checked = _settings.ColorStatus; _saveSettings(); RebuildNotes(); }, true);
            status.Checked = _settings.ColorStatus;
            _compareButton = Add("⧉", "Porównanie", "", "Włączone: gdy edytor jest otwarty, skrót zrzutu dokłada drugi zrzut obok albo pod spodem",
                () => { _settings.CompareMode = !_settings.CompareMode; _compareButton.Checked = _settings.CompareMode; _saveSettings(); }, true);
            _compareButton.Checked = _settings.CompareMode;
            labels = Add("💡", "Opisy", "F1", "Opisy (F1): napisy na przyciskach i podpowiedzi pod obrazem. Wyłącz, gdy znasz już skróty.",
                ToggleLabels, true);
            labels.Checked = !_settings.HideLabels;
            _labelsButton = labels;
            return ts;
        }

        /// <summary>Włącznik „Opisy”: napisy na przyciskach i pasek podpowiedzi albo same ikony (więcej miejsca).</summary>
        void ToggleLabels()
        {
            _settings.HideLabels = !_settings.HideLabels; _saveSettings();
            BarButton.ShowLabels = !_settings.HideLabels;
            _labelsButton.Checked = !_settings.HideLabels;
            foreach (var b in _barButtons) b.Relabel();
            _hint.Visible = !_settings.HideLabels;
            UpdateHint();
        }

        // ---------- szybkie podpowiedzi ----------

        void UpdateHint()
        {
            if (_hint == null || _settings.HideLabels) return;
            string t;
            int sel = _canvas.Selected;
            if (sel >= 0 && sel < _canvas.Items.Count)
            {
                var a = _canvas.Items[sel];
                t = "Zaznaczone: " + Annotation.KindLabel(a.Kind) + (a.Number > 0 ? " " + a.Number : "")
                    + "   ·   Alt+R / O / G zmienia kolor (status)   ·   prawy przycisk – przesuń   ·   Delete – usuń";
            }
            else if (_canvas.MoveTool) t = "Przesuń: złap znacznik i przeciągnij. Za rogi i końce zmieniasz kształt.";
            else
                switch (_canvas.Tool)
                {
                    case AnnotationKind.Box: t = "Ramka: przeciągnij wokół miejsca. Shift = kwadrat."; break;
                    case AnnotationKind.Arrow: t = "Strzałka: zacznij na wskazanym punkcie, puść tam, gdzie ma stać numer. Shift = co 45°."; break;
                    case AnnotationKind.Step: t = "Numer: kliknij w miejscu – kolejny numer, uwagę wpisz po prawej."; break;
                    case AnnotationKind.Bubble: t = "Dymek: zacznij na wskazanym punkcie, puść tam, gdzie ma stać dymek. Tekst wpisz po prawej."; break;
                    case AnnotationKind.Text: t = "Tekst: kliknij i wpisz krótki napis po prawej."; break;
                    default: t = "Rozmyj: przeciągnij po hasłach i danych osobowych."; break;
                }
            if (sel < 0)
                t += "   ·   Esc w polu uwagi – wróć do rysowania   ·   Enter – kopiuj do AI";
            _hint.Text = t;
        }

        Bitmap ColorDot(string hex, bool selected)
        {
            int n = S(18);
            var bmp = new Bitmap(n, n);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using (var b = new SolidBrush(Renderer.C(hex))) g.FillEllipse(b, 1, 1, n - 3, n - 3);
                using (var p = new Pen(selected ? Color.White : Color.FromArgb(120, 255, 255, 255), selected ? S(2) : 1)) g.DrawEllipse(p, 1, 1, n - 3, n - 3);
            }
            return bmp;
        }

        void SetColor(string hex)
        {
            _canvas.ColorHex = hex; _settings.LastColor = hex;
            foreach (var b in _colorButtons) b.Image = ColorDot((string)b.Tag, (string)b.Tag == hex);
        }

        void SetTool(AnnotationKind k)
        {
            _canvas.Tool = k; _canvas.MoveTool = false; _canvas.Cursor = Cursors.Cross;
            if (_moveButton != null) _moveButton.Checked = false;
            foreach (var kv in _toolButtons) kv.Value.Checked = kv.Key == k;
            UpdateHint();
        }

        void SetMove()
        {
            _canvas.MoveTool = true; _canvas.Cursor = Cursors.Default;
            _moveButton.Checked = true;
            foreach (var kv in _toolButtons) kv.Value.Checked = false;
            UpdateHint();
        }

        public Bitmap Image => _canvas.Image;
        public double Dpi => _dpi;
        public string CurrentFile => _files != null && _index >= 0 && _index < _files.Count ? _files[_index] : null;

        /// <summary>Przeglądarka: strzałki ← → przełączają zdjęcia z listy (np. zrzuty z telefonu).</summary>
        /// <summary>Zapisany wcześniej zrzut otwarty do poprawy (null = nowe zdjęcie).</summary>
        public Snip Existing { get; private set; }

        /// <summary>Wczytuje znaczniki zapisanego zrzutu: można zmienić kolor/status, przesunąć, dopisać uwagę.</summary>
        public void ApplyExisting(Snip snip)
        {
            Existing = snip;
            if (snip == null) return;
            _canvas.Items = snip.Annotations ?? new List<Annotation>();
            _title.Text = snip.Title ?? "";
            if ((int)snip.Kind >= 0 && (int)snip.Kind < _kind.Items.Count) _kind.SelectedIndex = (int)snip.Kind;
            if (snip.Parts != null && snip.Parts.Count > 1) { _parts.Clear(); _parts.AddRange(snip.Parts); _sideBySide = snip.PartsSideBySide; }
            _canvas.Selected = -1;
            RebuildNotes(); _canvas.Invalidate();
            Text = Brand.Id + " – poprawa: " + (snip.FileName ?? "");
        }

        public void EnableBrowse(List<string> files, int index, Func<string, Loaded> loader, Func<string> autosave)
        {
            _files = files; _index = index; _loader = loader; _autosave = autosave;
            UpdateBrowseTitle();
        }

        void UpdateBrowseTitle()
        {
            if (CurrentFile == null) return;
            Text = Brand.Id + " – " + System.IO.Path.GetFileName(CurrentFile) + "  (" + (_index + 1) + "/" + _files.Count + ", ← → zmienia zdjęcie)";
        }

        void Step(int delta)
        {
            if (_files == null || _files.Count == 0) return;
            int next = _index + delta;
            if (next < 0 || next >= _files.Count) return;
            // bez pytania: uwagi zapisują się same
            if (!KeepNotes()) return;
            Loaded img;
            try { img = _loader(_files[next]); }
            catch (Exception ex) { MessageBox.Show(this, "Nie da się otworzyć: " + ex.Message, Brand.Id); return; }
            _index = next;
            var old = _canvas.Image;
            _canvas.Items = new List<Annotation>(); _canvas.Selected = -1; _undo.Clear(); _redo.Clear();
            _canvas.SetImage(img.Image);
            old.Dispose();          // w trybie przeglądania wszystkie obrazy należą do edytora
            _ownsImage = true;
            _dpi = img.Dpi; _canvas.Unit = Math.Max(1.0, _dpi);
            _parts.Clear(); _parts.Add(System.IO.Path.GetFileName(_files[next]));
            _title.Text = "";
            _agent = AgentSize.Target(img.Image.Width, img.Image.Height, _dpi, _settings.MaxLongEdge, _settings.MaxPixels);
            Existing = null;
            RebuildNotes(); UpdateBrowseTitle();
            if (img.Existing != null) ApplyExisting(img.Existing);
            _canvas.Focus();
        }

        bool KeepNotes()
        {
            if (_files == null || _canvas.Items.Count == 0) return true;
            try { _autosave?.Invoke(); return true; }
            catch (Exception ex) { MessageBox.Show(this, "Nie zapisano uwag: " + ex.Message, Brand.Id); return false; }
        }

        /// <summary>Przycina obraz do obszaru wokół znaczników (z marginesem).</summary>
        void Trim()
        {
            var img = _canvas.Image;
            var boxes = _canvas.Items.Select(a => { var r = Renderer.Bounds(a, _canvas.Unit); return new TrimPlan.Box(r.X, r.Y, r.Width, r.Height); });
            var plan = TrimPlan.Plan(boxes, img.Width, img.Height, (int)(40 * _canvas.Unit));
            if (plan == null) { _tokens.Text = "Nie ma czego przycinać – najpierw zaznacz coś na obrazku.\n" + _tokens.Text.Split('\n').Last(); return; }
            var b = plan.Value;
            var cut = img.Clone(new Rectangle(b.X, b.Y, b.W, b.H), img.PixelFormat);
            TrimPlan.Shift(_canvas.Items, b.X, b.Y);
            _undo.Clear(); _redo.Clear(); // cofanie po przycięciu dotyczyłoby starych współrzędnych
            _canvas.SetImage(cut);
            if (_ownsImage) img.Dispose();
            _ownsImage = true;
            _agent = AgentSize.Target(cut.Width, cut.Height, _dpi, _settings.MaxLongEdge, _settings.MaxPixels);
            UpdateTokens();
        }

        /// <summary>Porównanie: dokłada drugi zrzut obok albo pod spodem (co lepiej wypełni ekran).</summary>
        public void Append(Bitmap second, string source)
        {
            var first = _canvas.Image;
            var view = _canvas.ClientSize;
            var p = Compose.Place(first.Width, first.Height, second.Width, second.Height, Math.Max(200, view.Width), Math.Max(200, view.Height));
            var combined = new Bitmap(p.Width, p.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(combined))
            {
                g.Clear(Color.White);
                g.DrawImageUnscaled(first, 0, 0);
                g.DrawImageUnscaled(second, p.X2, p.Y2);
                using (var pen = new Pen(Color.FromArgb(150, 150, 158), 2) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash })
                {
                    if (p.SideBySide) g.DrawLine(pen, p.X2 - Compose.Gap / 2, 0, p.X2 - Compose.Gap / 2, p.Height);
                    else g.DrawLine(pen, 0, p.Y2 - Compose.Gap / 2, p.Width, p.Y2 - Compose.Gap / 2);
                }
            }
            if (_parts.Count == 1) _sideBySide = p.SideBySide; // przy 3+ częściach opis i tak numeruje
            _parts.Add(source ?? "");
            _canvas.SetImage(combined);
            if (_ownsImage) first.Dispose();
            _ownsImage = true;
            _agent = AgentSize.Target(combined.Width, combined.Height, _dpi, _settings.MaxLongEdge, _settings.MaxPixels);
            Text = Brand.Id + " – porównanie (" + _parts.Count + " zrzuty)";
            UpdateTokens();
        }

        // ---------- panel boczny ----------

        Control BuildSidePanel()
        {
            int pad = S(14);
            var side = new Panel { Dock = DockStyle.Right, Width = S(380), Padding = new Padding(pad, S(10), pad, pad), BackColor = SideBg };
            Label L(string t) => new Label { Text = t, Dock = DockStyle.Top, Height = S(30), Padding = new Padding(0, S(8), 0, 0), Font = UiFont(9.5f, FontStyle.Bold), ForeColor = Color.FromArgb(70, 70, 76) };

            FillProjects();
            _project.SelectedIndexChanged += OnProjectChanged;
            foreach (SnipKind k in Enum.GetValues(typeof(SnipKind))) _kind.Items.Add(Snip.KindLabel(k));
            _kind.SelectedIndex = 0;
            _project.Font = _kind.Font = _title.Font = UiFont(10.5f);

            var top = new Panel { Dock = DockStyle.Top, Height = S(3 * 30 + 3 * 34 + 6) };
            // Dock = Top układa od dołu, więc dodajemy w odwrotnej kolejności
            top.Controls.Add(_title); top.Controls.Add(L("O co chodzi (jedno zdanie)"));
            top.Controls.Add(_kind); top.Controls.Add(L("Typ"));
            top.Controls.Add(_project); top.Controls.Add(L("Projekt (zeszyt)"));

            int bw = S(380) - 2 * pad;
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = S(54 + 4 * 44 + 16), FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(0, S(8), 0, 0) };
            Button B(string text, string key, OutputMode m, bool main = false)
            {
                var b = new RoundButton
                {
                    Text = text, Shortcut = key, Main = main, UiScale = _s,
                    Width = bw, Height = S(main ? 48 : 38), Margin = new Padding(0, S(3), 0, S(3)),
                    Font = UiFont(main ? 11f : 10f, main ? FontStyle.Bold : FontStyle.Regular),
                };
                b.Click += (s, e) => Finish(m);
                return b;
            }
            buttons.Controls.Add(B("➤  Kopiuj do modelu AI", "Enter", OutputMode.Chat, true));
            buttons.Controls.Add(B("▣  Tylko obraz", "Shift+Enter", OutputMode.ImageOnly));
            buttons.Controls.Add(B("@  Ścieżka dla agenta AI", "Ctrl+Enter", OutputMode.ClaudeCode));
            buttons.Controls.Add(B("✉  Dla ludzi: Teams, mail", "Ctrl+Shift+Enter", OutputMode.People));
            buttons.Controls.Add(B("⤓  Tylko zapisz", "Ctrl+S", OutputMode.SaveOnly));
            var tip = new ToolTip();
            foreach (Control c in buttons.Controls) tip.SetToolTip(c, Tips(((RoundButton)c).Shortcut));

            _size = new Segmented
            {
                Dock = DockStyle.Bottom, Height = S(52), UiScale = _s, Font = UiFont(10f), DetailFont = UiFont(8.5f),
                Selected = _settings.AgentSizeOnClipboard ? 0 : 1,
            };
            _size.Changed += i => { _settings.AgentSizeOnClipboard = i == 0; _saveSettings(); UpdateTokens(); };
            new ToolTip().SetToolTip(_size, "Rozmiar obrazu, który trafi do schowka. Zrzut zawsze zapisuje się w pełnej rozdzielczości – wybierasz tutaj, w ostatniej chwili.\nMniejszy (zalecany): mniej tokenów. Pełny: drobny tekst.");
            var sizeLabel = new Label { Text = "Obraz dla AI (wybór zapamiętany)", Dock = DockStyle.Bottom, Height = S(26), Padding = new Padding(0, S(6), 0, 0), Font = UiFont(9.5f, FontStyle.Bold), ForeColor = Color.FromArgb(70, 70, 76) };
            _tokens.Height = S(48);
            _tokens.Font = UiFont(9f);
            _tokens.Padding = new Padding(0, S(6), 0, 0);

            side.Controls.Add(_notes);
            side.Controls.Add(L("Uwagi 1, 2, 3…  (Esc – wróć do rysowania)"));
            side.Controls.Add(top);
            side.Controls.Add(_tokens);
            side.Controls.Add(sizeLabel);
            side.Controls.Add(_size);
            side.Controls.Add(buttons);
            RebuildNotes();
            return side;
        }

        static string Tips(string key)
        {
            switch (key)
            {
                case "Enter": return "Zapisuje zrzut i kopiuje obraz + tekst uwag. Wklej Ctrl+V w czacie AI (Claude, ChatGPT…).";
                case "Shift+Enter": return "Kopiuje sam obraz ze znacznikami, bez tekstu.";
                case "Ctrl+Enter": return "Kopiuje @ścieżkę do pliku + uwagi – dla agenta AI w terminalu (np. Claude Code).";
                case "Ctrl+Shift+Enter": return "Obraz z legendą uwag pod spodem – dla ludzi (Teams, mail).";
                default: return "Tylko zapisuje zrzut i opis w folderze, nic nie kopiuje.";
            }
        }

        void FillProjects()
        {
            _project.Items.Clear();
            _project.Items.Add(NoProject);
            foreach (var p in _settings.Projects.Where(p => !p.Archived)) _project.Items.Add(p.Name);
            _project.Items.Add(NewProject);
            int i = _project.Items.IndexOf(_settings.ActiveProject ?? "");
            _project.SelectedIndex = i > 0 ? i : 0;
        }

        void OnProjectChanged(object sender, EventArgs e)
        {
            var sel = _project.SelectedItem as string;
            if (sel == NewProject)
            {
                string name = Ask.Text(this, "Nowy projekt", "Nazwa projektu (zeszytu), np. nuc-portal:");
                if (!string.IsNullOrWhiteSpace(name))
                {
                    if (_settings.Find(name) == null) _settings.Projects.Add(new Project { Name = name.Trim() });
                    else _settings.Find(name).Archived = false;
                    _settings.ActiveProject = _settings.Find(name).Name;
                }
                _project.SelectedIndexChanged -= OnProjectChanged;
                FillProjects();
                _project.SelectedIndexChanged += OnProjectChanged;
            }
            else _settings.ActiveProject = sel == NoProject ? "" : sel;
            _saveSettings();
        }

        void RebuildNotes()
        {
            UpdateHint();
            _notes.SuspendLayout();
            _notes.Controls.Clear();
            Numbering.Renumber(_canvas.Items);
            for (int i = 0; i < _canvas.Items.Count; i++)
            {
                var a = _canvas.Items[i];
                if (a.Number == 0 && a.Kind != AnnotationKind.Text && (!a.IsShape || string.IsNullOrWhiteSpace(a.Note))) continue;
                int idx = i;
                int rowW = S(380) - S(28) - SystemInformation.VerticalScrollBarWidth;
                var row = new Panel { Width = rowW, Height = S(36), Margin = new Padding(0, S(2), 0, S(2)) };
                var lbl = new Label
                {
                    Text = (a.Number > 0 ? a.Number + "." : "•") + " " + (_settings.ColorStatus && Palette.Status(a.Color) != null ? Palette.Status(a.Color) : Annotation.KindLabel(a.Kind)),
                    AutoSize = false, Width = S(96), Height = S(30), Top = S(5), Left = 0,
                    ForeColor = Renderer.C(a.Color), Font = UiFont(10f, FontStyle.Bold),
                };
                var tb = new TextBox { Text = a.Note, Left = S(98), Top = S(3), Width = rowW - S(98) - S(34), Tag = idx, BorderStyle = BorderStyle.FixedSingle, Font = UiFont(10.5f) };
                tb.TextChanged += (s, e) => { a.Note = tb.Text; if (a.Kind == AnnotationKind.Bubble || a.Kind == AnnotationKind.Text || a.IsShape) _canvas.Invalidate(); UpdateTokens(); };
                tb.Enter += (s, e) => { _canvas.Selected = idx; _canvas.Invalidate(); UpdateHint(); };
                var del = new Button { Text = "×", Left = rowW - S(30), Top = S(2), Width = S(30), Height = S(30), TabStop = false, FlatStyle = FlatStyle.Flat, Font = UiFont(11f), ForeColor = Color.FromArgb(120, 120, 128), Cursor = Cursors.Hand };
                del.FlatAppearance.BorderSize = 0;
                del.Click += (s, e) => { Snapshot(); _canvas.Items.RemoveAt(idx); _canvas.Selected = -1; RebuildNotes(); _canvas.Invalidate(); };
                row.Controls.Add(lbl); row.Controls.Add(tb); row.Controls.Add(del);
                _notes.Controls.Add(row);
            }
            if (_notes.Controls.Count == 0)
                _notes.Controls.Add(new Label
                {
                    Text = "Narysuj na obrazku ramkę, strzałkę, numer albo dymek – tu pojawi się pole na uwagę.",
                    AutoSize = false, Width = S(330), Height = S(60), ForeColor = Color.FromArgb(120, 120, 128), Font = UiFont(10f),
                });
            _notes.ResumeLayout();
            UpdateTokens();
        }

        void FocusNote(int index)
        {
            foreach (Control row in _notes.Controls)
                foreach (Control c in row.Controls)
                    if (c is TextBox tb && (int)tb.Tag == index) { tb.Focus(); return; }
            _canvas.Focus(); // np. rozmycie nie ma pola
        }

        void UpdateTokens()
        {
            var s = BuildSnip();
            // pełna rozdzielczość: model i tak zmniejsza duże obrazy, więc liczymy z jego limitu
            var size = _settings.AgentSizeOnClipboard ? _agent : AgentSize.Target(_canvas.Image.Width, _canvas.Image.Height, 1.0, _settings.MaxLongEdge, _settings.MaxPixels);
            int img = AgentSize.Tokens(size.Width, size.Height), txt = AgentSize.TextTokens(Prompt.ForChat(s));
            int fw = _canvas.Image.Width, fh = _canvas.Image.Height;
            bool same = _agent.Width == fw && _agent.Height == fh;
            if (_size != null)
            {
                _size.Titles = new[] { "Mniejszy", "Pełny" };
                _size.Details = new[] { _agent + " · ≈" + AgentSize.Tokens(_agent.Width, _agent.Height) + " tok.",
                                        same ? "bez różnicy" : fw + "×" + fh + " · ≈" + AgentSize.Tokens(fw, fh) + " tok." };
                _size.Selected = _settings.AgentSizeOnClipboard ? 0 : 1;
                _size.Invalidate();
            }
            _tokens.Text = "Razem dla AI ≈ " + (img + txt) + " tok.  (obraz ≈ " + img + ", tekst ≈ " + txt + ")\n"
                           + (same ? "Przy tym zrzucie nie ma czego zmniejszać (ekran 100%, mały wycinek)."
                                   : "Pełny = więcej szczegółów (drobny tekst), ale więcej tokenów.");
        }

        public Snip BuildSnip() => new Snip
        {
            Kind = _kind.SelectedIndex < 0 ? SnipKind.Fix : (SnipKind)_kind.SelectedIndex,
            Title = _title.Text.Trim(),
            Project = _settings.ActiveProject ?? "",
            Width = _canvas.Image.Width, Height = _canvas.Image.Height,
            AgentWidth = _agent.Width, AgentHeight = _agent.Height,
            Annotations = _canvas.Items,
            Parts = _parts.Count > 1 ? new List<string>(_parts) : new List<string>(),
            PartsSideBySide = _sideBySide,
            ColorStatus = _settings.ColorStatus,
            Context = _settings.Find(_settings.ActiveProject ?? "")?.Context ?? "",
        };

        // ---------- cofanie i klawisze ----------

        void Snapshot() { _undo.Push(Json.Write(_canvas.Items)); _redo.Clear(); }

        void Undo() => Swap(_undo, _redo);
        void Redo() => Swap(_redo, _undo);

        /// <summary>Cofnij (Ctrl+Z) / ponów (Ctrl+Y): stan znaczników razem z uwagami.</summary>
        void Swap(Stack<string> from, Stack<string> to)
        {
            if (from.Count == 0) return;
            to.Push(Json.Write(_canvas.Items));
            _canvas.Items = Json.Read<List<Annotation>>(from.Pop()) ?? new List<Annotation>();
            _canvas.Selected = -1;
            RebuildNotes();
            _canvas.Invalidate();
            _canvas.Focus();
        }

        void Finish(OutputMode m) { Mode = m; DialogResult = DialogResult.OK; }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            var combo = ActiveControl as ComboBox;
            bool dropped = combo != null && combo.DroppedDown;
            bool typing = ActiveControl is TextBox;

            // kolory z klawiatury: Alt+R/O/G/B/K (działa też podczas pisania uwagi)
            if ((keyData & Keys.Modifiers) == Keys.Alt)
            {
                string hex = Palette.ForKey((char)(keyData & Keys.KeyCode));
                if (hex != null) { RecolorSelectedOr(hex); return true; }
            }
            if (!dropped)
            {
                switch (keyData)
                {
                    case Keys.Enter: Finish(OutputMode.Chat); return true;
                    case Keys.Shift | Keys.Enter: Finish(OutputMode.ImageOnly); return true;
                    case Keys.Control | Keys.Enter: Finish(OutputMode.ClaudeCode); return true;
                    case Keys.Control | Keys.Shift | Keys.Enter: Finish(OutputMode.People); return true;
                    case Keys.Control | Keys.S: Finish(OutputMode.SaveOnly); return true;
                    case Keys.Control | Keys.N: if (KeepNotes()) { NewRequested = true; DialogResult = DialogResult.Cancel; } return true;
                    case Keys.F1: ToggleLabels(); return true;
                    case Keys.Escape:
                        // Esc w polu uwagi = wróć do rysowania (litery R/A/N/V… znów są narzędziami)
                        if (typing) { _canvas.Focus(); return true; }
                        if (_canvas.Items.Count == 0 || MessageBox.Show(this, "Zamknąć bez zapisu?", Brand.Id, MessageBoxButtons.YesNo) == DialogResult.Yes)
                            DialogResult = DialogResult.Cancel;
                        return true;
                }
            }
            // Ctrl+Z / Ctrl+Y zawsze cofa znaczniki – także gdy kursor stoi w polu uwagi (tam ląduje po rysowaniu)
            if (keyData == (Keys.Control | Keys.Z)) { Undo(); return true; }
            if (keyData == (Keys.Control | Keys.Y) || keyData == (Keys.Control | Keys.Shift | Keys.Z)) { Redo(); return true; }
            if (ActiveControl == _canvas)
            {
                switch (keyData)
                {
                    case Keys.Left: Step(-1); return true;
                    case Keys.Right: Step(+1); return true;
                    case Keys.V: SetMove(); return true;
                    case Keys.P: Trim(); return true;
                    case Keys.R: SetTool(AnnotationKind.Box); return true;
                    case Keys.A: SetTool(AnnotationKind.Arrow); return true;
                    case Keys.N: SetTool(AnnotationKind.Step); return true;
                    case Keys.B: SetTool(AnnotationKind.Bubble); return true;
                    case Keys.T: SetTool(AnnotationKind.Text); return true;
                    case Keys.M: SetTool(AnnotationKind.Blur); return true;
                    case Keys.Delete:
                        if (_canvas.Selected >= 0 && _canvas.Selected < _canvas.Items.Count)
                        { Snapshot(); _canvas.Items.RemoveAt(_canvas.Selected); _canvas.Selected = -1; RebuildNotes(); _canvas.Invalidate(); }
                        return true;
                }
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        /// <summary>Kolor z klawiatury: zmienia kolor zaznaczonej adnotacji (np. status) i ustawia go dla następnych.</summary>
        void RecolorSelectedOr(string hex)
        {
            SetColor(hex);
            if (_canvas.Selected >= 0 && _canvas.Selected < _canvas.Items.Count && _canvas.Items[_canvas.Selected].Color != hex)
            {
                Snapshot();
                Recolor.Apply(_canvas.Items, _canvas.Selected, hex);
                _canvas.Invalidate();
                RebuildNotesKeepFocus();
            }
        }

        void RebuildNotesKeepFocus()
        {
            int sel = _canvas.Selected;
            bool hadFocus = ActiveControl is TextBox;
            RebuildNotes();
            _canvas.Selected = sel;
            if (hadFocus) FocusNote(sel);
        }

        protected override void Dispose(bool disposing)
        {
            // obraz złożony w trybie porównania należy do edytora; pierwszy wycinek zwalnia zasobnik
            if (disposing && _ownsImage) _canvas.Image?.Dispose();
            base.Dispose(disposing);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Activate(); Native.SetForegroundWindow(Handle);
            _canvas.Focus();
        }
    }
}
