using System.Drawing;
using System.Windows.Forms;

namespace NucSnip
{
    /// <summary>Małe okienko z jednym polem tekstowym.</summary>
    static class Ask
    {
        public static string Text(IWin32Window owner, string title, string label, string value = "")
        {
            float k = (float)System.Math.Max(1.0, Native.ScaleAt(Cursor.Position));
            int S(int v) => (int)(v * k);
            using (var f = new Form { Text = title, FormBorderStyle = FormBorderStyle.FixedDialog, MinimizeBox = false, MaximizeBox = false,
                                      StartPosition = FormStartPosition.CenterScreen, AutoScaleMode = AutoScaleMode.None,
                                      Font = new Font("Segoe UI", 14f * k, GraphicsUnit.Pixel), ClientSize = new Size(S(440), S(140)), TopMost = true, ShowInTaskbar = false })
            {
                var l = new Label { Text = label, Left = S(14), Top = S(12), Width = S(412), AutoSize = false, Height = S(24) };
                var t = new TextBox { Text = value ?? "", Left = S(14), Top = S(42), Width = S(412) };
                var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Left = S(246), Top = S(90), Width = S(86), Height = S(34) };
                var cancel = new Button { Text = "Anuluj", DialogResult = DialogResult.Cancel, Left = S(340), Top = S(90), Width = S(86), Height = S(34) };
                f.Controls.AddRange(new Control[] { l, t, ok, cancel });
                f.AcceptButton = ok; f.CancelButton = cancel;
                return f.ShowDialog(owner) == DialogResult.OK ? t.Text.Trim() : null;
            }
        }
    }
}
