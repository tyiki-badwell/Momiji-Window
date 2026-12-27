using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.ExceptionServices;
using Microsoft.Extensions.Logging;
using Momiji.Internal.Window;
using User32 = Momiji.Interop.User32.NativeMethods;

namespace Momiji.Core.Window;

internal interface IWindowMessageHandler
{
    void DoWindowMessage(User32.HWND hwnd, IWindowFactory.IMessage message);
    void DoThreadMessage(IWindowFactory.IMessage message);
    void ThrowIfOccurredInWndProc();

}

internal sealed record class Message : IWindowFactory.IMessage
{
    public required int Msg
    {
        get; init;
    }
    public required nint WParam
    {
        get; init;
    }
    public required nint LParam
    {
        get; init;
    }

    private readonly int _ownerThreadId = Environment.CurrentManagedThreadId;

    public int OwnerThreadId => _ownerThreadId;

    private nint _result;

    public nint Result
    {
        get => _result;
        set
        {
            if (OwnerThreadId != Environment.CurrentManagedThreadId)
            {
                throw new InvalidOperationException("called from other thread");
            }

            _result = value;
        }
    }

    public bool Handled
    {
        get; set;
    }
    public override string ToString()
    {
        return $"[Msg:{Msg:X}][WParam:{WParam:X}][LParam:{LParam:X}][OwnerThreadId:{OwnerThreadId:X}][Result:{Result:X}][Handled:{Handled}]";
    }
}

internal sealed partial class WindowMessageHandler : IWindowMessageHandler
{
    private readonly ILogger<WindowMessageHandler> _logger;

    private readonly IWindowFunction _windowFunction;
    private readonly IWindowMessageMapper _windowMessageMapper;
    private readonly IDispatcherQueueSynchronizationContext _dispatcherQueueSynchronizationContext;
    private readonly IWindowMap _windowMap;
    private readonly IWindowCallStack _windowCallStack;
    private readonly ConcurrentStack<Exception> _wndProcExceptionStack = [];

    public WindowMessageHandler(
        ILogger<WindowMessageHandler> logger,
        IWindowFunction windowFunction,
        IWindowMessageMapper windowMessageMapper,
        IDispatcherQueueSynchronizationContext dispatcherQueueSynchronizationContext,
        IWindowMap windowMap,
        IWindowCallStack windowCallStack
    )
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(windowFunction);
        ArgumentNullException.ThrowIfNull(windowMessageMapper);
        ArgumentNullException.ThrowIfNull(dispatcherQueueSynchronizationContext);
        ArgumentNullException.ThrowIfNull(windowMap);
        ArgumentNullException.ThrowIfNull(windowCallStack);

        _logger = logger;
        _windowFunction = windowFunction;
        _windowMessageMapper = windowMessageMapper;
        _dispatcherQueueSynchronizationContext = dispatcherQueueSynchronizationContext;
        _windowMap = windowMap;
        _windowCallStack = windowCallStack;
    }

    public void DoWindowMessage(User32.HWND hwnd, IWindowFactory.IMessage message)
    {
        try
        {
            _logger.LogWithMsg(LogLevel.Trace, "OnWindowMessage", hwnd, message, Environment.CurrentManagedThreadId);

            using var switchContext = new DispatcherQueueSynchronizationContextScope(_dispatcherQueueSynchronizationContext, _logger);

            _windowMessageMapper.TryGetValue(message.Msg, out var mapper);

            try
            {
                WindowDebug.CheckDpiAwarenessContext(_logger, hwnd);

                mapper?.InvokeWndProcBefore(hwnd, message);
                if (message.Handled)
                {
                    return;
                }

                if (TryGetWindow(hwnd, out var window))
                {
                    //ウインドウに流す
                    window.OnMessage(message);

                    mapper?.InvokeWndProcAfter(window, message);
                }
                else
                {
                    _logger.LogWithMsg(LogLevel.Trace, "unkown window handle", hwnd, message, Environment.CurrentManagedThreadId);

                    _windowFunction.DefWindowProc(hwnd, message);
                }
            }
            catch (Exception)
            {
                //msgによってreturnを分ける
                mapper?.InvokeWndProcError(hwnd, message);
                throw;
            }
        }
        catch (Exception e)
        {
            var error = new WndProcException("error occurred in WndProc", hwnd, message.Msg, message.WParam, message.LParam, e);
            _logger.LogWithLine(LogLevel.Trace, error, "error occurred in WndProc", Environment.CurrentManagedThreadId);
            _wndProcExceptionStack.Push(error);
        }
    }

    private bool TryGetWindow(User32.HWND hwnd, [MaybeNullWhen(false)] out IWindowInternal window)
    {
        if (_windowMap.TryGetWindow(hwnd, out window))
        {
            return true;
        }

        return _windowCallStack.TryGetWindow(hwnd, out window);
    }

    public void DoThreadMessage(IWindowFactory.IMessage message)
    {
        _windowMessageMapper.TryGetValue(message.Msg, out var mapper);
        try
        {
            mapper?.InvokeThreadMessage(message);
        }
        catch (Exception e)
        {
            var error = new WndProcException("error occurred at thread message", User32.HWND.None, message.Msg, message.WParam, message.LParam, e);
            _logger.LogWithLine(LogLevel.Trace, error, "error occurred in WndProc", Environment.CurrentManagedThreadId);
            _wndProcExceptionStack.Push(error);
        }
    }

    private sealed class WndProcException(
        string message,
        User32.HWND hwnd,
        int msg,
        nint wParam,
        nint lParam,
        Exception innerException
    ) : Exception(message, innerException)
    {
        public readonly User32.HWND Hwnd = hwnd;
        public readonly int Msg = msg;
        public readonly nint WParam = wParam;
        public readonly nint LParam = lParam;
    }

    public void ThrowIfOccurredInWndProc()
    {
        //TODO 何かのコンテキストに移す
        if (_logger.IsEnabled(LogLevel.Trace))
        {
            _logger.LogWithLine(LogLevel.Trace, $"ThrowIfOccurredInWndProc [count:{_wndProcExceptionStack.Count}]", Environment.CurrentManagedThreadId);
        }

        if (_wndProcExceptionStack.IsEmpty)
        {
            return;
        }

        var exceptions = new Exception[_wndProcExceptionStack.Count];

        _wndProcExceptionStack.TryPopRange(exceptions);

        if (exceptions.Length == 1)
        {
            ExceptionDispatchInfo.Throw(exceptions[0]);
        }
        else if (exceptions.Length > 1)
        {
            throw new AggregateException(exceptions);
        }
    }
}
