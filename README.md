# MicLink 1.1

安卓手机通过局域网给 Windows 电脑提供实时麦克风输入。成品位于 [dist/1.1](dist/1.1)。升级时先退出旧版 EXE，手机直接覆盖安装 APK。

## 首次使用请自行安装 VB-CABLE

MicLink 不捆绑音频驱动。要在微信、游戏或会议软件中使用手机麦克风，请在 Windows 电脑上完成以下设置。

1. 从 [VB-Audio 官网下载 VB-CABLE](https://vb-audio.com/Cable/)，选择基础版的 Windows 驱动包，完整解压 ZIP。
2. 在 64 位 Windows 上右键点击 `VBCABLE_Setup_x64.exe`，选择「以管理员身份运行」，点击 **Install Driver**，安装完成后重启电脑。
3. 启动 `MicLink.exe`，在「音频输出」选择 **CABLE Input (VB-Audio Virtual Cable)**。若接收端已在托盘运行，请先点「刷新设备」。
4. 手机安装 `MicLink.apk`，连接同一局域网，选择电脑并在电脑弹窗中确认配对码。
5. 在微信、游戏或会议软件中选择 **CABLE Output (VB-Audio Virtual Cable)** 作为麦克风。扬声器仍选自己的耳机或音箱。

声音的传递方向为 **手机 → MicLink → CABLE Input → CABLE Output → 通话软件**。建议保持系统默认播放设备不变，以免把其他电脑声音一起送入通话。仅用耳机试听时可以跳过驱动安装。

Windows 界面使用 PerMonitorV2，在每个显示器上按实际 DPI 绘制文字。点击主窗口关闭按钮会收起到托盘。单击托盘图标恢复，右键可静音、断开和退出。主窗口隐藏时，连接请求仍独立弹出。关闭请求弹窗会拒绝该次配对。

Android 默认沿用 MIC 录音配置。连接前可打开「通话语音」，用 [VOICE_COMMUNICATION](https://developer.android.com/reference/android/media/MediaRecorder.AudioSource#VOICE_COMMUNICATION) 录音，并在当前录音会话请求 [降噪](https://developer.android.com/reference/android/media/audiofx/NoiseSuppressor)、回声消除和自动增益。手机只展示系统报告已启用的效果。通话音源启动失败时尝试普通麦克风。手机端的回声消除能力取决于音频路由，无法保证消除电脑扬声器的回声。

## 运行环境

- Android 8.0+，原生 Java，最低 API 26，目标 API 35。
- Windows 10/11 和 .NET Framework 4.8。接收端调用 WinMM。EXE 未签名，APK 用本地生成的开发密钥签名。
- Windows 端优先选择已安装的 VB-CABLE，不会修改系统默认音频设备。

## 使用与传输

手机应用在前台时每 3 秒广播发现请求，同时响应电脑的主动搜索。手机使用 UDP 43962，电脑在 UDP 43961 应答。电脑还监听 TCP 43961。只在信任的网络上使用，防火墙入站建议限制为专用网络和本地子网。设备名和发现包是明文，搜索是应用级发现，不扫描其他服务。

点选电脑即授权手机向该接收端发起 TLS 1.2 连接。电脑每次运行创建临时自签名证书。双方显示用证书和会话随机数生成的六位核对码，用户在电脑端核对并允许一次，手机收到允许信号后才开始采音。发现协议没有认证，首次连接请只在可信网络选择自己控制的电脑。手机在本次服务内固定对端证书，电脑为异常中断的会话保留 120 秒的重连窗口。初次连接失败最多重试 3 次，已传音的会话最多重试 50 次，间隔逐步增大至 2 秒。主动停止后需重新确认。没有云服务器或录音文件。

音频为 48 kHz 单声道 16 位小端 PCM，每帧 10 ms，净载荷约 0.77 Mbps。每帧含类型字节和 960 字节数据。电脑每 25 帧返回一次心跳，输出队列上限 8 帧，排满时丢新帧。TCP 在拥堵时可能产生额外延迟。当前只允许一路连接。

## 锁屏与测试

手机在界面可见时启动 [microphone 前台服务](https://developer.android.com/develop/background-work/services/fgs/service-types#microphone)，录音独立于 Activity 生命周期。传音期间请求 CPU 和 Wi-Fi 保持锁，结束后释放。Android [Doze](https://developer.android.com/training/monitoring-device-state/doze-standby) 和厂商后台管理仍可能挂起网络或结束应用。先在系统里允许后台运行，关闭 MicLink 的电池优化。电脑在传音期间请求防止自动睡眠，仍可关屏。

真机验收建议

1. 配对后在会议软件麦克风测试页检查电平。锁屏并拔掉充电器，静置 30 分钟，分别在第 1、10、30 分钟对手机说话，检查电平和电脑端累计时长。
2. 从锁屏通知切换静音，确认 Windows 端电平下降。恢复后声音应正常。
3. 保持电脑和应用不重启，短暂关闭手机 Wi-Fi 再恢复至原网络，检查自动重连。
4. 点击停止，检查通知和麦克风使用指示消失，电脑不应再自动接收。

## 构建与测试

在 PowerShell 中运行。需 Windows 自带的 .NET Framework C# 编译器和 JDK 17。Android 依赖为 SDK Platform 35 和 Build Tools 35.0.0，不依赖 Gradle、Android Studio 或第三方库。

```powershell
# 本工作区已在 .tools 解压 Google 官方工具包
.\build.ps1
# 只构建 Windows
.\build.ps1 -WindowsOnly
# 其他机器可以指定 Android SDK 和 JDK 路径
.\build.ps1 -AndroidJar "$env:ANDROID_HOME\platforms\android-35\android.jar" -BuildTools "$env:ANDROID_HOME\build-tools\35.0.0" -Jdk "$env:JAVA_HOME"
# 使用独立回环端口 44961。测试会向本机可用的虚拟音频设备发送合成音频
.\tests\test.ps1
# 编译后测试托盘、配对弹窗和四档 DPI，预览图保存在 build
.\tests\ui.ps1
```

本地签名文件为 `.tools/miclink-local.p12` 和 `.tools/miclink-local.pass`。请私下备份并限制读取权限，勿随安装包分发或提交。升级安装需要沿用相同签名。产物目录只分发 exe、apk 和使用说明。

- `windows/` 包含接收、音频输出和 WinForms 界面。
- `android/` 包含手机界面、发现、前台服务和传输代码。
- `tests/` 包含 C# 本机回环和 Java 对 Windows 通信测试。它们不覆盖手机录音硬件、真实 Wi-Fi 广播和厂商锁屏策略。
