using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

public class LidMonitorWatcher : Form
{
    private const int WM_POWERBROADCAST = 0x0218;
    private const int PBT_POWERSETTINGCHANGE = 0x8013;
    private const int DEVICE_NOTIFY_WINDOW_HANDLE = 0x00000000;

    private const byte VCP_POWER_MODE = 0xD6;
    private const uint VCP_POWER_ON = 0x01;
    private const uint VCP_POWER_STANDBY = 0x04;

    private const uint WM_SYSCOMMAND = 0x0112;
    private static readonly IntPtr HWND_BROADCAST = new IntPtr(0xFFFF);
    private static readonly IntPtr SC_MONITORPOWER = new IntPtr(0xF170);
    private static readonly IntPtr MONITOR_ON = new IntPtr(-1);

    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int DWMWA_CLOAKED = 14;

    private const int SW_SHOWNORMAL = 1;
    private const int SW_SHOWMINIMIZED = 2;
    private const int SW_SHOWMAXIMIZED = 3;
    private const int SW_RESTORE = 9;

    private const uint SWP_NOZORDER = 0x0004;
    private const uint SWP_NOACTIVATE = 0x0010;
    private const uint SWP_NOOWNERZORDER = 0x0200;

    private const uint EVENT_SYSTEM_FOREGROUND = 0x0003;
    private const uint EVENT_SYSTEM_MOVESIZEEND = 0x000B;
    private const uint WINEVENT_OUTOFCONTEXT = 0x0000;
    private const uint WINEVENT_SKIPOWNPROCESS = 0x0002;
    private const int SM_CMONITORS = 80;
    private static readonly IntPtr DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2 = new IntPtr(-4);

