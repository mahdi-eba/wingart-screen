using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace WingArtScreen
{
    /// <summary>
    /// Protocol (v1):
    ///   UDP 47800  : phone sends "WINGART_DISCOVER", PC answers "WINGART_HOST|name|47801"
    ///   TCP 47801  : phone sends "HELLO pin width height\n"; PC answers "OK\n" or "DENY\n",
    ///                then a stream of frames: [int32 big-endian length][JPEG bytes]
    /// </summary>
    internal sealed class StreamServer
    {
        public const int DiscoveryPort = 47800;
        public const int StreamPort = 47801;
        private const int MaxFailures = 5;

        public event Action<string, bool> StatusChanged; // text, viewerConnected

        private readonly object _gate = new object();
        private readonly Queue<DateTime> _failures = new Queue<DateTime>();
        private readonly ImageCodecInfo _jpeg = FindJpeg();
        private readonly int _rop;

        private volatile bool _run;
        private TcpListener _tcp;
        private UdpClient _udp;
        private TcpClient _current;

        public bool Running { get { return _run; } }
        public int ActivePort { get; private set; }

        private static TcpListener TryListen(int port, out Exception error)
        {
            error = null;
            try { var l = new TcpListener(IPAddress.Any, port); l.Start(4); return l; }
            catch (Exception ex) { error = ex; return null; }
        }

        private sealed class ViewerState { public volatile int W = 1280; public volatile int H = 720; }

        private Rectangle _bounds = Rectangle.Empty;
        private readonly object _boundsLock = new object();

        private Rectangle CurrentBounds() { lock (_boundsLock) return _bounds; }

        private static Screen PickScreen()
        {
            string dev = Settings.Monitor;
            if (!string.IsNullOrEmpty(dev))
            {
                foreach (var sc in Screen.AllScreens) if (sc.DeviceName == dev) return sc;
            }
            return Screen.PrimaryScreen;
        }

        public StreamServer()
        {
            // CAPTUREBLT also grabs layered windows; on Windows 7 it can make Aero flicker, so only use it on 8+.
            bool win8 = Environment.OSVersion.Version >= new Version(6, 2);
            _rop = win8 ? 0x40CC0020 : 0x00CC0020; // SRCCOPY (| CAPTUREBLT)
        }

        // ---------------------------------------------------------------- lifecycle

        public bool Start(out string error)
        {
            error = null;
            if (_run) return true;
            Exception listenError;
            TcpListener l = TryListen(StreamPort, out listenError);
            if (l == null)
            {
                Log.Write(listenError, "TCP listen on " + StreamPort);
                // maybe an old copy of this app is still running: close it and try again
                if (Diag.KillStaleSelf(StreamPort))
                {
                    Thread.Sleep(700);
                    l = TryListen(StreamPort, out listenError);
                }
            }
            if (l == null)
            {
                // let Windows pick any free port; the phone learns it via auto-discovery or the USB tunnel
                Exception e2;
                l = TryListen(0, out e2);
                if (l == null)
                {
                    Log.Write(e2, "TCP listen on any port");
                    error = Lang.F("port_busy", StreamPort) + "\n\n" + (listenError == null ? "" : listenError.Message);
                    return false;
                }
            }
            _tcp = l;
            ActivePort = ((IPEndPoint)l.LocalEndpoint).Port;
            Log.Write("Listening on TCP " + ActivePort);

            _run = true;
            StartThread(AcceptLoop, "wingart-accept");
            StartThread(DiscoveryLoop, "wingart-discovery");
            Raise("WAIT", false);
            return true;
        }

        public void Stop()
        {
            if (!_run) return;
            _run = false;
            try { _tcp.Stop(); } catch { }
            try { _udp.Close(); } catch { }
            lock (_gate)
            {
                if (_current != null) { try { _current.Close(); } catch { } _current = null; }
            }
            Raise("OFF", false);
        }

        private static void StartThread(ThreadStart fn, string name)
        {
            var t = new Thread(fn) { IsBackground = true, Name = name };
            t.Start();
        }

        private void Raise(string text, bool connected)
        {
            var h = StatusChanged;
            if (h != null) { try { h(text, connected); } catch (Exception ex) { Log.Write(ex, "StatusChanged"); } }
        }

        // ---------------------------------------------------------------- discovery

        private void DiscoveryLoop()
        {
            try
            {
                _udp = new UdpClient(AddressFamily.InterNetwork);
                _udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                _udp.Client.Bind(new IPEndPoint(IPAddress.Any, DiscoveryPort));
            }
            catch (Exception ex)
            {
                Log.Write(ex, "UDP bind (auto-discovery disabled, manual IP still works)");
                return;
            }

            while (_run)
            {
                try
                {
                    var from = new IPEndPoint(IPAddress.Any, 0);
                    byte[] data = _udp.Receive(ref from);
                    if (Encoding.ASCII.GetString(data).Trim() == "WINGART_DISCOVER")
                    {
                        string name = Environment.MachineName.Replace('|', '-');
                        byte[] reply = Encoding.UTF8.GetBytes("WINGART_HOST|" + name + "|" + ActivePort);
                        _udp.Send(reply, reply.Length, from);
                    }
                }
                catch (SocketException) { if (!_run) break; }
                catch (ObjectDisposedException) { break; }
                catch (Exception ex) { Log.Write(ex, "Discovery"); }
            }
        }

        // ---------------------------------------------------------------- connections

        private void AcceptLoop()
        {
            while (_run)
            {
                try
                {
                    TcpClient c = _tcp.AcceptTcpClient();
                    StartThread(() => Handle(c), "wingart-client");
                }
                catch (SocketException) { if (!_run) break; }
                catch (ObjectDisposedException) { break; }
                catch (InvalidOperationException) { break; }
                catch (Exception ex) { Log.Write(ex, "Accept"); }
            }
        }

        private bool Locked()
        {
            lock (_failures)
            {
                while (_failures.Count > 0 && (DateTime.UtcNow - _failures.Peek()).TotalSeconds > 60) _failures.Dequeue();
                return _failures.Count >= MaxFailures;
            }
        }

        private void Fail() { lock (_failures) _failures.Enqueue(DateTime.UtcNow); }

        private static string ReadLine(Stream s, int max)
        {
            var sb = new StringBuilder();
            while (sb.Length < max)
            {
                int b = s.ReadByte();
                if (b < 0) throw new IOException("closed");
                if (b == '\n') return sb.ToString().Trim();
                sb.Append((char)b);
            }
            throw new IOException("line too long");
        }

        private static void WriteLine(Stream s, string text)
        {
            byte[] b = Encoding.ASCII.GetBytes(text + "\n");
            s.Write(b, 0, b.Length);
            s.Flush();
        }

        private void Handle(TcpClient c)
        {
            string remote = "?";
            try { remote = c.Client.RemoteEndPoint.ToString(); } catch { }
            try
            {
                c.NoDelay = true;
                try { c.SendBufferSize = 64 * 1024; } catch { } // small buffer = at most one frame in flight = low latency
                c.SendTimeout = 8000;
                c.ReceiveTimeout = 5000;
                NetworkStream ns = c.GetStream();

                Log.Write("Connection from " + remote);
                string hello = ReadLine(ns, 128);
                string[] p = hello.Split(' ');
                if (p.Length < 2 || p[0] != "HELLO") { WriteLine(ns, "DENY"); return; }

                if (Locked()) { WriteLine(ns, "DENY"); Log.Write("Locked out: " + remote); return; }
                if (p[1] != Settings.Pin)
                {
                    Fail();
                    Thread.Sleep(800);
                    WriteLine(ns, "DENY");
                    Log.Write("Wrong code from " + remote);
                    return;
                }

                int cw = 1280, ch = 720, t;
                if (p.Length >= 4)
                {
                    if (int.TryParse(p[2], out t)) cw = Math.Max(320, Math.Min(8192, t));
                    if (int.TryParse(p[3], out t)) ch = Math.Max(240, Math.Min(8192, t));
                }

                lock (_gate)
                {
                    if (_current != null) { try { _current.Close(); } catch { } }
                    _current = c;
                }

                var vs = new ViewerState();
                vs.W = cw; vs.H = ch;

                WriteLine(ns, "OK");
                c.ReceiveTimeout = 0;
                Log.Write("Viewer connected: " + remote + " (" + cw + "x" + ch + ")");
                Raise("LIVE:" + remote.Split(':')[0], true);

                StartThread(() => ReadControl(c, ns, vs), "wingart-control");
                StreamFrames(c, ns, vs);
            }
            catch (IOException) { /* viewer left */ }
            catch (ObjectDisposedException) { }
            catch (SocketException) { }
            catch (Exception ex) { Log.Write(ex, "Client " + remote); }
            finally
            {
                try { c.Close(); } catch { }
                bool wasCurrent = false;
                lock (_gate)
                {
                    if (ReferenceEquals(_current, c)) { _current = null; wasCurrent = true; }
                }
                if (wasCurrent && _run)
                {
                    Log.Write("Viewer disconnected: " + remote);
                    Raise("WAIT", false);
                }
            }
        }

        // ---------------------------------------------------------------- touch input from the viewer
        // Messages (one per line): S w h | M x y | D x y | U x y | R x y | W notches    (x,y are 0..10000 inside the frame)

        private void ReadControl(TcpClient c, NetworkStream ns, ViewerState vs)
        {
            bool leftHeld = false;
            try
            {
                var rd = new BufferedStream(ns, 1024);
                while (_run && ReferenceEquals(_current, c))
                {
                    string line = ReadLine(rd, 64);
                    string[] p = line.Split(' ');
                    if (p.Length < 2) continue;
                    int a, b;
                    if (!int.TryParse(p[1], out a)) continue;
                    b = 0;
                    if (p.Length > 2) int.TryParse(p[2], out b);

                    switch (p[0])
                    {
                        case "S":
                            vs.W = Math.Max(200, Math.Min(8192, a));
                            vs.H = Math.Max(200, Math.Min(8192, b));
                            break;
                        case "M": case "D": case "U": case "R":
                            if (!Settings.TouchEnabled) break;
                            Rectangle bd = CurrentBounds();
                            if (bd.Width < 2) break;
                            a = Math.Max(0, Math.Min(10000, a)); b = Math.Max(0, Math.Min(10000, b));
                            Input.MoveTo(bd.X + (int)((long)a * (bd.Width - 1) / 10000), bd.Y + (int)((long)b * (bd.Height - 1) / 10000));
                            if (p[0] == "D") { Input.LeftDown(); leftHeld = true; }
                            else if (p[0] == "U") { if (leftHeld) Input.LeftUp(); leftHeld = false; }
                            else if (p[0] == "R") Input.RightClick();
                            break;
                        case "W":
                            if (Settings.TouchEnabled) Input.Wheel(Math.Max(-20, Math.Min(20, a)));
                            break;
                    }
                }
            }
            catch (IOException) { }
            catch (ObjectDisposedException) { }
            catch (SocketException) { }
            catch (Exception ex) { Log.Write(ex, "Control reader"); }
            finally
            {
                // never leave the mouse button stuck down
                if (leftHeld) { try { Input.LeftUp(); } catch { } }
                try { c.Close(); } catch { }
            }
        }

        // ---------------------------------------------------------------- capture + encode

        private static Size Fit(Size src, int cw, int ch, int maxWidth)
        {
            double s = Math.Min(1.0, Math.Min((double)cw / src.Width, (double)ch / src.Height));
            s = Math.Min(s, (double)maxWidth / src.Width); // keep frames small and fast
            int w = Math.Max(2, ((int)(src.Width * s)) & ~1);
            int h = Math.Max(2, ((int)(src.Height * s)) & ~1);
            return new Size(w, h);
        }

        private void StreamFrames(TcpClient c, NetworkStream ns, ViewerState vs)
        {
            Bitmap full = null, scaled = null;
            var ms = new MemoryStream(1 << 20);
            byte[] last = null;
            int lastLen = 0;
            var frameTimer = new Stopwatch();
            var sinceSend = Stopwatch.StartNew();
            var hdr = new byte[4];
            int effQuality = Settings.Quality;
            double avgSendMs = 0;
            var sendTimer = new Stopwatch();
            bool captureErrorLogged = false, firstFrameLogged = false;
            IntPtr prevBuf = IntPtr.Zero;
            int prevBytes = 0, idleCount = 0;
            bool havePrev = false;

            try
            {
                while (_run && ReferenceEquals(_current, c))
                {
                    frameTimer.Restart();

                    // Keep-alive: a zero-length frame once a second so the viewer knows we are still here.
                    if (sinceSend.ElapsedMilliseconds > 1000)
                    {
                        hdr[0] = 0; hdr[1] = 0; hdr[2] = 0; hdr[3] = 0;
                        ns.Write(hdr, 0, 4);
                        sinceSend.Restart();
                    }

                    Screen primary = PickScreen();
                    Rectangle b = primary == null ? Rectangle.Empty : primary.Bounds;
                    if (b.Width < 2 || b.Height < 2) { Thread.Sleep(250); continue; }
                    lock (_boundsLock) _bounds = b;

                    if (full == null || full.Width != b.Width || full.Height != b.Height)
                    {
                        if (full != null) full.Dispose();
                        full = new Bitmap(b.Width, b.Height, PixelFormat.Format24bppRgb);
                    }

                    try
                    {
                        using (Graphics g = Graphics.FromImage(full))
                        {
                            Capture(g, b);
                            DrawCursor(g, b);
                        }
                    }
                    catch (Exception ex)
                    {
                        // Secure desktop (UAC prompt / lock screen) or a driver hiccup: keep the link alive and retry.
                        if (!captureErrorLogged) { Log.Write(ex, "Capture"); captureErrorLogged = true; }
                        Thread.Sleep(300);
                        continue;
                    }

                    // Nothing moved on screen? Skip encoding and sending entirely (saves CPU, battery and bandwidth).
                    bool unchanged = false;
                    BitmapData bd = full.LockBits(new Rectangle(0, 0, full.Width, full.Height), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
                    try
                    {
                        int bytes = Math.Abs(bd.Stride) * bd.Height;
                        if (prevBuf == IntPtr.Zero || prevBytes != bytes)
                        {
                            if (prevBuf != IntPtr.Zero) Marshal.FreeHGlobal(prevBuf);
                            prevBuf = Marshal.AllocHGlobal(bytes);
                            prevBytes = bytes;
                            havePrev = false;
                        }
                        if (havePrev && memcmpPtr(prevBuf, bd.Scan0, new UIntPtr((uint)bytes)) == 0) unchanged = true;
                        else { CopyMem(prevBuf, bd.Scan0, new UIntPtr((uint)bytes)); havePrev = true; }
                    }
                    finally { full.UnlockBits(bd); }

                    if (unchanged && last != null)
                    {
                        idleCount++;
                        int idleInterval = idleCount > 20 ? 60 : 1000 / Math.Max(1, Settings.Fps); // quiet screen: look less often
                        int idleWait = idleInterval - (int)frameTimer.ElapsedMilliseconds;
                        if (idleWait > 0) Thread.Sleep(idleWait);
                        continue;
                    }
                    idleCount = 0;

                    Bitmap toSend = full;
                    Size o = Fit(b.Size, vs.W, vs.H, Settings.MaxWidthFor(Settings.Quality));
                    if (o.Width != b.Width || o.Height != b.Height)
                    {
                        if (scaled == null || scaled.Width != o.Width || scaled.Height != o.Height)
                        {
                            if (scaled != null) scaled.Dispose();
                            scaled = new Bitmap(o.Width, o.Height, PixelFormat.Format24bppRgb);
                        }
                        using (Graphics g2 = Graphics.FromImage(scaled))
                        {
                            g2.CompositingQuality = CompositingQuality.HighSpeed;
                            g2.InterpolationMode = InterpolationMode.Bilinear;
                            g2.SmoothingMode = SmoothingMode.None;
                            g2.PixelOffsetMode = PixelOffsetMode.HighSpeed;
                            g2.DrawImage(full, new Rectangle(0, 0, o.Width, o.Height),
                                0, 0, full.Width, full.Height, GraphicsUnit.Pixel);
                        }
                        toSend = scaled;
                    }

                    ms.SetLength(0);
                    using (var ep = new EncoderParameters(1))
                    {
                        ep.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, (long)effQuality);
                        toSend.Save(ms, _jpeg, ep);
                    }

                    int len = (int)ms.Length;
                    byte[] buf = ms.GetBuffer();
                    bool same = last != null && lastLen == len && memcmp(last, buf, new UIntPtr((uint)len)) == 0;

                    // Unchanged screen: send nothing (the keep-alive above covers the silence).
                    if (!same)
                    {
                        hdr[0] = (byte)(len >> 24); hdr[1] = (byte)(len >> 16); hdr[2] = (byte)(len >> 8); hdr[3] = (byte)len;
                        sendTimer.Restart();
                        ns.Write(hdr, 0, 4);
                        ns.Write(buf, 0, len);
                        avgSendMs = avgSendMs * 0.8 + sendTimer.ElapsedMilliseconds * 0.2;
                        if (!same)
                        {
                            if (last == null || last.Length < len) last = new byte[len + len / 4];
                            Buffer.BlockCopy(buf, 0, last, 0, len);
                            lastLen = len;
                        }
                        sinceSend.Restart();
                        if (!firstFrameLogged) { firstFrameLogged = true; Log.Write("First frame sent: " + len + " bytes, " + toSend.Width + "x" + toSend.Height); }
                    }

                    // Adaptive quality: if the link can't keep up, soften the picture; recover when it can.
                    int interval = 1000 / Math.Max(1, Settings.Fps);
                    if (effQuality > Settings.Quality) effQuality = Settings.Quality;
                    if (avgSendMs > interval * 0.8) effQuality = Math.Max(35, effQuality - 4);
                    else if (avgSendMs < interval * 0.3 && effQuality < Settings.Quality) effQuality = Math.Min(Settings.Quality, effQuality + 2);

                    int wait = 1000 / Math.Max(1, Settings.Fps) - (int)frameTimer.ElapsedMilliseconds;
                    if (wait > 0) Thread.Sleep(wait);
                }
            }
            finally
            {
                if (full != null) full.Dispose();
                if (scaled != null) scaled.Dispose();
                if (prevBuf != IntPtr.Zero) Marshal.FreeHGlobal(prevBuf);
                ms.Dispose();
            }
        }

        [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);
        [DllImport("gdi32.dll")] private static extern bool BitBlt(IntPtr dest, int x, int y, int w, int h, IntPtr src, int sx, int sy, int rop);

        /// <summary>Copies the screen area into g. Uses BitBlt directly (includes layered windows); falls back to GDI+.</summary>
        private void Capture(Graphics g, Rectangle b)
        {
            IntPtr screenDc = GetDC(IntPtr.Zero);
            if (screenDc != IntPtr.Zero)
            {
                bool ok = false;
                IntPtr hdc = g.GetHdc();
                try { ok = BitBlt(hdc, 0, 0, b.Width, b.Height, screenDc, b.X, b.Y, _rop); }
                finally { g.ReleaseHdc(hdc); ReleaseDC(IntPtr.Zero, screenDc); }
                if (ok) return;
            }
            g.CopyFromScreen(b.Location, Point.Empty, b.Size, CopyPixelOperation.SourceCopy);
        }

        private static ImageCodecInfo FindJpeg()
        {
            foreach (var codec in ImageCodecInfo.GetImageEncoders())
                if (codec.FormatID == ImageFormat.Jpeg.Guid) return codec;
            throw new InvalidOperationException("JPEG encoder not found");
        }

        // ---------------------------------------------------------------- native helpers

        [StructLayout(LayoutKind.Sequential)]
        private struct PT { public int X, Y; }

        [StructLayout(LayoutKind.Sequential)]
        private struct CURSORINFO { public int cbSize; public int flags; public IntPtr hCursor; public PT pt; }

        [StructLayout(LayoutKind.Sequential)]
        private struct ICONINFO { public bool fIcon; public int xHotspot; public int yHotspot; public IntPtr hbmMask; public IntPtr hbmColor; }

        [DllImport("user32.dll")] private static extern bool GetCursorInfo(ref CURSORINFO ci);
        [DllImport("user32.dll")] private static extern bool GetIconInfo(IntPtr hIcon, out ICONINFO ii);
        [DllImport("user32.dll")] private static extern bool DrawIconEx(IntPtr hdc, int x, int y, IntPtr hIcon, int cx, int cy, int step, IntPtr brush, int flags);
        [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr obj);
        [DllImport("msvcrt.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int memcmp(byte[] a, byte[] b, UIntPtr count);
        [DllImport("msvcrt.dll", EntryPoint = "memcmp", CallingConvention = CallingConvention.Cdecl)]
        private static extern int memcmpPtr(IntPtr a, IntPtr b, UIntPtr count);
        [DllImport("kernel32.dll", EntryPoint = "RtlMoveMemory")]
        private static extern void CopyMem(IntPtr dst, IntPtr src, UIntPtr count);

        private static void DrawCursor(Graphics g, Rectangle bounds)
        {
            try
            {
                var ci = new CURSORINFO();
                ci.cbSize = Marshal.SizeOf(typeof(CURSORINFO));
                if (!GetCursorInfo(ref ci) || (ci.flags & 1) == 0 || ci.hCursor == IntPtr.Zero) return;

                int hx = 0, hy = 0;
                ICONINFO ii;
                if (GetIconInfo(ci.hCursor, out ii))
                {
                    hx = ii.xHotspot; hy = ii.yHotspot;
                    if (ii.hbmMask != IntPtr.Zero) DeleteObject(ii.hbmMask);
                    if (ii.hbmColor != IntPtr.Zero) DeleteObject(ii.hbmColor);
                }

                IntPtr hdc = g.GetHdc();
                try { DrawIconEx(hdc, ci.pt.X - bounds.X - hx, ci.pt.Y - bounds.Y - hy, ci.hCursor, 0, 0, 0, IntPtr.Zero, 3); }
                finally { g.ReleaseHdc(hdc); }
            }
            catch { /* cursor is cosmetic */ }
        }
    }
}
