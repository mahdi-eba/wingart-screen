using System;
using System.IO;
using System.Security.Cryptography;

namespace WingArtScreen
{
    internal static class Settings
    {
        public static volatile int Fps = 30;
        public static volatile int Quality = 60;
        public static string Pin = "";
        public static string Language = "en";
        public static volatile string Monitor = "";
        public static volatile bool TouchEnabled = true;

        /// <summary>Lower presets also send a smaller picture: much less data, much less lag.</summary>
        public static int MaxWidthFor(int quality)
        {
            if (quality <= 45) return 960;
            if (quality <= 65) return 1280;
            if (quality <= 80) return 1600;
            return 1920;
        }

        private static string FilePath { get { return Path.Combine(Log.Dir, "settings.ini"); } }

        public static void Load()
        {
            try
            {
                Language = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "fa" ? "fa" : "en";
                if (File.Exists(FilePath))
                {
                    foreach (var line in File.ReadAllLines(FilePath))
                    {
                        int i = line.IndexOf('=');
                        if (i <= 0) continue;
                        string k = line.Substring(0, i).Trim();
                        string v = line.Substring(i + 1).Trim();
                        int n;
                        switch (k)
                        {
                            case "fps":
                                if (int.TryParse(v, out n) && n >= 5 && n <= 60) Fps = n;
                                break;
                            case "quality":
                                if (int.TryParse(v, out n) && n >= 10 && n <= 100) Quality = n;
                                break;
                            case "lang":
                                if (v == "fa" || v == "en") Language = v;
                                break;
                            case "monitor":
                                Monitor = v;
                                break;
                            case "touch":
                                TouchEnabled = v != "0";
                                break;
                            case "pin":
                                if (v.Length == 4 && int.TryParse(v, out n)) Pin = v;
                                break;
                        }
                    }
                }
            }
            catch (Exception ex) { Log.Write(ex, "Settings.Load"); }

            Lang.Fa = Language == "fa";
            if (Pin.Length != 4) { Pin = NewPin(); Save(); }
        }

        public static void Save()
        {
            try
            {
                Directory.CreateDirectory(Log.Dir);
                File.WriteAllLines(FilePath, new[] { "fps=" + Fps, "quality=" + Quality, "pin=" + Pin, "monitor=" + Monitor, "lang=" + Language, "touch=" + (TouchEnabled ? "1" : "0") });
            }
            catch (Exception ex) { Log.Write(ex, "Settings.Save"); }
        }

        public static string NewPin()
        {
            var b = new byte[4];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(b);
            return (BitConverter.ToUInt32(b, 0) % 10000).ToString("D4");
        }
    }
}
