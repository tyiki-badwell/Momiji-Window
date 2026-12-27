using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Logging;
using Momiji.Internal.Window;
using User32 = Momiji.Interop.User32.NativeMethods;

namespace Momiji.Core.Window;

internal interface IWindowMessageMapper
{
    internal delegate void HWNDMessageEventHandler(User32.HWND hwnd, IWindowFactory.IMessage message);
    internal delegate void WindowMessageEventHandler(IWindowInternal window, IWindowFactory.IMessage message);
    internal delegate void ThreadMessageEventHandler(IWindowFactory.IMessage message);

    void AddWndProc(int msg, HWNDMessageEventHandler? beforeHandler = default, WindowMessageEventHandler? afterHandler = default, HWNDMessageEventHandler? errorHandler = default);
    void AddThreadMessage(int msg, ThreadMessageEventHandler handler);
    void RemoveWndProc(int msg, HWNDMessageEventHandler? beforeHandler = default, WindowMessageEventHandler? afterHandler = default, HWNDMessageEventHandler? errorHandler = default);
    void RemoveThreadMessage(int msg, ThreadMessageEventHandler handler);

    bool TryGetValue(int msg, [MaybeNullWhen(false)] out Mapper? mapper);

    internal class Mapper
    {
        public event HWNDMessageEventHandler? OnWndProcBefore;
        public event WindowMessageEventHandler? OnWndProcAfter;
        public event HWNDMessageEventHandler? OnWndProcError;
        public event ThreadMessageEventHandler? ThreadMessage;

        public void InvokeWndProcBefore(User32.HWND hwnd, IWindowFactory.IMessage message)
        {
            OnWndProcBefore?.Invoke(hwnd, message);
        }
        public void InvokeWndProcAfter(IWindowInternal window, IWindowFactory.IMessage message)
        {
            OnWndProcAfter?.Invoke(window, message);
        }
        public void InvokeWndProcError(User32.HWND hwnd, IWindowFactory.IMessage message)
        {
            OnWndProcError?.Invoke(hwnd, message);
        }
        public void InvokeThreadMessage(IWindowFactory.IMessage message)
        {
            ThreadMessage?.Invoke(message);
        }
    }

}

internal sealed partial class WindowMessageMapper : IWindowMessageMapper, IDisposable
{
    private bool _disposed;
    private readonly ILogger<WindowMessageMapper> _logger;

    private readonly ConcurrentDictionary<int, IWindowMessageMapper.Mapper> _messageMap = [];


    public WindowMessageMapper(
        ILogger<WindowMessageMapper> logger
    )
    {
        ArgumentNullException.ThrowIfNull(logger);

        _logger = logger;
    }

    ~WindowMessageMapper()
    {
        Dispose(false);
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    private void Dispose(bool disposing)
    {
        if (Interlocked.CompareExchange(ref _disposed, true, false) == true)
        {
            _logger.LogWithLine(LogLevel.Information, "already disposed", Environment.CurrentManagedThreadId);
            return;
        }

        if (disposing)
        {
            _logger.LogWithLine(LogLevel.Information, "disposing", Environment.CurrentManagedThreadId);
        }
    }

    public void AddWndProc(
        int msg, 
        IWindowMessageMapper.HWNDMessageEventHandler? beforeHandler, 
        IWindowMessageMapper.WindowMessageEventHandler? afterHandler, 
        IWindowMessageMapper.HWNDMessageEventHandler? errorHandler
    )
    {
        var mapper = _messageMap.GetOrAdd(msg, _ => new IWindowMessageMapper.Mapper());
        if (beforeHandler != null)
        {
            mapper.OnWndProcBefore += beforeHandler;
        }
        if (afterHandler != null)
        {
            mapper.OnWndProcAfter += afterHandler;
        }
        if (errorHandler != null)
        {
            mapper.OnWndProcError += errorHandler;
        }
    }

    public void AddThreadMessage(int msg, IWindowMessageMapper.ThreadMessageEventHandler handler)
    {
        var mapper = _messageMap.GetOrAdd(msg, _ => new IWindowMessageMapper.Mapper());
        mapper.ThreadMessage += handler;
    }

    public void RemoveWndProc(
        int msg,
        IWindowMessageMapper.HWNDMessageEventHandler? beforeHandler,
        IWindowMessageMapper.WindowMessageEventHandler? afterHandler,
        IWindowMessageMapper.HWNDMessageEventHandler? errorHandler
    )
    {
        if (_messageMap.TryGetValue(msg, out var mapper))
        {
            if (beforeHandler != null)
            {
                mapper.OnWndProcBefore -= beforeHandler;
            }
            if (afterHandler != null)
            {
                mapper.OnWndProcAfter -= afterHandler;
            }
            if (errorHandler != null)
            {
                mapper.OnWndProcError -= errorHandler;
            }
        }
    }

    public void RemoveThreadMessage(int msg, IWindowMessageMapper.ThreadMessageEventHandler handler)
    {
        if (_messageMap.TryGetValue(msg, out var mapper))
        {
            mapper.ThreadMessage -= handler;
        }
    }

    public bool TryGetValue(int msg, [MaybeNullWhen(false)] out IWindowMessageMapper.Mapper? mapper)
    {
        return _messageMap.TryGetValue(msg, out mapper);
    }

}
