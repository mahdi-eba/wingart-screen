using System.Collections.Generic;

namespace WingArtScreen
{
    /// <summary>English / Persian texts. Fa = true switches everything to Persian.</summary>
    internal static class Lang
    {
        public static bool Fa;

        private static readonly Dictionary<string, string[]> D = new Dictionary<string, string[]>
        {
            { "tagline", new[] { "A SECOND SCREEN FOR THE SILVER AGE", "مانیتور دوم، به سبک سینمای قدیم" } },
            { "nav_main", new[] { "PROJECTION", "پخش تصویر" } },
            { "nav_about", new[] { "ABOUT US", "درباره ما" } },
            { "access_code", new[] { "ACCESS CODE", "کد دسترسی" } },
            { "new_code", new[] { "NEW CODE", "کد جدید" } },
            { "st_wait", new[] { "ON AIR  -  waiting for a viewer", "در حال پخش - منتظر اتصال گوشی" } },
            { "st_live", new[] { "LIVE  -  {0}", "متصل شد - {0}" } },
            { "st_off", new[] { "OFF AIR", "پخش خاموش است" } },
            { "addr", new[] { "PC address:  ", "آدرس کامپیوتر:  " } },
            { "no_net", new[] { "Not connected to a network.\r\nUSB cable mode still works.", "به هیچ شبکه‌ای وصل نیستی.\r\nحالت کابل USB همچنان کار می‌کنه." } },
            { "quality", new[] { "PICTURE QUALITY", "کیفیت تصویر" } },
            { "q_low", new[] { "Low  (fastest)", "کم (سریع‌ترین)" } },
            { "q_bal", new[] { "Balanced", "متعادل" } },
            { "q_high", new[] { "High", "بالا" } },
            { "q_ultra", new[] { "Ultra", "فوق‌العاده" } },
            { "fps", new[] { "FRAME RATE", "تعداد فریم" } },
            { "screen", new[] { "SCREEN TO SHARE", "صفحه‌ای که نمایش داده بشه" } },
            { "mon_main", new[] { "Main display (mirror)", "صفحه‌ی اصلی (میرور)" } },
            { "mon_disp", new[] { "Display", "نمایشگر" } },
            { "mon_tag", new[] { " (main)", " (اصلی)" } },
            { "qr_hint", new[] { "Scan with the phone app", "با اپ گوشی اسکن کن" } },
            { "touch", new[] { "Allow touch control from the phone / tablet", "اجازه‌ی کنترل با لمس از گوشی / تبلت" } },
            { "btn_stop", new[] { "STOP BROADCAST", "توقف پخش" } },
            { "btn_start", new[] { "START BROADCAST", "شروع پخش" } },
            { "btn_usb", new[] { "USB CABLE SETUP", "راه‌اندازی کابل USB" } },
            { "btn_virtual", new[] { "ADD A VIRTUAL SCREEN (EXTEND)", "افزودن مانیتور مجازی (Extend)" } },
            { "usb_looking", new[] { "Looking for your phone...", "در حال پیدا کردن گوشی..." } },
            { "usb_unauth", new[] { "Phone found but not authorized. Unlock it and accept the \"Allow USB debugging\" prompt, then try again.", "گوشی پیدا شد ولی مجوز نداره. قفلش رو باز کن، پیام «Allow USB debugging» رو تأیید کن و دوباره امتحان کن." } },
            { "usb_nodev", new[] { "No phone found. Plug in the cable and turn on Developer options > USB debugging, then try again.", "گوشی پیدا نشد. کابل رو وصل کن و USB debugging رو توی Developer options روشن کن، بعد دوباره امتحان کن." } },
            { "usb_ready", new[] { "USB ready. On the phone, tap \"USB CABLE\".", "کابل آماده‌ست. توی گوشی روی «کابل USB» بزن." } },
            { "usb_noadb", new[] { "adb was not found. Reinstall WingArt Screen with the setup file (it includes adb).", "adb پیدا نشد. برنامه رو با فایل نصبی دوباره نصب کن (adb همراهشه)." } },
            { "usb_tunnel", new[] { "adb could not open the tunnel: {0}", "adb نتونست تونل رو باز کنه: {0}" } },
            { "usb_fail", new[] { "USB setup failed: {0}", "راه‌اندازی USB ناموفق بود: {0}" } },
            { "about_desc", new[] {
                "Turn your Android phone or tablet into a second screen for Windows, over Wi-Fi or a USB cable. Light on resources, quiet, and dressed in black and white.",
                "گوشی یا تبلت اندرویدیت رو با وای‌فای یا کابل USB به مانیتور دوم ویندوز تبدیل کن. سبک، ساده و سیاه‌وسفید." } },
            { "about_made", new[] { "Made with care by WingArt Studio.", "ساخته‌شده با دقت توسط استودیو وینگ‌آرت" } },
            { "ver", new[] { "version", "نسخه" } },
            { "open_log", new[] { "OPEN LOG FOLDER", "باز کردن پوشه‌ی لاگ" } },
            { "tray_open", new[] { "Open WingArt Screen", "باز کردن WingArt Screen" } },
            { "tray_exit", new[] { "Exit", "خروج" } },
            { "tray_balloon", new[] { "Still running in the tray. Right-click the icon to exit.", "برنامه هنوز توی تری (کنار ساعت) فعاله. برای خروج روی آیکون راست‌کلیک کن." } },
            { "virt_title", new[] { "WingArt Screen - Extend mode", "WingArt Screen - حالت Extend" } },
            { "virt_text", new[] {
                "Extend mode needs a virtual monitor. WingArt Screen can stream any display you choose, so any virtual display driver works.\n\n" +
                "Free and open source option for Windows 10/11: Virtual Display Driver.\n" +
                "1. Download and install it from its releases page.\n" +
                "2. In Windows Settings > System > Display, set the new monitor to \"Extend these displays\".\n" +
                "3. Come back here and pick it under \"Screen to share\".\n\n" +
                "Open the download page now?",
                "حالت Extend به یک مانیتور مجازی نیاز داره. WingArt Screen هر نمایشگری رو که انتخاب کنی پخش می‌کنه، پس هر درایور نمایشگر مجازی جواب میده.\n\n" +
                "گزینه‌ی رایگان و متن‌باز برای ویندوز ۱۰/۱۱: Virtual Display Driver.\n" +
                "۱. از صفحه‌ی Releases دانلود و نصبش کن.\n" +
                "۲. توی Settings > System > Display مانیتور جدید رو روی «Extend these displays» بذار.\n" +
                "۳. برگرد اینجا و همون رو از «صفحه‌ای که نمایش داده بشه» انتخاب کن.\n\n" +
                "صفحه‌ی دانلود باز بشه؟" } },
            { "port_busy", new[] { "Port {0} is busy or blocked. Is another copy running?", "پورت {0} مشغوله یا بسته‌ست. شاید یه نسخه‌ی دیگه از برنامه باز باشه؟" } },
        };

        public static string T(string key)
        {
            string[] v;
            if (!D.TryGetValue(key, out v)) return key;
            return Fa ? v[1] : v[0];
        }

        public static string F(string key, params object[] args)
        {
            return string.Format(T(key), args);
        }
    }
}
