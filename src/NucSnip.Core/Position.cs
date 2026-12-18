namespace NucSnip.Core
{
    /// <summary>Opis położenia słowami (krótko i tanio dla modelu), np. „lewa góra”, „środek”.</summary>
    public static class Position
    {
        public static string Describe(Pt p, int width, int height)
        {
            if (width <= 0 || height <= 0) return "środek";
            int col = Third(p.X, width), row = Third(p.Y, height);
            string[] rows = { "góra", "środek", "dół" };
            if (row == 1 && col == 1) return "środek";
            if (col == 1) return rows[row] + ", środek";
            if (row == 1) return (col == 0 ? "lewa" : "prawa") + " strona, środek";
            if (row == 0) return (col == 0 ? "lewa" : "prawa") + " góra";
            return (col == 0 ? "lewy" : "prawy") + " dół";
        }

        static int Third(int v, int size)
        {
            if (v < size / 3) return 0;
            if (v >= size * 2 / 3) return 2;
            return 1;
        }
    }
}
