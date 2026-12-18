using System;
using System.Windows.Forms;

namespace NucSnip
{
    /// <summary>Globalny skrót (np. „Win+Shift+Q”) przez RegisterHotKey – bez haków klawiatury.</summary>
    sealed class HotKey : NativeWindow, IDisposable
    {
        const int Id = 0xA11;
        public event Action Pressed;
        public bool Registered { get; private set; }
        /// <summary>Skrót, który faktycznie działa (może być zapasowy).</summary>
        public string Active { get; private set; } = "";

        /// <summary>Próbuje skrótów po kolei i zostaje przy pierwszym wolnym.</summary>
        public HotKey(System.Collections.Generic.IEnumerable<string> candidates)
        {
            CreateHandle(new CreateParams());
            foreach (var spec in candidates)
            {
                if (!Parse(spec, out uint mods, out uint vk)) continue;
                if (Native.RegisterHotKey(Handle, Id, mods | Native.MOD_NOREPEAT, vk)) { Registered = true; Active = spec; return; }
            }
        }

        public static bool Parse(string spec, out uint mods, out uint vk)
        {
            mods = 0; vk = 0;
            foreach (var raw in (spec ?? "").Split('+'))
            {
                string p = raw.Trim().ToLowerInvariant();
                if (p == "win") mods |= Native.MOD_WIN;
                else if (p == "shift") mods |= Native.MOD_SHIFT;
                else if (p == "ctrl" || p == "control") mods |= Native.MOD_CONTROL;
                else if (p == "alt") mods |= Native.MOD_ALT;
                else if (p == "prtscn" || p == "printscreen") vk = (uint)Keys.PrintScreen;
                else if (p.Length == 1) vk = (uint)char.ToUpperInvariant(p[0]);
                else if (Enum.TryParse(raw.Trim(), true, out Keys k)) vk = (uint)k;
            }
            return vk != 0;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_HOTKEY && (int)m.WParam == Id) Pressed?.Invoke();
            base.WndProc(ref m);
        }

        public void Dispose()
        {
            if (Registered) Native.UnregisterHotKey(Handle, Id);
            DestroyHandle();
        }
    }
}
