using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;

namespace WingArtScreen
{
    /// <summary>USB cable mode: uses "adb reverse" so the phone reaches the PC through the cable.</summary>
    internal static class Usb
    {
        private static string AdbPath()
        {
            string bundled = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "adb", "adb.exe");
            return File.Exists(bundled) ? bundled : "adb";
        }

        private static string Run(string args)
        {
            var psi = new ProcessStartInfo(AdbPath(), args)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            using (var p = Process.Start(psi))
            {
                string o = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
                if (!p.WaitForExit(15000)) { try { p.Kill(); } catch { } throw new TimeoutException("adb timed out"); }
                return o;
            }
        }

        /// <summary>Returns a message for the user. Safe to call from a background thread.</summary>
        public static string Setup(out bool ok)
        {
            ok = false;
            try
            {
                string list = Run("devices");
                bool any = false, unauthorized = false;
                foreach (var raw in list.Split('\n'))
                {
                    string line = raw.Trim();
                    if (line.EndsWith("\tdevice")) any = true;
                    else if (line.EndsWith("\tunauthorized")) unauthorized = true;
                }
                if (unauthorized && !any)
                    return "Phone found but not authorized. Unlock it and accept the \"Allow USB debugging\" prompt, then try again.";
                if (!any)
                    return "No phone found. Plug in the cable and turn on Developer options > USB debugging, then try again.";

                string r = Run("reverse tcp:" + StreamServer.StreamPort + " tcp:" + StreamServer.StreamPort);
                if (r.ToLowerInvariant().Contains("error"))
                {
                    Log.Write("adb reverse: " + r);
                    return "adb could not open the tunnel: " + r.Trim();
                }
                ok = true;
                return "USB ready. On the phone, tap \"USB CABLE\".";
            }
            catch (Win32Exception)
            {
                return "adb was not found. Reinstall WingArt Screen with the setup file (it includes adb).";
            }
            catch (Exception ex)
            {
                Log.Write(ex, "Usb.Setup");
                return "USB setup failed: " + ex.Message;
            }
        }
    }
}
