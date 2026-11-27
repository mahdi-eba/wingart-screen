package ir.wingart.screen

import android.app.Activity
import android.app.AlertDialog
import android.content.Intent
import android.graphics.Color
import android.graphics.Typeface
import android.graphics.drawable.GradientDrawable
import android.net.Uri
import android.net.wifi.WifiManager
import android.os.Bundle
import android.text.InputFilter
import android.text.InputType
import android.view.Gravity
import android.view.View
import android.widget.Button
import android.widget.EditText
import android.widget.FrameLayout
import android.widget.LinearLayout
import android.widget.ScrollView
import android.widget.TextView
import android.widget.Toast
import java.net.DatagramPacket
import java.net.DatagramSocket
import java.net.InetAddress
import java.net.InetSocketAddress
import java.net.SocketTimeoutException
import kotlin.concurrent.thread

class MainActivity : Activity() {

    private data class Host(val name: String, val port: Int)

    private val prefs by lazy { getSharedPreferences("wingart", MODE_PRIVATE) }
    private val hosts = LinkedHashMap<String, Host>()
    private var scanToken: Any? = null

    private lateinit var hostList: LinearLayout
    private lateinit var scanText: TextView
    private lateinit var hostInput: EditText
    private lateinit var pinInput: EditText

    // ------------------------------------------------------------------ lifecycle

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        window.statusBarColor = Noir.BG
        window.navigationBarColor = Noir.BG
        buildUi()
        hostInput.setText(prefs.getString("host", ""))
        pinInput.setText(prefs.getString("pin", ""))
    }

    override fun onResume() {
        super.onResume()
        startScan()
    }

    override fun onPause() {
        super.onPause()
        scanToken = null
    }

    // ------------------------------------------------------------------ UI

    private fun dp(v: Int): Int = (v * resources.displayMetrics.density).toInt()

    private fun label(
        t: String, size: Float, color: Int,
        bold: Boolean = false, italic: Boolean = false, spacing: Float = 0f
    ): TextView {
        val style = when {
            bold && italic -> Typeface.BOLD_ITALIC
            bold -> Typeface.BOLD
            italic -> Typeface.ITALIC
            else -> Typeface.NORMAL
        }
        val tv = TextView(this)
        tv.text = t
        tv.textSize = size
        tv.setTextColor(color)
        tv.typeface = Typeface.create(Typeface.SERIF, style)
        tv.letterSpacing = spacing
        tv.gravity = Gravity.CENTER
        return tv
    }

    private fun box(fill: Int, stroke: Int, strokePx: Int): GradientDrawable {
        val d = GradientDrawable()
        d.setColor(fill)
        d.setStroke(strokePx, stroke)
        return d
    }

    private fun input(hintText: String): EditText {
        val e = EditText(this)
        e.hint = hintText
        e.setHintTextColor(Noir.DIM)
        e.setTextColor(Noir.FG)
        e.typeface = Typeface.SERIF
        e.textSize = 17f
        e.setSingleLine(true)
        e.background = box(Noir.PANEL, Noir.LINE, dp(1))
        e.setPadding(dp(14), dp(12), dp(14), dp(12))
        return e
    }

    private fun button(text: String, filled: Boolean, onClick: () -> Unit): Button {
        val b = Button(this)
        b.text = text
        b.setTextColor(if (filled) Noir.BG else Noir.FG)
        b.typeface = Typeface.create(Typeface.SERIF, Typeface.BOLD)
        b.textSize = 15f
        b.letterSpacing = 0.12f
        b.background = box(if (filled) Noir.FG else Color.TRANSPARENT, Noir.FG, dp(1))
        b.setPadding(dp(12), dp(14), dp(12), dp(14))
        b.setOnClickListener { onClick() }
        return b
    }

    private fun frame(margin: Int, widthPx: Int, color: Int): View {
        val v = View(this)
        v.background = box(Color.TRANSPARENT, color, widthPx)
        val lp = FrameLayout.LayoutParams(FrameLayout.LayoutParams.MATCH_PARENT, FrameLayout.LayoutParams.MATCH_PARENT)
        lp.setMargins(margin, margin, margin, margin)
        v.layoutParams = lp
        return v
    }

    private fun LinearLayout.add(v: View, top: Int = 12, height: Int = LinearLayout.LayoutParams.WRAP_CONTENT) {
        val lp = LinearLayout.LayoutParams(LinearLayout.LayoutParams.MATCH_PARENT, height)
        lp.topMargin = dp(top)
        addView(v, lp)
    }

    private fun buildUi() {
        val root = FrameLayout(this)
        root.setBackgroundColor(Noir.BG)
        root.addView(frame(dp(8), dp(2), Noir.LINE))
        root.addView(frame(dp(14), dp(1), Noir.LINE))

        val col = LinearLayout(this)
        col.orientation = LinearLayout.VERTICAL
        col.setPadding(dp(30), dp(30), dp(30), dp(30))

        col.add(label("WINGART SCREEN", 28f, Noir.FG, bold = true, spacing = 0.12f), top = 8)
        col.add(label("A SECOND SCREEN FOR THE SILVER AGE", 11f, Noir.DIM, italic = true, spacing = 0.18f), top = 4)

        val rule = View(this)
        rule.setBackgroundColor(Noir.LINE)
        val ruleLp = LinearLayout.LayoutParams(dp(80), dp(1))
        ruleLp.gravity = Gravity.CENTER_HORIZONTAL
        ruleLp.topMargin = dp(18)
        col.addView(rule, ruleLp)

        col.add(label("NOW SHOWING", 12f, Noir.FG, bold = true, spacing = 0.2f), top = 20)
        scanText = label("Searching for projectors on this network...", 13f, Noir.DIM, italic = true)
        col.add(scanText, top = 4)

        hostList = LinearLayout(this)
        hostList.orientation = LinearLayout.VERTICAL
        col.add(hostList, top = 6)

        col.add(label("OR ENTER BY HAND", 12f, Noir.FG, bold = true, spacing = 0.2f), top = 22)
        hostInput = input("PC address (e.g. 192.168.1.5)")
        hostInput.inputType = InputType.TYPE_CLASS_TEXT or InputType.TYPE_TEXT_VARIATION_URI
        col.add(hostInput, top = 8)

        pinInput = input("4-digit access code")
        pinInput.inputType = InputType.TYPE_CLASS_NUMBER
        pinInput.filters = arrayOf<InputFilter>(InputFilter.LengthFilter(4))
        col.add(pinInput, top = 10)

        col.add(button("CONNECT", true) { connect(hostInput.text.toString(), Noir.STREAM_PORT) }, top = 16)
        col.add(button("USB CABLE", false) { connect("127.0.0.1", Noir.STREAM_PORT) }, top = 10)
        col.add(
            label("Cable mode: plug in, turn on USB debugging, then press \"USB CABLE SETUP\" in WingArt Screen on your PC.",
                12f, Noir.DIM, italic = true),
            top = 8
        )

        val about = label("ABOUT US  \u00B7  \u062F\u0631\u0628\u0627\u0631\u0647 \u0645\u0627", 13f, Noir.FG, bold = true, spacing = 0.1f)
        about.setPadding(0, dp(14), 0, dp(14))
        about.setOnClickListener { showAbout() }
        col.add(about, top = 14)

        col.add(label("v" + versionName(), 11f, Noir.DIM), top = 2)

        val scroll = ScrollView(this)
        scroll.isFillViewport = true
        scroll.addView(col)
        root.addView(scroll)
        root.addView(NoirOverlayView(this))
        setContentView(root)
    }

    private fun versionName(): String =
        try {
            packageManager.getPackageInfo(packageName, 0).versionName ?: ""
        } catch (e: Exception) {
            ""
        }

    private fun showAbout() {
        val msg = "WingArt Screen  v" + versionName() + "\n\n" +
                "Turn your Android phone or tablet into a second screen for Windows, over Wi-Fi or USB cable.\n\n" +
                "Made with care by WingArt Studio.\n" +
                "\u062F\u0631\u0628\u0627\u0631\u0647 \u0645\u0627: \u0633\u0627\u062E\u062A\u0647\u200C\u0634\u062F\u0647 \u062A\u0648\u0633\u0637 \u0627\u0633\u062A\u0648\u062F\u06CC\u0648 \u0648\u06CC\u0646\u06AF\u200C\u0622\u0631\u062A\n\n" +
                "https://t.me/wingartstudio"
        AlertDialog.Builder(this, AlertDialog.THEME_DEVICE_DEFAULT_DARK)
            .setTitle("About Us")
            .setMessage(msg)
            .setPositiveButton("Open Telegram") { _, _ ->
                try {
                    startActivity(Intent(Intent.ACTION_VIEW, Uri.parse("https://t.me/wingartstudio")))
                } catch (e: Exception) {
                    toast("No app can open this link")
                }
            }
            .setNegativeButton("Close", null)
            .show()
    }

    private fun toast(msg: String) = Toast.makeText(this, msg, Toast.LENGTH_LONG).show()

    // ------------------------------------------------------------------ connect

    private fun connect(rawHost: String, port: Int) {
        val host = rawHost.trim()
        val pin = pinInput.text.toString().trim()
        if (host.isEmpty()) {
            toast("Enter the PC address, or pick a projector from the list")
            return
        }
        if (pin.length != 4) {
            toast("Enter the 4-digit access code shown on your PC")
            pinInput.requestFocus()
            return
        }
        if (host != "127.0.0.1") prefs.edit().putString("host", host).apply()
        prefs.edit().putString("pin", pin).apply()

        val i = Intent(this, ViewerActivity::class.java)
        i.putExtra("host", host)
        i.putExtra("port", port)
        i.putExtra("pin", pin)
        startActivity(i)
    }

    // ------------------------------------------------------------------ discovery

    private fun broadcastTargets(): List<InetAddress> {
        val list = ArrayList<InetAddress>()
        try {
            list.add(InetAddress.getByName("255.255.255.255"))
        } catch (e: Exception) {
        }
        try {
            val wm = applicationContext.getSystemService(WIFI_SERVICE) as WifiManager
            @Suppress("DEPRECATION")
            val d = wm.dhcpInfo
            if (d != null && d.ipAddress != 0 && d.netmask != 0) {
                val b = (d.ipAddress and d.netmask) or d.netmask.inv()
                val bytes = ByteArray(4) { i -> ((b shr (i * 8)) and 0xFF).toByte() }
                list.add(InetAddress.getByAddress(bytes))
            }
        } catch (e: Exception) {
        }
        return list
    }

    private fun startScan() {
        val token = Any()
        scanToken = token
        thread(isDaemon = true, name = "wingart-scan") {
            var sock: DatagramSocket? = null
            try {
                sock = DatagramSocket(null as java.net.SocketAddress?)
                sock.reuseAddress = true
                sock.broadcast = true
                sock.soTimeout = 600
                sock.bind(InetSocketAddress(0))

                val msg = "WINGART_DISCOVER".toByteArray()
                val targets = broadcastTargets()
                val buf = ByteArray(256)

                while (scanToken === token) {
                    for (t in targets) {
                        try {
                            sock.send(DatagramPacket(msg, msg.size, t, Noir.DISCOVERY_PORT))
                        } catch (e: Exception) {
                        }
                    }
                    val end = System.currentTimeMillis() + 2000
                    while (scanToken === token && System.currentTimeMillis() < end) {
                        try {
                            val p = DatagramPacket(buf, buf.size)
                            sock.receive(p)
                            val parts = String(p.data, 0, p.length, Charsets.UTF_8).split("|")
                            val ip = p.address?.hostAddress
                            if (ip != null && parts.size >= 3 && parts[0] == "WINGART_HOST") {
                                val h = Host(parts[1], parts[2].toIntOrNull() ?: Noir.STREAM_PORT)
                                runOnUiThread {
                                    if (scanToken === token) addHost(ip, h)
                                }
                            }
                        } catch (e: SocketTimeoutException) {
                        }
                    }
                }
            } catch (e: Exception) {
                runOnUiThread { scanText.text = "Auto-search unavailable. Enter the address by hand." }
            } finally {
                try {
                    sock?.close()
                } catch (e: Exception) {
                }
            }
        }
    }

    private fun addHost(ip: String, h: Host) {
        if (hosts[ip] == h) return
        hosts[ip] = h
        scanText.text = "Projector found. Tap to connect."
        hostList.removeAllViews()
        for ((addr, host) in hosts) {
            val b = button("\u25B6  ${host.name}   \u00B7   $addr", false) {
                hostInput.setText(addr)
                connect(addr, host.port)
            }
            b.textSize = 14f
            b.letterSpacing = 0.04f
            hostList.add(b, top = 8)
        }
    }
}
