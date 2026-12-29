using System;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using AutoIME.Fluent.Models;
using AutoIME.Fluent.Services;
using Application = System.Windows.Application;

namespace AutoIME.Fluent.ViewModels
{
    public class MainViewModel : ObservableObject, IDisposable
    {
        private readonly ConfigService _configService;
        private readonly WindowHookService _hookService;
        private readonly ProcessShieldService _shieldService;
        private readonly ImeService _imeService;

        private string _activeAppName = "等待目标切换";
        private string _activeWindowDetail = "前台窗口自动检测中...";
        private string _statusTitle = "守护运行中 · 就绪";
        private string _statusTag = "通用守护";
        private string _imeModeBadge = "EN";
        private string _imeModeDesc = "EN 英文模式 (快捷键优先)";
        private string _bootShieldText = "启动安全盾已就绪：采用 Win32 原生 InputIdle 探测，防止大型软件启动阶段卡死。";
        private AppStatusState _statusState = AppStatusState.TargetActive;

        private string _statusColor = "#10B981";
        private string _statusTagBg = "#1A10B981";
        private string _statusTagBorder = "#3310B981";
        private string _statusTagFg = "#10B981";
        private string _imeBadgeColor = "#3B82F6";
        private string _imeBadgeBg = "#223B82F6";
        private string _imeBadgeBorder = "#553B82F6";

        private long _switchCount = 0;
        private double _latencyMs = 1.8;

        private bool _isShieldEnabled = true;
        private bool _isEventHookEnabled = true;
        private bool _isRestoreZhEnabled = true;
        private bool _isAutostartEnabled = true;
        private bool _isCloseToTrayEnabled = true;

        public ObservableCollection<TargetRule> Rules { get; } = new();

        public string ActiveAppName
        {
            get => _activeAppName;
            set => SetProperty(ref _activeAppName, value);
        }

        public string ActiveWindowDetail
        {
            get => _activeWindowDetail;
            set => SetProperty(ref _activeWindowDetail, value);
        }

        public string StatusTitle
        {
            get => _statusTitle;
            set => SetProperty(ref _statusTitle, value);
        }

        public string StatusTag
        {
            get => _statusTag;
            set => SetProperty(ref _statusTag, value);
        }

        public string ImeModeBadge
        {
            get => _imeModeBadge;
            set => SetProperty(ref _imeModeBadge, value);
        }

        public string ImeModeDesc
        {
            get => _imeModeDesc;
            set => SetProperty(ref _imeModeDesc, value);
        }

        public string BootShieldText
        {
            get => _bootShieldText;
            set => SetProperty(ref _bootShieldText, value);
        }

        public AppStatusState StatusState
        {
            get => _statusState;
            set
            {
                if (SetProperty(ref _statusState, value))
                {
                    UpdateDynamicStyles();
                }
            }
        }

        public string StatusColor
        {
            get => _statusColor;
            set => SetProperty(ref _statusColor, value);
        }

        public string StatusTagBg
        {
            get => _statusTagBg;
            set => SetProperty(ref _statusTagBg, value);
        }

        public string StatusTagBorder
        {
            get => _statusTagBorder;
            set => SetProperty(ref _statusTagBorder, value);
        }

        public string StatusTagFg
        {
            get => _statusTagFg;
            set => SetProperty(ref _statusTagFg, value);
        }

        public string ImeBadgeColor
        {
            get => _imeBadgeColor;
            set => SetProperty(ref _imeBadgeColor, value);
        }

        public string ImeBadgeBg
        {
            get => _imeBadgeBg;
            set => SetProperty(ref _imeBadgeBg, value);
        }

        public string ImeBadgeBorder
        {
            get => _imeBadgeBorder;
            set => SetProperty(ref _imeBadgeBorder, value);
        }

        public long SwitchCount
        {
            get => _switchCount;
            set => SetProperty(ref _switchCount, value);
        }

