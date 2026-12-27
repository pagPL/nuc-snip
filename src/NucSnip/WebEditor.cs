using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using NucSnip.Core;

namespace NucSnip
{
    /// <summary>Edytor zrzutu – wspólne wejście dla nowego (WebView2) i starego (WinForms) okna.</summary>
    interface ISnipEditor : IDisposable
    {
        Form Window { get; }
        OutputMode Mode { get; }
        Bitmap Image { get; }
        double Dpi { get; }
        string CurrentFile { get; }
        Snip Existing { get; }
        /// <summary>Czysta kartka: edytor zaczyna od prostokąta, nie od ramki z numerem.</summary>
        bool Blank { set; }
        /// <summary>Po zamknięciu program otwiera czystą kartkę („Nowy”, Ctrl+N).</summary>
        bool NewRequested { get; }
        /// <summary>Kasowanie zapisanych zrzutów (przycisk „Kasuj”).</summary>
        Cleanup Cleanup { set; }
        void ApplyExisting(Snip snip);
        /// <param name="autosave">zapis uwag bieżącego zdjęcia przed przejściem dalej; zwraca tekst do pokazania, błąd = wyjątek</param>
        void EnableBrowse(List<string> files, int index, Func<string, Loaded> loader, Func<string> autosave);
        void Append(Bitmap second, string source);
        Snip BuildSnip();
        DialogResult ShowDialog();
        /// <summary>Na czas zrzutu porównawczego okno znika z ekranu, ale zostaje otwarte.</summary>
        void HideForCapture(bool hide);
    }

    static class Editors
    {
        /// <summary>Nowy edytor, gdy w Windows jest WebView2 (Edge); inaczej stary – program działa zawsze.</summary>
        public static ISnipEditor Create(bool classic, Bitmap image, double dpi, string source, Settings settings, Action save)
        {
            if (!classic && Wv2.Available && !WebEditorForm.Broken)
            {
                try { return WebEditorForm.Open(image, dpi, source, settings, save); }
                catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
            }
            return new EditorForm(image, dpi, source, settings, save);
        }

        /// <summary>Okno edytora przygotowane w tle od startu – po zrzucie otwiera się od razu.</summary>
        public static void Prewarm()
        {
            try { if (Wv2.Available) WebEditorForm.Warm(); } catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
        }
    }

    /// <summary>
    /// WebView2 wbudowany w exe: biblioteki .NET ładowane z zasobów, WebView2Loader.dll rozpakowany raz do %LOCALAPPDATA%.
    /// Sam silnik (Edge WebView2 Runtime) jest w Windows 10/11.
    /// </summary>
    static class Wv2
    {
        static bool? _available;
        static string Root => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Brand.Id);

        public static void Install()
        {
            AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
            {
                string name = new AssemblyName(e.Name).Name;
                // rozpoznawanie tekstu: kompilujemy z nowszym opisem tej biblioteki, a Windows ma swoją – bierzemy tę z Windows
                if (name == "System.Runtime.WindowsRuntime" && !e.Name.Contains("Version=4.0.0.0"))
                    return Assembly.Load("System.Runtime.WindowsRuntime, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089");
                string res = name == "Microsoft.Web.WebView2.Core" ? "wv2.core.dll" : name == "Microsoft.Web.WebView2.WinForms" ? "wv2.winforms.dll" : null;
                if (res == null) return null;
                using (var st = Assembly.GetExecutingAssembly().GetManifestResourceStream(res))
                {
                    if (st == null) return null;
                    using (var ms = new MemoryStream()) { st.CopyTo(ms); return Assembly.Load(ms.ToArray()); }
                }
            };
        }

        public static bool Available
        {
            get
            {
                if (_available == null)
                {
                    try { _available = Check(); }
                    catch { _available = false; }
                }
                return _available.Value;
            }
        }

        static bool Check()
        {
            if (Environment.GetEnvironmentVariable("NUCSNIP_STARY_EDYTOR") == "1") return false;
            string arch = Environment.Is64BitProcess
                ? (System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture == System.Runtime.InteropServices.Architecture.Arm64 ? "arm64" : "x64")
                : "x86";
            var asm = Assembly.GetExecutingAssembly();
            string dir = Path.Combine(Root, "wv2-" + asm.GetName().Version + "-" + arch);
            string dll = Path.Combine(dir, "WebView2Loader.dll");
            if (!File.Exists(dll))
            {
                using (var st = asm.GetManifestResourceStream("wv2.loader." + arch + ".dll"))
                {
                    if (st == null) return false;
                    Directory.CreateDirectory(dir);
                    string tmp = dll + ".tmp";
                    using (var f = File.Create(tmp)) st.CopyTo(f);
                    File.Move(tmp, dll);
                }
            }
            return Probe(dir);
        }

