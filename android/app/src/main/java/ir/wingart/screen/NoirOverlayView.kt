package ir.wingart.screen

import android.content.Context
import android.graphics.Bitmap
import android.graphics.BitmapShader
import android.graphics.Canvas
import android.graphics.Color
import android.graphics.Paint
import android.graphics.RadialGradient
import android.graphics.Shader
import android.view.View
import java.util.Random

/** Film grain, a soft vignette and the odd projector scratch. Draws on top and never takes touches. */
class NoirOverlayView(context: Context) : View(context) {

    private val rnd = Random()
    private val tile = 160
    private val grainPaint = Paint()
    private val vignettePaint = Paint()
    private val scratchPaint = Paint()

    init {
        isClickable = false
        isFocusable = false
        val px = IntArray(tile * tile) {
            val v = rnd.nextInt(256)
            Color.rgb(v, v, v)
        }
        val bmp = Bitmap.createBitmap(px, tile, tile, Bitmap.Config.ARGB_8888)
        grainPaint.shader = BitmapShader(bmp, Shader.TileMode.REPEAT, Shader.TileMode.REPEAT)
        scratchPaint.color = Color.WHITE
        scratchPaint.strokeWidth = 1f
    }

    override fun onSizeChanged(w: Int, h: Int, oldw: Int, oldh: Int) {
        super.onSizeChanged(w, h, oldw, oldh)
        vignettePaint.shader = RadialGradient(
            w / 2f, h / 2f, maxOf(w, h) * 0.75f,
            intArrayOf(Color.TRANSPARENT, 0xCC000000.toInt()),
            floatArrayOf(0.55f, 1f), Shader.TileMode.CLAMP
        )
    }

    override fun onDraw(canvas: Canvas) {
        val w = width.toFloat()
        val h = height.toFloat()
        canvas.drawRect(0f, 0f, w, h, vignettePaint)

        val dx = rnd.nextInt(tile)
        val dy = rnd.nextInt(tile)
        grainPaint.alpha = 20 + rnd.nextInt(14)
        canvas.save()
        canvas.translate(-dx.toFloat(), -dy.toFloat())
        canvas.drawRect(dx.toFloat(), dy.toFloat(), dx + w, dy + h, grainPaint)
        canvas.restore()

        if (rnd.nextInt(14) == 0) {
            scratchPaint.alpha = 18 + rnd.nextInt(20)
            val x = rnd.nextFloat() * w
            canvas.drawLine(x, 0f, x + rnd.nextFloat() * 4f - 2f, h, scratchPaint)
        }
        postInvalidateDelayed(90)
    }
}