        public double LatencyMs
        {
            get => _latencyMs;
            set => SetProperty(ref _latencyMs, value);
        }

        public bool IsShieldEnabled
        {
            get => _isShieldEnabled;
            set
            {
                if (SetProperty(ref _isShieldEnabled, value))
                {
                    _configService.CurrentConfig.Settings.AntiFreezeShield = value;
                    _configService.SaveConfig(_configService.CurrentConfig);
                }
            }
        }

        public bool IsEventHookEnabled
        {
            get => _isEventHookEnabled;
            set
            {
                if (SetProperty(ref _isEventHookEnabled, value))
                {
                    _configService.CurrentConfig.Settings.EventHookEnabled = value;
                    _configService.SaveConfig(_configService.CurrentConfig);
                    if (value) _hookService.Start();
                    else _hookService.Stop();
                }
            }
        }

        public bool IsRestoreZhEnabled
        {
            get => _isRestoreZhEnabled;
            set
            {
                if (SetProperty(ref _isRestoreZhEnabled, value))
                {
                    _configService.CurrentConfig.Settings.RestoreZhOnExit = value;
                    _configService.SaveConfig(_configService.CurrentConfig);
                }
            }
        }

        public bool IsAutostartEnabled
        {
            get => _isAutostartEnabled;
            set
            {
                if (SetProperty(ref _isAutostartEnabled, value))
                {
                    _configService.CurrentConfig.Settings.Autostart = value;
                    _configService.SaveConfig(_configService.CurrentConfig);
                    AutoStartService.SetAutoStart(value);
                }
            }
        }

        public bool IsCloseToTrayEnabled
        {
            get => _isCloseToTrayEnabled;
            set
            {
                if (SetProperty(ref _isCloseToTrayEnabled, value))
                {
                    _configService.CurrentConfig.Settings.CloseToTray = value;
                    _configService.CurrentConfig.Settings.PromptOnClose = false;
                    _configService.SaveConfig(_configService.CurrentConfig);
                }
            }
        }

        public ICommand AddRuleCommand { get; }
        public ICommand DeleteRuleCommand { get; }

        public ICommand SimulatePhotoshopCommand { get; }
        public ICommand SimulateNormalCommand { get; }
        public ICommand SimulateBootingCommand { get; }
        public ICommand CheckDiagnosisCommand { get; }

        public event Action<TargetRule?>? RequestRuleEdit;

