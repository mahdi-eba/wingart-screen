package ir.wingart.screen

import android.Manifest
import android.app.Activity
import android.content.Intent
import android.content.pm.PackageManager
import android.graphics.Color
import android.graphics.Typeface
import android.graphics.drawable.GradientDrawable
import android.hardware.Camera
import android.net.Uri
import android.os.Build
import android.os.Bundle
import android.view.Gravity
import android.view.Surface
import android.view.SurfaceHolder
import android.view.SurfaceView
import android.view.View
import android.view.WindowManager
import android.widget.FrameLayout
import android.widget.TextView
import android.widget.Toast
import com.google.zxing.BarcodeFormat
import com.google.zxing.BinaryBitmap
import com.google.zxing.DecodeHintType
import com.google.zxing.MultiFormatReader
import com.google.zxing.PlanarYUVLuminanceSource
import com.google.zxing.common.HybridBinarizer
import java.util.concurrent.Executors
import java.util.concurrent.atomic.AtomicBoolean

/**
 * Scans the QR code shown by WingArt Screen on the PC and connects straight away.
 * Payload:  wingart://c?h=127.0.0.1,192.168.1.5&p=47801&c=1234
 */
@Suppress("DEPRECATION")
class ScanActivity : Activity(), SurfaceHolder.Callback, Camera.PreviewCallback {

    private lateinit var surfaceView: SurfaceView
    private var camera: Camera? = null
    private var previewW = 0
    private var previewH = 0
    private var surfaceReady = false
    private var permitted = false
    private var lastWarn = 0L

