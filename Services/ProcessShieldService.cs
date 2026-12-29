using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace AutoIME.Fluent.Services
{
    public class ProcessShieldService
    {
        // 缓存已确认就绪的 PID 及其启动时刻，避免工作期重复进行耗时检测
        private readonly ConcurrentDictionary<uint, DateTime> _readySessions = new();
        private readonly ConcurrentDictionary<uint, DateTime> _lastUxpChecks = new();
        private readonly ConcurrentDictionary<uint, bool> _uxpReadySessions = new();

        public bool IsProcessReady(uint pid, IntPtr hwnd, string exeName, out string statusReason)
        {
            if (hwnd == IntPtr.Zero || !NativeMethods.IsWindow(hwnd))
            {
                statusReason = "无效窗口句柄";
                return false;
            }

            // 1. 检查可见性与响应性
            if (!NativeMethods.IsWindowVisible(hwnd))
            {
                statusReason = "窗口不可见 (可能为后台/伪窗口)";
                return false;
            }

            if (NativeMethods.IsHungAppWindow(hwnd))
            {
                statusReason = "目标进程主线程当前无响应 (Hung)";
                return false;
            }

            // 2. 提取并核查类名
            var sbClass = new StringBuilder(256);
            NativeMethods.GetClassName(hwnd, sbClass, 256);
            string className = sbClass.ToString();

            bool isPhotoshop = exeName.Contains("photoshop", StringComparison.OrdinalIgnoreCase);

            // 针对 Photoshop 的特异化严格准入规则
            if (isPhotoshop)
            {
                // 严禁向启动闪屏与浮动加载窗投递
                if (className.Equals("PSFloatC", StringComparison.OrdinalIgnoreCase))
                {
                    statusReason = $"检测到 Photoshop 启动闪屏窗口 (类名: {className})";
                    return false;
                }

                // 核心安全检查：检测当前进程中是否仍有可见的 PSFloatC 闪屏窗口
                if (HasVisibleSplashWindow(pid, "PSFloatC"))
                {
                    statusReason = "Photoshop 启动闪屏尚未完全关闭，暂缓下发";
                    return false;
                }
            }
            else
            {
                // 通用软件的临时类名过滤
                if (className.Contains("Splash", StringComparison.OrdinalIgnoreCase) ||
                    className.Contains("Dummy", StringComparison.OrdinalIgnoreCase) ||
                    className.Contains("Orphanage", StringComparison.OrdinalIgnoreCase))
                {
                    statusReason = $"检测到启动临时类名 [{className}]";
                    return false;
                }

                // 通用尺寸检测（过滤微型窗口）
                if (NativeMethods.GetWindowRect(hwnd, out var rect))
                {
                    if (rect.Width < 400 || rect.Height < 300)
                    {
                        statusReason = $"窗口尺寸仅 {rect.Width}x{rect.Height}，疑似闪屏或初始化微窗";
                        return false;
                    }
                }
            }

            // 3. 检查是否在已就绪缓存中
            IntPtr hProc = NativeMethods.OpenProcess(
                NativeMethods.SYNCHRONIZE | NativeMethods.PROCESS_QUERY_LIMITED_INFORMATION,
                false,
                pid);

            if (hProc == IntPtr.Zero)
            {
                statusReason = "无法打开目标进程句柄";
                return true; // 无法获取句柄时放行，避免永久阻断
            }

            try
            {
                if (NativeMethods.GetProcessTimes(hProc, out var creationTime, out _, out _, out _))
                {
                    DateTime startTime = creationTime.ToDateTime();
                    if (_readySessions.TryGetValue(pid, out var cachedStart) && cachedStart == startTime)
                    {
                        statusReason = "会话已就绪 (工作期瞬时通道)";
                        return true;
                    }

                    // 启动初期避让保护：
                    // Photoshop 启动包含 UXP、CEP 扩展，给足 7.0 秒避让期；普通软件 3.0 秒
                    double requiredGraceSeconds = isPhotoshop ? 7.0 : 3.0;
                    double processAgeSeconds = (DateTime.UtcNow - startTime).TotalSeconds;
                    if (processAgeSeconds < requiredGraceSeconds)
                    {
                        statusReason = $"目标启动仅 {processAgeSeconds:F1}s (保护阈值 {requiredGraceSeconds}s)，安全盾启动避让保护中";
                        return false;
                    }

                    // Photoshop 2024 以 UXP 日志里的 "PERF - All done" 作为权威就绪判据（约启动后 32s 写入）。
                    // WaitForInputIdle 对 PS 这种消息泵长期繁忙的进程并不可靠（实测经常返回 WAIT_TIMEOUT），
                    // 一旦把它当硬门槛，安全盾就会长时间拦截输入法切换，因此只对普通软件使用它。
                    bool isPhotoshop2024 = isPhotoshop && IsPhotoshop2024Process(pid);
                    if (isPhotoshop2024)
                    {
                        if (!IsPhotoshop2024StartupComplete(pid, startTime, out statusReason))
                        {
                            return false;
                        }
                    }
                    else
                    {
                        // 4. 原生 WaitForInputIdle 检查 (0ms 非阻塞轮询)
                        uint waitRes = NativeMethods.WaitForInputIdle(hProc, 0);
                        if (waitRes != NativeMethods.WAIT_OBJECT_0)
                        {
                            statusReason = $"进程消息泵尚未完全空闲 (WaitForInputIdle={waitRes})";
                            return false;
                        }
                        statusReason = "进程消息泵已空闲 (WaitForInputIdle=0)";
                    }

                    // 确认就绪，加入缓存。
                    // 这里保留子判据给出的真实原因（UXP 标记 / 兜底放行 / 消息泵空闲），
                    // 否则日志里只剩一句笼统的"验证通过"，排查时无法判断走的是哪条路径。
                    _readySessions[pid] = startTime;
                    statusReason = $"首次启动就绪验证通过：{statusReason}";
                    return true;
                }
            }
            finally
            {
                NativeMethods.CloseHandle(hProc);
            }

            statusReason = "进程检查通过";
            return true;
        }

        private bool IsPhotoshop2024StartupComplete(uint pid, DateTime processStart, out string statusReason)
        {
            if (_uxpReadySessions.ContainsKey(pid))
            {
                statusReason = "Photoshop UXP 启动流程已完成 (缓存)";
                return true;
            }

            double ageSeconds = (DateTime.UtcNow - processStart).TotalSeconds;

            string processPath = GetProcessPath(pid);

            DateTime now = DateTime.UtcNow;
            if (_lastUxpChecks.TryGetValue(pid, out DateTime lastCheck) &&
                (now - lastCheck).TotalMilliseconds < 800)
            {
                statusReason = "等待 Photoshop 闪屏关闭与 UXP 初始化完成";
                return false;
            }
            _lastUxpChecks[pid] = now;

            string? currentLog = FindCurrentUxpLog(processPath, processStart);
            if (!string.IsNullOrEmpty(currentLog))
            {
                try
                {
                    // 必须显式用 FileShare.ReadWrite 打开才能读到正在写入的日志。
                    using var stream = new FileStream(
                        currentLog,
                        FileMode.Open,
                        FileAccess.Read,
                        FileShare.ReadWrite | FileShare.Delete);
                    using var reader = new StreamReader(stream);

                    string? line;
                    while ((line = reader.ReadLine()) != null)
                    {
                        if (line.Contains("PERF - All done", StringComparison.OrdinalIgnoreCase) ||
                            line.Contains("PERF - Photoshop lateLoad done", StringComparison.OrdinalIgnoreCase))
                        {
                            _uxpReadySessions[pid] = true;
                            statusReason = $"Photoshop UXP 初始化完成 ({Path.GetFileName(currentLog)})";
                            return true;
                        }
                    }
                }
                catch (IOException)
                {
                    // 极少数情况下日志仍不可读，下一轮重试即可。
                }
                catch (UnauthorizedAccessException)
                {
                    // 日志暂时不可读时继续保持拦截，避免错误放行。
                }
            }

            // 兜底放行阈值：防止未生成或异常 UXP 日志导致永久拦截；
            // 需给足 45 秒避让窗口，避免在 UXP/TSF 初始化未完成时提前切换输入法引发主线程卡死。
            if (ageSeconds >= 45.0)
            {
                _uxpReadySessions[pid] = true;
                statusReason = $"已越过 Photoshop 启动避让安全窗口 ({ageSeconds:F1}s)，自动放行";
                return true;
            }

            statusReason = string.IsNullOrEmpty(currentLog)
                ? "等待 Photoshop 当前会话的启动闪屏关闭"
                : "等待 Photoshop UXP 初始化标记";
            return false;
        }

        public static bool IsPhotoshop2024Process(uint pid)
        {
            string path = GetProcessPath(pid);
            return path.Contains("Adobe Photoshop 2024", StringComparison.OrdinalIgnoreCase);
        }

        public bool IsCachedReady(uint pid)
        {
            return _readySessions.ContainsKey(pid);
        }

        /// <summary>
        /// 选取用于就绪探测的窗口。
        /// Photoshop 的前台窗口经常是文档窗口、浮动面板等临时顶层窗口（类名不是 "Photoshop"），
        /// 若直接拿前台窗口或触发时的临时窗口做判据，IsProcessReady 会一直判定
        /// "非 Photoshop 主工作区窗口" 并长期拦截输入法切换，因此这里始终回落到进程自己的主工作区窗口。
        /// </summary>
        public static IntPtr ResolveProbeWindow(uint pid, IntPtr hwnd, string exeName)
        {
            if (exeName.Contains("photoshop", StringComparison.OrdinalIgnoreCase))
            {
                IntPtr mainWindow = FindVisibleWindowOfClass(pid, "Photoshop");
                return mainWindow != IntPtr.Zero ? mainWindow : hwnd;
            }

            // 其他软件：优先使用目标进程自己的前台窗口，否则沿用触发时的窗口。
            IntPtr currentForeground = NativeMethods.GetForegroundWindow();
            NativeMethods.GetWindowThreadProcessId(currentForeground, out uint foregroundPid);
            return foregroundPid == pid ? currentForeground : hwnd;
        }

        private static IntPtr FindVisibleWindowOfClass(uint pid, string className)
        {
            IntPtr found = IntPtr.Zero;
            var sb = new StringBuilder(256);

            NativeMethods.EnumWindows((h, _) =>
            {
                NativeMethods.GetWindowThreadProcessId(h, out uint p);
                if (p != pid || !NativeMethods.IsWindowVisible(h))
                {
                    return true;
                }

                sb.Clear();
                NativeMethods.GetClassName(h, sb, 256);
                if (sb.ToString().Equals(className, StringComparison.OrdinalIgnoreCase))
                {
                    found = h;
                    return false; // 终止枚举
                }

                return true;
            }, IntPtr.Zero);

            return found;
        }

        private static string GetProcessPath(uint pid)
        {
            IntPtr hProc = NativeMethods.OpenProcess(
                NativeMethods.PROCESS_QUERY_LIMITED_INFORMATION,
                false,
                pid);
            if (hProc == IntPtr.Zero) return string.Empty;

            try
            {
                var sb = new StringBuilder(1024);
                uint size = (uint)sb.Capacity;
                return NativeMethods.QueryFullProcessImageName(hProc, 0, sb, ref size)
                    ? sb.ToString()
                    : string.Empty;
            }
            catch
            {
                return string.Empty;
            }
            finally
            {
                NativeMethods.CloseHandle(hProc);
            }
        }

        private static string? FindCurrentUxpLog(string processPath, DateTime processStart)
        {
            string adobeRoot = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "Adobe");
            if (!Directory.Exists(adobeRoot)) return null;

            string? versionFolder = null;
            string? processFolder = Path.GetDirectoryName(processPath);
            if (!string.IsNullOrEmpty(processFolder))
            {
                DirectoryInfo currentFolder = new(processFolder);
                if (currentFolder.Name.StartsWith("Adobe Photoshop ", StringComparison.OrdinalIgnoreCase))
                {
                    versionFolder = currentFolder.Name;
                }
            }

            string[] folders = !string.IsNullOrEmpty(versionFolder)
                ? new[] { Path.Combine(adobeRoot, versionFolder, "Logs") }
                : Directory.GetDirectories(adobeRoot, "Adobe Photoshop *", SearchOption.TopDirectoryOnly);

            DateTime processStartUtc = processStart.ToUniversalTime().AddSeconds(-15);
            string? newest = null;
            DateTime newestTime = DateTime.MinValue;

            foreach (string folder in folders)
            {
                if (!Directory.Exists(folder)) continue;
                foreach (string file in Directory.EnumerateFiles(folder, "UXPLogs_*.log"))
                {
                    DateTime created = File.GetCreationTimeUtc(file);
                    if (created >= processStartUtc && created > newestTime)
                    {
                        newest = file;
                        newestTime = created;
                    }
                }
            }

            return newest;
        }

        private static bool HasVisibleSplashWindow(uint targetPid, string splashClassName)
        {
            bool hasSplash = false;
            var sb = new StringBuilder(256);

            NativeMethods.EnumWindows((h, l) =>
            {
                NativeMethods.GetWindowThreadProcessId(h, out uint p);
                if (p == targetPid)
                {
                    sb.Clear();
                    NativeMethods.GetClassName(h, sb, 256);
                    if (sb.ToString().Equals(splashClassName, StringComparison.OrdinalIgnoreCase))
                    {
                        if (NativeMethods.IsWindowVisible(h))
                        {
                            hasSplash = true;
                            return false; // 终止枚举
                        }
                    }
                }
                return true;
            }, IntPtr.Zero);

            return hasSplash;
        }

        public void ClearSession(uint pid)
        {
            _readySessions.TryRemove(pid, out _);
            _lastUxpChecks.TryRemove(pid, out _);
            _uxpReadySessions.TryRemove(pid, out _);
        }
    }
}
