using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Runtime.InteropServices;
using NucSnip.Core;

namespace NucSnip
{
    /// <summary>Kasowanie zapisanych zrzutów z folderu zrzutów – zawsze do Kosza.</summary>
    sealed class Cleanup
    {
        public readonly string Folder;
        public Cleanup(string folder) { Folder = folder; }

        public int Images => SavedFiles.Images(Folder).Count;
        public int Notes => SavedFiles.Notes(Folder).Count;

        /// <summary>Zwraca, ile widocznych plików zniknęło i ile zostało (np. otwarte w innym programie).</summary>
        public void Delete(bool images, IntPtr owner, out int gone, out int left)
        {
            var visible = images ? SavedFiles.Images(Folder) : SavedFiles.Notes(Folder);
            ToRecycleBin(images ? SavedFiles.ImageFiles(Folder) : SavedFiles.NoteFiles(Folder), owner);
            left = visible.Count(File.Exists);
            gone = visible.Count - left;
        }

        // ---------- Kosz ----------

        const uint FO_DELETE = 3;
        // ALLOWUNDO = Kosz; WANTNUKEWARNING = pytaj, gdyby Windows miał skasować na stałe (np. dysk bez Kosza)
        const ushort Flags = 0x0040 /*ALLOWUNDO*/ | 0x0010 /*NOCONFIRMATION*/ | 0x0004 /*SILENT*/ | 0x0400 /*NOERRORUI*/ | 0x4000 /*WANTNUKEWARNING*/;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct Op64
        {
            public IntPtr hwnd; public uint wFunc; public string pFrom; public string pTo; public ushort fFlags;
            [MarshalAs(UnmanagedType.Bool)] public bool aborted; public IntPtr mappings; public string title;
        }

        // na 32 bitach Windows układa tę strukturę bez odstępów
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode, Pack = 1)]
        struct Op32
        {
            public IntPtr hwnd; public uint wFunc; public string pFrom; public string pTo; public ushort fFlags;
            [MarshalAs(UnmanagedType.Bool)] public bool aborted; public IntPtr mappings; public string title;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHFileOperationW")] static extern int Run64(ref Op64 op);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHFileOperationW")] static extern int Run32(ref Op32 op);

        /// <summary>Wszystkie pliki jedną operacją (szybko, a Ctrl+Z w Eksploratorze przywraca całość).</summary>
        static void ToRecycleBin(List<string> files, IntPtr owner)
        {
            if (files.Count == 0) return;
            string from = string.Join("\0", files) + "\0\0";
            if (IntPtr.Size == 8) { var op = new Op64 { hwnd = owner, wFunc = FO_DELETE, pFrom = from, fFlags = Flags }; Run64(ref op); }
            else { var op = new Op32 { hwnd = owner, wFunc = FO_DELETE, pFrom = from, fFlags = Flags }; Run32(ref op); }
        }
    }
}