    private val busy = AtomicBoolean(false)
    private val done = AtomicBoolean(false)
    private val exec = Executors.newSingleThreadExecutor()
    private val reader = MultiFormatReader()

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        L.init(this)
        window.addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON)

        reader.setHints(
            mapOf<DecodeHintType, Any>(
                DecodeHintType.POSSIBLE_FORMATS to listOf(BarcodeFormat.QR_CODE),
                DecodeHintType.TRY_HARDER to true
            )
        )

        val dm = resources.displayMetrics
        val dens = dm.density

        val root = FrameLayout(this)
        root.setBackgroundColor(Color.BLACK)

        surfaceView = SurfaceView(this)
        surfaceView.holder.addCallback(this)
        root.addView(surfaceView)

        val aim = View(this)
        val box = GradientDrawable()
        box.setColor(Color.TRANSPARENT)
        box.setStroke((3 * dens).toInt(), Noir.FG)
        aim.background = box
        val side = (minOf(dm.widthPixels, dm.heightPixels) * 0.62f).toInt()
        val alp = FrameLayout.LayoutParams(side, side)
        alp.gravity = Gravity.CENTER
        root.addView(aim, alp)

        val hint = TextView(this)
        hint.text = L.t("scan_hint")
        hint.setTextColor(Noir.FG)
        hint.typeface = Typeface.create(Typeface.SERIF, Typeface.ITALIC)
        hint.textSize = 16f
        hint.gravity = Gravity.CENTER
        hint.setBackgroundColor(0xB0000000.toInt())
        val pad = (16 * dens).toInt()
        hint.setPadding(pad, pad, pad, pad)
        val hlp = FrameLayout.LayoutParams(FrameLayout.LayoutParams.MATCH_PARENT, FrameLayout.LayoutParams.WRAP_CONTENT)
        hlp.gravity = Gravity.BOTTOM
        root.addView(hint, hlp)

        setContentView(root)

        permitted = if (Build.VERSION.SDK_INT >= 23) {
            checkSelfPermission(Manifest.permission.CAMERA) == PackageManager.PERMISSION_GRANTED
        } else {
            true
        }
        if (!permitted && Build.VERSION.SDK_INT >= 23) {
            requestPermissions(arrayOf(Manifest.permission.CAMERA), 7)
        }
    }

    override fun onRequestPermissionsResult(requestCode: Int, permissions: Array<out String>, grantResults: IntArray) {
        super.onRequestPermissionsResult(requestCode, permissions, grantResults)
        permitted = grantResults.isNotEmpty() && grantResults[0] == PackageManager.PERMISSION_GRANTED
        if (permitted) {
            startCamera()
        } else {
            Toast.makeText(this, L.t("cam_denied"), Toast.LENGTH_LONG).show()
            finish()
        }
    }

    override fun onResume() {
        super.onResume()
        startCamera()
    }

    override fun onPause() {
        super.onPause()
        stopCamera()
    }

    override fun onDestroy() {
        super.onDestroy()
        exec.shutdownNow()
    }

    // ------------------------------------------------------------------ surface

    override fun surfaceCreated(holder: SurfaceHolder) {
        surfaceReady = true
        startCamera()
    }

    override fun surfaceChanged(holder: SurfaceHolder, format: Int, width: Int, height: Int) {}

    override fun surfaceDestroyed(holder: SurfaceHolder) {
        surfaceReady = false
        stopCamera()
    }

    // ------------------------------------------------------------------ camera

    private fun displayOrientation(info: Camera.CameraInfo): Int {
        val degrees = when (windowManager.defaultDisplay.rotation) {
            Surface.ROTATION_90 -> 90
            Surface.ROTATION_180 -> 180
            Surface.ROTATION_270 -> 270
            else -> 0
        }
        return if (info.facing == Camera.CameraInfo.CAMERA_FACING_FRONT) {
            (360 - (info.orientation + degrees) % 360) % 360
        } else {
            (info.orientation - degrees + 360) % 360
        }
    }

    private fun startCamera() {
        if (camera != null || !surfaceReady || !permitted || done.get()) return
        try {
            var id = 0
            val info = Camera.CameraInfo()
            for (i in 0 until Camera.getNumberOfCameras()) {
                Camera.getCameraInfo(i, info)
                if (info.facing == Camera.CameraInfo.CAMERA_FACING_BACK) {
                    id = i
                    break
                }
            }
            Camera.getCameraInfo(id, info)

            val cam = Camera.open(id)
            val p = cam.parameters
            val dm = resources.displayMetrics
            val screenRatio = maxOf(dm.widthPixels, dm.heightPixels).toFloat() / minOf(dm.widthPixels, dm.heightPixels)

            var best: Camera.Size? = null
            var bestScore = Float.MAX_VALUE
            for (sz in p.supportedPreviewSizes) {
                if (sz.width < 640) continue
                val ratio = sz.width.toFloat() / sz.height
                val score = Math.abs(ratio - screenRatio) * 10f + Math.abs(sz.width - 1280) / 1280f
                if (score < bestScore) {
                    bestScore = score
                    best = sz
                }
            }
            val size = best ?: p.supportedPreviewSizes[0]
            p.setPreviewSize(size.width, size.height)
            val modes = p.supportedFocusModes
            if (modes != null && modes.contains(Camera.Parameters.FOCUS_MODE_CONTINUOUS_PICTURE)) {
                p.focusMode = Camera.Parameters.FOCUS_MODE_CONTINUOUS_PICTURE
            }
            cam.parameters = p
            cam.setDisplayOrientation(displayOrientation(info))
            cam.setPreviewDisplay(surfaceView.holder)
            cam.setPreviewCallback(this)
            cam.startPreview()

            previewW = size.width
            previewH = size.height
            camera = cam
        } catch (e: Exception) {
            Toast.makeText(this, L.t("cam_fail"), Toast.LENGTH_LONG).show()
            finish()
        }
    }

    private fun stopCamera() {
        val cam = camera ?: return
        camera = null
        try {
            cam.setPreviewCallback(null)
            cam.stopPreview()
        } catch (e: Exception) {
        }
        try {
            cam.release()
        } catch (e: Exception) {
        }
    }

    // ------------------------------------------------------------------ decoding

    override fun onPreviewFrame(data: ByteArray?, cam: Camera?) {
        if (data == null || done.get()) return
        if (!busy.compareAndSet(false, true)) return
        val copy = data.clone()
        val w = previewW
        val h = previewH
        try {
            exec.execute {
                try {
                    val src = PlanarYUVLuminanceSource(copy, w, h, 0, 0, w, h, false)
                    val result = reader.decodeWithState(BinaryBitmap(HybridBinarizer(src)))
                    handle(result.text)
                } catch (e: Exception) {
                    // no QR code in this frame
                } finally {
                    reader.reset()
                    busy.set(false)
                }
            }
        } catch (e: Exception) {
            busy.set(false)
        }
    }

    private fun handle(text: String?) {
        if (text == null || done.get()) return
        val uri = try {
            Uri.parse(text)
        } catch (e: Exception) {
            return
        }
        val hosts = uri.getQueryParameter("h")
        val pin = uri.getQueryParameter("c")
        if (uri.scheme != "wingart" || hosts == null || pin == null) {
            val now = System.currentTimeMillis()
            if (now - lastWarn > 3000) {
                lastWarn = now
                runOnUiThread { Toast.makeText(this, L.t("scan_bad"), Toast.LENGTH_SHORT).show() }
            }
            return
        }
        val port = uri.getQueryParameter("p")?.toIntOrNull() ?: Noir.STREAM_PORT
        if (!done.compareAndSet(false, true)) return

        runOnUiThread {
            val firstLan = hosts.split(",").map { it.trim() }.firstOrNull { it.isNotEmpty() && it != "127.0.0.1" }
            val ed = getSharedPreferences("wingart", MODE_PRIVATE).edit()
            ed.putString("pin", pin)
            if (firstLan != null) ed.putString("host", firstLan)
            ed.apply()

            val i = Intent(this, ViewerActivity::class.java)
            i.putExtra("host", hosts)
            i.putExtra("port", port)
            i.putExtra("pin", pin)
            startActivity(i)
            finish()
        }
    }
}
