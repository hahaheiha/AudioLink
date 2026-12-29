using System;
using System.Globalization;
using System.IO;

namespace MicLink
{
    static class Lang
    {
        public const int SystemDefault=0, Chinese=1, English=2;
        public static int Choice {get; private set;}
        public static bool IsEnglish {get; private set;}
        static string path;

        public static void Load(string file)
        {
            path=file;
            int choice=SystemDefault;
            try
            {
                string value=File.ReadAllText(file).Trim();
                if(value=="en") choice=English;
                if(value=="zh") choice=Chinese;
            }
            catch(IOException) {}
            catch(UnauthorizedAccessException) {}
            Select(choice);
        }

        static void Select(int choice)
        {
            Choice=choice;
            IsEnglish=choice==English || (choice==SystemDefault &&
                CultureInfo.CurrentUICulture.TwoLetterISOLanguageName!="zh");
        }

        public static bool Save(int choice)
        {
            Select(choice);
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path,choice==English?"en":choice==Chinese?"zh":"auto");
                return true;
            }
            catch(IOException) {return false;}
            catch(UnauthorizedAccessException) {return false;}
        }

        public static string T(string text)
        {
            if(!IsEnglish) return text;
            switch(text)
            {
                case "静音": return "Mute";
                case "暂停共享声音": return "Pause sharing";
                case "断开连接": return "Disconnect";
                case "端口已被占用。请检查系统托盘，或先退出旧版 MicLink 或 AudioLink。": return "Port in use. Check the system tray and quit any other copy of AudioLink or MicLink.";
                case "AudioLink 无法启动": return "AudioLink cannot start";
                case "AudioLink 启动失败": return "AudioLink failed to start";
                case "局域网与 USB 传音": return "LAN and USB audio";
                case "局域网  /  USB": return "LAN  /  USB";
                case "手机麦克风": return "Phone mic";
                case "电脑声音": return "PC audio";
                case "手机麦克风  →  电脑输出": return "Phone mic  →  PC output";
                case "刷新设备": return "Refresh";
                case "手机仅作扬声器时无需设置此项。": return "Skip this setting when using your phone as a speaker only.";
                case "通话软件的麦克风请选择 Steam Streaming Microphone。": return "Select Steam Streaming Microphone as the mic in your calling app.";
                case "通话软件的麦克风请选择 CABLE Output。": return "Select CABLE Output as the mic in your calling app.";
                case "当前为直接试听，建议戴耳机以免产生回声。": return "Live monitoring. Use headphones to avoid feedback.";
                case "电脑播放设备  →  手机扬声器": return "PC playback device  →  Phone speaker";
                case "连接设备": return "Devices";
                case "USB 连接": return "USB setup";
                case "USB 等待中": return "USB pending";
                case "USB 已就绪": return "USB ready";
                case "等待 USB 设备": return "Waiting for a USB device";
                case "正在检查 USB…": return "Checking USB…";
                case "已更换手机，请停止后重新启用 ADB。": return "Phone changed. Stop and re-enable ADB.";
                case "手机端口 43963 已被占用，请检查其他转发。": return "Port 43963 on the phone is busy. Check other forwards.";
                case "请解锁手机，允许此电脑进行 USB 调试。": return "Unlock your phone and authorize USB debugging for this PC.";
                case "请只连接一台 USB 调试设备。": return "Connect only one USB debugging device.";
                case "ADB 连接失败，请检查数据线、驱动和调试授权。": return "ADB failed. Check the cable, driver and debugging permission.";
                case "ADB 未启用": return "ADB is off";
                case "未能清除转发，拔下数据线后重试。": return "Could not clear the forward. Unplug the cable and try again.";
                case "USB 网络共享": return "USB tethering";
                case "手机开启 USB 网络共享，在「USB 共享」中选择电脑，或输入下方 IP。电脑上网可能消耗手机套餐流量。": return "Enable USB tethering on the phone. Select the PC under USB tethering or enter its IP below. PC internet use may count toward your mobile plan.";
                case "USB 调试 (ADB)": return "USB debugging (ADB)";
                case "手机开启 USB 调试，仅授权可信电脑。启用 ADB 后，在手机「USB 调试」中连接。无需共享网络。": return "Turn on USB debugging. Only authorize trusted PCs. Enable ADB here, then tap USB ADB on the phone. No tethering needed.";
                case "选择 adb.exe": return "Select adb.exe";
                case "下载 Android SDK Platform-Tools": return "Download Android SDK Platform-Tools";
                case "关闭此窗口后，ADB 会保持到退出应用。": return "ADB stays on until you quit AudioLink.";
                case "暂未识别 USB 网卡，请在手机上搜索电脑。": return "USB adapter not detected. Search for the PC on the phone.";
                case "请选择官方 Platform-Tools 解压目录中的 adb.exe。": return "Select adb.exe in the extracted Android SDK Platform-Tools folder.";
                case "停止 ADB": return "Stop ADB";
                case "启用 ADB": return "Enable ADB";
                case "搜索手机": return "Scan";
                case "正在搜索…": return "Searching…";
                case "麦克风静音": return "Mute mic";
                case "断开": return "Disconnect";
                case "打开 AudioLink": return "Open AudioLink";
                case "关闭窗口时": return "When closing the window";
                case "每次询问": return "Always ask";
                case "退出应用": return "Exit app";
                case "最小化到系统托盘": return "Minimize to tray";
                case "退出 AudioLink": return "Exit AudioLink";
                case "无法保存关闭偏好，请检查本地应用数据文件夹的写入权限。": return "Could not save your preference. Check write access to your local app data folder.";
                case "仅作扬声器无需此项。使用麦克风时可安装 VB-CABLE。": return "Speaker mode needs no mic output. Install VB-CABLE for voice apps.";
                case "AudioLink · 连接已断开": return "AudioLink · Disconnected";
                case "正在双向传音": return "Streaming both ways";
                case "已暂停共享": return "Sharing paused";
                case "正在向手机播放": return "Streaming to phone";
                case "麦克风已静音": return "Mic muted";
                case "正在接收麦克风": return "Receiving phone mic";
                case "收到连接请求": return "Connection request";
                case "等待手机重连": return "Waiting for reconnection";
                case "等待手机连接": return "Waiting for a phone";
                case "正在建立连接": return "Connecting";
                case " 已断开": return " disconnected";
                case "打开手机上的 AudioLink，选择这台电脑。": return "Open AudioLink on your phone and select this PC.";
                case "仅对选中的实体播放设备执行自动静音。": return "Automatic muting applies only to physical playback devices.";
                case "电脑保留原有音量，声音同时发送到手机。": return "Both your phone and PC will play audio at their own volume.";
                case "断开后电脑将保持静音，需手动恢复。": return "The PC will stay muted after disconnecting. Unmute it manually.";
                case "仅手机播放。断开或退出时，恢复所选设备原来的音量与静音状态。": return "Phone only. PC volume and mute settings will be restored on disconnect.";
                case "开启麦克风": return "Unmute mic";
                case "恢复共享声音": return "Resume sharing";
                case "取消重连": return "Cancel reconnect";
                case "48 kHz    /    16 bit    ·    TLS 加密   ": return "48 kHz    /    16 bit    ·    TLS encrypted   ";
                case "立体声播放": return "Stereo output";
                case "最大间隔 ": return "Max gap ";
                case "输出丢帧 ": return "Output drops ";
                case "自动发现不可用，请在手机上输入电脑 IP。": return "Discovery unavailable. Enter the PC IP address on your phone.";
                case "暂未发现手机，请检查局域网或设置 USB 连接。": return "No phones found. Check the network or set up USB.";
                case "  等 ": return "  ·  ";
                case " 台": return " devices";
                case "关闭 AudioLink": return "Close AudioLink";
                case "断开连接并结束传音。": return "Disconnect and stop streaming.";
                case "保持连接，单击托盘图标可恢复窗口。": return "Stay connected. Click the tray icon to reopen.";
                case "记住选择，以后不再提示": return "Remember my choice and don't ask again";
                case "确定": return "OK";
                case "取消": return "Cancel";
                case "AudioLink  ·  连接请求": return "AudioLink  ·  Connection request";
                case "接收手机麦克风？": return "Use the phone as a mic?";
                case "允许双向传音？": return "Allow two-way audio?";
                case "向手机共享电脑声音？": return "Share PC audio with the phone?";
                case "共享此设备的所有声音  →  手机": return "Share all audio from this device  →  Phone";
                case "拒绝": return "Decline";
                case "允许连接": return "Allow connection";
                case "断开后电脑将保持静音": return "PC will stay muted after disconnecting";
                case "核对手机配对码后允许连接": return "Check the code on your phone before allowing";
                case " 秒": return " s";
                case "串流时静音电脑": return "Mute PC audio";
                case "断开后恢复音量和静音状态": return "Restore volume and mute state";
                case "本次时长 ": return "Duration ";
                case "   ·   断开时间 ": return "   ·   Disconnected ";
                case "请选择麦克风输出设备": return "Select an output for the phone microphone";
                case "请选择要共享的电脑播放设备": return "Select the playback device to share";
                case "请为两个方向选择不同设备，避免声音回传": return "Choose different devices to prevent feedback";
                case "电脑静音失败，请检查所选设备的音量设置": return "Could not mute this device. Check its volume settings.";
                case "未能恢复原设备的音量，请检查 Windows 声音设置": return "Could not restore volume. Check Windows sound settings.";
                case "麦克风输出设备已断开": return "The microphone output device was disconnected";
                case "通话语音": return "Voice call";
                case "普通麦克风（通话音源不可用）": return "Standard mic (voice call unavailable)";
                case "普通麦克风": return "Standard mic";
                case "音频设备不可用，请刷新后重连": return "Audio device unavailable. Refresh devices and reconnect.";
                case "音频设备不可用，请重新选择输出（": return "Audio device unavailable. Select an output again (";
                case "设备未能静音": return "Could not mute the device";
                case "请将播放设备设置为 48 kHz 立体声": return "Set the playback device to 48 kHz stereo";
                case "跟随系统": return "System";
                case "无法保存语言选择。": return "Could not save the language setting.";
                case "AudioLink  ·  语音增强": return "AudioLink  ·  Voice enhancement";
                case "语音增强 · 开": return "Voice FX · On";
                case "语音增强 · 关": return "Voice FX · Off";
                case "语音增强 · 检查": return "Voice FX · Check";
                case "无法保存语音增强设置。": return "Could not save voice settings.";
                case "启用语音增强": return "Enable voice enhancement";
                case "推荐手机使用普通麦克风，避免重复处理。": return "Use Standard mic to avoid processing twice.";
                case "降噪": return "Noise suppression";
                case "低": return "Low";
                case "中（推荐）": return "Medium (default)";
                case "高": return "High";
                case "自动跟踪底噪。轻度降噪，优先保留轻声和尾音。": return "Adapts to background noise. Low preserves softer speech.";
                case "自动跟踪底噪。适合较嘈杂的环境，轻声可能被削弱。": return "Adapts to louder backgrounds. High may suppress soft speech.";
                case "自动跟踪底噪。日常通话和游戏建议用中档。": return "Adapts to background noise. Use Medium for calls and games.";
                case "自动增益": return "Automatic gain";
                case "自动平衡说话音量，限制过大的声音。": return "Balances speech volume and limits loud peaks.";
                case "手机回声消除不可用，未消除回声。": return "Phone echo cancellation unavailable. Echo is not filtered.";
                case "手机正在消除回声": return "Echo cancellation active on the phone";
                case "正在等待手机启用回声消除…": return "Waiting for phone echo cancellation…";
                case "电脑回声参考设备（仅麦克风模式）": return "PC echo reference (mic-only mode)";
                case "跟随 Windows 默认播放设备": return "Follow Windows default playback device";
                case "已选设备未连接": return "Selected device disconnected";
                case "参考设备不可用，请选择实际播放声音的音箱。": return "Reference unavailable. Select the speakers playing the audio.";
                case "通话语音由手机系统管理回声消除。": return "Voice call mode uses Android's echo control.";
                case "仅扬声器模式无需回声消除。": return "Speaker-only mode has no mic to process.";
                case "回声消除": return "Echo cancellation";
                case "戴耳机时建议关闭。双向传音由手机处理。": return "Turn off for headphones. Duplex uses phone audio.";
                case "完成": return "Done";
                case "更改即时生效": return "Changes apply immediately";
                case "回声消除不可用，请检查电脑播放设备。": return "Echo cancellation unavailable. Check the playback device.";
                case "参考设备 · ": return "Reference · ";
                case "仅处理手机麦克风": return "Only phone mic audio is processed";
                case "语音增强不可用，已使用原声。": return "Voice enhancement unavailable. Using original audio.";
                default: return text;
            }
        }
    }
}