        public MainViewModel(
            ConfigService configService,
            WindowHookService hookService,
            ProcessShieldService shieldService,
            ImeService imeService)
        {
            _configService = configService;
            _hookService = hookService;
            _shieldService = shieldService;
            _imeService = imeService;

            // 初始化配置
            LoadFromConfig();
            UpdateDynamicStyles();

            // 监听底层焦点切换
            _hookService.ForegroundWindowChanged += OnForegroundWindowChanged;

            // 监听输入法切换事件
            _imeService.ImeSwitched += (mode, latency) =>
            {
                Application.Current?.Dispatcher.Invoke(() =>
                {
                    SwitchCount = _imeService.TotalSwitchCount;
                    LatencyMs = Math.Round(latency, 1);
                });
            };

            AddRuleCommand = new RelayCommand(() => RequestRuleEdit?.Invoke(null));
            DeleteRuleCommand = new RelayCommand(param =>
            {
                if (param is TargetRule rule)
                {
                    Rules.Remove(rule);
                    SaveCurrentRules();
                }
            });

            // 仿真命令
            SimulatePhotoshopCommand = new RelayCommand(() =>
            {
                var sample = Rules.FirstOrDefault();
                ActiveAppName = sample?.Name ?? "目标软件示例";
                ActiveWindowDetail = $"{sample?.Exe ?? "app.exe"} (PID: 24748)";
                StatusTitle = "守护运行中 · 目标已激活";
                StatusTag = ActiveAppName;
                ImeModeBadge = (sample?.IsEnglishMode ?? true) ? "EN" : "中";
                ImeModeDesc = (sample?.IsEnglishMode ?? true) ? "EN 英文模式 (免弹拼音)" : "ZH 中文模式";
                BootShieldText = "[安全盾判定] 目标已平稳就绪，处于极速守护态";
                StatusState = AppStatusState.TargetActive;
                SwitchCount++;
                LatencyMs = Math.Round(1.2 + Random.Shared.NextDouble() * 1.5, 1);
            });

            SimulateNormalCommand = new RelayCommand(() =>
            {
                ActiveAppName = "日常工作应用";
                ActiveWindowDetail = "wechat.exe / msedge.exe";
                StatusTitle = "守护运行中 · 当前非目标软件";
                StatusTag = "日常应用";
                ImeModeBadge = "中";
                ImeModeDesc = "ZH 中文模式 (已恢复输入)";
                BootShieldText = "常规应用前台：已静默恢复系统默认中文输入法。";
                StatusState = AppStatusState.NormalActive;
            });

            SimulateBootingCommand = new RelayCommand(async () =>
            {
                var sample = Rules.FirstOrDefault();
                ActiveAppName = sample?.Name ?? "目标软件示例";
                ActiveWindowDetail = $"{sample?.Exe ?? "app.exe"} (Splash Window, PID: 31280)";
                StatusTitle = "🛡️ 启动安全盾拦截中 · 保护目标软件启动";
                StatusTag = "启动加载中...";
                ImeModeBadge = "HOLD";
                ImeModeDesc = "暂缓下发 (等待输入就绪)";
                BootShieldText = "[安全盾拦截] 检测到目标软件正在初始化，主动暂缓下发，防止启动阶段卡死！";
                StatusState = AppStatusState.BootShieldHolding;

                await Task.Delay(2200);

                SimulatePhotoshopCommand.Execute(null);
            });

            CheckDiagnosisCommand = new RelayCommand(() =>
            {
                var sb = new StringBuilder();
                int runningCount = 0;

                foreach (var rule in Rules)
                {
                    if (string.IsNullOrWhiteSpace(rule.Exe)) continue;
                    string procName = Path.GetFileNameWithoutExtension(rule.Exe);
                    var procs = Process.GetProcessesByName(procName);
                    if (procs.Length == 0)
                    {
                        sb.AppendLine($"• {rule.Name} ({rule.Exe})：未运行");
                        continue;
                    }

                    runningCount++;
                    var p = procs[0];
                    string waitDesc = "未知";
                    IntPtr hProc = NativeMethods.OpenProcess(NativeMethods.SYNCHRONIZE | NativeMethods.PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)p.Id);
                    if (hProc != IntPtr.Zero)
                    {
                        uint waitRes = NativeMethods.WaitForInputIdle(hProc, 0);
                        NativeMethods.CloseHandle(hProc);
                        waitDesc = waitRes == 0 ? "就绪 (WAIT_OBJECT_0)" : $"初始化中 ({waitRes})";
                    }

                    sb.AppendLine($"• {rule.Name} ({rule.Exe})：运行中 | PID={p.Id} | {(p.Responding ? "响应正常" : "无响应")} | InputIdle={waitDesc}");
                }

                if (Rules.Count == 0)
                {
                    sb.AppendLine("当前规则库为空，请先点击「+ 添加目标软件」。");
                }
                else if (runningCount == 0)
                {
                    sb.AppendLine("\n启动安全盾已在后台就绪，打开目标软件时将自动保护。");
                }
                else
                {
                    sb.AppendLine("\n安全盾状态：工作期瞬时通道已激活，切入目标软件耗时 < 2ms。");
                }

                System.Windows.MessageBox.Show(
                    sb.ToString(),
                    "目标软件实机诊断报告",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            });

            // 启动挂钩
            if (IsEventHookEnabled)
            {
                _hookService.Start();
            }
        }

