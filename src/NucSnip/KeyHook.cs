using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using NucSnip.Core;

namespace NucSnip
{
    /// <summary>
    /// Przejęcie Win+Shift+S (zajętego przez Wycinek Windows – RegisterHotKey tu nie działa).
    /// Niskopoziomowy hak klawiatury łapie tylko tę jedną kombinację i jej nie przepuszcza dalej;
    /// wszystkie inne klawisze idą bez zmian. Hak ma własny wątek, więc zajęty program nie spowalnia klawiatury.
    /// Gdy haka nie da się założyć, działa zwykły skrót (Win+Shift+Q).
    /// Drugie zadanie: póki nakładka zaznaczania jest na ekranie, Esc i Enter idą zawsze do niej – nawet gdy
    /// fokus klawiatury został w innym oknie (np. w ukrytym edytorze WebView2 przy drugim zrzucie).
    /// </summary>
    sealed class KeyHook : IDisposable
    {
        const int WH_KEYBOARD_LL = 13, WM_KEYDOWN = 0x100, WM_KEYUP = 0x101, WM_SYSKEYDOWN = 0x104, WM_SYSKEYUP = 0x105;
        const int VK_SHIFT = 0x10, VK_CONTROL = 0x11, VK_MENU = 0x12, VK_LWIN = 0x5B, VK_RWIN = 0x5C;
        const uint LLKHF_INJECTED = 0x10, KEYEVENTF_KEYUP = 2, INPUT_KEYBOARD = 1;
        const ushort VK_DUMMY = 0xE8; // nieprzypisany klawisz – puszczony Win nie otworzy menu Start

        [StructLayout(LayoutKind.Sequential)] struct KBDLLHOOKSTRUCT { public uint vkCode, scanCode, flags, time; public IntPtr extra; }
        [StructLayout(LayoutKind.Sequential)] struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr extra; }
        // Sequential: unia wyrównana jak w Windows na x86 i x64; pad = rozmiar największego członu unii (MOUSEINPUT)
        [StructLayout(LayoutKind.Sequential)] struct INPUT { public uint type; public KEYBDINPUT ki; public uint pad1, pad2; }
        delegate IntPtr Proc(int code, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int id, Proc fn, IntPtr mod, uint thread);
        [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
        [DllImport("user32.dll")] static extern uint SendInput(uint n, INPUT[] inputs, int size);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        [StructLayout(LayoutKind.Sequential)] struct MSG { public IntPtr hwnd; public uint message; public IntPtr wParam, lParam; public uint time; public int x, y; }
        [DllImport("user32.dll")] static extern int GetMessage(out MSG m, IntPtr hwnd, uint min, uint max);
        [DllImport("user32.dll")] static extern bool PostThreadMessage(uint thread, uint msg, IntPtr w, IntPtr l);
        const uint WM_QUIT = 0x12;

        readonly Proc _proc;   // trzymamy referencję, żeby GC nie zebrał delegata
        IntPtr _hook;
        uint _threadId;
        bool _swallowing;      // S wciśnięte w kombinacji – połykamy też powtórzenia i puszczenie
        public event Action Pressed;
        /// <summary>false = Win+Shift+S zostaje dla Windows (ustawienie KeepWinShiftS); hak pilnuje wtedy tylko nakładki.</summary>
        public bool TakeWinShiftS = true;
        const int VK_ESCAPE = 0x1B, VK_RETURN = 0x0D, VK_Z = 0x5A;
        bool _overlayKey;      // Esc/Enter oddany nakładce – połykamy też jego puszczenie
        public bool Active => _hook != IntPtr.Zero;

        /// <summary>Zakłada hak na osobnym wątku i czeka (krótko), czy się udało.</summary>
        public KeyHook()
        {
            _proc = Callback;
            using (var ready = new System.Threading.ManualResetEventSlim())
            {
                var t = new System.Threading.Thread(() =>
                {
                    _threadId = GetCurrentThreadId();
                    try
                    {
                        using (var p = Process.GetCurrentProcess())
                        using (var m = p.MainModule)
                            _hook = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, GetModuleHandle(m.ModuleName), 0);
                    }
                    catch { _hook = IntPtr.Zero; }
                    ready.Set();
                    if (_hook == IntPtr.Zero) return;
                    while (GetMessage(out MSG msg, IntPtr.Zero, 0, 0) > 0) { } // hak LL potrzebuje pętli komunikatów
                    UnhookWindowsHookEx(_hook);
                    _hook = IntPtr.Zero;
                }) { IsBackground = true, Name = "Win+Shift+S" };
                t.Start();
                ready.Wait(2000);
            }
        }

        static bool Down(int vk) => (GetAsyncKeyState(vk) & 0x8000) != 0;

        IntPtr Callback(int code, IntPtr wParam, IntPtr lParam)
        {
            if (code >= 0)
            {
                var k = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
                int msg = (int)wParam;
                bool down = msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN, up = msg == WM_KEYUP || msg == WM_SYSKEYUP;
                bool ctrlZ = k.vkCode == VK_Z && Down(VK_CONTROL);
                if ((k.flags & LLKHF_INJECTED) == 0 && (k.vkCode == VK_ESCAPE || k.vkCode == VK_RETURN || ctrlZ))
                {
                    var key = k.vkCode == VK_ESCAPE ? System.Windows.Forms.Keys.Escape : k.vkCode == VK_RETURN ? System.Windows.Forms.Keys.Enter
                            : System.Windows.Forms.Keys.Control | System.Windows.Forms.Keys.Z;
                    if (down && OverlayForm.HookKey(key)) { _overlayKey = true; return (IntPtr)1; }
                    if (up && _overlayKey) { _overlayKey = false; return (IntPtr)1; }
                }
                if (TakeWinShiftS && (k.flags & LLKHF_INJECTED) == 0 && k.vkCode == SystemHotkey.VkS)
                {
                    if (down && (_swallowing || SystemHotkey.Matches((int)k.vkCode, Down(VK_LWIN) || Down(VK_RWIN), Down(VK_SHIFT), Down(VK_CONTROL), Down(VK_MENU))))
                    {
                        if (!_swallowing) { _swallowing = true; SendDummy(); Pressed?.Invoke(); }
                        return (IntPtr)1;
                    }
                    if (up && _swallowing) { _swallowing = false; return (IntPtr)1; }
                }
            }
            return CallNextHookEx(_hook, code, wParam, lParam);
        }

        static void SendDummy()
        {
            try
            {
                var a = new INPUT { type = INPUT_KEYBOARD, ki = new KEYBDINPUT { wVk = VK_DUMMY } };
                var b = new INPUT { type = INPUT_KEYBOARD, ki = new KEYBDINPUT { wVk = VK_DUMMY, dwFlags = KEYEVENTF_KEYUP } };
                SendInput(2, new[] { a, b }, Marshal.SizeOf(typeof(INPUT)));
            }
            catch { }
        }

        public void Dispose()
        {
            if (_threadId != 0) PostThreadMessage(_threadId, WM_QUIT, IntPtr.Zero, IntPtr.Zero);
        }
    }
}
