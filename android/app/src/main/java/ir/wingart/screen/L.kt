package ir.wingart.screen

import android.content.Context
import java.util.Locale

/** English / Persian texts. The choice is remembered; the first launch follows the phone's language. */
object L {
    var fa = false

    private val m: Map<String, Array<String>> = mapOf(
        "tagline" to arrayOf("A SECOND SCREEN FOR THE SILVER AGE", "مانیتور دوم، به سبک سینمای قدیم"),
        "now_showing" to arrayOf("NOW SHOWING", "کامپیوترهای پیدا شده"),
        "searching" to arrayOf("Searching for projectors on this network...", "در حال جستجوی کامپیوتر توی این شبکه..."),
        "found" to arrayOf("Projector found. Tap to connect.", "کامپیوتر پیدا شد. برای اتصال لمسش کن."),
        "autosearch_fail" to arrayOf("Auto-search unavailable. Enter the address by hand.", "جستجوی خودکار کار نکرد. آدرس رو دستی وارد کن."),
        "or_enter" to arrayOf("OR ENTER BY HAND", "یا دستی وارد کن"),
        "host_hint" to arrayOf("PC address (e.g. 192.168.1.5)", "آدرس کامپیوتر (مثلاً 192.168.1.5)"),
        "pin_hint" to arrayOf("4-digit access code", "کد دسترسی ۴ رقمی"),
        "connect" to arrayOf("CONNECT", "اتصال"),
        "usb" to arrayOf("USB CABLE", "کابل USB"),
        "usb_note" to arrayOf(
            "Cable mode: plug in, turn on USB debugging, then press \"USB CABLE SETUP\" in WingArt Screen on your PC.",
            "حالت کابل: گوشی رو وصل کن، USB debugging رو روشن کن، بعد توی برنامه‌ی ویندوز «راه‌اندازی کابل USB» رو بزن."
        ),
        "about_link" to arrayOf("ABOUT US  ·  درباره ما", "درباره ما  ·  ABOUT US"),
        "about_title" to arrayOf("About Us", "درباره ما"),
        "about_body" to arrayOf(
            "WingArt Screen  v%s\n\nTurn your Android phone or tablet into a second screen for Windows, over Wi-Fi or USB cable.\n\nMade with care by WingArt Studio.\nدرباره ما: ساخته‌شده توسط استودیو وینگ‌آرت\n\nhttps://t.me/wingartstudio",
            "WingArt Screen  v%s\n\nگوشی یا تبلت اندرویدیت رو با وای‌فای یا کابل USB به مانیتور دوم ویندوز تبدیل کن.\n\nساخته‌شده با دقت توسط استودیو وینگ‌آرت.\n\nhttps://t.me/wingartstudio"
        ),
        "open_tg" to arrayOf("Open Telegram", "باز کردن تلگرام"),
        "close" to arrayOf("Close", "بستن"),
        "no_app" to arrayOf("No app can open this link", "برنامه‌ای برای باز کردن این لینک نیست"),
        "toast_host" to arrayOf("Enter the PC address, or pick a projector from the list", "آدرس کامپیوتر رو وارد کن یا یکی از لیست انتخاب کن"),
        "toast_pin" to arrayOf("Enter the 4-digit access code shown on your PC", "کد ۴ رقمی نمایش‌داده‌شده توی برنامه‌ی ویندوز رو وارد کن"),
        "connecting" to arrayOf("Connecting to %s...", "در حال اتصال به %s..."),
        "wrong_code" to arrayOf("Wrong access code.\nCheck the number on your PC.", "کد دسترسی اشتباهه.\nعدد توی برنامه‌ی ویندوز رو چک کن."),
        "lost" to arrayOf("Signal lost.\nReconnecting...", "ارتباط قطع شد.\nدر حال اتصال دوباره..."),
        "usb_hint" to arrayOf("USB tunnel is not open. On the PC, press \"USB CABLE SETUP\" first.", "تونل USB باز نیست. اول توی برنامه‌ی ویندوز «راه‌اندازی کابل USB» رو بزن."),
        "scan" to arrayOf("SCAN QR CODE", "اسکن QR کد"),
        "scan_hint" to arrayOf("Point the camera at the QR code shown in WingArt Screen on your PC", "دوربین رو روی QR کدی که توی برنامه‌ی ویندوز نشون داده میشه بگیر"),
        "cam_denied" to arrayOf("Camera permission is needed to scan the QR code", "برای اسکن QR کد، اجازه‌ی دوربین لازمه"),
        "cam_fail" to arrayOf("Could not open the camera", "دوربین باز نشد"),
        "scan_bad" to arrayOf("This is not a WingArt Screen code", "این QR کد مال WingArt Screen نیست"),
        "menu_touch" to arrayOf("Touch control: %s", "کنترل با لمس: %s"),
        "on" to arrayOf("ON", "روشن"),
        "off" to arrayOf("OFF", "خاموش"),
        "menu_orient" to arrayOf("Orientation: %s", "جهت صفحه: %s"),
        "landscape" to arrayOf("LANDSCAPE", "افقی"),
        "portrait" to arrayOf("PORTRAIT", "عمودی"),
        "auto" to arrayOf("AUTO", "خودکار"),
        "menu_lang" to arrayOf("Language: English  (tap for فارسی)", "زبان: فارسی  (برای English لمس کن)"),
        "menu_disconnect" to arrayOf("Disconnect", "قطع اتصال")
    )

    fun init(ctx: Context) {
        val p = ctx.getSharedPreferences("wingart", Context.MODE_PRIVATE)
        val saved = p.getString("lang", null)
        fa = if (saved != null) saved == "fa" else Locale.getDefault().language == "fa"
    }

    fun set(ctx: Context, persian: Boolean) {
        fa = persian
        ctx.getSharedPreferences("wingart", Context.MODE_PRIVATE).edit().putString("lang", if (persian) "fa" else "en").apply()
    }

    fun t(key: String): String {
        val v = m[key] ?: return key
        return if (fa) v[1] else v[0]
    }

    fun f(key: String, arg: String): String = String.format(t(key), arg)
}
