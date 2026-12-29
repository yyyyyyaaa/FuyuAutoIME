using System;
using System.IO;
using System.Text;
using System.Threading;

namespace AutoIME.Fluent.Services
{
    public class WindowFocusInfo
    {
        public IntPtr Hwnd { get; set; }
        public uint ProcessId { get; set; }
        public string ExeName { get; set; } = "";
        public string Title { get; set; } = "";
        public string ClassName { get; set; } = "";
    }

    public class WindowHookService : IDisposable
    {
        private Thread? _hookThread;
        private IntPtr _hookHandle = IntPtr.Zero;
        private NativeMethods.WinEventDelegate? _hookDelegate;
        private uint _hookThreadId;
        private readonly object _lock = new object();

        public event Action<WindowFocusInfo>? ForegroundWindowChanged;

        public void Start()
        {
            lock (_lock)
            {
                if (_hookThread != null) return;

                _hookThread = new Thread(HookThreadProc)
                {
                    IsBackground = true,
                    Name = "AutoIME_WinEventHookThread"
                };
                _hookThread.Start();
            }
        }

        public void Stop()
        {
            lock (_lock)
            {
                if (_hookHandle != IntPtr.Zero)
                {
                    NativeMethods.UnhookWinEvent(_hookHandle);
                    _hookHandle = IntPtr.Zero;
                }

                if (_hookThreadId != 0)
                {
                    // 发送 WM_QUIT 终止消息循环
                    NativeMethods.PostThreadMessage(_hookThreadId, 0x0012, IntPtr.Zero, IntPtr.Zero);
                }

                _hookThread = null;
            }
        }

        private void HookThreadProc()
        {
            _hookThreadId = NativeMethods.GetCurrentThreadId();
            _hookDelegate = new NativeMethods.WinEventDelegate(OnWinEvent);

            _hookHandle = NativeMethods.SetWinEventHook(
                NativeMethods.EVENT_SYSTEM_FOREGROUND,
                NativeMethods.EVENT_SYSTEM_FOREGROUND,
                IntPtr.Zero,
                _hookDelegate,
                0,
                0,
                NativeMethods.WINEVENT_OUTOFCONTEXT | NativeMethods.WINEVENT_SKIPOWNPROCESS);

            if (_hookHandle == IntPtr.Zero)
            {
                System.Diagnostics.Debug.WriteLine("[WindowHookService] Failed to set hook!");
                return;
            }

            // 启动时主动触发一次当前前台窗口检测
            IntPtr initialHwnd = NativeMethods.GetForegroundWindow();
            if (initialHwnd != IntPtr.Zero)
            {
                TriggerFocusInfo(initialHwnd);
            }

            // Win32 标准消息循环，保持 WinEventHook 回调正常派发
            while (NativeMethods.GetMessage(out var msg, IntPtr.Zero, 0, 0))
            {
                NativeMethods.TranslateMessage(ref msg);
                NativeMethods.DispatchMessage(ref msg);
            }

            if (_hookHandle != IntPtr.Zero)
            {
                NativeMethods.UnhookWinEvent(_hookHandle);
                _hookHandle = IntPtr.Zero;
            }
        }

        private void OnWinEvent(
            IntPtr hWinEventHook,
            uint eventType,
            IntPtr hwnd,
            int idObject,
            int idChild,
            uint dwEventThread,
            uint dwmsEventTime)
        {
            if (hwnd == IntPtr.Zero) return;
            TriggerFocusInfo(hwnd);
        }

        private void TriggerFocusInfo(IntPtr hwnd)
        {
            NativeMethods.GetWindowThreadProcessId(hwnd, out uint pid);
            if (pid == 0) return;

            string exeName = GetProcessExeName(pid);
            if (string.IsNullOrEmpty(exeName)) return;

            var sbClass = new StringBuilder(256);
            NativeMethods.GetClassName(hwnd, sbClass, 256);

            var sbTitle = new StringBuilder(256);
            NativeMethods.GetWindowText(hwnd, sbTitle, 256);

            var info = new WindowFocusInfo
            {
                Hwnd = hwnd,
                ProcessId = pid,
                ExeName = exeName.ToLower(),
                Title = sbTitle.ToString(),
                ClassName = sbClass.ToString()
            };

            ForegroundWindowChanged?.Invoke(info);
        }

        private static string GetProcessExeName(uint pid)
        {
            IntPtr hProc = NativeMethods.OpenProcess(NativeMethods.PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (hProc == IntPtr.Zero) return "";

            try
            {
                var sb = new StringBuilder(1024);
                uint size = (uint)sb.Capacity;
                if (NativeMethods.QueryFullProcessImageName(hProc, 0, sb, ref size))
                {
                    return Path.GetFileName(sb.ToString());
                }
                return "";
            }
            finally
            {
                NativeMethods.CloseHandle(hProc);
            }
        }

        public void Dispose()
        {
            Stop();
        }
    }
}