        // osobna metoda: typy WebView2 ładują się dopiero tu (po Install)
        static bool Probe(string dir)
        {
            CoreWebView2Environment.SetLoaderDllFolderPath(dir);
            return !string.IsNullOrEmpty(CoreWebView2Environment.GetAvailableBrowserVersionString());
        }

        public static string DataFolder => Path.Combine(Root, "WebView2");
        public static Task<CoreWebView2Environment> Env() => Wv2Env.Get();
    }

    /// <summary>Osobna klasa: pole z typem WebView2 nie może być w Wv2, bo Wv2.Install działa, zanim biblioteki są dostępne.</summary>
    static class Wv2Env
    {
        static Task<CoreWebView2Environment> _env;
        public static Task<CoreWebView2Environment> Get() => _env ?? (_env = CoreWebView2Environment.CreateAsync(null, Wv2.DataFolder));
    }

#pragma warning disable CS0649 // pola wypełnia DataContractJsonSerializer
    [DataContract]
    sealed class WebMsg
    {
        [DataMember] public string t = "";
        [DataMember] public string mode = "";
        [DataMember] public string title = "";
        [DataMember] public string project = "";
        [DataMember] public string key = "";
        [DataMember] public string value = "";
        [DataMember] public string name = "";
        [DataMember] public int kind;
        [DataMember] public int dir;
        [DataMember] public bool images;  // przy „delete”: true = obrazy, false = pliki .md
        [DataMember] public bool dirty;   // przy „step”, „new” i „delete”: uwagi zmienione od wczytania zdjęcia
        [DataMember] public List<Annotation> annotations;
        [DataMember] public bool original;   // dołącz zrzut bez oznaczeń (tylko ten zrzut)
        [DataMember] public bool textOnly;   // do AI idzie sam tekst ze zrzutu (tylko ten zrzut)
        [DataMember] public int id;          // przy „redact”: numer prośby, wraca w odpowiedzi
        [DataMember] public int[] pad;   // dodane białe miejsce wokół zrzutu: lewo, góra, prawo, dół
    }
