using System.Globalization;
using System.Net;
using System.Text;

namespace NucSnip.Core
{
    /// <summary>
    /// Format schowka „HTML Format” (CF_HTML): uwagi + obraz w jednym wklejeniu dla programów, które biorą
    /// tylko jeden format naraz (Teams, Outlook, Word, Gmail). Nagłówek podaje pozycje w bajtach UTF-8.
    /// </summary>
    public static class ClipHtml
    {
        public static string Body(string text, string pngBase64)
        {
            var sb = new StringBuilder();
            foreach (var line in (text ?? "").Replace("\r", "").Split('\n'))
                sb.Append("<div>").Append(WebUtility.HtmlEncode(line)).Append("</div>");
            if (!string.IsNullOrEmpty(pngBase64)) sb.Append("<div><img src=\"data:image/png;base64,").Append(pngBase64).Append("\"></div>");
            return sb.ToString();
        }

        public static string Build(string fragment)
        {
            const string header = "Version:0.9\r\nStartHTML:{0:D10}\r\nEndHTML:{1:D10}\r\nStartFragment:{2:D10}\r\nEndFragment:{3:D10}\r\n";
            const string pre = "<html><body><!--StartFragment-->", post = "<!--EndFragment--></body></html>";
            int headerLen = Encoding.UTF8.GetByteCount(string.Format(CultureInfo.InvariantCulture, header, 0, 0, 0, 0));
            int startHtml = headerLen;
            int startFrag = startHtml + Encoding.UTF8.GetByteCount(pre);
            int endFrag = startFrag + Encoding.UTF8.GetByteCount(fragment);
            int endHtml = endFrag + Encoding.UTF8.GetByteCount(post);
            return string.Format(CultureInfo.InvariantCulture, header, startHtml, endHtml, startFrag, endFrag) + pre + fragment + post;
        }
    }
}
