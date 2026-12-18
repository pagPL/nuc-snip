using System.IO;
using System.Runtime.Serialization.Json;
using System.Text;

namespace NucSnip.Core
{
    /// <summary>JSON bez zewnętrznych bibliotek (wbudowany DataContractJsonSerializer) – exe zostaje mały.</summary>
    public static class Json
    {
        public static string Write<T>(T obj)
        {
            var ser = new DataContractJsonSerializer(typeof(T));
            using (var ms = new MemoryStream())
            {
                using (var w = JsonReaderWriterFactory.CreateJsonWriter(ms, Encoding.UTF8, false, true, "  "))
                    ser.WriteObject(w, obj);
                return Encoding.UTF8.GetString(ms.ToArray());
            }
        }

        public static T Read<T>(string json) where T : class
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            var ser = new DataContractJsonSerializer(typeof(T));
            using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(json)))
                return ser.ReadObject(ms) as T;
        }

        public static T Load<T>(string path) where T : class =>
            File.Exists(path) ? Read<T>(File.ReadAllText(path, Encoding.UTF8)) : null;

        /// <summary>Zapis przez plik tymczasowy, żeby przerwany zapis nie zepsuł pliku.</summary>
        public static void Save<T>(string path, T obj)
        {
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, Write(obj), new UTF8Encoding(false));
            if (File.Exists(path)) File.Replace(tmp, path, null);
            else File.Move(tmp, path);
        }
    }
}
