# AudioLink

[简体中文](README.md) · [Latest release](https://github.com/hahaheiha/AudioLink/releases/latest) · [User guide](dist/1.7.2/Guide.txt)

Stream audio between an Android phone and a Windows PC on the same local network. Use the phone as a microphone, a speaker, or both at once. No account or cloud service is required.

## Quick start

1. Download [AudioLink.exe](https://github.com/hahaheiha/AudioLink/releases/latest/download/AudioLink.exe) for Windows 10 or 11 with .NET Framework 4.8. Install [AudioLink.apk](https://github.com/hahaheiha/AudioLink/releases/latest/download/AudioLink.apk) on Android 8 or later. Use the EXE and APK from the same release. Windows 1.7.2 uses the Android 1.7.0 app and the `AL2` protocol. If you already have Android 1.7.0, update just the EXE.
2. Connect both devices to the same trusted network. Open the apps and choose a mode on the phone.
3. Tap the PC name. Match the six digits, review the selected devices and click **Allow connection** on the PC.
4. To switch languages, use the control at the top right of either app. **System** selects Simplified Chinese on Chinese systems and English elsewhere. Each device remembers its own setting.

| Phone mode | Phone mic → PC output | PC playback device → Phone speaker |
| --- | --- | --- |
| Mic | CABLE Input | Off |
| Speaker | Off | The device playing your PC audio |
| Both | CABLE Input | The physical speakers or headphones playing your PC audio |

## Calls and games

For a selectable microphone, install [VB-CABLE](https://vb-audio.com/Cable/) separately and restart Windows. Choose **CABLE Input** in AudioLink and **CABLE Output** as the microphone in the voice app. For a quick test, listen directly through headphones. Speaker mode works without a virtual driver.

Standard mic is the default. An explicit selection is remembered across updates. Voice call mode is optional and requests the phone's built-in voice processing. Both apps show the active mode. For two-way audio, use headphones to reduce feedback. The two inputs of the same virtual cable cannot act as independent routes.

During mic streaming, Max gap is the longest interval between complete mic frames received by the PC this session. Output drops counts frames discarded when the Windows playback queue was full. The counters reset on reconnect. A zero count does not rule out gaps before capture or in the voice app.

## Voice enhancement

Click Voice FX next to Phone mic → PC output. The master switch starts off. Changes apply live and are saved on this PC.

Start with Standard mic on the phone. Stacking Voice call and PC processing can suppress soft speech.

The initial preset uses Medium noise suppression and automatic gain. Echo cancellation starts off.

Each strength adapts to the noise background. Try Low to preserve soft speech or High for persistent fan noise.

Turn echo cancellation off with headphones. With Standard mic, enable Echo cancellation on Windows to select the processing location automatically. Noise suppression and gain stay on the PC.

In Both mode, send game and team chat audio to the selected playback device. Use Mute PC audio to avoid a second speaker. The phone uses the audio accepted by its player to cancel echo before uploading the mic signal. Check for confirmation in Voice FX.

In mic-only mode with Standard mic, open Voice FX and enable Echo cancellation. PC echo reference follows the Windows default playback device. If a game or calling app overrides that default, select its actual speakers here. You can switch during a call. AudioLink remembers your choice, warns if the device disconnects, and resumes when it returns. This setting is independent of the audio shared with the phone. The reference stays on the PC.

Voice call mode leaves echo control to Android, independent of the app switch. Phone echo cancellation requires ARM64 or x86-64 with compatible native libraries. If loading fails, an alert appears and audio continues without echo cancellation.

The Phone mic meter on Windows shows the signal sent to the selected output after voice processing and muting. The phone meter shows the audio sent to the PC.

## Playback and background use

- Windows shares the selected playback mix, including notifications. The PC can mute the selected output during streaming and restore its previous state on disconnect. If muting also silences your phone, uncheck **Mute PC audio**.
- Start the stream while the phone is unlocked. Allow notifications and unrestricted battery use. Android and manufacturer power policies can still interrupt a connection.
- Choose **Minimize to tray** to keep streaming after closing the Windows window. Right-click the tray icon to change this preference.
- Disconnect notifications include the session duration and local end time. Reconnecting starts a new timer. AudioLink does not save audio or connection history.

## Network and privacy

Use a trusted LAN. Discovery broadcasts device names in plain text over UDP (PC 43961, phone 43962). You can also enter the PC's IPv4 address manually. The phone initiates a TLS 1.2 stream to TCP 43961 on the PC. Verify the pairing code before approving. Audio uses 48 kHz, 16-bit PCM in 10 ms frames, mono from the phone and stereo from the PC.

## Build and test

The first Windows build or test fetches [SoundFlow.Extensions.WebRtc.Apm 1.4.2](https://www.nuget.org/packages/SoundFlow.Extensions.WebRtc.Apm/1.4.2) and checks its SHA-256. The EXE embeds only the Windows x86/x64 native APM libraries and [notices](THIRD-PARTY-NOTICES.txt). When enabled, the matching native module is extracted and verified under `%LOCALAPPDATA%\AudioLink\apm`. Processing is local and requires no .NET 8 runtime.

Use PowerShell on Windows with JDK 17, Android SDK Platform 35 and Build Tools 35.0.0. Extract [Zig 0.13.0 Windows x64](https://ziglang.org/download/0.13.0/zig-windows-x86_64-0.13.0.zip) under `.tools/zig-windows-x86_64-0.13.0/` (archive SHA-256 `d859994725ef9402381e557c60bb57497215682e355204d754ee3df75ee3c158`). The APK build cross-compiles the JNI bridge, uses the Android libraries from the same WebRTC package, and takes only the Android NDK libc++ runtime from a hash-checked fbjni 0.7.0 archive on Maven Central. Libraries and notices ship in the signed APK. No runtime downloads are needed.

Set `ANDROID_HOME` and `JAVA_HOME` to your local installations.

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
