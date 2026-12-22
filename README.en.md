# AudioLink

[简体中文](README.md) · [Latest release](https://github.com/hahaheiha/AudioLink/releases/latest) · [User guide](dist/1.5.0/Guide.txt)

Stream audio between an Android phone and a Windows PC on the same local network. Use the phone as a microphone, a speaker, or both at once. No account or cloud service is required.

## Quick start

1. Download [AudioLink.exe](https://github.com/hahaheiha/AudioLink/releases/latest/download/AudioLink.exe) for Windows 10 or 11 with .NET Framework 4.8. Install [AudioLink.apk](https://github.com/hahaheiha/AudioLink/releases/latest/download/AudioLink.apk) on Android 8 or later.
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

## Windows voice enhancement

Click Voice FX next to Phone mic → PC output. The master switch starts off. Changes apply live and are saved on this PC.

Start with Standard mic on the phone. Stacking Voice call and PC processing can suppress soft speech.

The initial preset uses Medium noise suppression and automatic gain. Echo cancellation starts off.

Each strength adapts to the noise background. Try Low to preserve soft speech or High for persistent fan noise.

Turn echo cancellation off with headphones. For speaker echo, select the actual speakers under PC playback device before connecting.

When enabled, the PC uses the selected playback mix as a local reference during mic streaming. Mic-only mode never sends PC audio to the phone.

Use a physical device distinct from the mic output. If unavailable, AudioLink warns you and keeps the other selected effects.

Only the phone-to-PC microphone path is processed. Turn off the master switch to compare the original sound.

## Playback and background use

- Windows shares the selected playback mix, including notifications. The PC can mute the selected output during streaming and restore its previous state on disconnect. If muting also silences your phone, uncheck **Mute PC audio**.
- Start the stream while the phone is unlocked. Allow notifications and unrestricted battery use. Android and manufacturer power policies can still interrupt a connection.
- Choose **Minimize to tray** to keep streaming after closing the Windows window. Right-click the tray icon to change this preference.
- Disconnect notifications include the session duration and local end time. Reconnecting starts a new timer. AudioLink does not save audio or connection history.

## Network and privacy

Use a trusted LAN. Discovery broadcasts device names in plain text over UDP (PC 43961, phone 43962). You can also enter the PC's IPv4 address manually. The phone initiates a TLS 1.2 stream to TCP 43961 on the PC. Verify the pairing code before approving. Audio uses 48 kHz, 16-bit PCM in 10 ms frames, mono from the phone and stereo from the PC.

## Build and test

The first Windows build or test fetches [SoundFlow.Extensions.WebRtc.Apm 1.4.2](https://www.nuget.org/packages/SoundFlow.Extensions.WebRtc.Apm/1.4.2) and checks its SHA-256. The EXE embeds only the Windows x86/x64 native APM libraries and [notices](THIRD-PARTY-NOTICES.txt). When enabled, the matching native module is extracted and verified under `%LOCALAPPDATA%\AudioLink\apm`. Processing is local and requires no .NET 8 runtime.

Use PowerShell on Windows with JDK 17, Android SDK Platform 35 and Build Tools 35.0.0. Set `ANDROID_HOME` and `JAVA_HOME` to your local installations.

```powershell
.\build.ps1 -AndroidJar "$env:ANDROID_HOME\platforms\android-35\android.jar" -BuildTools "$env:ANDROID_HOME\build-tools\35.0.0" -Jdk "$env:JAVA_HOME"
# Windows only
.\build.ps1 -WindowsOnly
# Run with VB-CABLE idle and another playback device available
.\tests\test.ps1
.\tests\ui.ps1
```

The Windows executable is unsigned. The build script creates a local Android signing key under `.tools` on the first build. Keep the key and its password private. Self-built APKs signed with another key cannot update the release APK in place.
