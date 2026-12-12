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
        L.init(this)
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
        tv.letterSpacing = if (L.fa) 0f else spacing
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
        b.letterSpacing = if (L.fa) 0f else 0.12f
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

        val langRow = LinearLayout(this)
        langRow.orientation = LinearLayout.HORIZONTAL
        langRow.gravity = Gravity.CENTER
        langRow.addView(langChoice("English", false))
        langRow.addView(langChoice("فارسی", true))
        col.add(langRow, top = 0)

        col.add(label("WINGART SCREEN", 28f, Noir.FG, bold = true, spacing = 0.12f), top = 4)
        col.add(label(L.t("tagline"), 11f, Noir.DIM, italic = true, spacing = 0.18f), top = 4)

        val rule = View(this)
        rule.setBackgroundColor(Noir.LINE)
        val ruleLp = LinearLayout.LayoutParams(dp(80), dp(1))
        ruleLp.gravity = Gravity.CENTER_HORIZONTAL
        ruleLp.topMargin = dp(18)
        col.addView(rule, ruleLp)

        col.add(button(L.t("scan"), true) { startActivity(Intent(this, ScanActivity::class.java)) }, top = 20)

        col.add(label(L.t("now_showing"), 12f, Noir.FG, bold = true, spacing = 0.2f), top = 20)
        scanText = label(L.t("searching"), 13f, Noir.DIM, italic = true)
        col.add(scanText, top = 4)

        hostList = LinearLayout(this)
        hostList.orientation = LinearLayout.VERTICAL
        col.add(hostList, top = 6)

        col.add(label(L.t("or_enter"), 12f, Noir.FG, bold = true, spacing = 0.2f), top = 22)
        hostInput = input(L.t("host_hint"))
        hostInput.inputType = InputType.TYPE_CLASS_TEXT or InputType.TYPE_TEXT_VARIATION_URI
        col.add(hostInput, top = 8)

        pinInput = input(L.t("pin_hint"))
        pinInput.inputType = InputType.TYPE_CLASS_NUMBER
        pinInput.filters = arrayOf<InputFilter>(InputFilter.LengthFilter(4))
        col.add(pinInput, top = 10)

        col.add(button(L.t("connect"), false) { connect(hostInput.text.toString(), Noir.STREAM_PORT) }, top = 16)
        col.add(button(L.t("usb"), false) { connect("127.0.0.1", Noir.STREAM_PORT) }, top = 10)
        col.add(
            label(L.t("usb_note"), 12f, Noir.DIM, italic = true),
            top = 8
        )

        val about = label(L.t("about_link"), 13f, Noir.FG, bold = true, spacing = 0.1f)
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

    private fun langChoice(name: String, persian: Boolean): TextView {
        val active = L.fa == persian
        val tv = label(name, 14f, if (active) Noir.FG else Noir.DIM, bold = active)
        tv.setPadding(dp(14), dp(8), dp(14), dp(8))
        tv.setOnClickListener {
            if (L.fa != persian) {
                L.set(this, persian)
                recreate()
            }
        }
        return tv
    }

    private fun versionName(): String =
        try {
            packageManager.getPackageInfo(packageName, 0).versionName ?: ""
        } catch (e: Exception) {
            ""
        }

    private fun showAbout() {
        val msg = L.f("about_body", versionName())
        AlertDialog.Builder(this, AlertDialog.THEME_DEVICE_DEFAULT_DARK)
            .setTitle(L.t("about_title"))
            .setMessage(msg)
            .setPositiveButton(L.t("open_tg")) { _, _ ->
                try {
                    startActivity(Intent(Intent.ACTION_VIEW, Uri.parse("https://t.me/wingartstudio")))
                } catch (e: Exception) {
                    toast(L.t("no_app"))
                }
            }
            .setNegativeButton(L.t("close"), null)
            .show()
    }

    private fun toast(msg: String) = Toast.makeText(this, msg, Toast.LENGTH_LONG).show()

    // ------------------------------------------------------------------ connect

    private fun connect(rawHost: String, port: Int) {
        var host = rawHost.trim()
        var targetPort = port
        val colon = host.lastIndexOf(':')
        if (colon > 0) {
            val pp = host.substring(colon + 1).toIntOrNull()
            if (pp != null) {
                targetPort = pp
                host = host.substring(0, colon)
            }
        }
        val pin = pinInput.text.toString().trim()
        if (host.isEmpty()) {
            toast(L.t("toast_host"))
            return
        }
        if (pin.length != 4) {
            toast(L.t("toast_pin"))
            pinInput.requestFocus()
            return
        }
        if (host != "127.0.0.1") prefs.edit().putString("host", host).apply()
        prefs.edit().putString("pin", pin).apply()

        val i = Intent(this, ViewerActivity::class.java)
        i.putExtra("host", host)
        i.putExtra("port", targetPort)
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
                runOnUiThread { scanText.text = L.t("autosearch_fail") }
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
        scanText.text = L.t("found")
        hostList.removeAllViews()
        for ((addr, host) in hosts) {
            val b = button("\u25B6  ${host.name}   \u00B7   $addr", false) {
                hostInput.setText(addr)
                connect(addr, host.port)
            }
            b.textSize = 14f
            b.letterSpacing = 0f
            hostList.add(b, top = 8)
        }
    }
}
