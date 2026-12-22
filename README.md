# AudioLink

[English](README.en.md) · [下载最新版](https://github.com/hahaheiha/AudioLink/releases/latest) · [使用说明](dist/1.4.1/使用说明.txt)

把安卓手机当作 Windows 电脑的无线麦克风、扬声器，或同时使用两者。音频在局域网内传输，无需注册账号。

**快速开始**　下载 [AudioLink.exe](https://github.com/hahaheiha/AudioLink/releases/latest/download/AudioLink.exe) 在电脑运行，在手机上安装 [AudioLink.apk](https://github.com/hahaheiha/AudioLink/releases/latest/download/AudioLink.apk)。从旧版升级时，请先右键托盘图标退出旧版，手机可直接覆盖安装同一签名的 APK。

**切换语言**　在电脑和手机右上角选择「跟随系统」「简体中文」或「English」。两端分别保存设置。默认在中文系统使用简体中文，其他系统使用英文。

## 选择手机用途

手机和电脑连接同一可信局域网。在手机上选择模式并点选电脑。电脑配对弹窗会展示共享方向、设备和六位核对码。检查后点一次「允许连接」。要换模式或设备，先断开再重连。

| 手机模式 | 手机麦克风 → 电脑输出 | 电脑播放设备 → 手机扬声器 |
| --- | --- | --- |
| 麦克风 | CABLE Input | 关闭 |
| 扬声器 | 关闭，无需录音权限 | 选实际发声的音箱或耳机 |
| 双向 | CABLE Input | 选实际发声的音箱或耳机 |

## 只让手机发声

在电脑端选择应用实际使用的播放设备，保持以下两项勾选。主窗口和配对弹窗都可以设置。只有电脑允许连接并启动扬声器或双向模式后才会静音。仅作麦克风时不改播放设置。

- **串流时静音电脑** 仅静音所选的电脑播放设备，其他设备不受影响。串流中取消勾选即可恢复该设备原先的状态。要静音手机收到的声音，用「暂停共享声音」。
- **断开后恢复音量和静音状态** 正常断开、检测到网络中断或从托盘退出后，恢复本次静音前的音量和静音状态。原来已静音的音箱不会被打开。若取消此项，断开后需自行调整 Windows 声音。设备被拔出或进程被强制终止时可能无法自动恢复。

扬声器模式使用 Windows [WASAPI 回环采集](https://learn.microsoft.com/windows/win32/coreaudio/loopback-recording)，无需虚拟声卡。默认选中打开窗口时的电脑播放设备。确认后会共享该设备上混合播放的声音，包括其他应用和通知。手机用媒体音量键独立调节。受保护的音频、独占播放可能无法采集。部分驱动静音时也会让回环信号消失，可取消「串流时静音电脑」再试。仅用扬声器模式时，也可将目标应用输出和共享来源都设为 CABLE Input。AudioLink 不会对已识别的 VB-CABLE 执行自动静音。

双向模式建议给手机接上耳机，避免麦克风收回手机或电脑外放的声音。不能让麦克风输出和共享来源指向同一设备或同一条 VB-CABLE 的两个端口。两个方向可以独立静音，断开连接才会释放采集设备。

## 在通话软件中使用麦克风

AudioLink 不捆绑音频驱动。要在微信、游戏或会议软件中使用手机麦克风，请在 Windows 电脑上完成以下设置。

1. 从 [VB-Audio 官网下载 VB-CABLE](https://vb-audio.com/Cable/)，选择基础版的 Windows 驱动包，完整解压 ZIP。
2. 在 64 位 Windows 上右键点击 `VBCABLE_Setup_x64.exe`，选择「以管理员身份运行」，点击 **Install Driver**，安装完成后重启电脑。
3. 启动 `AudioLink.exe`，在「手机麦克风 → 电脑输出」选择 **CABLE Input (VB-Audio Virtual Cable)**。若接收端已在托盘运行，请先点「刷新设备」。
4. 手机安装 `AudioLink.apk`，连接同一局域网，选择电脑并在电脑弹窗中确认配对码。
5. 在微信、游戏或会议软件中选择 **CABLE Output (VB-Audio Virtual Cable)** 作为麦克风。扬声器仍选自己的耳机或音箱。

声音的传递方向为 **手机 → AudioLink → CABLE Input → CABLE Output → 通话软件**。建议保持系统默认播放设备不变，以免把其他电脑声音一起送入通话。仅用耳机试听时可以跳过驱动安装。

Windows 界面使用 PerMonitorV2，在每个显示器上按实际 DPI 绘制文字。关闭主窗口时默认选中「退出应用」。想保持连接可选「最小化到系统托盘」。勾选「记住选择，以后不再提示」可保存选择。右键托盘图标，在「关闭窗口时」里可重新选择或恢复「每次询问」。单击托盘图标恢复，右键可静音、断开和退出。主窗口隐藏时，连接请求仍独立弹出。关闭请求弹窗会拒绝该次配对。

电脑端运行时，每次已建立的连接断开都会发出一次系统托盘通知，包括主动停止和断网。通知显示本次连接时长和电脑检测到断开的本地日期、时间，精确到秒。主窗口同步提示 8 秒。时长从串流建立时算起，自动重连后重新计时。应用不保存连接历史。Windows 通知设置可能影响横幅显示。配对被拒绝或超时不会触发通知。

Android 在麦克风和双向模式下默认使用普通麦克风，保留之前手动选择的设置。游戏语音建议先用普通麦克风。连接前可选「通话语音」。开启后使用 [VOICE_COMMUNICATION](https://developer.android.com/reference/android/media/MediaRecorder.AudioSource#VOICE_COMMUNICATION) 录音，并在当前录音会话请求 [降噪](https://developer.android.com/reference/android/media/audiofx/NoiseSuppressor)、回声消除和自动增益。手机只展示系统报告已启用的效果。通话音源启动失败时尝试普通麦克风。传音时，手机界面、手机通知和电脑状态栏显示实际使用的录音模式。手机端的回声消除能力取决于音频路由，无法保证消除电脑扬声器的回声。

麦克风串流时，Windows 显示本次连接收到相邻两帧的最大时间间隔和输出队列满时丢弃的帧数。每帧 10 毫秒，收到的间隔可能因手机调度、网络或电脑负载而变化。输出丢帧只统计电脑播放端，计数为 0 也可能有上游静音或下游语音处理。重新连接后统计清零。

## 运行环境

- Android 8.0+，原生 Java，最低 API 26，目标 API 35。
- Windows 10/11 和 .NET Framework 4.8。接收端调用 WinMM。EXE 未签名，APK 用本地生成的开发密钥签名。
- Windows 端优先选择已安装的 VB-CABLE，不会修改系统默认音频设备。

## 使用与传输

手机应用在前台时每 3 秒广播发现请求，同时响应电脑的主动搜索。手机使用 UDP 43962，电脑在 UDP 43961 应答。电脑还监听 TCP 43961。只在信任的网络上使用，防火墙入站建议限制为专用网络和本地子网。设备名和发现包是明文，搜索是应用级发现，不扫描其他服务。

点选电脑即授权手机向该接收端发起 TLS 1.2 连接。电脑每次运行创建临时自签名证书。双方显示用证书和会话随机数生成的六位核对码，用户在电脑端核对并允许一次，手机收到允许信号后才开始采音。发现协议没有认证，首次连接请只在可信网络选择自己控制的电脑。手机在本次服务内固定对端证书，电脑为异常中断的会话保留 120 秒的重连窗口。初次连接失败最多重试 3 次，已传音的会话最多重试 50 次，间隔逐步增大至 2 秒。主动停止后需重新确认。没有云服务器或录音文件。

每次连接一台手机，单个 TLS 连接可双向收发。首次握手标记 1、2、3 分别表示麦克风、扬声器和双向模式。麦克风协议继续兼容 1.1。重连不能额外开启另一方向，也不会自动切换到其他电脑播放设备。

音频为 48 kHz、16 位小端 PCM，每帧 10 ms。麦克风上行单声道，每帧 960 字节。电脑声音下行立体声，每帧 1920 字节。双向传输净载荷约 2.30 Mbps。电脑端将常见的 PCM 或浮点混音格式转换为立体声，Android 使用 AudioTrack 播放。空闲时通过心跳保持连接。拥堵或播放端缓冲区排满可能导致延迟或丢帧。

## 锁屏与测试

手机在界面可见时按模式启动 [录音或媒体播放前台服务](https://developer.android.com/develop/background-work/services/fgs/service-types)。传音期间请求 CPU 和 Wi-Fi 保持锁，结束后释放。Android [Doze](https://developer.android.com/training/monitoring-device-state/doze-standby) 和厂商后台管理仍可能挂起网络或结束应用。先在系统里允许后台运行，关闭 AudioLink 的电池优化。电脑在传音期间请求防止自动睡眠，仍可关屏。

真机验收建议

1. 配对后在会议软件麦克风测试页检查电平。锁屏并拔掉充电器，静置 30 分钟，分别在第 1、10、30 分钟对手机说话，检查电平和电脑端累计时长。
2. 从锁屏通知切换静音，确认 Windows 端电平下降。恢复后声音应正常。
3. 保持电脑和应用不重启，短暂关闭手机 Wi-Fi 再恢复至原网络，检查电脑端断开通知和自动重连。
4. 点击停止，检查通知和麦克风使用指示消失，电脑不应再自动接收。
5. 在不授予录音权限的情况下测试扬声器，播放有左右声道区分的音频，锁屏后检查播放、静音、静默后恢复及重连。
6. 双向模式戴耳机测试，一边播放电脑声音一边说话。分别静音两个方向，确认互不干扰。

## 构建与测试

在 PowerShell 中运行。需 Windows 自带的 .NET Framework C# 编译器和 JDK 17。Android 依赖为 SDK Platform 35 和 Build Tools 35.0.0，不依赖 Gradle、Android Studio 或第三方库。

```powershell
# 若已将 SDK 放到 build.ps1 中约定的 .tools 目录，可直接运行
.\build.ps1
# 只构建 Windows
.\build.ps1 -WindowsOnly
# 从 GitHub 克隆后，指定本地 Android SDK 和 JDK 路径，仓库不包含 SDK
.\build.ps1 -AndroidJar "$env:ANDROID_HOME\platforms\android-35\android.jar" -BuildTools "$env:ANDROID_HOME\build-tools\35.0.0" -Jdk "$env:JAVA_HOME"
# 使用回环端口 44961。包括每 120 毫秒一批的麦克风回环测试。完整测试需要 VB-CABLE 和另一个播放设备。
# 仅在 VB-CABLE 没有承载其他音频时运行。合成测试音仅发送到虚拟设备，第二个设备只播放静音。
.\tests\test.ps1
# 编译后测试中英文切换、托盘、关闭偏好、断开提醒、配对弹窗和四档 DPI，预览图保存在 build
.\tests\ui.ps1
# 可选实机测试。需 VB-CABLE，会短暂静音指定音箱，在本机回环端口检测合成音。
# 仅在该设备空闲时运行，并换成实际的播放设备名称
.\tests\local-playback.ps1 -Device '扬声器 (示例音箱)'
```

本地签名文件为 `.tools/miclink-local.p12` 和 `.tools/miclink-local.pass`。请私下备份并限制读取权限，勿随安装包分发或提交。升级安装需要沿用相同签名。产物目录只分发 exe、apk 和使用说明。

- `windows/` 包含收发、WASAPI 回环采集、音频输出和 WinForms 界面。
- `android/` 包含手机界面、发现、前台服务和传输代码。
- `tests/` 包含 C# 本机回环和 Java 对 Windows 通信测试。它们不覆盖手机录音硬件、真实 Wi-Fi 广播和厂商锁屏策略。
