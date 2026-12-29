# AudioLink

把安卓手机变成 Windows 电脑的麦克风和扬声器。支持局域网、USB 网络共享和 USB 调试（ADB），无需账号，手机锁屏后也能继续使用。

[下载最新版](https://github.com/hahaheiha/AudioLink/releases/latest) · [使用指南](docs/guide.md) · [构建与测试](docs/development.md) · [English](README.en.md)

## 三种传音模式

| 模式 | 用法 |
| --- | --- |
| 麦克风 | 用手机收音，在电脑上参加会议、微信通话或游戏语音。 |
| 扬声器 | 用手机播放电脑的立体声，可自动静音电脑音箱，断开后恢复。 |
| 双向 | 用手机同时听和说，可以分别静音两个方向。 |

- **语音增强**　可选三档降噪、自动增益和回声消除。用音箱外放时，可跟随 Windows 默认设备或手动指定音箱。
- **连接管理**　自动发现局域网设备，核对配对码后加密传音。短暂断网后自动尝试重连。
- **后台使用**　支持 Windows 托盘控制、断开提醒和连接时长显示。手机和电脑可分别选择中文或英文。

## 快速开始

1. 在 Windows 10/11 上运行 [AudioLink.exe](https://github.com/hahaheiha/AudioLink/releases/latest/download/AudioLink.exe)，在 Android 8.0 及以上手机上安装 [AudioLink.apk](https://github.com/hahaheiha/AudioLink/releases/latest/download/AudioLink.apk)。
2. 连接同一可信局域网，或用数据线按[USB 指南](docs/guide.md#usb)连接。手机选「局域网连接」（含 USB 共享）或「USB 直连」。
3. 核对两端的六位配对码和音频设备，在电脑上点击「允许连接」。

**在通话软件中使用手机麦克风**需要另装 [VB-CABLE](https://vb-audio.com/Cable/)。AudioLink 选择 **CABLE Input**，通话软件的麦克风选择 **CABLE Output**。只用手机当扬声器无需安装驱动。
