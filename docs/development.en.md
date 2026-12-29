# AudioLink development guide

[Home](../README.en.md) · [User guide](guide.en.md) · [简体中文](development.md)

## Audio transport

Discovery and the application handshake inside TLS use the `AL2` marker. The request byte combines direction (1 mic, 2 speaker, 3 both) and transport (0 LAN, 4 USB tethering, 8 ADB). Pairing and reconnection bind the entire byte. ADB uses `adb -d reverse --no-rebind tcp:43963 tcp:43961` with loopback on both ends. A reconnect cannot add another direction or change the PC playback device shared with the phone.

Audio travels in 10 ms frames of 48 kHz, 16-bit little-endian PCM. Each mic frame carries 960 bytes of mono audio. Each playback frame carries 1,920 bytes of stereo audio. A full-duplex connection uses about 2.30 Mbps of audio payload.

## Build and test

The first Windows build or test fetches [SoundFlow.Extensions.WebRtc.Apm 1.4.2](https://www.nuget.org/packages/SoundFlow.Extensions.WebRtc.Apm/1.4.2) and checks its SHA-256. The EXE embeds only the Windows x86/x64 native APM libraries and [notices](../THIRD-PARTY-NOTICES.txt). When enabled, the matching native module is extracted and verified under `%LOCALAPPDATA%\AudioLink\apm`. Processing is local and requires no .NET 8 runtime.

Use PowerShell on Windows with JDK 17, Android SDK Platform 35 and Build Tools 35.0.0. Extract [Zig 0.13.0 Windows x64](https://ziglang.org/download/0.13.0/zig-windows-x86_64-0.13.0.zip) under `.tools/zig-windows-x86_64-0.13.0/` (archive SHA-256 `d859994725ef9402381e557c60bb57497215682e355204d754ee3df75ee3c158`). The APK build cross-compiles the JNI bridge, uses the Android libraries from the same WebRTC package, and takes only the Android NDK libc++ runtime from a hash-checked fbjni 0.7.0 archive on Maven Central. Libraries and notices ship in the signed APK. No runtime downloads are needed.

Run the commands from the repository root. Set `ANDROID_HOME` and `JAVA_HOME` to your local installations.

```powershell
.\build.ps1 -AndroidJar "$env:ANDROID_HOME\platforms\android-35\android.jar" -BuildTools "$env:ANDROID_HOME\build-tools\35.0.0" -Jdk "$env:JAVA_HOME"
# Windows only
.\build.ps1 -WindowsOnly
# Run with VB-CABLE idle and another playback device available
.\tests\test.ps1
# Synthetic phone Java/JNI test on x64 Windows
.\tests\phone-echo.ps1
.\tests\ui.ps1
```

The Windows executable is unsigned. The build script creates a local Android signing key under `.tools` on the first build. Keep the key and its password private. Self-built APKs signed with another key cannot update the release APK in place.

## On-device checks

- Start a LAN stream, unplug the phone and lock it for 30 minutes. Check the mic at 1, 10 and 30 minutes.
- Mute and unmute from the phone notification. Check the Windows meter each time.
- Drop Wi-Fi briefly, restore the same network and verify that streaming resumes. Stop intentionally and confirm that the microphone is released.
- Try speaker mode without microphone permission. Check stereo playback, mute, silence and resume.
- Test both directions with headphones. Muting one direction should leave the other running.
- Disable Wi-Fi, enable USB tethering and check the USB tether label under LAN. Test discovery, manual IPv4 and all three modes. Unplug and check that the session drops without a LAN fallback.
- Disable tethering, check USB direct and test switch persistence, ADB authorization, pairing, screen lock and a brief unplug/replug. Compare `adb -d reverse --list` before, during and after use to check that pre-existing mappings survive.
- Test Wi-Fi and USB tethering together. Check route labels and the mobile data warning. Switch to Settings during a stream, change the language and return to Audio. Verify the stream and mute state. Turn off tethering and check that the warning clears.