#pragma warning restore CS0649

    /// <summary>Nowy edytor: strona HTML (web/editor.html) w WebView2. Zrzut, schowek i pliki zostają w C#.</summary>
    sealed class WebEditorForm : Form, ISnipEditor
    {
        static WebEditorForm _pool;
        public static bool Broken;

        readonly WebView2 _web;
        bool _ready;
        string _pending;
        Settings _settings; Action _save;
        Bitmap _image; bool _ownsImage; double _dpi;
        Bitmap _base; int[] _pad = new int[4];   // zrzut bez dodanego tła; _image = _base + _pad
        AgentSize.Size _agent;
        readonly List<string> _parts = new List<string>();
        bool _sideBySide = true;
        List<Annotation> _items = new List<Annotation>();
        int _kind; string _title = ""; bool _original, _textOnly;
        OcrPage _page; Bitmap _pageOf; string _pageLayers;   // rozpoznany tekst i to, z czego go czytano
        int _session; bool _finishing;
        List<string> _files; int _index; Func<string, Loaded> _loader; Func<string> _autosave;
        byte[] _imgBytes; int _imgVer;

        public Form Window => this;
        public OutputMode Mode { get; private set; }
        public Snip Existing { get; private set; }
        public bool Blank { private get; set; }
        public bool NewRequested { get; private set; }
        public Cleanup Cleanup { private get; set; }
        public Bitmap Image => _image;
        public double Dpi => _dpi;
        public string CurrentFile => _files != null && _index >= 0 && _index < _files.Count ? _files[_index] : null;

        public static void Warm() { if (_pool == null || _pool.IsDisposed) _pool = new WebEditorForm(); }

        public static WebEditorForm Open(Bitmap image, double dpi, string source, Settings settings, Action save)
        {
            Warm();
            _pool.Reset(image, dpi, source, settings, save);
            return _pool;
        }

        WebEditorForm()
        {
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Brand.CanvasBg;
            ShowInTaskbar = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            _web = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = Brand.CanvasBg };
            Controls.Add(_web);
            var h = Handle;            // uchwyt bez pokazywania okna – WebView2 startuje w tle
            var hw = _web.Handle;
            InitWeb();
        }

        async void InitWeb()
        {
            try
            {
                var env = await Wv2.Env();
                await _web.EnsureCoreWebView2Async(env);
                var cw = _web.CoreWebView2;
                var st = cw.Settings;
                st.AreBrowserAcceleratorKeysEnabled = false;   // bez F5, Ctrl+R, Ctrl+P, Ctrl+F przeglądarki
                st.IsZoomControlEnabled = false;               // Ctrl+kółko = powiększenie obrazu w edytorze
                st.IsStatusBarEnabled = false;
                st.AreDevToolsEnabled = Environment.GetEnvironmentVariable("NUCSNIP_DEVTOOLS") == "1";
                st.IsPinchZoomEnabled = false;
                cw.AddWebResourceRequestedFilter("https://snip.local/*", CoreWebView2WebResourceContext.All);
                cw.WebResourceRequested += Serve;
                cw.WebMessageReceived += OnMessage;
                cw.ProcessFailed += (s, e) => { _ready = false; if (Visible) Fail("silnik edytora przestał działać"); };
                cw.Navigate("https://snip.local/editor.html");
            }
            catch (Exception ex) { Fail(ex.Message); }
        }

        void Fail(string why)
        {
            Broken = true;
            if (Visible) { MessageBox.Show(this, "Nowy edytor nie działa (" + why + "). Następny zrzut otworzy się w prostym edytorze.", Brand.Id); DialogResult = DialogResult.Cancel; }
        }

        void Serve(object sender, CoreWebView2WebResourceRequestedEventArgs e)
        {
            var uri = new Uri(e.Request.Uri);
            Stream body = null; string type = null;
            if (uri.AbsolutePath == "/editor.html")
            {
                body = Assembly.GetExecutingAssembly().GetManifestResourceStream("editor.html"); type = "text/html; charset=utf-8";
            }
            else if (uri.AbsolutePath == "/img" && _imgBytes != null)
            {
                body = new MemoryStream(_imgBytes, false); type = "image/bmp";
            }
            var env = _web.CoreWebView2.Environment;
            e.Response = body == null
                ? env.CreateWebResourceResponse(null, 404, "Not Found", "")
                : env.CreateWebResourceResponse(body, 200, "OK", "Content-Type: " + type + "\r\nCache-Control: no-store");
        }

        // ---------- stan ----------

        void Reset(Bitmap image, double dpi, string source, Settings settings, Action save)
        {
            _settings = settings; _save = save;
            _session++; _finishing = false; _page = null; _pageOf = null;
            _image = _base = image; _ownsImage = false; _pad = new int[4]; _dpi = dpi;
            _parts.Clear(); _parts.Add(source ?? ""); _sideBySide = true;
            _items = new List<Annotation>(); _kind = 0; _title = ""; _original = _textOnly = false;
            _files = null; _index = -1; _loader = null; _autosave = null;
            Existing = null; Mode = OutputMode.Chat; Blank = NewRequested = false; Cleanup = null;
            _agent = AgentSize.Target(image.Width, image.Height, dpi, settings.MaxLongEdge, settings.MaxPixels);
            Text = Brand.Id + " – " + (string.IsNullOrWhiteSpace(source) ? "zrzut" : source);
            ApplyTheme();
            Place(image.Width, image.Height);
            DialogResult = DialogResult.None;
        }

        /// <summary>Belka okna i tło pod stroną w kolorze motywu (stronę maluje editor.html).</summary>
        void ApplyTheme()
        {
            BackColor = _settings.LightTheme ? Brand.SideBg : Brand.CanvasBg;
            _web.DefaultBackgroundColor = BackColor;
            Theme.Light = _settings.LightTheme;
            Native.ThemeFrame(Handle, !Theme.Light, Theme.Bar);
        }

        /// <summary>Pełny ekran, jeśli ostatnio był; inaczej okno na miarę zrzutu (+ pasek i panel), w granicach ekranu.</summary>
        void Place(int imgW, int imgH)
        {
            var scr = Screen.FromPoint(Cursor.Position);
            var wa = scr.WorkingArea;
            WindowState = FormWindowState.Normal;
            StartPosition = FormStartPosition.Manual;
            if (_settings.EditorMaximized) { Bounds = wa; WindowState = FormWindowState.Maximized; return; }
            double s = Math.Max(1.0, Native.ScaleAt(Cursor.Position));
            var frame = SizeFromClientSize(new Size(100, 100)) - new Size(100, 100);   // ramka i belka tytułu
            int w = imgW + (int)((380 + 92 + 44 + 2) * s) + frame.Width;
            int h = imgH + (int)((54 + 38 + 44) * s) + frame.Height;
            w = Math.Min(wa.Width, Math.Max((int)(1000 * s), w));
            h = Math.Min(wa.Height, Math.Max((int)(700 * s), h));
            Bounds = new Rectangle(wa.X + (wa.Width - w) / 2, wa.Y + (wa.Height - h) / 2, w, h);
        }

        public void ApplyExisting(Snip snip)
        {
            Existing = snip;
            if (snip == null) return;
            _items = snip.Annotations ?? new List<Annotation>();
            _title = snip.Title ?? "";
            _kind = (int)snip.Kind;
            _original = snip.WithOriginal; _textOnly = snip.TextOnly;
            if (snip.Parts != null && snip.Parts.Count > 1) { _parts.Clear(); _parts.AddRange(snip.Parts); _sideBySide = snip.PartsSideBySide; }
            Text = Brand.Id + " – poprawa: " + (snip.FileName ?? "");
        }

        public void EnableBrowse(List<string> files, int index, Func<string, Loaded> loader, Func<string> autosave)
        {
            _files = files; _index = index; _loader = loader; _autosave = autosave;
            BrowseTitle();
        }

        void BrowseTitle()
        {
            if (CurrentFile != null) Text = Brand.Id + " – " + Path.GetFileName(CurrentFile) + "  (" + (_index + 1) + "/" + _files.Count + ")";
        }

        public Snip BuildSnip() => new Snip
        {
            Kind = Enum.IsDefined(typeof(SnipKind), _kind) ? (SnipKind)_kind : SnipKind.Fix,
            Title = (_title ?? "").Trim(),
            Project = _settings.ActiveProject ?? "",
            Width = _image.Width, Height = _image.Height,
            AgentWidth = _agent.Width, AgentHeight = _agent.Height,
            Annotations = _items,
            Parts = _parts.Count > 1 ? new List<string>(_parts) : new List<string>(),
            PartsSideBySide = _sideBySide,
            ColorStatus = _settings.ColorStatus,
            WithOriginal = _original,
            TextOnly = _textOnly,
            // składany zawsze od nowa z bieżących znaczników – to, co rozmyto przed chwilą, już nie wyjdzie w tekście
            OcrText = _textOnly && TextReady ? OcrText.Compose(_page, _items, Math.Max(1.0, _dpi)) : null,
            Context = _settings.Find(_settings.ActiveProject ?? "")?.Context ?? "",
        };

        public new DialogResult ShowDialog()
        {
            Post(InitJson());
            var r = base.ShowDialog();
            if (_settings.EditorMaximized != (WindowState == FormWindowState.Maximized)) { _settings.EditorMaximized = WindowState == FormWindowState.Maximized; _save(); }
            Post("{\"t\":\"clear\"}");
            return r;
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Activate(); Native.SetForegroundWindow(Handle);
            _web.Focus();
        }

        protected override void OnActivated(EventArgs e) { base.OnActivated(e); _web.Focus(); }

        // ---------- wiadomości ----------

        void Post(string json)
        {
            if (_ready && _web.CoreWebView2 != null) _web.CoreWebView2.PostWebMessageAsJson(json);
            else if (json.StartsWith("{\"t\":\"init\"")) _pending = json;
        }

        void OnMessage(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            WebMsg m;
            try { m = Json.Read<WebMsg>(e.WebMessageAsJson); } catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); return; }
            if (m == null) return;
            switch (m.t)
            {
                case "ready":
                    _ready = true;
                    if (_pending != null) { var p = _pending; _pending = null; Post(p); }
                    break;
                case "state": TakeState(m); if (_textOnly) RefreshText(); else PostTokens(); break;
                case "finish":
                    if (_finishing) break;
                    TakeState(m);
                    OutputMode mode;
                    Mode = Enum.TryParse(m.mode, out mode) ? mode : OutputMode.Chat;
                    if (_textOnly && Mode != OutputMode.ImageOnly && Mode != OutputMode.People) FinishText();
                    else if (Visible) DialogResult = DialogResult.OK;
                    break;
                case "redact": TakeState(m); Redact(m.id); break;
                case "cancel": if (Visible) DialogResult = DialogResult.Cancel; break;
                case "setting": Setting(m.key, m.value); break;
                case "newProject":
                    string name = (m.name ?? "").Trim();
                    if (name.Length > 0)
                    {
                        var pr = _settings.Find(name);
                        if (pr == null) _settings.Projects.Add(new Project { Name = name });
                        else pr.Archived = false;
                        _settings.ActiveProject = _settings.Find(name).Name;
                        _save();
                    }
                    break;
                case "trim": TakeState(m); Trim(); break;
                case "step": TakeState(m); Step(m.dir, m.dirty); break;
                case "new": TakeState(m); if (KeepNotes(m.dirty, out _)) CloseForNew(); break;
                case "cleanup": PostCleanup(); break;
                case "delete":
                    TakeState(m);
                    int session = _session;
                    BeginInvoke((Action)(() => { if (session == _session && Visible) Delete(m.images, m.dirty); }));   // Windows może o coś zapytać – nie w trakcie wiadomości
                    break;
            }
        }

        void TakeState(WebMsg m)
        {
            if (m.annotations != null) _items = m.annotations;
            Extend(m.pad);
            _kind = m.kind; _title = m.title ?? ""; _original = m.original; _textOnly = m.textOnly;
        }

        void Setting(string key, string value)
        {
            bool on = value == "true";
            switch (key)
            {
                case "lastColor": _settings.LastColor = value; break;
                case "activeProject": _settings.ActiveProject = value ?? ""; break;
                case "agentSmall": _settings.AgentSizeOnClipboard = on; PostTokens(); break;
                case "colorStatus": _settings.ColorStatus = on; PostTokens(); break;
                case "compare": _settings.CompareMode = on; break;
                case "snap": _settings.SnapOff = !on; break;
                case "hops": _settings.HopsOff = !on; break;
                case "light": _settings.LightTheme = on; ApplyTheme(); break;
                case "labels": _settings.HideLabels = !on; break;
                case "autostart":
                    try { TrayApp.Autostart = on; } catch (Exception ex) { Post("{\"t\":\"toast\",\"text\":" + Str("Autostart: " + ex.Message) + "}"); }
                    return;
                default: return;
            }
            _save();
        }

        void PostTokens()
        {
            var s = BuildSnip();
            var size = _settings.AgentSizeOnClipboard ? _agent : AgentSize.Target(_image.Width, _image.Height, 1.0, _settings.MaxLongEdge, _settings.MaxPixels);
            var pair = OriginalView.Pair(size.Width, size.Height);
            int img = _textOnly ? 0 : _original ? AgentSize.Tokens(pair.Width, pair.Height) : AgentSize.Tokens(size.Width, size.Height), txt = AgentSize.TextTokens(Prompt.ForChat(s, _original));
            Post("{\"t\":\"tokens\",\"img\":" + img + ",\"txt\":" + txt + ",\"total\":" + (img + txt) + ",\"agent\":{\"w\":" + _agent.Width + ",\"h\":" + _agent.Height + "}}");
        }

        // ---------- tekst ze zrzutu ----------

        /// <summary>Przeniesione i wycięte kawałki zmieniają to, co jest do przeczytania; rozmycia i znaczniki – nie.</summary>
        string LayerKey() => string.Join(";", _items.Where(a => a.Kind == AnnotationKind.Erase || a.Kind == AnnotationKind.Patch)
            .Select(a => (int)a.Kind + "," + a.A.X + "," + a.A.Y + "," + a.B.X + "," + a.B.Y + "," + (a.Data ?? "").GetHashCode()));

        bool TextReady => _page != null && _image != null && ReferenceEquals(_pageOf, _image) && _pageLayers == LayerKey();

        /// <summary>Czyta tekst ze zrzutu (raz na obraz). false = w tym czasie zrzut się zmienił albo zamknięto edytor.</summary>
        async Task<bool> ReadText()
        {
            if (TextReady) return true;
            int session = _session; var image = _image; string layers = LayerKey();
            if (image == null) return false;
            Ocr.Input input;
            using (var flat = Renderer.Flat(image, _items, Math.Max(1.0, _dpi))) input = Ocr.Prepare(flat, _dpi);
            var page = await Task.Run(() => Ocr.Read(input));
            if (session != _session || !ReferenceEquals(image, _image) || layers != LayerKey()) return false;
            _page = page; _pageOf = image; _pageLayers = layers;
            return true;
        }

        void PostText(string text, string error)
        {
            Post("{\"t\":\"ocr\",\"text\":" + Str(text ?? "") + ",\"error\":" + (error == null ? "null" : Str(error)) + "}");
        }

        static string Why(Exception ex) => "Nie udało się odczytać tekstu: " + ex.Message;

        async void RefreshText()
        {
            int session = _session;
            try
            {
                if (!await ReadText() || !_textOnly) return;   // nowszy stan ma już własne odczytywanie
                PostText(BuildSnip().OcrText, null);
                PostTokens();
            }
            catch (Exception ex) { if (session == _session) PostText(null, Why(ex)); }
        }

        /// <summary>Enter w trybie „tylko tekst”: czeka na odczytanie; bez tekstu nic nie wysyła, bo AI dostałoby pustkę.</summary>
        async void FinishText()
        {
            int session = _session; _finishing = true;
            try
            {
                bool ready = false;
                for (int i = 0; i < 3 && !ready; i++)   // false = zrzut zmienił się w trakcie czytania, więc czytamy nowy
                {
                    ready = await ReadText();
                    if (session != _session || !Visible) return;
                }
                if (!ready) PostText(null, "Nie zdążyłem odczytać tekstu – włącz „Tylko tekst” jeszcze raz albo wyślij obraz.");
                else if (string.IsNullOrWhiteSpace(BuildSnip().OcrText)) PostText(null, "Na tym zrzucie nie widać tekstu – wyślij obraz.");
                else DialogResult = DialogResult.OK;
            }
            catch (Exception ex) { if (session == _session) PostText(null, Why(ex)); }
            finally { if (session == _session) _finishing = false; }
        }

        /// <summary>Szuka e-maili i telefonów; rozmycia stawia edytor, więc Ctrl+Z i poprawki działają jak zwykle.</summary>
        async void Redact(int id)
        {
            int session = _session;
            string head = "{\"t\":\"redact\",\"id\":" + id;
            try
            {
                bool ready = await ReadText();
                if (session != _session) return;
                if (!ready) { Post(head + ",\"error\":" + Str("Zrzut zmienił się w trakcie szukania – kliknij jeszcze raz.") + "}"); return; }
                var hits = Pii.Find(_page, Math.Max(1.0, _dpi));
                Post(head + ",\"error\":null,\"mails\":" + hits.Count(h => h.Kind == Pii.Kind.Mail) + ",\"phones\":" + hits.Count(h => h.Kind == Pii.Kind.Phone)
                     + ",\"rects\":[" + string.Join(",", hits.Select(h => "[" + h.X + "," + h.Y + "," + h.W + "," + h.H + "]")) + "]}");
            }
            catch (Exception ex) { if (session == _session) Post(head + ",\"error\":" + Str(Why(ex)) + "}"); }
        }

        // ---------- obraz ----------

        void SetImage(Bitmap img)
        {
            if (!ReferenceEquals(_image, _base)) _image?.Dispose();
            if (_ownsImage && _base != null && !ReferenceEquals(img, _base)) _base.Dispose();
            _image = _base = img; _ownsImage = true; _pad = new int[4];
            _agent = AgentSize.Target(img.Width, img.Height, _dpi, _settings.MaxLongEdge, _settings.MaxPixels);
        }

        /// <summary>Większe tło: białe miejsce wokół zrzutu, sam zrzut bez skalowania. Edytor podaje całość, więc cofanie też tu trafia.</summary>
        void Extend(int[] pad)
        {
            if (pad == null || pad.Length != 4 || pad.SequenceEqual(_pad) || _base == null) return;
            Bitmap next = _base;
            if (pad.Any(v => v != 0))
            {
                next = new Bitmap(_base.Width + pad[0] + pad[2], _base.Height + pad[1] + pad[3], PixelFormat.Format32bppArgb);
                using (var g = Graphics.FromImage(next))
                {
                    g.Clear(Color.White);
                    g.DrawImage(_base, pad[0], pad[1], _base.Width, _base.Height);
                }
            }
            if (!ReferenceEquals(_image, _base)) _image.Dispose();
            _image = next; _pad = pad;
            _agent = AgentSize.Target(next.Width, next.Height, _dpi, _settings.MaxLongEdge, _settings.MaxPixels);
        }

        string ImageJson(bool withItems)
        {
            using (var ms = new MemoryStream())
            {
                _image.Save(ms, ImageFormat.Bmp);   // BMP: bez kompresji – szybciej niż PNG, i tak zostaje w pamięci
                _imgBytes = ms.ToArray();
            }
            _imgVer++;
            var sb = new StringBuilder();
            sb.Append("{\"url\":\"https://snip.local/img?v=").Append(_imgVer).Append("\",\"unit\":").Append(Num(Math.Max(1.0, _dpi)))
              .Append(",\"agent\":{\"w\":").Append(_agent.Width).Append(",\"h\":").Append(_agent.Height).Append('}');
            if (withItems) sb.Append(",\"annotations\":").Append(Json.Write(_items ?? new List<Annotation>()));
            return sb.Append('}').ToString();
        }

        string InitJson()
        {
            var b = new StringBuilder("{\"t\":\"init\",\"brand\":{");
            b.Append("\"title\":").Append(Str(Brand.Title))
             .Append(",\"barBg\":").Append(Hex(Brand.BarBg)).Append(",\"barHover\":").Append(Hex(Brand.BarHover))
             .Append(",\"canvasBg\":").Append(Hex(Brand.CanvasBg)).Append(",\"side\":").Append(Hex(Brand.SideBg))
             .Append(",\"accent\":").Append(Hex(Brand.Accent)).Append(",\"accentHover\":").Append(Hex(Brand.AccentHover))
             .Append(",\"accentText\":").Append(Hex(Brand.AccentText)).Append(",\"text\":").Append(Hex(Brand.Text))
             .Append(",\"muted\":").Append(Hex(Brand.Muted)).Append(",\"border\":").Append(Hex(Brand.Border))
             .Append("},\"palette\":[");
            bool first = true;
            foreach (var hex in Palette.All)
            {
                char key = hex == Palette.Red ? 'R' : hex == Palette.Orange ? 'O' : hex == Palette.Green ? 'G' : hex == Palette.Blue ? 'B' : 'K';
                if (!first) b.Append(','); first = false;
                b.Append("{\"hex\":").Append(Str(hex)).Append(",\"name\":").Append(Str(Palette.Name(hex)))
                 .Append(",\"status\":").Append(Palette.Status(hex) == null ? "null" : Str(Palette.Status(hex))).Append(",\"key\":\"").Append(key).Append("\"}");
            }
            b.Append("],\"kinds\":[").Append(string.Join(",", Enum.GetValues(typeof(SnipKind)).Cast<SnipKind>().Select(k => Str(Snip.KindLabel(k))))).Append(']');
            b.Append(",\"kind\":").Append(_kind);
            b.Append(",\"projects\":[").Append(string.Join(",", _settings.Projects.Where(p => !p.Archived).Select(p => Str(p.Name)))).Append(']');
            b.Append(",\"project\":").Append(Str(_settings.ActiveProject ?? ""));
            b.Append(",\"title\":").Append(Str(_title)).Append(",\"original\":").Append(Bool(_original)).Append(",\"textOnly\":").Append(Bool(_textOnly));
            b.Append(",\"settings\":{\"colorStatus\":").Append(Bool(_settings.ColorStatus)).Append(",\"compare\":").Append(Bool(_settings.CompareMode))
             .Append(",\"snap\":").Append(Bool(!_settings.SnapOff)).Append(",\"hops\":").Append(Bool(!_settings.HopsOff)).Append(",\"light\":").Append(Bool(_settings.LightTheme)).Append(",\"labels\":").Append(Bool(!_settings.HideLabels)).Append(",\"autostart\":").Append(Bool(AutostartSafe())).Append(",\"agentSmall\":").Append(Bool(_settings.AgentSizeOnClipboard))
             .Append(",\"lastColor\":").Append(Str(string.IsNullOrWhiteSpace(_settings.LastColor) ? Palette.Red : _settings.LastColor)).Append('}');
            b.Append(",\"blank\":").Append(Bool(Blank)).Append(",\"image\":").Append(ImageJson(true));
            b.Append(",\"browse\":").Append(BrowseJson());
            return b.Append('}').ToString();
        }

        static bool AutostartSafe() { try { return TrayApp.Autostart; } catch { return false; } }

        string BrowseJson() => _files == null ? "null" : "{\"index\":" + _index + ",\"count\":" + _files.Count + "}";

        void PostImage(bool withItems, bool withTitle)
        {
            var b = new StringBuilder("{\"t\":\"image\",\"image\":").Append(ImageJson(withItems));
            if (withTitle) b.Append(",\"title\":").Append(Str(_title)).Append(",\"kind\":").Append(_kind).Append(",\"original\":").Append(Bool(_original)).Append(",\"textOnly\":").Append(Bool(_textOnly));
            b.Append(",\"browse\":").Append(BrowseJson());
            Post(b.Append('}').ToString());
            PostTokens();
        }

        static string Hex(Color c) => "\"#" + c.R.ToString("x2") + c.G.ToString("x2") + c.B.ToString("x2") + "\"";
        static string Bool(bool v) => v ? "true" : "false";
        static string Num(double v) => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
        static string Str(string s)
        {
            var b = new StringBuilder("\"");
            foreach (char c in s ?? "")
            {
                switch (c)
                {
                    case '"': b.Append("\\\""); break;
                    case '\\': b.Append("\\\\"); break;
                    case '\n': b.Append("\\n"); break;
                    case '\r': b.Append("\\r"); break;
                    case '\t': b.Append("\\t"); break;
                    default:
                        if (c < 0x20 || c == '\u2028' || c == '\u2029') b.Append("\\u").Append(((int)c).ToString("x4"));
                        else b.Append(c);
                        break;
                }
            }
            return b.Append('"').ToString();
        }

        // ---------- przycinanie, porównanie, przeglądanie ----------

        void Trim()
        {
            double unit = Math.Max(1.0, _dpi);
            var boxes = _items.Select(a => { var r = Renderer.Bounds(a, unit); return new TrimPlan.Box(r.X, r.Y, r.Width, r.Height); });
            var plan = TrimPlan.Plan(boxes, _image.Width, _image.Height, (int)(40 * unit));
            if (plan == null) { Post("{\"t\":\"toast\",\"text\":\"Nie ma czego przycinać – najpierw zaznacz coś na obrazku.\"}"); return; }
            var b = plan.Value;
            var cut = _image.Clone(new Rectangle(b.X, b.Y, b.W, b.H), _image.PixelFormat);
            TrimPlan.Shift(_items, b.X, b.Y);
            SetImage(cut);
            PostImage(true, false);
        }

        public void Append(Bitmap second, string source)
        {
            var first = _image;
            int viewW = Math.Max(200, ClientSize.Width - (int)((380 + 92) * DeviceDpi / 96.0)), viewH = Math.Max(200, ClientSize.Height - (int)(92 * DeviceDpi / 96.0));
            var p = Compose.Place(first.Width, first.Height, second.Width, second.Height, viewW, viewH);
            var combined = new Bitmap(p.Width, p.Height, PixelFormat.Format32bppArgb);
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
            if (_parts.Count == 1) _sideBySide = p.SideBySide;
            _parts.Add(source ?? "");
            SetImage(combined);
            Text = Brand.Id + " – porównanie (" + _parts.Count + " zrzuty)";
            PostImage(false, false);   // znaczniki pierwszej części zostają na miejscu
        }

        void Step(int delta, bool dirty)
        {
            if (_files == null || _files.Count == 0) return;
            int next = _index + delta;
            if (next < 0 || next >= _files.Count) return;
            if (!KeepNotes(dirty, out string saved)) return;
            Loaded img;
            try { img = _loader(_files[next]); }
            catch (Exception ex) { Post("{\"t\":\"toast\",\"text\":" + Str("Nie da się otworzyć: " + ex.Message) + "}"); return; }
            _index = next;
            _dpi = img.Dpi;
            _ownsImage = true;        // w przeglądaniu wszystkie obrazy należą do edytora
            SetImage(img.Image);
            _items = new List<Annotation>(); _title = ""; _kind = 0; _original = _textOnly = false; Existing = null;
            _parts.Clear(); _parts.Add(Path.GetFileName(_files[next]));
            BrowseTitle();
            if (img.Existing != null) ApplyExisting(img.Existing);
            PostImage(true, true);
            if (saved != null) Post("{\"t\":\"toast\",\"text\":" + Str(saved) + "}");
        }

        /// <summary>Bez pytania: zmienione uwagi przeglądanego zdjęcia zapisują się same (także usunięcie wszystkich). false = nie udało się, zostajemy.</summary>
        bool KeepNotes(bool dirty, out string saved)
        {
            saved = null;
            if (CurrentFile == null || !dirty || (_items.Count == 0 && Existing == null)) return true;
            try { saved = _autosave?.Invoke(); return true; }
            catch (Exception ex) { Post("{\"t\":\"toast\",\"text\":" + Str("Nie zapisano uwag: " + ex.Message) + "}"); return false; }
        }

        void CloseForNew()
        {
            if (!Visible) return;
            NewRequested = true;
            DialogResult = DialogResult.Cancel;
        }

        // ---------- kasowanie zapisanych zrzutów ----------

        void PostCleanup()
        {
            if (Cleanup == null) return;
            try { Post("{\"t\":\"cleanup\",\"images\":" + Cleanup.Images + ",\"notes\":" + Cleanup.Notes + ",\"folder\":" + Str(Cleanup.Folder) + "}"); }
            catch (Exception ex) { Post("{\"t\":\"toast\",\"text\":" + Str("Nie da się przejrzeć folderu: " + ex.Message) + "}"); }
        }

        void Delete(bool images, bool dirty)
        {
            if (Cleanup == null) return;
            // świeże uwagi z kasowanego zrzutu najpierw na dysk – razem z nim trafią do Kosza, więc da się je przywrócić
            if (images && CurrentFile != null && EditStore.Has(CurrentFile) && !KeepNotes(dirty, out _)) return;
            string text;
            try
            {
                Cleanup.Delete(images, Handle, out int gone, out int left);
                text = (images ? "Obrazy w Koszu: " : "Pliki MD w Koszu: ") + gone + (left > 0 ? " · nie udało się skasować: " + left : "");
            }
            catch (Exception ex) { text = "Nie udało się skasować: " + ex.Message; }
            if (_files != null)
            {
                string now = CurrentFile;
                _files.RemoveAll(f => !File.Exists(f));
                _index = _files.IndexOf(now);
                if (_index < 0) { CloseForNew(); return; }   // skasowane zdjęcie było na ekranie
                BrowseTitle();
                Post("{\"t\":\"browse\",\"browse\":" + BrowseJson() + "}");
            }
            Post("{\"t\":\"toast\",\"text\":" + Str(text) + "}");
        }

        FormWindowState _wasState; Rectangle _wasBounds;
        public void HideForCapture(bool hide)
        {
            // bez przezroczystości okna: WebView2 nie lubi okien „layered”, więc przesuwamy je poza ekran
            if (hide)
            {
                _wasState = WindowState; _wasBounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
                WindowState = FormWindowState.Normal;
                Location = new Point(-32000, -32000);
            }
            else
            {
                Bounds = _wasBounds;
                WindowState = _wasState;
            }
        }

        // ---------- sprzątanie ----------

        /// <summary>„using” w programie zwalnia tylko obraz – samo okno zostaje gotowe na następny zrzut.</summary>
        void IDisposable.Dispose()
        {
            if (!ReferenceEquals(_image, _base)) _image?.Dispose();
            if (_ownsImage) _base?.Dispose();
            _session++; _page = null; _pageOf = null;
            _image = _base = null; _pad = new int[4]; _ownsImage = false; _imgBytes = null;
            _items = new List<Annotation>();
        }
    }
}