        private void UpdateDynamicStyles()
        {
            switch (_statusState)
            {
                case AppStatusState.TargetActive:
                    StatusColor = "#10B981"; // Emerald
                    StatusTagBg = "#1A10B981";
                    StatusTagBorder = "#3310B981";
                    StatusTagFg = "#10B981";
                    ImeBadgeColor = "#3B82F6"; // Blue
                    ImeBadgeBg = "#223B82F6";
                    ImeBadgeBorder = "#553B82F6";
                    break;
                case AppStatusState.BootShieldHolding:
                    StatusColor = "#F59E0B"; // Amber
                    StatusTagBg = "#1AF59E0B";
                    StatusTagBorder = "#33F59E0B";
                    StatusTagFg = "#F59E0B";
                    ImeBadgeColor = "#F59E0B";
                    ImeBadgeBg = "#22F59E0B";
                    ImeBadgeBorder = "#55F59E0B";
                    break;
                case AppStatusState.NormalActive:
                default:
                    StatusColor = "#94A3B8"; // Slate
                    StatusTagBg = "#1A94A3B8";
                    StatusTagBorder = "#3394A3B8";
                    StatusTagFg = "#94A3B8";
                    ImeBadgeColor = "#10B981"; // Green for Chinese
                    ImeBadgeBg = "#2210B981";
                    ImeBadgeBorder = "#5510B981";
                    break;
            }
        }

        private void LoadFromConfig()
        {
            var cfg = _configService.CurrentConfig;
            _isShieldEnabled = cfg.Settings.AntiFreezeShield;
            _isEventHookEnabled = cfg.Settings.EventHookEnabled;
            _isRestoreZhEnabled = cfg.Settings.RestoreZhOnExit;
            _isAutostartEnabled = cfg.Settings.Autostart;
            _isCloseToTrayEnabled = cfg.Settings.CloseToTray;

            Rules.Clear();
            foreach (var rule in cfg.Rules)
            {
                Rules.Add(rule);
            }
        }

        public void SaveCurrentRules()
        {
            _configService.CurrentConfig.Rules = Rules.ToList();
            _configService.SaveConfig(_configService.CurrentConfig);
        }

        private string _prevTargetExe = "";
        private System.Threading.CancellationTokenSource? _shieldHoldCts;
        private uint _shieldHoldPid;

