using System;
using System.IO;

namespace WingArtScreen
{
    internal static class Log
    {
        private static readonly object Gate = new object();

        public static readonly string Dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "WingArtScreen");

        public static string FilePath { get { return Path.Combine(Dir, "log.txt"); } }

        public static void Write(string message)
        {
            try
            {
                lock (Gate)
                {
                    Directory.CreateDirectory(Dir);
                    var fi = new FileInfo(FilePath);
                    if (fi.Exists && fi.Length > 512 * 1024) fi.Delete();
                    File.AppendAllText(FilePath,
                        DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + message + Environment.NewLine);
                }
            }
            catch { /* logging must never crash the app */ }
        }

        public static void Write(Exception ex, string context)
        {
            Write(context + ": " + (ex == null ? "unknown error" : ex.ToString()));
        }
    }
}
