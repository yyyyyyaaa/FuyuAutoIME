using System;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using AutoIME.Fluent.Models;
using AutoIME.Fluent.Services;
using AutoIME.Fluent.ViewModels;
using AutoIME.Fluent.Views;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;
using Forms = System.Windows.Forms;

namespace AutoIME.Fluent
{
    public partial class MainWindow : FluentWindow
    {
        private readonly ConfigService _configService;
        private readonly MainViewModel _viewModel;
        private readonly SingleInstanceService _singleInstanceService;
        private Forms.NotifyIcon? _trayIcon;
        private bool _isExplicitExit = false;

        public MainWindow() : this(new SingleInstanceService())
        {
        }

        public MainWindow(SingleInstanceService singleInstanceService)
        {
            InitializeComponent();

            _singleInstanceService = singleInstanceService;
            _singleInstanceService.WakeupRequested += () =>
            {
                Dispatcher.Invoke(ShowWindow);
            };

            // 初始化底层基础服务
            _configService = new ConfigService();
            var hookService = new WindowHookService();
            var shieldService = new ProcessShieldService();
            var imeService = new ImeService();

            _viewModel = new MainViewModel(_configService, hookService, shieldService, imeService);
            DataContext = _viewModel;

            _viewModel.RequestRuleEdit += OnRequestRuleEdit;

            // 应用配置的主题
            ApplyAppTheme(_configService.CurrentConfig.Theme);

            // 独立初始化系统托盘组件（使用 Win32 原生 NotifyIcon，与 WPF 视图树完全解耦，100% 可靠）
            _trayIcon = new Forms.NotifyIcon
            {
                Text = "赋予自动输入法 (FuyuAutoIME)"
            };

            // 优先从运行目录读取 cat.ico，若无则从主执行文件自身提取图标
            System.Drawing.Icon? loadedIcon = null;
            try
            {
                string localIco = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "cat.ico");
                if (File.Exists(localIco))
                {
                    loadedIcon = new System.Drawing.Icon(localIco);
                }
            }
            catch { }

            if (loadedIcon == null)
            {
                try
                {
                    string exePath = Environment.ProcessPath ?? "";
                    if (!string.IsNullOrEmpty(exePath) && File.Exists(exePath))
                    {
                        var extracted = System.Drawing.Icon.ExtractAssociatedIcon(exePath);
                        if (extracted != null)
                        {
                            loadedIcon = (System.Drawing.Icon)extracted.Clone();
                            extracted.Dispose();
                        }
                    }
                }
                catch { }
            }

            if (loadedIcon == null)
            {
                loadedIcon = System.Drawing.SystemIcons.Application;
            }

            _trayIcon.Icon = loadedIcon;
            BuildTrayMenu();
            _trayIcon.Visible = true;
            AppLogger.Log($"[Tray] System.Windows.Forms.NotifyIcon initialized successfully. Visible=true, Icon={(_trayIcon.Icon != null ? "Loaded" : "Null")}");
        }

