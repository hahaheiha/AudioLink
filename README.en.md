# AudioLink

Use your Android phone as a microphone and speaker for Windows over LAN, USB tethering or USB debugging (ADB). No account is required, and streaming can continue with the screen locked.

[Download](https://github.com/hahaheiha/AudioLink/releases/latest) · [User guide](docs/guide.en.md) · [Build and test](docs/development.en.md) · [简体中文](README.md)

## Three ways to use your phone

| Mode | What it does |
| --- | --- |
| Mic | Use the phone microphone for calls, meetings and in-game chat on your PC. |
| Speaker | Listen to stereo PC audio on your phone. Optionally mute the PC speakers and restore them on disconnect. |
| Both | Listen and talk at the same time. Mute either direction independently. |

- **Voice enhancement** offers three noise suppression levels, automatic gain and echo cancellation. Follow the Windows default speakers or choose a specific output as the echo reference.
- **Local connections** support automatic discovery, pairing codes, encrypted audio and reconnection after short interruptions.
- **Background controls** include a Windows tray menu, disconnect alerts and session duration. Choose English or Simplified Chinese independently on each device.

## Quick start

1. Run [AudioLink.exe](https://github.com/hahaheiha/AudioLink/releases/latest/download/AudioLink.exe) on Windows 10 or 11 and install [AudioLink.apk](https://github.com/hahaheiha/AudioLink/releases/latest/download/AudioLink.apk) on Android 8.0 or later.
2. Join the same trusted network or follow the [USB guide](docs/guide.en.md#usb). On your phone, select Network (includes USB tethering) or USB direct.
3. Match the six-digit code, check the selected audio devices and click **Allow connection** on the PC.

**For calls and games**, install [VB-CABLE](https://vb-audio.com/Cable/) separately. Choose **CABLE Input** in AudioLink and **CABLE Output** as the microphone in your voice app. Speaker mode needs no virtual driver.
