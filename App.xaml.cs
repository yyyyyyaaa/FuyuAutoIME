using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AutoIME.Fluent.Services;

namespace AutoIME.Fluent
{
    public partial class App : System.Windows.Application
    {
        private SingleInstanceService? _singleInstanceService;
        private MainWindow? _mainWindow;

        private void Log(string msg)
        {
            try
            {
                File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "startup.log"), $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] {msg}\r\n");
            }
            catch { }
        }

        protected override void OnStartup(StartupEventArgs e)
        {
            Log("App OnStartup started");

            AppDomain.CurrentDomain.UnhandledException += (s, args) =>
            {
                Log($"UnhandledException: {args.ExceptionObject}");
            };

            DispatcherUnhandledException += (s, args) =>
            {
                Log($"DispatcherUnhandledException: {args.Exception}");
            };

            _singleInstanceService = new SingleInstanceService();
            bool acquired = _singleInstanceService.CheckOrAcquire();
            Log($"CheckOrAcquire result: {acquired}");

            if (!acquired)
            {
                Log("Another instance is running, shutting down this one");
                Shutdown();
                return;
            }

            base.OnStartup(e);
            Log("base.OnStartup called");
            ShutdownMode = ShutdownMode.OnExplicitShutdown;

            try
            {
                Log("Creating MainWindow...");
                _mainWindow = new MainWindow(_singleInstanceService);
                Log("MainWindow created successfully");

                if (e.Args.Any(a => a.Equals("--snapshot", StringComparison.OrdinalIgnoreCase)))
                {
                    _mainWindow.Show();
                    _mainWindow.UpdateLayout();
                    int width = (int)_mainWindow.ActualWidth;
                    int height = (int)_mainWindow.ActualHeight;
                    if (width <= 0) width = 680;
                    if (height <= 0) height = 820;

                    var rtb = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
                    rtb.Render(_mainWindow);
                    var encoder = new PngBitmapEncoder();
                    encoder.Frames.Add(BitmapFrame.Create(rtb));
                    string snapPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "window_snapshot.png");
                    using (var fs = File.Create(snapPath))
                    {
                        encoder.Save(fs);
                    }
                    Log($"Snapshot saved successfully to {snapPath}");
                    _singleInstanceService.Dispose();
                    Shutdown();
                    return;
                }

                bool startInTray = e.Args.Any(a => 
                    a.Equals("--tray", StringComparison.OrdinalIgnoreCase) ||
                    a.Equals("-minimized", StringComparison.OrdinalIgnoreCase));

                Log($"startInTray: {startInTray}");

                if (!startInTray)
                {
                    Log("Showing MainWindow...");
                    _mainWindow.ShowWindow();
                    Log("ShowWindow called");
                }
            }
            catch (Exception ex)
            {
                Log($"Exception creating/showing MainWindow: {ex}");
            }
        }

        protected override void OnExit(ExitEventArgs e)
        {
            Log($"App OnExit with code {e.ApplicationExitCode}");
            _singleInstanceService?.Dispose();
            base.OnExit(e);
        }
    }
}