        private void BuildTrayMenu()
        {
            if (_trayIcon == null) return;

            var contextMenu = new Forms.ContextMenuStrip();

            var itemOpen = new Forms.ToolStripMenuItem("打开主界面")
            {
                Font = new System.Drawing.Font("Microsoft YaHei UI", 9F, System.Drawing.FontStyle.Bold)
            };
            itemOpen.Click += (s, e) => Dispatcher.Invoke(ShowWindow);

            var itemAutostart = new Forms.ToolStripMenuItem("开机自启动") { CheckOnClick = true };
            itemAutostart.Click += (s, e) =>
            {
                Dispatcher.Invoke(() => _viewModel.IsAutostartEnabled = itemAutostart.Checked);
            };

            var itemShield = new Forms.ToolStripMenuItem("启动安全盾") { CheckOnClick = true };
            itemShield.Click += (s, e) =>
            {
                Dispatcher.Invoke(() => _viewModel.IsShieldEnabled = itemShield.Checked);
            };

            var itemCloseToTray = new Forms.ToolStripMenuItem("点击关闭时最小化到托盘") { CheckOnClick = true };
            itemCloseToTray.Click += (s, e) =>
            {
                Dispatcher.Invoke(() => _viewModel.IsCloseToTrayEnabled = itemCloseToTray.Checked);
            };

            var itemExit = new Forms.ToolStripMenuItem("退出程序");
            itemExit.Click += (s, e) => Dispatcher.Invoke(PerformExit);

            // 每次右键呼出托盘菜单时，自动同步主界面的最新开关状态
            contextMenu.Opening += (s, e) =>
            {
                Dispatcher.Invoke(() =>
                {
                    itemAutostart.Checked = _viewModel.IsAutostartEnabled;
                    itemShield.Checked = _viewModel.IsShieldEnabled;
                    itemCloseToTray.Checked = _viewModel.IsCloseToTrayEnabled;
                });
            };

            contextMenu.Items.Add(itemOpen);
            contextMenu.Items.Add(new Forms.ToolStripSeparator());
            contextMenu.Items.Add(itemAutostart);
            contextMenu.Items.Add(itemShield);
            contextMenu.Items.Add(itemCloseToTray);
            contextMenu.Items.Add(new Forms.ToolStripSeparator());
            contextMenu.Items.Add(itemExit);

            _trayIcon.ContextMenuStrip = contextMenu;

            // 单击或双击托盘图标，均可呼出主界面
            _trayIcon.MouseDoubleClick += (s, e) =>
            {
                if (e.Button == Forms.MouseButtons.Left)
                {
                    Dispatcher.Invoke(ShowWindow);
                }
            };
            _trayIcon.MouseClick += (s, e) =>
            {
                if (e.Button == Forms.MouseButtons.Left)
                {
                    Dispatcher.Invoke(ShowWindow);
                }
            };
        }

        private void ApplyAppTheme(string theme)
        {
            if (theme.Equals("light", StringComparison.OrdinalIgnoreCase))
            {
                ApplicationThemeManager.Apply(ApplicationTheme.Light);
            }
            else
            {
                ApplicationThemeManager.Apply(ApplicationTheme.Dark);
            }
        }

        private void OnToggleThemeClick(object sender, RoutedEventArgs e)
        {
            var currentTheme = ApplicationThemeManager.GetAppTheme();
            var nextTheme = currentTheme == ApplicationTheme.Light ? ApplicationTheme.Dark : ApplicationTheme.Light;
            ApplicationThemeManager.Apply(nextTheme);
        }

        private void OnAddRuleClick(object sender, RoutedEventArgs e)
        {
            OnRequestRuleEdit(null);
        }

