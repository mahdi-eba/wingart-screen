# WingArt Screen

Turn an Android phone or tablet into a second screen for Windows, over Wi-Fi or a USB cable.
Light, quiet, black-and-white — a small silver-screen projector for your desk.

Made by **WingArt Studio** · https://t.me/wingartstudio

## Download
Go to **Releases** and take:
- `WingArtScreen-Setup-x64.exe` — Windows 64-bit
- `WingArtScreen-Setup-x86.exe` — Windows 32-bit
- `WingArtScreen.apk` — Android 5.0+

## Use it
1. Install and open **WingArt Screen** on the PC. It starts broadcasting and shows a 4-digit access code.
2. Open the app on the phone. Your PC appears under *Now showing*; type the code and tap it.
   (If it doesn't appear, enter the PC address by hand.)
3. **USB cable:** turn on *Developer options → USB debugging* on the phone, plug it in, press
   *USB CABLE SETUP* on the PC, then tap *USB CABLE* on the phone.

## Extend mode (real second monitor)
Windows only gives you a second monitor if a display exists for it. Install a virtual display driver
(free, open source: https://github.com/VirtualDrivers/Virtual-Display-Driver/releases, Windows 10/11),
set the new monitor to *Extend these displays* in Windows Settings, then pick it under **Screen to share**.
The button *Add a virtual screen* in the PC app walks you through it. Without a virtual display the app
mirrors your main screen.

## Touch
Tap = click · drag = drag · hold = right-click · two-finger drag = scroll.
Turn it off from the PC (checkbox) or from the ☰ menu on the phone. Windows ignores injected input on
elevated (administrator) windows and on the UAC prompt.

## Phone menu (☰, top-right)
Touch on/off · orientation (landscape / portrait / auto) · disconnect.

## Speed
Frames that did not change are not sent. If the link is slow, picture quality drops by itself and recovers.

## Releases and versions
Every push to `main` runs `.github/workflows/build.yml`, builds both installers and the APK, bumps the
version automatically (`1.0.<run number>`) and publishes a GitHub Release.

## Layout
- `host/` — Windows app (C#, .NET Framework 4.8, WinForms, no external packages)
- `installer/` — Inno Setup script (also adds the firewall rule and bundles adb)
- `android/` — Android app (Kotlin, no external libraries)
- `tools/make_icons.py` — regenerates the icons

## Protocol (v1)
- UDP 47800: phone sends `WINGART_DISCOVER`, PC replies `WINGART_HOST|name|47801`
- TCP 47801: phone sends `HELLO <pin> <width> <height>\n`, PC replies `OK\n` or `DENY\n`, then frames of
  `[int32 big-endian length][JPEG]`. Five wrong codes in a minute lock the PC out for that minute.

## Logs
Windows: `%AppData%\WingArtScreen\log.txt` (About Us → Open log folder). Send it with bug reports.

## Build locally
- Windows: `dotnet build host/WingArtScreen.Host.csproj -c Release -p:PlatformTarget=x64`
- Android: open `android/` in Android Studio, or `gradle -p android assembleRelease`
