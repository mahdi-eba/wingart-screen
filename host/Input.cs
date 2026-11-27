using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WingArtScreen
{
    /// <summary>Turns touches from the phone into mouse input on the PC.</summary>
    internal static class Input
    {
        private const uint INPUT_MOUSE = 0;
        private const uint MOVE = 0x0001, LEFTDOWN = 0x0002, LEFTUP = 0x0004, RIGHTDOWN = 0x0008,
                           RIGHTUP = 0x0010, WHEEL = 0x0800, VIRTUALDESK = 0x4000, ABSOLUTE = 0x8000;

        [StructLayout(LayoutKind.Sequential)]
        private struct MOUSEINPUT
        {
            public int dx, dy;
            public uint mouseData, dwFlags, time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct INPUT
        {
            public uint type;
            public MOUSEINPUT mi;
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint SendInput(uint n, INPUT[] inputs, int size);

        private static void Send(uint flags, int dx, int dy, int data)
        {
            var i = new INPUT();
            i.type = INPUT_MOUSE;
            i.mi.dx = dx; i.mi.dy = dy; i.mi.mouseData = unchecked((uint)data); i.mi.dwFlags = flags;
            SendInput(1, new[] { i }, Marshal.SizeOf(typeof(INPUT)));
        }

        /// <summary>Moves the cursor to a pixel position on the virtual desktop.</summary>
        public static void MoveTo(int px, int py)
        {
            Rectangle v = SystemInformation.VirtualScreen;
            if (v.Width < 2 || v.Height < 2) return;
            int ax = (int)(((long)(px - v.X)) * 65535 / (v.Width - 1));
            int ay = (int)(((long)(py - v.Y)) * 65535 / (v.Height - 1));
            ax = Math.Max(0, Math.Min(65535, ax));
            ay = Math.Max(0, Math.Min(65535, ay));
            Send(MOVE | ABSOLUTE | VIRTUALDESK, ax, ay, 0);
        }

        public static void LeftDown() { Send(LEFTDOWN, 0, 0, 0); }
        public static void LeftUp() { Send(LEFTUP, 0, 0, 0); }
        public static void RightClick() { Send(RIGHTDOWN, 0, 0, 0); Send(RIGHTUP, 0, 0, 0); }
        public static void Wheel(int notches) { Send(WHEEL, 0, 0, notches * 120); }
    }
}
