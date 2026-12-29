package io.miclink;

import java.util.Locale;

// The activity and the foreground service share one language selection.
// Resolve status messages when drawing them, even during a live stream.
final class Lang {
    static final String AUTO="auto", ZH="zh", EN="en";
    private static volatile boolean english;

    static void select(String choice, Locale system) {
        english=EN.equals(choice) || (!ZH.equals(choice) && !"zh".equals(system.getLanguage()));
    }

    static String t(String text) {
        if (!english || text==null) return text;
        switch (text) {
            case "电脑声音": return "PC audio";
            case "麦克风": return "Mic";
            case "等待连接": return "Ready to connect";
            case "静音": return "Mute";
            case "播放静音": return "Mute playback";
            case "停止连接": return "Disconnect";
            case "手机用途": return "Use phone as";
            case "扬声器": return "Speaker";
            case "双向": return "Both";
            case "通话语音": return "Voice call";
            case "连接方式": return "Connection";
            case "USB 直连": return "USB direct";
            case "连接电脑": return "Connect to PC";
            case "正在搜索电脑": return "Searching for PCs";
            case "USB 直连失败，请检查电脑端开关和手机调试授权": return "Check USB direct on the PC and debugging authorization on the phone.";
            case "局域网": return "LAN";
            case "USB 共享": return "USB tether";
            case "打开开发者选项": return "Open developer options";
            case "打开网络共享设置": return "Open tethering settings";
            case "请检查 USB 网络共享、电脑 USB 地址和防火墙": return "Check USB tethering, the PC USB address and the firewall.";
            case "正在搜索，请打开电脑端 AudioLink。": return "Searching… Open AudioLink on your PC.";
            case "重新搜索": return "Scan again";
            case "手动连接": return "Connect manually";
            case "输入电脑 IPv4 地址": return "Enter the PC's IPv4 address";
            case "连接此地址": return "Connect";
            case "锁屏传音": return "Stream with the screen off";
            case "请允许后台运行，并将 AudioLink 的电池用量设为「无限制」。接通后即可锁屏，通知栏可静音或停止。": return "Allow background activity and set battery use to Unrestricted for AudioLink. Lock the screen after connecting. Use the notification to mute or stop.";
            case "打开电池设置": return "Open battery settings";
            case "当前模式 · 通话语音\n按手机能力启用降噪、回声消除和自动增益。": return "Mode · Voice call\nUses noise suppression, echo cancellation and automatic gain control when supported.";
            case "当前模式 · 普通麦克风\n沿用手机默认录音处理，建议游戏语音使用。": return "Mode · Standard mic\nUses the phone's default processing. Recommended for in-game chat.";
            case "在手机上听电脑声音，无需麦克风权限。音量用手机媒体音量键调节。": return "Listen to PC audio on your phone. Use the media volume buttons. No microphone permission needed.";
            case "外放时可在电脑端开启回声消除。戴耳机时建议关闭。": return "For speaker playback, enable echo cancellation on the PC. Turn it off with headphones.";
            case "单声道": return "Mono";
            case "立体声": return "Stereo";
            case "单声道录音 + 立体声播放": return "Mono mic + stereo playback";
            case "请输入有效的电脑 IPv4 地址": return "Enter a valid IPv4 address for the PC";
            case "需要麦克风权限才能传音。": return "Allow microphone access to stream audio.";
            case "去设置": return "Open settings";
            case "取消": return "Cancel";
            case "点选电脑，在电脑弹窗确认后自动传音。": return "Select a PC, then approve the request on that PC.";
            case "配对码   ": return "Code   ";
            case "请核对配对码，在电脑上点「允许连接」。": return "Check the code and click Allow connection on your PC.";
            case "   ·   TLS 加密连接": return "   ·   TLS encrypted";
            case "当前模式 · ": return "Mode · ";
            case "开启麦克风": return "Unmute mic";
            case "麦克风静音": return "Mute mic";
            case "恢复播放": return "Unmute playback";
            case "已忽略电池优化  ·  查看设置": return "Unrestricted  ·  Battery settings";
            case "打开电池优化设置": return "Battery optimization settings";
            case "手机麦克风": return "Phone microphone";
            case "手机扬声器": return "Phone speaker";
            case "双向传音": return "Two-way audio";
            case "   ·   点按查看连接": return "   ·   Tap for details";
            case "停止": return "Stop";
            case "已停止": return "Stopped";
            case "正在连接": return "Connecting";
            case "音频传输": return "Audio streaming";
            case "请检查权限并在应用前台连接": return "Check permissions and connect with AudioLink open";
            case "等待电脑确认": return "Waiting for approval";
            case "电脑声音  ·  48 kHz 立体声": return "PC audio  ·  48 kHz stereo";
            case "连接失败，请检查网络和电脑防火墙": return "Connection failed. Check your network and PC firewall.";
            case "正在重连  ·  ": return "Reconnecting  ·  ";
            case "设备不支持 48 kHz 录音": return "48 kHz recording unavailable";
            case "录音中断": return "Recording interrupted";
            case "麦克风不可用，请检查权限或其他录音应用": return "Mic unavailable. Check permissions and other recording apps.";
            case "降噪": return "Noise suppression";
            case "  ·  手机回声消除": return "  ·  Phone echo cancellation";
            case "  ·  回声消除不可用": return "  ·  Echo cancellation unavailable";
            case "回声消除": return "Echo cancellation";
            case "自动增益": return "Auto gain";
            case "普通麦克风（通话音源不可用）": return "Standard mic (voice call unavailable)";
            case "普通麦克风": return "Standard mic";
            case "通话语音  ·  ": return "Voice call  ·  ";
            case "未检测到已启用的系统音效": return "No active audio effects detected";
            case "已开启": return "Enabled · ";
            case "未启用扬声器": return "Speaker disabled";
            case "电脑已断开或配对超时": return "Disconnected by PC or pairing timed out";
            case "电脑正忙": return "PC busy";
            case "电脑音频设备不可用，请刷新后重连": return "PC audio unavailable. Refresh devices and reconnect.";
            case "电脑身份已变化，请重新配对": return "PC identity changed. Pair again.";
            case "电脑确认超时": return "PC approval timed out";
            case "请在电脑上重新配对": return "Pair again on your PC";
            case "音频协议不匹配": return "Incompatible audio protocol";
            case "手机播放设备不可用": return "Playback device unavailable";
            case "播放已结束": return "Playback ended";
            case "手机不支持 48 kHz 立体声": return "48 kHz stereo unavailable";
            case "暂时无法播放，请结束其他通话后重试": return "End other calls and try again";
            case "无法启动手机扬声器": return "Could not start the phone speaker";
            case "播放已中断，请重新连接": return "Playback interrupted. Reconnect to resume.";
            case "跟随系统": return "System";
            case "语言": return "Language";
            case "、": return ", ";
            case "传音": return "Audio";
            case "设置": return "Settings";
            case "局域网连接": return "LAN";
            case "支持 Wi-Fi 和 USB 网络共享。": return "Supports Wi-Fi and USB tethering.";
            case "USB 设置": return "USB settings";
            case "应用信息与权限": return "App info and permissions";
            case "开启手机 USB 调试，授权可信电脑，并在电脑勾选「USB 直连」。": return "Enable USB debugging, authorize a trusted PC and check USB direct on the PC.";
            case "如果无法识别手机，请尝试将 USB 用途切换为「传输文件」。": return "Phone not detected? Try changing the USB mode to File transfer.";
            case "使用 USB 网络共享时，在传音页选择「局域网连接」。": return "For USB tethering, select LAN on the Audio tab.";
            case "USB 直连需要开启 USB 调试。仅授权可信电脑。": return "USB direct requires USB debugging. Only authorize a trusted PC.";
            case "当前处于 USB 共享网络，电脑上网可能消耗手机流量。": return "Audio is using USB tethering. PC internet use may consume mobile data.";
            case "检测到 USB 网络共享，电脑上网可能消耗手机流量。": return "USB tethering detected. PC internet use may consume mobile data.";
            default: return text;
        }
    }
}
