using System;
using System.Runtime.InteropServices;
using System.Text;

namespace AutoIME.Fluent.Services
{
    public static class NativeMethods
    {
        public const uint EVENT_SYSTEM_FOREGROUND = 0x0003;
        public const uint WINEVENT_OUTOFCONTEXT = 0x0000;
        public const uint WINEVENT_SKIPOWNPROCESS = 0x0002;

        public const uint WM_INPUTLANGCHANGEREQUEST = 0x0050;

        public const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
        public const uint SYNCHRONIZE = 0x00100000;

        public const uint WM_IME_CONTROL = 0x0283;
        public const uint IMC_GETCONVERSIONMODE = 0x0001;
        public const uint IMC_SETCONVERSIONMODE = 0x0002;
        public const uint IMC_SETOPENSTATUS = 0x0006;
        public const uint IME_CMODE_ALPHANUMERIC = 0x0000;
        public const uint IME_CMODE_NATIVE = 0x0001;

        public static readonly IntPtr HKL_EN = (IntPtr)0x04090409;
        public static readonly IntPtr HKL_ZH = (IntPtr)0x08040804;

        public static IntPtr GetEffectiveEnHkl()
        {
            try
            {
                uint count = GetKeyboardLayoutList(0, null!);
                if (count > 0)
                {
                    var list = new IntPtr[count];
                    GetKeyboardLayoutList((int)count, list);
                    // 1. 优先寻找英语语言 (低 8 位为 0x09，如 0x0409, 0x4809, 0x0809)
                    foreach (var hkl in list)
                    {
                        long val = hkl.ToInt64() & 0xFFFF;
                        if ((val & 0xFF) == 0x09)
                        {
                            return hkl;
                        }
                    }
                    // 2. 其次寻找高 16 位为 0x0409 (US 键盘代码) 且低 16 位不是中文 0x0804
                    foreach (var hkl in list)
                    {
                        long low = hkl.ToInt64() & 0xFFFF;
                        long high = (hkl.ToInt64() >> 16) & 0xFFFF;
                        if (high == 0x0409 && low != 0x0804)
                        {
                            return hkl;
                        }
                    }
                    // 3. 寻找任何非中文布局
                    foreach (var hkl in list)
                    {
                        long low = hkl.ToInt64() & 0xFFFF;
                        if (low != 0x0804)
                        {
                            return hkl;
                        }
                    }
                }
            }
            catch { }

            return HKL_EN;
        }

        public static IntPtr GetEffectiveZhHkl()
        {
            try
            {
                uint count = GetKeyboardLayoutList(0, null!);
                if (count > 0)
                {
                    var list = new IntPtr[count];
                    GetKeyboardLayoutList((int)count, list);
                    foreach (var hkl in list)
                    {
                        long low = hkl.ToInt64() & 0xFFFF;
                        if (low == 0x0804)
                        {
                            return hkl;
                        }
                    }
                }
            }
            catch { }

            return HKL_ZH;
        }

        public const uint WAIT_OBJECT_0 = 0x00000000;
        public const uint WAIT_TIMEOUT = 0x00000102;
        public const uint ERROR_ALREADY_EXISTS = 183;

        public delegate void WinEventDelegate(
            IntPtr hWinEventHook,
            uint eventType,
            IntPtr hwnd,
            int idObject,
            int idChild,
            uint dwEventThread,
            uint dwmsEventTime);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr SetWinEventHook(
            uint eventMin,
            uint eventMax,
            IntPtr hmodWinEventProc,
            WinEventDelegate lpfnWinEventProc,
            uint idProcess,
            uint idThread,
            uint dwFlags);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UnhookWinEvent(IntPtr hWinEventHook);

        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll", SetLastError = true)]
        public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

        [DllImport("user32.dll")]
        public static extern bool IsWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool IsHungAppWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern uint GetKeyboardLayoutList(int nBuff, [Out] IntPtr[] lpList);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        public static extern IntPtr SendMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [DllImport("imm32.dll")]
        public static extern IntPtr ImmGetDefaultIMEWnd(IntPtr hWnd);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern uint WaitForInputIdle(IntPtr hProcess, uint dwMilliseconds);

        [DllImport("user32.dll")]
        public static extern IntPtr ActivateKeyboardLayout(IntPtr hkl, uint flags);

        [DllImport("user32.dll")]
        public static extern bool GetMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

        [DllImport("user32.dll")]
        public static extern bool TranslateMessage([In] ref MSG lpMsg);

        [DllImport("user32.dll")]
        public static extern IntPtr DispatchMessage([In] ref MSG lpMsg);

        [DllImport("user32.dll")]
        public static extern bool PostThreadMessage(uint idThread, uint msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("kernel32.dll")]
        public static extern uint GetCurrentThreadId();

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, uint dwProcessId);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool CloseHandle(IntPtr hObject);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern bool QueryFullProcessImageName(IntPtr hProcess, uint dwFlags, StringBuilder lpExeName, ref uint lpdwSize);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool GetProcessTimes(
            IntPtr hProcess,
            out FILETIME lpCreationTime,
            out FILETIME lpExitTime,
            out FILETIME lpKernelTime,
            out FILETIME lpUserTime);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern IntPtr CreateMutex(IntPtr lpMutexAttributes, bool bInitialOwner, string lpName);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern IntPtr CreateEvent(IntPtr lpEventAttributes, bool bManualReset, bool bInitialState, string lpName);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool SetEvent(IntPtr hEvent);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern uint WaitForSingleObject(IntPtr hHandle, uint dwMilliseconds);

        [StructLayout(LayoutKind.Sequential)]
        public struct MSG
        {
            public IntPtr hwnd;
            public uint message;
            public IntPtr wParam;
            public IntPtr lParam;
            public uint time;
            public int pt_x;
            public int pt_y;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
            public int Width => Right - Left;
            public int Height => Bottom - Top;
        }

        public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr hWnd);

        [StructLayout(LayoutKind.Sequential)]
        public struct FILETIME
        {
            public uint dwLowDateTime;
            public uint dwHighDateTime;

            public DateTime ToDateTime()
            {
                long fileTime = ((long)dwHighDateTime << 32) | dwLowDateTime;
                return DateTime.FromFileTimeUtc(fileTime);
            }
        }
    }
}

