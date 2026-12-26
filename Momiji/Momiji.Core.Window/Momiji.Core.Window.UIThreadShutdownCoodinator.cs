using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Momiji.Internal.Window;

namespace Momiji.Core.Window;

internal interface IUIThreadShutdownCoodinator
{
    public enum ShutdownState
    {
        Running,
        Closing,
        Forcing,
        Complete
    }

    ShutdownState State { get; }

    bool IsComplete { get; }

    void GracefulShutdown();
    void ForceShutdown();

    bool Check(CancellationToken ct);

}

internal sealed partial class UIThreadShutdownCoodinator : IUIThreadShutdownCoodinator
{

    private readonly ILogger<UIThreadShutdownCoodinator> _logger;
    private readonly IUIThreadActivator _uiThreadActivator;
    private readonly IWindowMap _windowMap;

    private IUIThreadShutdownCoodinator.ShutdownState _state = IUIThreadShutdownCoodinator.ShutdownState.Running;

    public IUIThreadShutdownCoodinator.ShutdownState State => _state;

    public bool IsComplete => State == IUIThreadShutdownCoodinator.ShutdownState.Complete;

    private readonly Stopwatch _closeTimeoutCounter = new();

    public UIThreadShutdownCoodinator(
        ILogger<UIThreadShutdownCoodinator> logger,
        IUIThreadActivator uiThreadActivator,
        IWindowMap windowMap
    )
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(uiThreadActivator);
        ArgumentNullException.ThrowIfNull(windowMap);

        _logger = logger;
        _uiThreadActivator = uiThreadActivator;
        _windowMap = windowMap;
    }

    public bool Check(CancellationToken ct)
    {
        if (_state == IUIThreadShutdownCoodinator.ShutdownState.Running)
        {
            if (ct.IsCancellationRequested)
            {
                _logger.LogWithLine(LogLevel.Information, "canceled.", Environment.CurrentManagedThreadId);
                GracefulShutdown();

                _closeTimeoutCounter.Start();
            }
            else
            {
                _logger.LogWithLine(LogLevel.Debug, "running.", Environment.CurrentManagedThreadId);
            }
        }
        else
        {
            if (_windowMap.IsEmpty)
            {
                _logger.LogWithLine(LogLevel.Information, "all closed.", Environment.CurrentManagedThreadId);
                return true;
            }

            var elapsed = _closeTimeoutCounter.Elapsed.TotalSeconds;
            if (_logger.IsEnabled(LogLevel.Information))
            {
                _logger.LogWithLine(LogLevel.Information, $"wait close. elapsed: {elapsed} sec", Environment.CurrentManagedThreadId);
            }

            if (_state == IUIThreadShutdownCoodinator.ShutdownState.Closing)
            {
                if (elapsed > 5)
                {
                    _logger.LogWithLine(LogLevel.Warning, "forceCancel", Environment.CurrentManagedThreadId);
                    ForceShutdown();
                }
            }
        }

        return false;
    }

    public void GracefulShutdown()
    {
        if (Interlocked.CompareExchange(
                ref _state, 
                IUIThreadShutdownCoodinator.ShutdownState.Closing, 
                IUIThreadShutdownCoodinator.ShutdownState.Running
            ) == IUIThreadShutdownCoodinator.ShutdownState.Closing)
        {
            _logger.LogWithLine(LogLevel.Information, "already closing", Environment.CurrentManagedThreadId);
            return;
        }

        foreach (var window in _windowMap.GetSnapshot())
        {
            window.Close();
        }
    }

    public void ForceShutdown()
    {
        //UIスレッドで呼び出す必要アリ
        _uiThreadActivator.ThrowIfCalledFromOtherThread();

        if (Interlocked.CompareExchange(
                ref _state,
                IUIThreadShutdownCoodinator.ShutdownState.Forcing,
                IUIThreadShutdownCoodinator.ShutdownState.Closing
            ) == IUIThreadShutdownCoodinator.ShutdownState.Forcing)
        {
            _logger.LogWithLine(LogLevel.Information, "already forcing", Environment.CurrentManagedThreadId);
            return;
        }

        foreach (var window in _windowMap.GetSnapshot())
        {
            //NOTE UIThreadで実行しないとエラーになる
            window.Dispose();
        }
    }


}
