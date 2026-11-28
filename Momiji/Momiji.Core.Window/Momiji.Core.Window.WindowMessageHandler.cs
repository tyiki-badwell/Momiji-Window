using System.Runtime.ExceptionServices;
using Microsoft.Extensions.Logging;
using Momiji.Internal.Window;
using User32 = Momiji.Interop.User32.NativeMethods;

namespace Momiji.Core.Window;

internal interface IWindowMessageHandler
{

    internal delegate void WindowMessageEventHandler(User32.HWND hwnd, IWindowManager.IMessage message);
    event WindowMessageEventHandler? OnWindowMessage;
    internal delegate void OnThreadMessageEventHandler(IWindowManager.IMessage message);
    event OnThreadMessageEventHandler? OnThreadMessage;

    void DoWindowMessage(User32.HWND hwnd, IWindowManager.IMessage message);
    void DoThreadMessage(IWindowManager.IMessage message);
    void ThrowIfOccurredInWndProc();

}

internal sealed record class Message : IWindowManager.IMessage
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

    public event IWindowMessageHandler.WindowMessageEventHandler? OnWindowMessage;
    public event IWindowMessageHandler.OnThreadMessageEventHandler? OnThreadMessage;
    private readonly Stack<Exception> _wndProcExceptionStack = [];

    public WindowMessageHandler(
        ILogger<WindowMessageHandler> logger
    )
    {
        ArgumentNullException.ThrowIfNull(logger);

        _logger = logger;
    }

    public void DoWindowMessage(User32.HWND hwnd, IWindowManager.IMessage message)
    {
        try
        {
            OnWindowMessage?.Invoke(hwnd, message);
        }
        catch (Exception e)
        {
            var error = new WndProcException("error occurred in WndProc", hwnd, message.Msg, message.WParam, message.LParam, e);
            _logger.LogWithLine(LogLevel.Trace, error, "error occurred in WndProc", Environment.CurrentManagedThreadId);
            _wndProcExceptionStack.Push(error);
        }
    }
    public void DoThreadMessage(IWindowManager.IMessage message)
    {
        try
        {
            OnThreadMessage?.Invoke(message);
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
        lock (_wndProcExceptionStack)
        {
            if (_wndProcExceptionStack.Count == 1)
            {
                ExceptionDispatchInfo.Throw(_wndProcExceptionStack.Pop());
            }
            else if (_wndProcExceptionStack.Count > 1)
            {
                var aggregateException = new AggregateException(_wndProcExceptionStack);
                _wndProcExceptionStack.Clear();
                throw aggregateException;
            }
        }
    }
}
