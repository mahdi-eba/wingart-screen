package ir.wingart.screen

import android.app.Activity
import android.app.AlertDialog
import android.content.pm.ActivityInfo
import android.os.Handler
import android.os.Looper
import android.net.wifi.WifiManager
import android.util.DisplayMetrics
import android.view.MotionEvent
import android.graphics.Bitmap
import android.graphics.BitmapFactory
import android.graphics.Color
import android.graphics.Paint
import android.graphics.Rect
import android.graphics.Typeface
import android.graphics.drawable.GradientDrawable
import android.os.Build
import android.os.Bundle
import android.view.Gravity
import android.view.SurfaceHolder
import android.view.SurfaceView
import android.view.View
import android.view.WindowManager
import android.widget.FrameLayout
import android.widget.TextView
import java.io.BufferedInputStream
import java.io.DataInputStream
import java.io.IOException
import java.io.InputStream
import java.net.InetSocketAddress
import java.net.Socket
import java.util.concurrent.LinkedBlockingQueue
import java.util.concurrent.TimeUnit

/** Full-screen viewer. Connects to the PC, decodes JPEG frames and paints them letter-boxed on black. */
class ViewerActivity : Activity(), SurfaceHolder.Callback {

    private lateinit var surface: SurfaceView
    private lateinit var status: TextView

    @Volatile
    private var holderRef: SurfaceHolder? = null

    private var worker: Worker? = null
    private var host = ""
    private var port = Noir.STREAM_PORT
    private var pin = ""

    private val paint = Paint(Paint.FILTER_BITMAP_FLAG)
    private val dst = Rect()
    private val prefs by lazy { getSharedPreferences("wingart", MODE_PRIVATE) }
    private val ui = Handler(Looper.getMainLooper())

    // where the picture sits on the surface (used to map touches onto the PC screen)
    @Volatile private var picL = 0
    @Volatile private var picT = 0
    @Volatile private var picW = 1
    @Volatile private var picH = 1

    // touch state
    private var touchOn = true
    private var pending = false
    private var dragging = false
    private var longFired = false
    private var scrolling = false
    private var startX = 0f
    private var startY = 0f
    private var lastScrollY = 0f
    private var scrollAccum = 0f
    private val longPress = Runnable {
        if (pending && !dragging && !scrolling) {
            longFired = true
            send("R " + nx(startX) + " " + ny(startY))
        }
    }

