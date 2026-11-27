using System;
using System.Threading;
using System.Windows.Forms;

namespace WingArtScreen
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            bool created;
            using (var mutex = new Mutex(true, "WingArtScreen.SingleInstance", out created))
            {
                if (!created)
                {
                    MessageBox.Show("WingArt Screen is already running. Look for its icon in the system tray.\nبرنامه در حال اجراست. آیکونش رو کنار ساعت (تری) ببین.",
                        "WingArt Screen", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += (s, e) => Log.Write(e.Exception, "UI thread");
                AppDomain.CurrentDomain.UnhandledException += (s, e) => Log.Write(e.ExceptionObject as Exception, "Unhandled");

                Settings.Load();
                bool startHidden = Array.IndexOf(args, "--tray") >= 0;
                Application.Run(new MainForm(startHidden));
            }
        }
    }
}