        private void OnEditRuleClick(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement fe && fe.Tag is TargetRule rule)
            {
                OnRequestRuleEdit(rule);
            }
        }

        private void OnDeleteRuleClick(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement fe && fe.Tag is TargetRule rule)
            {
                var res = System.Windows.MessageBox.Show(
                    $"确定要移除针对「{rule.Name}」的切换规则吗？",
                    "删除确认",
                    System.Windows.MessageBoxButton.YesNo,
                    MessageBoxImage.Question);

                if (res == System.Windows.MessageBoxResult.Yes)
                {
                    _viewModel.Rules.Remove(rule);
                    _viewModel.SaveCurrentRules();
                }
            }
        }

        private void OnRequestRuleEdit(TargetRule? ruleToEdit)
        {
            var dlg = new RuleEditWindow(ruleToEdit)
            {
                Owner = this
            };

            if (dlg.ShowDialog() == true)
            {
                var result = dlg.ResultRule;
                if (ruleToEdit != null)
                {
                    int idx = _viewModel.Rules.IndexOf(ruleToEdit);
                    if (idx >= 0)
                    {
                        _viewModel.Rules[idx] = result;
                    }
                }
                else
                {
                    _viewModel.Rules.Add(result);
                }
                _viewModel.SaveCurrentRules();
            }
        }

        public void ShowWindow()
        {
            if (WindowState == WindowState.Minimized)
            {
                WindowState = WindowState.Normal;
            }
            Show();
            Activate();

            var helper = new System.Windows.Interop.WindowInteropHelper(this);
            if (helper.Handle != IntPtr.Zero)
            {
                NativeMethods.SetForegroundWindow(helper.Handle);
            }
            Focus();
        }

        public void PerformMinimizeToTray()
        {
            AppLogger.Log("[Window] PerformMinimizeToTray called - hiding main window and showing balloon notification.");
            Hide();
            try
            {
                _trayIcon?.ShowBalloonTip(
                    2000,
                    "赋予自动输入法",
                    "已最小化至系统托盘，后台持续守护中。\r\n单击或双击托盘图标可重新打开主界面。",
                    Forms.ToolTipIcon.Info);
            }
            catch { }
        }

        public void PerformExit()
        {
            AppLogger.Log("[Window] PerformExit called - initiating clean shutdown.");
            _isExplicitExit = true;
            try
            {
                if (_trayIcon != null)
                {
                    _trayIcon.Visible = false;
                    _trayIcon.Dispose();
                    _trayIcon = null;
                }
            }
            catch { }
            try
            {
                _viewModel?.Dispose();
            }
            catch { }
            try
            {
                _singleInstanceService?.Dispose();
            }
            catch { }
            System.Windows.Application.Current.Shutdown();
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            if (_isExplicitExit)
            {
                base.OnClosing(e);
                return;
            }

            AppLogger.Log($"[Window] OnClosing triggered. PromptOnClose={_configService.CurrentConfig.Settings.PromptOnClose}, CloseToTray={_configService.CurrentConfig.Settings.CloseToTray}");

            // 1. 若配置为“关闭时询问”
            if (_configService.CurrentConfig.Settings.PromptOnClose)
            {
                var dlg = new ClosePromptWindow
                {
                    Owner = this
                };

                if (dlg.ShowDialog() == true)
                {
                    AppLogger.Log($"[Window] ClosePromptWindow confirmed: Action={dlg.ChosenAction}, Remember={dlg.RememberChoice}");

                    if (dlg.ChosenAction == CloseAction.MinimizeToTray)
                    {
                        if (dlg.RememberChoice)
                        {
                            _configService.CurrentConfig.Settings.PromptOnClose = false;
                            _configService.CurrentConfig.Settings.CloseToTray = true;
                            _viewModel.IsCloseToTrayEnabled = true;
                            _configService.SaveConfig(_configService.CurrentConfig);
                        }

                        e.Cancel = true;
                        PerformMinimizeToTray();
                        return;
                    }
                    else if (dlg.ChosenAction == CloseAction.ExitApplication)
                    {
                        if (dlg.RememberChoice)
                        {
                            _configService.CurrentConfig.Settings.PromptOnClose = false;
                            _configService.CurrentConfig.Settings.CloseToTray = false;
                            _viewModel.IsCloseToTrayEnabled = false;
                            _configService.SaveConfig(_configService.CurrentConfig);
                        }

                        e.Cancel = true;
                        PerformExit();
                        return;
                    }
                }
                else
                {
                    // 用户取消操作，保持原状
                    AppLogger.Log("[Window] ClosePromptWindow cancelled by user - keeping window open.");
                    e.Cancel = true;
                    return;
                }
            }

            // 2. 若已记住选择，根据 CloseToTray 配置直接执行
            AppLogger.Log($"[Window] Direct closing execution: CloseToTray={_configService.CurrentConfig.Settings.CloseToTray}");
            if (_configService.CurrentConfig.Settings.CloseToTray)
            {
                e.Cancel = true;
                PerformMinimizeToTray();
            }
            else
            {
                e.Cancel = true;
                PerformExit();
            }
        }
    }
}