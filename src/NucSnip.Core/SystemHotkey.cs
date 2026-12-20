namespace NucSnip.Core
{
    /// <summary>
    /// Win+Shift+S – skrót Wycinka Windows, przejmowany hakiem klawiatury (bez zmian w systemie).
    /// Zwykły skrót (Win+Shift+Q) działa zawsze obok – także gdy przejęcie się nie uda.
    /// </summary>
    public static class SystemHotkey
    {
        public const string Label = "Win+Shift+S";
        public const int VkS = 0x53;

        /// <summary>Dokładnie Win+Shift+S – z Ctrl albo Alt to już inny skrót i go nie ruszamy.</summary>
        public static bool Matches(int vk, bool win, bool shift, bool ctrl, bool alt) =>
            vk == VkS && win && shift && !ctrl && !alt;

        /// <summary>Opis działających skrótów do menu i podpowiedzi, np. „Win+Shift+S, Win+Shift+Q”.</summary>
        public static string Describe(bool hookActive, string registered)
        {
            bool reg = !string.IsNullOrWhiteSpace(registered) && !registered.Trim().Equals(Label, System.StringComparison.OrdinalIgnoreCase);
            if (hookActive && reg) return Label + ", " + registered.Trim();
            if (hookActive) return Label;
            if (reg) return registered.Trim();
            return "klik w ikonę";
        }
    }
}
