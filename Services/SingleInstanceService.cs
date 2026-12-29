using System;
using System.Threading;

namespace AutoIME.Fluent.Services
{
    public class SingleInstanceService : IDisposable
    {
        private const string MutexName = "Fuyu_AutoIME_Fluent_Mutex_v4";
        private const string EventName = "Fuyu_AutoIME_Fluent_ShowEvent_v4";

        private Mutex? _mutex;
        private EventWaitHandle? _showEvent;
        private Thread? _waitThread;
        private bool _isRunning = false;

        public event Action? WakeupRequested;

        public bool CheckOrAcquire()
        {
            try
            {
                _mutex = new Mutex(true, MutexName, out bool createdNew);
                if (!createdNew)
                {
                    // 已有实例在运行：尝试发送唤醒事件让已有实例前台显示
                    try
                    {
                        using var ev = EventWaitHandle.OpenExisting(EventName);
                        ev.Set();
                    }
                    catch
                    {
                        // 忽略唤醒事件未找到异常
                    }
                    return false;
                }

                // 第一个实例：创建唤醒事件，并启动监听线程
                _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, EventName);
                _isRunning = true;

                _waitThread = new Thread(ListenForWakeup)
                {
                    IsBackground = true,
                    Name = "AutoIME_WakeupListener"
                };
                _waitThread.Start();

                return true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[SingleInstanceService] CheckOrAcquire Exception: {ex.Message}");
                // 异常保护：允许正常启动
                return true;
            }
        }

        private void ListenForWakeup()
        {
            while (_isRunning && _showEvent != null)
            {
                try
                {
                    if (_showEvent.WaitOne(1000))
                    {
                        WakeupRequested?.Invoke();
                    }
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch (AbandonedMutexException)
                {
                    break;
                }
                catch
                {
                    // 保护线程不崩溃
                }
            }
        }

        public void Dispose()
        {
            _isRunning = false;
            try
            {
                _showEvent?.Dispose();
                _showEvent = null;
            }
            catch { }

            try
            {
                if (_mutex != null)
                {
                    _mutex.ReleaseMutex();
                    _mutex.Dispose();
                    _mutex = null;
                }
            }
            catch { }
        }
    }
}
