# AudioLink user guide

[Home](../README.en.md) · [简体中文](guide.md) · [Latest release](https://github.com/hahaheiha/AudioLink/releases/latest)

## Quick start

1. Download [AudioLink.exe](https://github.com/hahaheiha/AudioLink/releases/latest/download/AudioLink.exe) for Windows 10 or 11 with .NET Framework 4.8. Install [AudioLink.apk](https://github.com/hahaheiha/AudioLink/releases/latest/download/AudioLink.apk) on Android 8 or later. Use the EXE and APK from the same release. Update both apps to 1.8.0 for USB support.
2. Join the same trusted network or follow the USB instructions below. Open the apps and choose a mode on the phone.
3. Select your connection on the phone. Match the six digits, review the selected devices and click **Allow connection** on the PC.
4. To switch languages, use the control at the top right of either app. **System** selects Simplified Chinese on Chinese systems and English elsewhere. Each device remembers its own setting.

| Phone mode | Phone mic → PC output | PC playback device → Phone speaker |
| --- | --- | --- |
| Mic | CABLE Input | Off |
| Speaker | Off | The device playing your PC audio |
| Both | CABLE Input | The physical speakers or headphones playing your PC audio |

## USB

**USB tethering**　Connect a data cable and turn on USB tethering in Android settings. Select USB tether in AudioLink and tap the PC. If you already tether, tap the entry marked USB. No ADB installation is needed. If discovery fails, open USB setup on Windows and enter the USB IPv4 address on your phone, or search from the PC. Check the firewall on this trusted network. If Android hides the tethering adapter, use ADB.

**USB debugging (ADB)**　Use this to keep your PC on Ethernet or Wi-Fi. No shared network or tethering is required.

1. Enable USB debugging under Developer options. Connect a data cable. Only authorize a trusted PC.
2. Open USB setup on the PC. If adb.exe is missing, download and extract Google's [Android SDK Platform-Tools](https://developer.android.com/tools/releases/platform-tools) and select adb.exe. Check the path, click Enable ADB and wait for USB ready.
3. Select USB ADB on the phone, tap Connect via USB (ADB), compare the codes and approve on the PC. Connect only one USB debugging device. Forwarding stays active in the tray. Enable it again after restarting AudioLink. Stop ADB before switching phones. Disable debugging or revoke authorization on the phone when no longer needed.

**Traffic and latency**　At 48 kHz, 16-bit PCM uses 0.768 Mbps for the mic, 1.536 Mbps for stereo playback and 2.304 Mbps for both, plus protocol overhead. Audio stays on the local USB link. With tethering, Windows may use the phone for internet access. Games, downloads and updates can consume mobile data and affect latency. AudioLink leaves system network priorities unchanged.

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

## Troubleshooting

### The PC does not appear

On the phone, enter the PC's local IPv4 address manually. Check for client isolation on guest Wi-Fi and make sure Windows allows AudioLink on your private network.

### Echo returns after switching speakers

Check **Reference** in **Voice FX**. If your voice app overrides the Windows default, select its actual speakers under **PC echo reference**. In Both mode, check **PC playback device → Phone speaker** in the main window.

### Speech breaks up

Try Standard mic with Voice FX off. Compare the same setup with the screen on and locked. Record CABLE Output locally and compare it with the audio in your game or calling app.

## Network and privacy

On LAN and USB tethering, use a trusted network. Discovery broadcasts device names in plain text over UDP (PC 43961, phone 43962). You can also enter the PC's IPv4 address manually. The phone initiates a TLS 1.2 stream to TCP 43961 on the PC. Verify the pairing code before approving. Audio uses 48 kHz, 16-bit PCM in 10 ms frames, mono from the phone and stereo from the PC.

[Build and test](development.en.md)
