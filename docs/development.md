# AudioLink 开发指南

[返回首页](../README.md) · [使用指南](guide.md) · [English](development.en.md)

## 运行环境

- Android 8.0+，原生 Java，最低 API 26，目标 API 35。
- Windows 10/11 和 .NET Framework 4.8。接收端调用 WinMM。EXE 未签名，APK 用本地生成的开发密钥签名。
- Windows 端优先选择已安装的 VB-CABLE，不会修改系统默认音频设备。

## 传输协议

每次连接一台手机，单个 TLS 连接可双向收发。局域网发现和 TLS 连接内的应用握手统一使用 `AL2` 标记。请求字节的低两位 1、2、3 分别表示麦克风、扬声器和双向模式。其余位为连接方式，0 为局域网，4 为 USB 网络共享，8 为 ADB。完整请求字节参与配对码计算和重连校验。ADB 使用 `adb -d reverse --no-rebind tcp:43963 tcp:43961`，手机仅连接本机回环地址，电脑只接受来自回环地址的 ADB 请求。使用麦克风时，每次连接都先上报实际录音模式。重连不能额外开启另一方向，也不会自动更换共享给手机的播放设备。

音频为 48 kHz、16 位小端 PCM，每帧 10 ms。麦克风上行单声道，每帧 960 字节。电脑声音下行立体声，每帧 1920 字节。双向传输净载荷约 2.30 Mbps。电脑端将常见的 PCM 或浮点混音格式转换为立体声，Android 使用 AudioTrack 播放。空闲时通过心跳保持连接。拥堵或播放端缓冲区排满可能导致延迟或丢帧。

## 构建与测试

在仓库根目录打开 PowerShell。需 Windows 自带的 .NET Framework C# 编译器和 JDK 17。Android 依赖为 SDK Platform 35 和 Build Tools 35.0.0，手机端无需 Gradle 或 Android Studio。

构建 APK 还需 [Zig 0.13.0 Windows x64](https://ziglang.org/download/0.13.0/zig-windows-x86_64-0.13.0.zip)，解压到 `.tools/zig-windows-x86_64-0.13.0/`。压缩包 SHA-256 为 `d859994725ef9402381e557c60bb57497215682e355204d754ee3df75ee3c158`。脚本交叉编译 JNI，使用同一 WebRTC 包的 Android 库，并从 Maven Central 下载并验证 fbjni 0.7.0，仅取其中的 Android NDK libc++ 运行库。APK 包含两套库的许可说明。手机端首次启用时从已签名的 APK 加载相应架构的库，无需联网。

Windows 首次构建或测试会从 NuGet 下载固定版本的 [SoundFlow.Extensions.WebRtc.Apm 1.4.2](https://www.nuget.org/packages/SoundFlow.Extensions.WebRtc.Apm/1.4.2)，验证包的 SHA-256 后，仅将其中的 x86/x64 原生 WebRTC APM 及[许可说明](../THIRD-PARTY-NOTICES.txt)嵌入 EXE。已缓存的构建可离线运行。首次开启增强时，程序将当前架构的模块解压至 `%LOCALAPPDATA%\AudioLink\apm` 并核对文件内容。使用增强无需联网或安装 .NET 8。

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
# 在 Windows x64 上用合成音频测试手机 Java 和 JNI 路径
.\tests\phone-echo.ps1
# 编译后测试中英文切换、托盘、关闭偏好、断开提醒、配对弹窗和四档 DPI，预览图保存在 build
.\tests\ui.ps1
# 可选实机测试。需 VB-CABLE，会短暂静音指定音箱，在本机回环端口检测合成音。
# 仅在该设备空闲时运行，并换成实际的播放设备名称
.\tests\local-playback.ps1 -Device '扬声器 (示例音箱)'
```

本地签名文件为 `.tools/miclink-local.p12` 和 `.tools/miclink-local.pass`。请私下备份并限制读取权限，勿随安装包分发或提交。升级安装需要沿用相同签名。产物目录分发 EXE、APK、中英文使用说明和第三方许可。

- `windows/` 包含收发、WASAPI 回环采集、音频输出和 WinForms 界面。
- `android/` 包含手机界面、发现、前台服务和传输代码。
- `tests/` 包含 C# 本机回环和 Java 对 Windows 通信测试。它们不覆盖手机录音硬件、真实 Wi-Fi 广播和厂商锁屏策略。

## 真机测试

1. 使用局域网配对后在会议软件麦克风测试页检查电平。锁屏并拔掉充电器，静置 30 分钟，分别在第 1、10、30 分钟对手机说话，检查电平和电脑端累计时长。
2. 从锁屏通知切换静音，确认 Windows 端电平下降。恢复后声音应正常。
3. 保持电脑和应用不重启，短暂关闭手机 Wi-Fi 再恢复至原网络，检查电脑端断开通知和自动重连。
4. 点击停止，检查通知和麦克风使用指示消失，电脑不应再自动接收。
5. 在不授予录音权限的情况下测试扬声器，播放有左右声道区分的音频，锁屏后检查播放、静音、静默后恢复及重连。
6. 双向模式戴耳机测试，一边播放电脑声音一边说话。分别静音两个方向，确认互不干扰。
7. 关闭手机 Wi-Fi，打开 USB 网络共享。在「局域网连接」下验证 USB 共享标记、手动 IP 和三种传音模式。拔线后检查断开提示，确认未自动切换至局域网。
8. 关闭网络共享，开启「USB 直连」，测试首次授权、配对、锁屏和短暂拔线重连。重启 Windows 端验证开关恢复，取消勾选验证直连中断。在启用前、启用后和退出后用 `adb -d reverse --list` 对比转发，确认原有规则保留。
9. 同时开启 Wi-Fi 和 USB 共享，检查两条线路标识和流量提醒。连接后切换「设置」修改语言，再回到「传音」检查配对状态、音量和静音，关闭共享后确认提醒消失。