    private static Guid GUID_LIDSWITCH_STATE_CHANGE = new Guid("BA3E0F4D-B817-4094-A2D1-D56379E6A0F3");

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
    private delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdcMonitor, ref RECT lprcMonitor, IntPtr dwData);
    private delegate void WinEventDelegate(IntPtr hWinEventHook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint dwEventThread, uint dwmsEventTime);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct PHYSICAL_MONITOR
    {
        public IntPtr hPhysicalMonitor;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string szPhysicalMonitorDescription;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WINDOWPLACEMENT
    {
        public int length;
        public int flags;
        public int showCmd;
        public POINT ptMinPosition;
        public POINT ptMaxPosition;
        public RECT rcNormalPosition;
    }

    private class WindowSnapshot
    {
        public IntPtr Handle;
        public WINDOWPLACEMENT Placement;
        public RECT ActualRect;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr RegisterPowerSettingNotification(IntPtr hRecipient, ref Guid PowerSettingGuid, int Flags);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterPowerSettingNotification(IntPtr Handle);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int ChangeDisplaySettingsEx(string lpszDeviceName, IntPtr lpDevMode, IntPtr hwnd, uint dwflags, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr lprcClip, MonitorEnumProc lpfnEnum, IntPtr dwData);

    [DllImport("dxva2.dll", SetLastError = true)]
    private static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr hMonitor, out uint pdwNumberOfPhysicalMonitors);

    [DllImport("dxva2.dll", SetLastError = true)]
    private static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr hMonitor, uint dwPhysicalMonitorArraySize, [Out] PHYSICAL_MONITOR[] pPhysicalMonitorArray);

    [DllImport("dxva2.dll", SetLastError = true)]
    private static extern bool DestroyPhysicalMonitors(uint dwPhysicalMonitorArraySize, PHYSICAL_MONITOR[] pPhysicalMonitorArray);

    [DllImport("dxva2.dll", SetLastError = true)]
    private static extern bool GetVCPFeatureAndVCPFeatureReply(IntPtr hMonitor, byte bVCPCode, out int pvct, out uint pdwCurrentValue, out uint pdwMaximumValue);

    [DllImport("dxva2.dll", SetLastError = true)]
    private static extern bool SetVCPFeature(IntPtr hMonitor, byte bVCPCode, uint dwNewValue);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool IsWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowTextLength(IntPtr hWnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll")]
    private static extern bool GetWindowPlacement(IntPtr hWnd, ref WINDOWPLACEMENT lpwndpl);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPlacement(IntPtr hWnd, ref WINDOWPLACEMENT lpwndpl);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out int pvAttribute, int cbAttribute);

    [DllImport("user32.dll")]
    private static extern IntPtr SetWinEventHook(uint eventMin, uint eventMax, IntPtr hmodWinEventProc, WinEventDelegate lpfnWinEventProc, uint idProcess, uint idThread, uint dwFlags);

    [DllImport("user32.dll")]
    private static extern bool UnhookWinEvent(IntPtr hWinEventHook);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int nIndex);

    [DllImport("user32.dll")]
    private static extern bool SetProcessDpiAwarenessContext(IntPtr dpiFlag);

    private IntPtr _notifyHandle = IntPtr.Zero;
    private IntPtr _foregroundHook = IntPtr.Zero;
    private IntPtr _moveSizeHook = IntPtr.Zero;
    private readonly WinEventDelegate _winEventCallback;
    private int? _lastLidState = null;
    private readonly System.Windows.Forms.Timer _offTimer;
    private readonly System.Windows.Forms.Timer _debounceSnapshotTimer;
    private readonly System.Windows.Forms.Timer _restorePollTimer;
    private readonly NotifyIcon _trayIcon;
    private readonly ContextMenuStrip _menu;

    private List<WindowSnapshot> _savedLayout = new List<WindowSnapshot>();
    private int _savedScreenCount = 0;
    private int _restoreAttempts = 0;
    private bool _pendingRestore = false;

    public LidMonitorWatcher(int delayMs)
    {
        this.ShowInTaskbar = false;
        this.WindowState = FormWindowState.Minimized;
        this.FormBorderStyle = FormBorderStyle.None;
        this.Opacity = 0;

        _offTimer = new System.Windows.Forms.Timer();
        _offTimer.Interval = Math.Max(300, delayMs);
        _offTimer.Tick += (s, e) =>
        {
            _offTimer.Stop();
            if (_lastLidState == 0)
            {
                TurnOffMonitors();
            }
        };

        // 纯事件驱动防抖快照：仅在窗口切换或拖动结束时触发一次，平时零轮询、零唤醒
        _debounceSnapshotTimer = new System.Windows.Forms.Timer();
        _debounceSnapshotTimer.Interval = 800;
        _debounceSnapshotTimer.Tick += (s, e) =>
        {
            _debounceSnapshotTimer.Stop();
            if (_lastLidState != 0 && !_pendingRestore)
            {
                CaptureWindowLayout();
            }
        };

        _winEventCallback = new WinEventDelegate(OnWinEvent);
        _foregroundHook = SetWinEventHook(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND, IntPtr.Zero, _winEventCallback, 0, 0, WINEVENT_OUTOFCONTEXT | WINEVENT_SKIPOWNPROCESS);
        _moveSizeHook = SetWinEventHook(EVENT_SYSTEM_MOVESIZEEND, EVENT_SYSTEM_MOVESIZEEND, IntPtr.Zero, _winEventCallback, 0, 0, WINEVENT_OUTOFCONTEXT | WINEVENT_SKIPOWNPROCESS);

        // 开盖后轮询等待 1 号屏恢复连接（用实时 SM_CMONITORS 避免 WinForms 缓存延迟）
        _restorePollTimer = new System.Windows.Forms.Timer();
        _restorePollTimer.Interval = 350;
        _restorePollTimer.Tick += (s, e) =>
        {
            _restoreAttempts++;
            int currentScreens = GetSystemMetrics(SM_CMONITORS);
            if ((_savedScreenCount >= 2 && currentScreens >= _savedScreenCount) || _restoreAttempts >= 25)
            {
                _restorePollTimer.Stop();
                // 800ms 首次还原，1800ms 二次校对（防止 Windows 自身延迟重排覆盖）
                var firstTimer = new System.Windows.Forms.Timer();
                firstTimer.Interval = 800;
                firstTimer.Tick += (st, se) =>
                {
                    firstTimer.Stop();
                    firstTimer.Dispose();
                    RestoreWindowLayout();

                    var secondTimer = new System.Windows.Forms.Timer();
                    secondTimer.Interval = 1000;
                    secondTimer.Tick += (st2, se2) =>
                    {
                        secondTimer.Stop();
                        secondTimer.Dispose();
                        RestoreWindowLayout();
                        _pendingRestore = false;
                    };
                    secondTimer.Start();
                };
                firstTimer.Start();
            }
        };

        _menu = new ContextMenuStrip();
        _menu.Items.Add("立即测试熄屏 (3秒后自动亮回)", null, (s, e) =>
        {
            TurnOffMonitors();
            var wakeTimer = new System.Windows.Forms.Timer();
            wakeTimer.Interval = 3000;
            wakeTimer.Tick += (ts, te) =>
            {
                wakeTimer.Stop();
                wakeTimer.Dispose();
                TurnOnMonitors();
            };
            wakeTimer.Start();
        });
        _menu.Items.Add("手动唤醒外接屏", null, (s, e) => TurnOnMonitors());
        _menu.Items.Add("手动还原窗口位置", null, (s, e) => RestoreWindowLayout());
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add("退出", null, (s, e) => Application.Exit());

        _trayIcon = new NotifyIcon();
        _trayIcon.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? SystemIcons.Application;
        _trayIcon.Text = "合盖自动熄灭外接显示器（含窗口位置还原）";
        _trayIcon.ContextMenuStrip = _menu;
        _trayIcon.Visible = true;

        CaptureWindowLayout();
    }

    private void OnWinEvent(IntPtr hWinEventHook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint dwEventThread, uint dwmsEventTime)
    {
        if (_lastLidState != 0 && !_pendingRestore && GetSystemMetrics(SM_CMONITORS) >= 2)
        {
            _debounceSnapshotTimer.Stop();
            _debounceSnapshotTimer.Start();
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        _notifyHandle = RegisterPowerSettingNotification(this.Handle, ref GUID_LIDSWITCH_STATE_CHANGE, DEVICE_NOTIFY_WINDOW_HANDLE);
    }

    protected override void SetVisibleCore(bool value)
    {
        if (!this.IsHandleCreated)
        {
            this.CreateHandle();
        }
        base.SetVisibleCore(false);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_POWERBROADCAST && m.WParam.ToInt32() == PBT_POWERSETTINGCHANGE && m.LParam != IntPtr.Zero)
        {
            Guid settingGuid = (Guid)Marshal.PtrToStructure(m.LParam, typeof(Guid));
            if (settingGuid == GUID_LIDSWITCH_STATE_CHANGE)
            {
                int dataLength = Marshal.ReadInt32(m.LParam, 16);
                int lidState = dataLength >= 4
                    ? Marshal.ReadInt32(m.LParam, 20)
                    : Marshal.ReadByte(m.LParam, 20);

                if (_lastLidState.HasValue && _lastLidState.Value != lidState)
                {
                    if (lidState == 0)
                    {
                        // 合盖：立即冻结快照（不再补记，避免记录到已开始迁移的窗口），延迟熄灭外接显示器
                        _debounceSnapshotTimer.Stop();
                        _restorePollTimer.Stop();
                        _pendingRestore = false;
                        _offTimer.Stop();
                        _offTimer.Start();
                    }
                    else if (lidState == 1)
                    {
                        // 开盖：唤醒显示器，并等待双屏就绪后还原窗口位置
                        _offTimer.Stop();
                        TurnOnMonitors();
                        if (_savedLayout.Count > 0)
                        {
                            _pendingRestore = true;
                            _restoreAttempts = 0;
                            _restorePollTimer.Stop();
                            _restorePollTimer.Start();
                        }
                    }
                }
                _lastLidState = lidState;
            }
        }
        base.WndProc(ref m);
    }

    private void CaptureWindowLayout()
    {
        int screenCount = GetSystemMetrics(SM_CMONITORS);
        if (screenCount < 2)
        {
            return;
        }

        var list = new List<WindowSnapshot>();
        EnumWindows((hWnd, lParam) =>
        {
            if (hWnd == this.Handle || !IsWindowVisible(hWnd))
            {
                return true;
            }
            if ((GetWindowLong(hWnd, GWL_EXSTYLE) & WS_EX_TOOLWINDOW) != 0)
            {
                return true;
            }
            if (GetWindowTextLength(hWnd) == 0)
            {
                return true;
            }

            int cloaked = 0;
            if (DwmGetWindowAttribute(hWnd, DWMWA_CLOAKED, out cloaked, Marshal.SizeOf(typeof(int))) == 0 && cloaked != 0)
            {
                return true;
            }

            var sb = new StringBuilder(128);
            GetClassName(hWnd, sb, sb.Capacity);
            string cls = sb.ToString();
            if (cls == "Shell_TrayWnd" || cls == "Shell_SecondaryTrayWnd" || cls == "Progman" || cls == "WorkerW")
            {
                return true;
            }

            WINDOWPLACEMENT wp = new WINDOWPLACEMENT();
            wp.length = Marshal.SizeOf(typeof(WINDOWPLACEMENT));
            RECT rect;
            if (GetWindowPlacement(hWnd, ref wp) && GetWindowRect(hWnd, out rect))
            {
                list.Add(new WindowSnapshot
                {
                    Handle = hWnd,
                    Placement = wp,
                    ActualRect = rect
                });
            }
            return true;
        }, IntPtr.Zero);

        if (list.Count > 0)
        {
            _savedLayout = list;
            _savedScreenCount = screenCount;
        }
    }

    private void RestoreWindowLayout()
    {
        if (_savedLayout == null || _savedLayout.Count == 0)
        {
            return;
        }

        uint flags = SWP_NOZORDER | SWP_NOACTIVATE | SWP_NOOWNERZORDER;

        foreach (var item in _savedLayout)
        {
            if (!IsWindow(item.Handle) || !IsWindowVisible(item.Handle))
            {
                continue;
            }

            WINDOWPLACEMENT currentWp = new WINDOWPLACEMENT();
            currentWp.length = Marshal.SizeOf(typeof(WINDOWPLACEMENT));
            if (!GetWindowPlacement(item.Handle, ref currentWp))
            {
                continue;
            }

            RECT curRect;
            GetWindowRect(item.Handle, out curRect);

            if (item.Placement.showCmd == SW_SHOWMAXIMIZED)
            {
                if (curRect.Left == item.ActualRect.Left &&
                    curRect.Top == item.ActualRect.Top &&
                    curRect.Right == item.ActualRect.Right &&
                    curRect.Bottom == item.ActualRect.Bottom &&
                    currentWp.showCmd == SW_SHOWMAXIMIZED)
                {
                    continue;
                }

                // 先还原，再用物理坐标移回原显示器，最后重新最大化
                ShowWindow(item.Handle, SW_RESTORE);
                int targetX = item.ActualRect.Left + 80;
                int targetY = item.ActualRect.Top + 80;
                int normalW = Math.Max(300, item.Placement.rcNormalPosition.Right - item.Placement.rcNormalPosition.Left);
                int normalH = Math.Max(200, item.Placement.rcNormalPosition.Bottom - item.Placement.rcNormalPosition.Top);
                SetWindowPos(item.Handle, IntPtr.Zero, targetX, targetY, normalW, normalH, flags);
                ShowWindow(item.Handle, SW_SHOWMAXIMIZED);
            }
            else if (item.Placement.showCmd == SW_SHOWMINIMIZED)
            {
                WINDOWPLACEMENT minWp = item.Placement;
                SetWindowPlacement(item.Handle, ref minWp);
            }
            else
            {
                if (curRect.Left == item.ActualRect.Left &&
                    curRect.Top == item.ActualRect.Top &&
                    curRect.Right == item.ActualRect.Right &&
                    curRect.Bottom == item.ActualRect.Bottom &&
                    currentWp.showCmd == SW_SHOWNORMAL)
                {
                    continue;
                }

                if (currentWp.showCmd == SW_SHOWMAXIMIZED)
                {
                    ShowWindow(item.Handle, SW_RESTORE);
                }

                int w = Math.Max(100, item.ActualRect.Right - item.ActualRect.Left);
                int h = Math.Max(60, item.ActualRect.Bottom - item.ActualRect.Top);
                // 连续设置两次以适配跨显示器不同 DPI 缩放
                SetWindowPos(item.Handle, IntPtr.Zero, item.ActualRect.Left, item.ActualRect.Top, w, h, flags);
                SetWindowPos(item.Handle, IntPtr.Zero, item.ActualRect.Left, item.ActualRect.Top, w, h, flags);
            }
        }
    }

    private static void SetExternalMonitorsPower(uint powerMode)
    {
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr hMon, IntPtr hdc, ref RECT rc, IntPtr data) =>
        {
            uint count = 0;
            if (GetNumberOfPhysicalMonitorsFromHMONITOR(hMon, out count) && count > 0)
            {
                var monitors = new PHYSICAL_MONITOR[count];
                if (GetPhysicalMonitorsFromHMONITOR(hMon, count, monitors))
                {
                    try
                    {
                        for (int i = 0; i < count; i++)
                        {
                            if (powerMode == VCP_POWER_ON)
                            {
                                // 唤醒时直接发送指令，不做前置 GetVCP 读取（部分显示器待机时拒绝读取但可接收唤醒）
                                SetVCPFeature(monitors[i].hPhysicalMonitor, VCP_POWER_MODE, VCP_POWER_ON);
                            }
                            else
                            {
                                int vct;
                                uint cur, max;
                                // 息屏时仅对支持 DDC/CI VCP 0xD6 的外接显示器生效，跳过笔记本内屏
                                if (GetVCPFeatureAndVCPFeatureReply(monitors[i].hPhysicalMonitor, VCP_POWER_MODE, out vct, out cur, out max))
                                {
                                    SetVCPFeature(monitors[i].hPhysicalMonitor, VCP_POWER_MODE, powerMode);
                                }
                            }
                        }
                    }
                    finally
                    {
                        DestroyPhysicalMonitors(count, monitors);
                    }
                }
            }
            return true;
        }, IntPtr.Zero);
    }

    public static void TurnOffMonitors()
    {
        // 通过 DDC/CI 硬件待机关闭外接显示器，避免在 S0 现代待机系统上触发整机睡眠
        SetExternalMonitorsPower(VCP_POWER_STANDBY);
    }

    public static void TurnOnMonitors()
    {
        SetExternalMonitorsPower(VCP_POWER_ON);
        PostMessage(HWND_BROADCAST, WM_SYSCOMMAND, SC_MONITORPOWER, MONITOR_ON);
        ChangeDisplaySettingsEx(null, IntPtr.Zero, IntPtr.Zero, 0, IntPtr.Zero);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _offTimer.Stop();
            _offTimer.Dispose();
            _debounceSnapshotTimer.Stop();
            _debounceSnapshotTimer.Dispose();
            _restorePollTimer.Stop();
            _restorePollTimer.Dispose();
            if (_foregroundHook != IntPtr.Zero)
            {
                UnhookWinEvent(_foregroundHook);
                _foregroundHook = IntPtr.Zero;
            }
            if (_moveSizeHook != IntPtr.Zero)
            {
                UnhookWinEvent(_moveSizeHook);
                _moveSizeHook = IntPtr.Zero;
            }
            if (_notifyHandle != IntPtr.Zero)
            {
                UnregisterPowerSettingNotification(_notifyHandle);
                _notifyHandle = IntPtr.Zero;
            }
            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
            }
            if (_menu != null)
            {
                _menu.Dispose();
            }
        }
        base.Dispose(disposing);
    }

    [STAThread]
    public static void Main(string[] args)
    {
        try
        {
            SetProcessDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
        }
        catch { }

        int delayMs = 1500;
        if (args.Length > 0)
        {
            int parsed;
            if (int.TryParse(args[0], out parsed) && parsed >= 300)
            {
                delayMs = parsed;
            }
        }

        bool createdNew;
        using (var mutex = new Mutex(true, "Local\\LidMonitorOff_SingleInstance_Mutex", out createdNew))
        {
            if (!createdNew)
            {
                return;
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using (var watcher = new LidMonitorWatcher(delayMs))
            {
                Application.Run(watcher);
            }
        }
    }
}
