using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using Momiji.Internal.Window;
using User32 = Momiji.Interop.User32.NativeMethods;

namespace Momiji.Core.Window;

internal interface IWindowCallStack
{
    TResult InvokeWithContext<TResult>(Func<IWindowInternal, TResult> func, IWindowInternal window);

    bool TryGetWindow(User32.HWND hwnd, [MaybeNullWhen(false)] out IWindowInternal window);
}

internal sealed partial class WindowCallStack : IWindowCallStack
{
    private readonly ILogger<WindowCallStack> _logger;
    private readonly ConcurrentStack<IWindowInternal> _windowStack = [];
    
    public WindowCallStack(
        ILogger<WindowCallStack> logger
    )
    {
        ArgumentNullException.ThrowIfNull(logger);

        _logger = logger;
    }

    internal readonly ref struct SwitchThreadDpiAwarenessContextPerMonitorAwareV2RAII
    {
        private readonly ILogger _logger;
        private readonly IWindowInternal _window;

        private readonly User32.DPI_AWARENESS_CONTEXT _oldContext;

        public SwitchThreadDpiAwarenessContextPerMonitorAwareV2RAII(
            IWindowInternal window,
            ILogger logger
        )
        {
            _window = window;
            _logger = logger;

            _oldContext = User32.SetThreadDpiAwarenessContext(User32.DPI_AWARENESS_CONTEXT.PER_MONITOR_AWARE_V2);

            var errorCode = Marshal.GetLastPInvokeError();
            if (_logger.IsEnabled(LogLevel.Trace))
            {
                _logger.LogWithHWndAndError(LogLevel.Trace, $"ON SetThreadDpiAwarenessContext [{_oldContext:X} -> PER_MONITOR_AWARE_V2]", _window.HWND, errorCode, Environment.CurrentManagedThreadId);
            }
        }

        public void Dispose()
        {
            if (_oldContext.Handle != 0)
            {
                var oldContext = User32.SetThreadDpiAwarenessContext(_oldContext);

                var errorCode = Marshal.GetLastPInvokeError();
                if (_logger.IsEnabled(LogLevel.Trace))
                {
                    _logger.LogWithHWndAndError(LogLevel.Trace, $"OFF SetThreadDpiAwarenessContext [{oldContext} -> {_oldContext}]", _window.HWND, errorCode, Environment.CurrentManagedThreadId);
                }
            }
        }
    }

    public TResult InvokeWithContext<TResult>(Func<IWindowInternal, TResult> func, IWindowInternal window)
    {
        //TODO スレッドセーフになっているか要確認(再入しても問題ないなら気にしない)
        //TODO 何かのコンテキストに移す
        if (_logger.IsEnabled(LogLevel.Trace))
        {
            _logger.LogWithLine(LogLevel.Trace, $"Push [handle:{window.Handle:X}] [stack:{_windowStack.Count}] [{SynchronizationContext.Current}]", Environment.CurrentManagedThreadId);
        }
        _windowStack.Push(window);

        try
        {
            //TODO CreateWindowだけ囲えば良さそうだが、一旦全部囲ってしまう
            using var switchContext = new SwitchThreadDpiAwarenessContextPerMonitorAwareV2RAII(window, _logger);

            _logger.LogWithLine(LogLevel.Trace, "Invoke start", Environment.CurrentManagedThreadId);
            var result = func(window);
            _logger.LogWithLine(LogLevel.Trace, "Invoke end", Environment.CurrentManagedThreadId);
            return result;
        }
        finally
        {
            if (!_windowStack.TryPop(out var window_))
            {
                Debug.Fail("pop failed.");
            }
            if (_logger.IsEnabled(LogLevel.Trace))
            {
                _logger.LogWithLine(LogLevel.Trace, $"Pop [handle:{window.Handle:X}] [stack:{_windowStack.Count}] [{SynchronizationContext.Current}]", Environment.CurrentManagedThreadId);
            }
            Debug.Assert(window_ == window);
        }
    }

    [Conditional("DEBUG")]
    private void PrintWindowStack()
    {
        _logger.LogWithLine(LogLevel.Trace, "================================= PrintWindowStack start", Environment.CurrentManagedThreadId);
        if (_windowStack.IsEmpty)
        {
            _logger.LogWithLine(LogLevel.Trace, "EMPTY", Environment.CurrentManagedThreadId);
        }
        else
        {
            if (_logger.IsEnabled(LogLevel.Trace))
            {
                _logger.LogWithLine(LogLevel.Trace, $"window stack {string.Join("<-", _windowStack.Select((window, idx) => $"[hash:{window.GetHashCode():X}][window:{window}]"))}", Environment.CurrentManagedThreadId);
            }
        }
        _logger.LogWithLine(LogLevel.Trace, "================================= PrintWindowStack end", Environment.CurrentManagedThreadId);
    }

    public bool TryGetWindow(User32.HWND hwnd, [MaybeNullWhen(false)] out IWindowInternal window)
    {
        PrintWindowStack();

        if (_windowStack.TryPeek(out window))
        {
            if (window.HWND.Handle == hwnd.Handle)
            {
                if (_logger.IsEnabled(LogLevel.Trace))
                {
                    _logger.LogWithHWnd(LogLevel.Trace, $"in window stack [hash:{window.GetHashCode():X}][{window}]", hwnd, Environment.CurrentManagedThreadId);
                }
                return true;
            }

            if (window.HWND.Handle == User32.HWND.None.Handle)
            {
                if (_logger.IsEnabled(LogLevel.Trace))
                {
                    _logger.LogWithHWnd(LogLevel.Trace, $"in window stack (until create process) [hash:{window.GetHashCode():X}][{window}]", hwnd, Environment.CurrentManagedThreadId);
                }
                //最速でHWNDを受け取る
                window.HWND = hwnd;
                return true;
            }

            if (_logger.IsEnabled(LogLevel.Trace))
            {
                _logger.LogWithHWnd(LogLevel.Trace, $"in window stack, but other window [hash:{window.GetHashCode():X}][{window}]", hwnd, Environment.CurrentManagedThreadId);
            }
            return false;
        }
        else
        {
            _logger.LogWithHWnd(LogLevel.Trace, "stack is empty", hwnd, Environment.CurrentManagedThreadId);
            return false;
        }
    }
}
