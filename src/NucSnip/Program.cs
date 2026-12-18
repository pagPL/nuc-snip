using System;
using System.Threading;
using System.Windows.Forms;

namespace NucSnip
{
    static class Program
    {
        const string MutexName = Brand.Id + "-jedna-kopia";
        const string CaptureEvent = Brand.Id + "-zrzut";

        const string OpenEvent = Brand.Id + "-otworz";
        static string OpenFilePath => System.IO.Path.Combine(System.IO.Path.GetTempPath(), Brand.Id + "-otworz.txt");

        [STAThread]
        static void Main(string[] args)
        {
            Wv2.Install();   // biblioteki WebView2 z wnętrza exe
            string file = args.Length > 0 ? args[0] : null;
            NucSnip.Core.Settings.DefaultHotkey = Brand.DefaultHotkey;
            using (var mutex = new Mutex(true, MutexName, out bool first))
            {
                if (!first)
                {
                    // druga kopia: poproś działającą o zrzut i zakończ (np. skrót na pulpicie / pasku zadań)
                    try
                    {
                        if (file != null)
                        {
                            System.IO.File.WriteAllText(OpenFilePath, file);
                            using (var ev = EventWaitHandle.OpenExisting(OpenEvent)) ev.Set();
                        }
                        else using (var ev = EventWaitHandle.OpenExisting(CaptureEvent)) ev.Set();
                    }
                    catch { }
                    return;
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                using (var ev = new EventWaitHandle(false, EventResetMode.AutoReset, CaptureEvent))
                using (var open = new EventWaitHandle(false, EventResetMode.AutoReset, OpenEvent))
                {
                    var app = new TrayApp();
                    var t2 = new Thread(() =>
                    {
                        try
                        {
                            while (open.WaitOne())
                            {
                                string p = null;
                                try { p = System.IO.File.ReadAllText(OpenFilePath).Trim(); System.IO.File.Delete(OpenFilePath); } catch { }
                                if (!string.IsNullOrEmpty(p)) app.OpenFromOtherThread(p);
                            }
                        }
                        catch (ObjectDisposedException) { }
                        catch (InvalidOperationException) { }
                    }) { IsBackground = true };
                    t2.Start();
                    if (file != null) app.OpenFromOtherThread(file);
                    var t = new Thread(() =>
                    {
                        try { while (ev.WaitOne()) app.CaptureFromOtherThread(); }
                        catch (ObjectDisposedException) { }      // koniec programu
                        catch (InvalidOperationException) { }
                    }) { IsBackground = true };
                    t.Start();
                    Application.Run(app);
                }
            }
        }
    }
}