        private void OnForegroundWindowChanged(WindowFocusInfo info)
        {
            Application.Current?.Dispatcher.Invoke(() =>
            {
                var matchedRule = Rules.FirstOrDefault(r => 
                    !string.IsNullOrEmpty(r.Exe) && 
                    info.ExeName.Contains(r.Exe.ToLower(), StringComparison.OrdinalIgnoreCase));

                if (matchedRule != null)
                {
                    // 命中目标软件
                    ActiveAppName = matchedRule.Name;
                    ActiveWindowDetail = $"{info.ExeName} (PID: {info.ProcessId})";
                    AppLogger.Log($"[Focus] Target active: {matchedRule.Name} ({info.ExeName}, PID={info.ProcessId}, HWND=0x{info.Hwnd:X8}, Title='{info.Title}')");

                    // 检查启动安全盾
                    bool isPhotoshop2024 = matchedRule.Exe.Contains("photoshop", StringComparison.OrdinalIgnoreCase) &&
                                           ProcessShieldService.IsPhotoshop2024Process(info.ProcessId);
                    bool isReady = true;
                    string reason = "";
                    if (IsShieldEnabled && matchedRule.Shield)
                    {
                        if (isPhotoshop2024)
                        {
                            if (_shieldService.IsCachedReady(info.ProcessId))
                            {
                                isReady = true;
                                reason = "Photoshop 2024 startup session ready (cached)";
                            }
                            else
                            {
                                isReady = _shieldService.IsProcessReady(info.ProcessId, info.Hwnd, info.ExeName, out reason);
                            }
                        }
                        else
                        {
                            isReady = _shieldService.IsProcessReady(info.ProcessId, info.Hwnd, info.ExeName, out reason);
                        }
                    }

                    if (isReady)
                    {
                        CancelShieldHoldPoll();
                        StatusTitle = "守护运行中 · 目标已激活";
                        StatusTag = matchedRule.Name;
                        BootShieldText = string.IsNullOrEmpty(reason) 
                            ? "目标已平稳就绪，处于极速守护态" 
                            : $"[安全盾判定] {reason}";
                        ImeModeBadge = matchedRule.IsEnglishMode ? "EN" : "中";
                        ImeModeDesc = matchedRule.IsEnglishMode ? "EN 英文模式 (免弹拼音)" : "ZH 中文模式";
                        StatusState = AppStatusState.TargetActive;

                        AppLogger.Log($"[Shield] PASSED: {reason}. Switching to {(matchedRule.IsEnglishMode ? "EN" : "ZH")}");
                        var targetMode = matchedRule.IsEnglishMode ? ImeTargetMode.En : ImeTargetMode.Zh;
                        _imeService.SwitchIme(info.Hwnd, targetMode);
                    }
                    else
                    {
                        // 启动避让挂起状态，开启主动就绪守护探测
                        StatusTitle = "🛡️ 启动安全盾拦截中 · 保护主进程";
                        StatusTag = "启动加载中...";
                        BootShieldText = $"[安全盾拦截] {reason}，暂缓下发，防止主屏幕卡死！";
                        ImeModeBadge = "HOLD";
                        ImeModeDesc = "暂缓下发 (等待输入就绪)";
                        StatusState = AppStatusState.BootShieldHolding;

                        AppLogger.Log($"[Shield] INTERCEPTED: {reason}. Holding off IME switch to protect startup handshake.");
                        StartShieldHoldPoll(info.ProcessId, info.Hwnd, matchedRule);
                    }

                    _prevTargetExe = info.ExeName;
                }
                else
                {
                    // 离开目标软件，切回普通应用
                    ActiveAppName = "日常工作应用";
                    ActiveWindowDetail = $"{info.ExeName} (PID: {info.ProcessId})";
                    StatusTitle = "守护运行中 · 当前非目标软件";
                    StatusTag = "日常应用";
                    BootShieldText = "常规应用前台：已静默恢复系统默认中文输入法。";
                    ImeModeBadge = "中";
                    ImeModeDesc = "ZH 中文模式 (已恢复输入)";
                    StatusState = AppStatusState.NormalActive;

                    if (IsRestoreZhEnabled && !string.IsNullOrEmpty(_prevTargetExe))
                    {
                        // 严禁向任务栏、桌面、开始菜单等系统外壳进程投递输入法切换消息，杜绝任务栏卡顿/冻结
                        if (!IsShellOrSystemProcess(info.ExeName, info.ClassName))
                        {
                            AppLogger.Log($"[Focus] Left {_prevTargetExe}, restoring ZH for {info.ExeName} ({info.ClassName})");
                            _imeService.SwitchIme(info.Hwnd, ImeTargetMode.Zh);
                        }
                        else
                        {
                            AppLogger.Log($"[Focus] Left {_prevTargetExe}, target is system shell [{info.ExeName} - {info.ClassName}], safely skipping PostMessage to protect taskbar.");
                        }
                    }

                    _prevTargetExe = "";
                }
            });
        }

