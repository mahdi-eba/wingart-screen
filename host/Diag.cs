using System;
using System.Diagnostics;

namespace WingArtScreen
{
    /// <summary>Finds out who is holding a port, and closes stale copies of this very app.</summary>
    internal static class Diag
    {
        public static int PortOwnerPid(int port, out string processName)
        {
            processName = null;
            try
            {
                var psi = new ProcessStartInfo("netstat.exe", "-ano -p tcp")
                {
                    UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true
                };
                using (var p = Process.Start(psi))
                {
                    string o = p.StandardOutput.ReadToEnd();
                    p.WaitForExit(5000);
                    foreach (string raw in o.Split('\n'))
                    {
                        string[] parts = raw.Split(new[] { ' ', '\t', '\r' }, StringSplitOptions.RemoveEmptyEntries);
                        if (parts.Length >= 5 && parts[3] == "LISTENING" && parts[1].EndsWith(":" + port))
                        {
                            int pid;
                            if (int.TryParse(parts[4], out pid))
                            {
                                try { processName = Process.GetProcessById(pid).ProcessName; } catch { }
                                return pid;
                            }
                        }
                    }
                }
            }
            catch (Exception ex) { Log.Write(ex, "PortOwner"); }
            return 0;
        }

        /// <summary>If another copy of WingArt Screen holds the port, close it. Returns true if one was closed.</summary>
        public static bool KillStaleSelf(int port)
        {
            string name;
            int pid = PortOwnerPid(port, out name);
            Log.Write("Port " + port + " owner: pid=" + pid + " name=" + (name ?? "?"));
            if (pid > 0 && pid != Process.GetCurrentProcess().Id &&
                string.Equals(name, "WingArtScreen", StringComparison.OrdinalIgnoreCase))
            {
                try { Process.GetProcessById(pid).Kill(); Log.Write("Closed stale WingArt Screen pid " + pid); return true; }
                catch (Exception ex) { Log.Write(ex, "Kill stale"); }
            }
            return false;
        }
    }
}
