using System;
using System.Diagnostics;
using AutoIME.Fluent.Models;

namespace AutoIME.Fluent.Services
{
    public class ImeService
    {
        private readonly Stopwatch _sw = new Stopwatch();

        public long TotalSwitchCount { get; private set; }
        public double LastLatencyMs { get; private set; }

        public event Action<ImeTargetMode, double>? ImeSwitched;

        public bool SwitchIme(IntPtr hwnd, ImeTargetMode targetMode)
        {
            if (hwnd == IntPtr.Zero || !NativeMethods.IsWindow(hwnd))
            {
                return false;
            }

            _sw.Restart();
            IntPtr targetHkl = (targetMode == ImeTargetMode.En) 
                ? NativeMethods.GetEffectiveEnHkl() 
                : NativeMethods.GetEffectiveZhHkl();

            // 同步切换本进程上下文
            NativeMethods.ActivateKeyboardLayout(targetHkl, 0);

            var sbClass = new System.Text.StringBuilder(256);
            NativeMethods.GetClassName(hwnd, sbClass, 256);
            string className = sbClass.ToString();

            // 严禁向 Windows 系统外壳类名（任务栏、桌面背景）投递输入法切换请求，杜绝 Explorer UI 线程卡死
            if (className.Equals("Shell_TrayWnd", StringComparison.OrdinalIgnoreCase) ||
                className.Equals("Shell_SecondaryTrayWnd", StringComparison.OrdinalIgnoreCase) ||
                className.Equals("Progman", StringComparison.OrdinalIgnoreCase) ||
                className.Equals("WorkerW", StringComparison.OrdinalIgnoreCase))
            {
                AppLogger.Log($"[IME] Safe boundary: Skipped PostMessage to shell window [{className}] HWND 0x{hwnd:X8}");
                return false;
            }

            // 1. 异步向目标窗口消息队列投递输入法切换请求，避免任何跨进程同步阻塞
            bool success = NativeMethods.PostMessage(
                hwnd, 
                NativeMethods.WM_INPUTLANGCHANGEREQUEST, 
                IntPtr.Zero, 
                targetHkl);

            // 2. 双重保障：通过 IMM32 控制目标窗口的默认 IME 转换状态（防微软拼音等依然处于中文模式）
            try
            {
                IntPtr defaultIme = NativeMethods.ImmGetDefaultIMEWnd(hwnd);
                if (defaultIme != IntPtr.Zero)
                {
                    if (targetMode == ImeTargetMode.En)
                    {
                        // 强制切换为纯半角英数直接输入模式 (ConversionMode = 0)
                        NativeMethods.PostMessage(defaultIme, NativeMethods.WM_IME_CONTROL, (IntPtr)NativeMethods.IMC_SETCONVERSIONMODE, IntPtr.Zero);
                    }
                    else
                    {
                        // 恢复中文模式 (IME_CMODE_NATIVE = 1)
                        NativeMethods.PostMessage(defaultIme, NativeMethods.WM_IME_CONTROL, (IntPtr)NativeMethods.IMC_SETCONVERSIONMODE, (IntPtr)NativeMethods.IME_CMODE_NATIVE);
                    }
                }
            }
            catch { }

            _sw.Stop();
            LastLatencyMs = _sw.Elapsed.TotalMilliseconds;
            if (success)
            {
                TotalSwitchCount++;
                ImeSwitched?.Invoke(targetMode, LastLatencyMs);
                AppLogger.Log($"[IME] Switched HWND 0x{hwnd:X8} to {targetMode} in {LastLatencyMs:F2}ms");
            }
            else
            {
                AppLogger.Log($"[IME] PostMessage failed for HWND 0x{hwnd:X8}");
            }

            return success;
        }
    }
}
