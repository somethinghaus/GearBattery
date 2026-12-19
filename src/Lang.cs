// Pacote de línguas: cada língua é um ficheiro de texto lang\<código>.txt ("Chave = Texto"), embutido no .exe.
// Para testar uma tradução sem compilar: pôr o ficheiro em %LOCALAPPDATA%\GearBattery\lang\.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;

namespace GearBattery
{
    static class Lang
    {
        static readonly Dictionary<string, string> english = Snapshot();
        public static string Active = "en-US";

        static Dictionary<string, string> Snapshot()
        {
            var d = new Dictionary<string, string>();
            foreach (var f in typeof(Strings).GetFields(BindingFlags.Public | BindingFlags.Static))
                if (!f.IsLiteral && f.FieldType == typeof(string)) d[f.Name] = (string)f.GetValue(null);
            return d;
        }

        public static Dictionary<string, string> English() { return new Dictionary<string, string>(english); }
        public static HashSet<string> Keys() { return new HashSet<string>(english.Keys); }

        // línguas embutidas, por ordem do código
        public static List<string> Codes()
        {
            var list = new List<string>();
            foreach (var n in Assembly.GetExecutingAssembly().GetManifestResourceNames())
                if (n.StartsWith("lang.") && n.EndsWith(".txt")) list.Add(n.Substring(5, n.Length - 9));
            list.Sort(StringComparer.Ordinal);
            return list;
        }

        static string Folder { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GearBattery\\lang"); } }

        public static Dictionary<string, string> Read(string code)
        {
            string text = null;
            try
            {
                string over = Path.Combine(Folder, code + ".txt");
                if (File.Exists(over)) text = File.ReadAllText(over, Encoding.UTF8);
            }
            catch { }
            if (text == null)
                using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("lang." + code + ".txt"))
                {
                    if (s == null) return new Dictionary<string, string>();
                    using (var r = new StreamReader(s, Encoding.UTF8)) text = r.ReadToEnd();
                }
            return Parse(text);
        }

        // os mesmos {0}, {1}… (uma tradução com {2} a mais rebentava o string.Format)
        public static bool SamePlaceholders(string english, string other)
        {
            if (other == null) return false;
            var a = Marks(english); var b = Marks(other);
            if (a.Count != b.Count) return false;
            foreach (var m in a) if (!b.Contains(m)) return false;
            try { string.Format(other, "a", "b", "c", "d"); } catch (FormatException) { return false; }
            return true;
        }

        static HashSet<string> Marks(string s)
        {
            var r = new HashSet<string>();
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(s ?? "", @"\{\d+[^}]*\}")) r.Add(m.Value);
            return r;
        }

        public static Dictionary<string, string> Parse(string text)
        {
            var d = new Dictionary<string, string>();
            foreach (var raw in text.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                d[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim().Replace("\\n", "\n");
            }
            return d;
        }

        // nome da língua na própria língua (para a lista nas definições)
        public static string NativeName(string code)
        {
            string n;
            return Read(code).TryGetValue("LanguageName", out n) ? n : code;
        }

        // língua do Windows -> ficheiro mais próximo
        public static string FromCulture(string culture)
        {
            var codes = Codes();
            string c = (culture ?? "").Trim();
            if (codes.Contains(c)) return c;
            string lang = c.Split('-')[0].ToLowerInvariant();
            switch (lang)
            {
                case "pt": return c.Equals("pt-BR", StringComparison.OrdinalIgnoreCase) ? "pt-BR" : "pt-PT";
                case "en": return c.Equals("en-US", StringComparison.OrdinalIgnoreCase) || c == "en" ? "en-US" : "en-GB";
                case "zh":
                    string u = c.ToUpperInvariant();
                    return u.Contains("HANT") || u.EndsWith("-TW") || u.EndsWith("-HK") || u.EndsWith("-MO") ? "zh-Hant" : "zh-Hans";
            }
            return codes.Contains(lang) ? lang : "en-US";
        }

        // "" = a língua do Windows
        public static void Apply(string code)
        {
            if (string.IsNullOrEmpty(code)) code = FromCulture(CultureInfo.CurrentUICulture.Name);
            foreach (var e in english) Set(e.Key, e.Value);
            if (code != "en-US")
                foreach (var e in Read(code))
                    if (english.ContainsKey(e.Key) && SamePlaceholders(english[e.Key], e.Value)) Set(e.Key, e.Value);
            Active = code;
        }

        static void Set(string key, string value)
        {
            var f = typeof(Strings).GetField(key, BindingFlags.Public | BindingFlags.Static);
            if (f != null && !f.IsLiteral) f.SetValue(null, value);
        }
    }
}