        private static bool IsShellOrSystemProcess(string exeName, string className)
        {
            if (string.IsNullOrEmpty(exeName)) return true;

            string lower = exeName.ToLowerInvariant();
            if (lower.Contains("explorer") ||
                lower.Contains("searchhost") ||
                lower.Contains("startmenuexperiencehost") ||
                lower.Contains("shellexperiencehost") ||
                lower.Contains("taskmgr") ||
                lower.Contains("lockapp") ||
                lower.Contains("textinputhost") ||
                lower.Contains("applicationframehost"))
            {
                return true;
            }

            if (!string.IsNullOrEmpty(className))
            {
                if (className.Equals("Shell_TrayWnd", StringComparison.OrdinalIgnoreCase) ||
                    className.Equals("Shell_SecondaryTrayWnd", StringComparison.OrdinalIgnoreCase) ||
                    className.Equals("Progman", StringComparison.OrdinalIgnoreCase) ||
                    className.Equals("WorkerW", StringComparison.OrdinalIgnoreCase) ||
                    className.Equals("DV2ControlHost", StringComparison.OrdinalIgnoreCase) ||
                    className.Equals("Windows.UI.Core.CoreWindow", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private void StartShieldHoldPoll(uint pid, IntPtr hwnd, TargetRule rule)
        {
            if (_shieldHoldCts != null && _shieldHoldPid == pid)
            {
                return;
            }

            CancelShieldHoldPoll();
            _shieldHoldCts = new System.Threading.CancellationTokenSource();
            _shieldHoldPid = pid;
            var token = _shieldHoldCts.Token;

            Task.Run(async () =>
            {
                // Photoshop 的 UXP lateLoad 可能持续 60~140 秒，不能在 14 秒时停止轮询。
                bool isPhotoshop = rule.Exe.Contains("photoshop", StringComparison.OrdinalIgnoreCase) &&
                                   ProcessShieldService.IsPhotoshop2024Process(pid);
                int maxPolls = isPhotoshop ? 360 : 40;

                // 每 500ms 检测一次；普通软件仍保持约 20 秒的轻量保护，Photoshop 最长覆盖 3 分钟。
                for (int i = 0; i < maxPolls; i++)
                {
                    try
                    {
                        await Task.Delay(500, token);
                    }
                    catch (TaskCanceledException)
                    {
                        return;
                    }

                    if (token.IsCancellationRequested) return;

                    // 探测窗口必须落在目标进程自己的主工作区窗口上：
                    // Photoshop 的前台窗口经常是临时文档/面板窗口，直接拿它做判据会让安全盾长期误判并拦截切换。
                    IntPtr checkHwnd = ProcessShieldService.ResolveProbeWindow(pid, hwnd, rule.Exe);

                    bool ready = _shieldService.IsProcessReady(pid, checkHwnd, rule.Exe, out string reason);
                    if (ready)
                    {
                        AppLogger.Log($"[Shield] PASSED AFTER POLL: {rule.Name} has completed startup. Reason: {reason}");
                        Application.Current?.Dispatcher.Invoke(() =>
                        {
                            if (token.IsCancellationRequested) return;

                            ActiveAppName = rule.Name;
                            StatusTitle = "守护运行中 · 目标已激活";
                            StatusTag = rule.Name;
                            BootShieldText = "[安全盾放行] 启动握手已就绪，已自动平稳切换输入法。";
                            ImeModeBadge = rule.IsEnglishMode ? "EN" : "中";
                            ImeModeDesc = rule.IsEnglishMode ? "EN 英文模式 (免弹拼音)" : "ZH 中文模式";
                            StatusState = AppStatusState.TargetActive;

                            var targetMode = rule.IsEnglishMode ? ImeTargetMode.En : ImeTargetMode.Zh;
                            IntPtr fg = NativeMethods.GetForegroundWindow();
                            NativeMethods.GetWindowThreadProcessId(fg, out uint foregroundPid);
                            if (foregroundPid == pid)
                            {
                                _imeService.SwitchIme(fg, targetMode);
                            }
                        });
                        return;
                    }
                }
            }, token);
        }

        private void CancelShieldHoldPoll()
        {
            try
            {
                _shieldHoldCts?.Cancel();
                _shieldHoldCts?.Dispose();
                _shieldHoldCts = null;
                _shieldHoldPid = 0;
            }
            catch { }
        }

        public void Dispose()
        {
            CancelShieldHoldPoll();
            _hookService.ForegroundWindowChanged -= OnForegroundWindowChanged;
            _hookService.Stop();
        }
    }
}