    // ------------------------------------------------------------------ lifecycle

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        L.init(this)
        window.addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON)
        if (Build.VERSION.SDK_INT >= 28) {
            val lp = window.attributes
            lp.layoutInDisplayCutoutMode = WindowManager.LayoutParams.LAYOUT_IN_DISPLAY_CUTOUT_MODE_SHORT_EDGES
            window.attributes = lp
        }

        host = intent.getStringExtra("host") ?: ""
        port = intent.getIntExtra("port", Noir.STREAM_PORT)
        pin = intent.getStringExtra("pin") ?: ""

        val root = FrameLayout(this)
        root.setBackgroundColor(Color.BLACK)

        surface = SurfaceView(this)
        surface.holder.addCallback(this)
        root.addView(surface)

        status = TextView(this)
        status.setTextColor(Noir.FG)
        status.typeface = Typeface.create(Typeface.SERIF, Typeface.ITALIC)
        status.textSize = 18f
        status.gravity = Gravity.CENTER
        val bg = GradientDrawable()
        bg.setColor(0xCC000000.toInt())
        bg.setStroke((1 * resources.displayMetrics.density).toInt(), Noir.LINE)
        status.background = bg
        val pad = (18 * resources.displayMetrics.density).toInt()
        status.setPadding(pad * 2, pad, pad * 2, pad)
        val lp = FrameLayout.LayoutParams(FrameLayout.LayoutParams.WRAP_CONTENT, FrameLayout.LayoutParams.WRAP_CONTENT)
        lp.gravity = Gravity.CENTER
        root.addView(status, lp)

        touchOn = prefs.getBoolean("touch", true)
        applyOrientation(prefs.getString("orient", "landscape") ?: "landscape")
        surface.setOnTouchListener { _, ev -> onSurfaceTouch(ev) }

        val dens = resources.displayMetrics.density
        val menu = TextView(this)
        menu.text = "\u2630"
        menu.textSize = 20f
        menu.setTextColor(Noir.FG)
        menu.alpha = 0.4f
        menu.gravity = Gravity.CENTER
        menu.setOnClickListener { showMenu() }
        val mlp = FrameLayout.LayoutParams((48 * dens).toInt(), (48 * dens).toInt())
        mlp.gravity = Gravity.TOP or Gravity.END
        root.addView(menu, mlp)

        setContentView(root)
        setStatus(L.f("connecting", shownHost()))
    }

    override fun onResume() {
        super.onResume()
        goImmersive()
        val w = Worker()
        worker = w
        w.start()
    }

    override fun onPause() {
        super.onPause()
        worker?.stopNow()
        worker = null
    }

    override fun onWindowFocusChanged(hasFocus: Boolean) {
        super.onWindowFocusChanged(hasFocus)
        if (hasFocus) goImmersive()
    }

    @Suppress("DEPRECATION")
    private fun goImmersive() {
        window.decorView.systemUiVisibility = (View.SYSTEM_UI_FLAG_LAYOUT_STABLE
                or View.SYSTEM_UI_FLAG_LAYOUT_HIDE_NAVIGATION
                or View.SYSTEM_UI_FLAG_LAYOUT_FULLSCREEN
                or View.SYSTEM_UI_FLAG_HIDE_NAVIGATION
                or View.SYSTEM_UI_FLAG_FULLSCREEN
                or View.SYSTEM_UI_FLAG_IMMERSIVE_STICKY)
    }

    private fun setStatus(msg: String?) {
        runOnUiThread {
            if (msg == null) {
                status.visibility = View.GONE
            } else {
                status.text = msg
                status.visibility = View.VISIBLE
            }
        }
    }

    // ------------------------------------------------------------------ surface

    override fun surfaceCreated(holder: SurfaceHolder) {
        holderRef = holder
    }

    override fun surfaceChanged(holder: SurfaceHolder, format: Int, width: Int, height: Int) {
        holderRef = holder
        send("S $width $height")
    }

    override fun surfaceDestroyed(holder: SurfaceHolder) {
        holderRef = null
    }

    /** Hardware canvas (Android 8+) draws big frames much faster than the software one. */
    private fun lockCanvasFast(h: SurfaceHolder): android.graphics.Canvas? {
        if (Build.VERSION.SDK_INT >= 26) {
            try {
                return h.surface.lockHardwareCanvas()
            } catch (e: Exception) {
            }
        }
        return h.lockCanvas()
    }

    private fun candidateList(): List<String> = host.split(",").map { it.trim() }.filter { it.isNotEmpty() }

    private fun shownHost(): String = candidateList().firstOrNull { it != "127.0.0.1" } ?: host

    private fun draw(bmp: Bitmap) {
        val h = holderRef ?: return
        var canvas: android.graphics.Canvas? = null
        try {
            canvas = lockCanvasFast(h) ?: return
            canvas.drawColor(Color.BLACK)
            val s = minOf(canvas.width.toFloat() / bmp.width, canvas.height.toFloat() / bmp.height)
            val dw = (bmp.width * s).toInt()
            val dh = (bmp.height * s).toInt()
            val l = (canvas.width - dw) / 2
            val t = (canvas.height - dh) / 2
            dst.set(l, t, l + dw, t + dh)
            picL = l; picT = t; picW = maxOf(1, dw); picH = maxOf(1, dh)
            canvas.drawBitmap(bmp, null, dst, paint)
        } catch (e: Exception) {
            // surface went away mid-frame; the next frame will recover
        } finally {
            if (canvas != null) {
                try {
                    h.unlockCanvasAndPost(canvas)
                } catch (e: Exception) {
                }
            }
        }
    }

    // ------------------------------------------------------------------ touch + menu

    private fun nx(x: Float): Int = (((x - picL) / picW).coerceIn(0f, 1f) * 10000).toInt()
    private fun ny(y: Float): Int = (((y - picT) / picH).coerceIn(0f, 1f) * 10000).toInt()

    private fun send(line: String) {
        worker?.send(line)
    }

    private fun onSurfaceTouch(ev: MotionEvent): Boolean {
        if (!touchOn) return true
        val slop = 10 * resources.displayMetrics.density
        when (ev.actionMasked) {
            MotionEvent.ACTION_DOWN -> {
                pending = true; dragging = false; longFired = false; scrolling = false
                startX = ev.x; startY = ev.y
                ui.postDelayed(longPress, 550)
            }
            MotionEvent.ACTION_POINTER_DOWN -> {
                ui.removeCallbacks(longPress)
                if (dragging) send("U " + nx(ev.x) + " " + ny(ev.y))
                pending = false; dragging = false
                scrolling = true
                lastScrollY = (ev.getY(0) + ev.getY(1)) / 2f
                scrollAccum = 0f
                send("M " + nx((ev.getX(0) + ev.getX(1)) / 2f) + " " + ny(lastScrollY))
            }
            MotionEvent.ACTION_MOVE -> {
                if (scrolling && ev.pointerCount >= 2) {
                    val cy = (ev.getY(0) + ev.getY(1)) / 2f
                    scrollAccum += cy - lastScrollY
                    lastScrollY = cy
                    val step = 14 * resources.displayMetrics.density
                    val notches = (scrollAccum / step).toInt()
                    if (notches != 0) {
                        scrollAccum -= notches * step
                        send("W $notches")
                    }
                } else if (pending && !longFired) {
                    val dx = ev.x - startX
                    val dy = ev.y - startY
                    if (dx * dx + dy * dy > slop * slop) {
                        ui.removeCallbacks(longPress)
                        pending = false; dragging = true
                        send("D " + nx(startX) + " " + ny(startY))
                        send("M " + nx(ev.x) + " " + ny(ev.y))
                    }
                } else if (dragging) {
                    send("M " + nx(ev.x) + " " + ny(ev.y))
                }
            }
            MotionEvent.ACTION_UP -> {
                ui.removeCallbacks(longPress)
                if (pending && !longFired && !scrolling) {
                    send("D " + nx(ev.x) + " " + ny(ev.y))
                    send("U " + nx(ev.x) + " " + ny(ev.y))
                } else if (dragging) {
                    send("U " + nx(ev.x) + " " + ny(ev.y))
                }
                pending = false; dragging = false; scrolling = false; longFired = false
            }
            MotionEvent.ACTION_CANCEL -> {
                ui.removeCallbacks(longPress)
                if (dragging) send("U " + nx(ev.x) + " " + ny(ev.y))
                pending = false; dragging = false; scrolling = false; longFired = false
            }
        }
        return true
    }

    private fun applyOrientation(mode: String) {
        requestedOrientation = when (mode) {
            "portrait" -> ActivityInfo.SCREEN_ORIENTATION_SENSOR_PORTRAIT
            "auto" -> ActivityInfo.SCREEN_ORIENTATION_FULL_SENSOR
            else -> ActivityInfo.SCREEN_ORIENTATION_SENSOR_LANDSCAPE
        }
    }

    private fun showMenu() {
        val orient = prefs.getString("orient", "landscape") ?: "landscape"
        val orientName = L.t(if (orient == "portrait") "portrait" else if (orient == "auto") "auto" else "landscape")
        val items = arrayOf(
            L.f("menu_touch", L.t(if (touchOn) "on" else "off")),
            L.f("menu_orient", orientName),
            L.t("menu_lang"),
            L.t("menu_disconnect")
        )
        AlertDialog.Builder(this, AlertDialog.THEME_DEVICE_DEFAULT_DARK)
            .setTitle("WingArt Screen")
            .setItems(items) { _, which ->
                when (which) {
                    0 -> {
                        touchOn = !touchOn
                        prefs.edit().putBoolean("touch", touchOn).apply()
                    }
                    1 -> {
                        val next = when (orient) {
                            "landscape" -> "portrait"
                            "portrait" -> "auto"
                            else -> "landscape"
                        }
                        prefs.edit().putString("orient", next).apply()
                        applyOrientation(next)
                    }
                    2 -> {
                        L.set(this, !L.fa)
                        recreate()
                    }
                    else -> finish()
                }
            }
            .show()
    }

    // ------------------------------------------------------------------ network

    private fun readLine(inp: InputStream): String {
        val sb = StringBuilder()
        while (sb.length < 256) {
            val b = inp.read()
            if (b < 0) throw IOException("closed")
            if (b == '\n'.code) return sb.toString().trim()
            sb.append(b.toChar())
        }
        throw IOException("line too long")
    }

    private class DeniedException : IOException("denied")

    private inner class Session(val sock: Socket, val out: java.io.OutputStream, val inp: DataInputStream)

    private inner class Worker : Thread("wingart-viewer") {
        @Volatile
        private var alive = true

        @Volatile
        private var sock: Socket? = null

        @Volatile
        private var queue: LinkedBlockingQueue<String>? = null

        fun send(line: String) {
            val q = queue ?: return
            // drop stale moves if the link is congested; clicks and scrolls are always kept
            if (q.size > 100 && line.startsWith("M")) return
            q.offer(line)
        }

        fun stopNow() {
            alive = false
            try {
                sock?.close()
            } catch (e: Exception) {
            }
        }

        /** USB tunnel first, then addresses on the phone's own Wi-Fi subnet, then the rest. */
        private fun orderCandidates(c: List<String>): List<String> {
            if (c.size < 2) return c
            var prefix = ""
            try {
                val wm = applicationContext.getSystemService(WIFI_SERVICE) as WifiManager
                @Suppress("DEPRECATION")
                val ip = wm.dhcpInfo?.ipAddress ?: 0
                if (ip != 0) prefix = "${ip and 0xFF}.${(ip shr 8) and 0xFF}.${(ip shr 16) and 0xFF}."
            } catch (e: Exception) {
            }
            return c.sortedBy {
                when {
                    it == "127.0.0.1" -> 0
                    prefix.isNotEmpty() && it.startsWith(prefix) -> 1
                    else -> 2
                }
            }
        }

        /** Connects and says hello. A dead USB tunnel accepts the connection and drops it, so each address is fully tested. */
        private fun openSession(cands: List<String>): Session {
            var last: Exception? = null
            val dm = DisplayMetrics()
            @Suppress("DEPRECATION")
            windowManager.defaultDisplay.getRealMetrics(dm)
            val w = maxOf(dm.widthPixels, dm.heightPixels)
            val h = minOf(dm.widthPixels, dm.heightPixels)

            for (c in cands) {
                if (!alive) throw IOException("stopped")
                val p = if (c == "127.0.0.1") Noir.STREAM_PORT else port
                val t = Socket()
                try {
                    t.tcpNoDelay = true
                    try {
                        t.receiveBufferSize = 256 * 1024
                    } catch (e: Exception) {
                    }
                    t.connect(InetSocketAddress(c, p), if (cands.size > 1) 1500 else 4000)
                    sock = t
                    t.soTimeout = 8000
                    val out = t.getOutputStream()
                    val inp = DataInputStream(BufferedInputStream(t.getInputStream(), 64 * 1024))
                    out.write("HELLO $pin $w $h\n".toByteArray())
                    out.flush()
                    val reply = readLine(inp)
                    if (reply.startsWith("DENY")) throw DeniedException()
                    if (!reply.startsWith("OK")) throw IOException("unexpected reply")
                    return Session(t, out, inp)
                } catch (e: DeniedException) {
                    try {
                        t.close()
                    } catch (x: Exception) {
                    }
                    throw e
                } catch (e: Exception) {
                    last = e
                    try {
                        t.close()
                    } catch (x: Exception) {
                    }
                }
            }
            throw last ?: IOException("no address")
        }

        override fun run() {
            while (alive) {
                var s: Socket? = null
                try {
                    setStatus(L.f("connecting", shownHost()))
                    val sess = openSession(orderCandidates(candidateList()))
                    s = sess.sock
                    val out = sess.out
                    val inp = sess.inp

                    setStatus(null)

                    val q = LinkedBlockingQueue<String>()
                    queue = q
                    val closed = java.util.concurrent.atomic.AtomicBoolean(false)
                    val writer = Thread {
                        try {
                            while (alive && !closed.get()) {
                                val line = q.poll(500, TimeUnit.MILLISECONDS) ?: continue
                                out.write((line + "\n").toByteArray())
                                out.flush()
                            }
                        } catch (e: Exception) {
                            // the read side will notice the broken link and reconnect
                        }
                    }
                    writer.isDaemon = true
                    writer.start()
                    val sw = resources.displayMetrics.widthPixels
                    val sh = resources.displayMetrics.heightPixels
                    q.offer("S $sw $sh")
                    try {
                        streamLoop(inp)
                    } finally {
                        closed.set(true)
                        queue = null
                    }
                } catch (e: DeniedException) {
                    setStatus(L.t("wrong_code"))
                    alive = false
                    try {
                        Thread.sleep(2500)
                    } catch (ie: InterruptedException) {
                    }
                    runOnUiThread { finish() }
                    return
                } catch (e: InterruptedException) {
                    return
                } catch (e: Exception) {
                    if (!alive) return
                    val detail = e.message ?: e.javaClass.simpleName
                    val hint = if (host == "127.0.0.1" && detail.contains("ECONNREFUSED")) "\n\n" + L.t("usb_hint") else ""
                    setStatus(L.t("lost") + "\n(" + detail + ")" + hint)
                    try {
                        Thread.sleep(1500)
                    } catch (ie: InterruptedException) {
                        return
                    }
                } finally {
                    try {
                        s?.close()
                    } catch (e: Exception) {
                    }
                }
            }
        }

        /**
         * Two threads: one reads frames off the network, one decodes and draws.
         * If decoding is slower than the PC sends, old frames are dropped so the picture never lags behind.
         */
        private fun streamLoop(inp: DataInputStream) {
            val frames = java.util.concurrent.ArrayBlockingQueue<ByteArray>(1)
            val running = java.util.concurrent.atomic.AtomicBoolean(true)

            val decoder = Thread {
                val opts = BitmapFactory.Options()
                opts.inMutable = true
                var reuse: Bitmap? = null
                while (running.get() && alive) {
                    val f: ByteArray = (try {
                        frames.poll(300, TimeUnit.MILLISECONDS)
                    } catch (e: InterruptedException) {
                        null
                    }) ?: continue
                    opts.inBitmap = reuse
                    val bmp: Bitmap? = try {
                        BitmapFactory.decodeByteArray(f, 0, f.size, opts)
                    } catch (e: Exception) {
                        opts.inBitmap = null
                        try {
                            BitmapFactory.decodeByteArray(f, 0, f.size, opts)
                        } catch (e2: Exception) {
                            null
                        }
                    }
                    if (bmp == null) {
                        reuse = null
                        continue
                    }
                    reuse = bmp
                    draw(bmp)
                }
            }
            decoder.isDaemon = true
            decoder.start()

            try {
                var buf = ByteArray(512 * 1024)
                while (alive) {
                    val len = inp.readInt()
                    if (len == 0) continue // keep-alive from the PC
                    if (len < 0 || len > 16 * 1024 * 1024) throw IOException("bad frame size: $len")
                    if (buf.size < len) buf = ByteArray(len)
                    inp.readFully(buf, 0, len)
                    val copy = buf.copyOf(len)
                    if (!frames.offer(copy)) {
                        frames.poll()
                        frames.offer(copy)
                    }
                }
            } finally {
                running.set(false)
            }
        }
    }
}
