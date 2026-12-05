# LidMonitorOff

轻量级 Windows 托盘工具：笔记本合盖后电脑保持后台运行，同时自动关闭外接显示器（2 号屏）；开盖后自动唤醒屏幕，并将被 Windows 移到外接屏的窗口自动还原回原位置。

## 特性

- **原生单文件**：纯 C# WinForms + Win32 API，通过 Windows 自带 .NET 编译器即可编译为 ~34 KB 无黑框 `.exe`，无需第三方依赖。
- **DDC/CI 硬件控屏（兼容 S0 现代待机）**：通过 `dxva2.dll` 向支持 DDC/CI（`VCP 0xD6`）的外接显示器直接发送硬件待机/唤醒指令，避免在 Windows Modern Standby（S0）机型上触发整机睡眠。
- **零轮询、0% 空闲 CPU**：基于 `RegisterPowerSettingNotification`（监听 `GUID_LIDSWITCH_STATE_CHANGE`）与 `SetWinEventHook` 事件驱动，无后台定时轮询。
- **自动还原窗口位置**：仅在窗口切换或拖动结束时做防抖快照，开盖双屏恢复后自动将 1 号屏窗口移回原位（兼容最大化窗口及跨屏不同 DPI 缩放）。
- **单实例 & 托盘控制**：防止重复启动；右下角托盘右键支持“立即测试熄屏”“手动唤醒外接屏”“手动还原窗口位置”“退出”。

## 使用前准备

打开 **控制面板 → 电源选项 → 选择关闭盖子的功能**，将“关闭盖子时”设为 **不采取任何操作**。

## 编译与运行

```powershell
# 编译生成 LidMonitorOff.exe（会自动生成 app.ico）
.\Build.ps1

# 运行（默认合盖后延迟 1500ms 熄屏，可通过参数自定义延迟毫秒数）
.\LidMonitorOff.exe
# 或自定义延迟（如 2000ms）
.\LidMonitorOff.exe 2000
```

## 开机自启

```powershell
# 添加开机自启快捷方式
.\Install-Startup.ps1

# 移除开机自启快捷方式
.\Uninstall-Startup.ps1
```
