using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Logging;
using Momiji.Internal.Window;
using User32 = Momiji.Interop.User32.NativeMethods;

namespace Momiji.Core.Window;

internal interface IWindowMap
{
    bool IsEmpty { get; }
    void Add(IWindowInternal window);
    void Remove(IWindowInternal window);
    IReadOnlyCollection<IWindowInternal> GetSnapshot();
    bool TryGetWindow(User32.HWND hwnd, [MaybeNullWhen(false)] out IWindowInternal window);
}

internal sealed partial class WindowMap : IWindowMap, IDisposable
{
    private bool _disposed;

    private readonly ILogger<WindowMap> _logger;

    public bool IsEmpty => _windowMap.IsEmpty;

    private readonly ConcurrentDictionary<User32.HWND, IWindowInternal> _windowMap = [];
    public IReadOnlyCollection<IWindowInternal> GetSnapshot() => _windowMap.Values.ToList().AsReadOnly();

    public WindowMap(
        ILogger<WindowMap> logger
    )
    {
        ArgumentNullException.ThrowIfNull(logger);

        _logger = logger;
    }

    ~WindowMap()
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
            _logger.LogWithLine(LogLevel.Warning, $"window left {_windowMap.Count}", Environment.CurrentManagedThreadId);
            PrintWindowMap();
        }
    }
    [Conditional("DEBUG")]
    private void PrintWindowMap()
    {
        _logger.LogWithLine(LogLevel.Trace, "================================= PrintWindowMap start", Environment.CurrentManagedThreadId);

        if (_windowMap.IsEmpty)
        {
            _logger.LogWithLine(LogLevel.Trace, "EMPTY", Environment.CurrentManagedThreadId);
        }
        else
        {
            foreach (var item in _windowMap)
            {
                if (_logger.IsEnabled(LogLevel.Trace))
                {
                    _logger.LogWithHWnd(LogLevel.Trace, $"window map [window:{item.Value}]", item.Key, Environment.CurrentManagedThreadId);
                }
            }
        }
        _logger.LogWithLine(LogLevel.Trace, "================================= PrintWindowMap end", Environment.CurrentManagedThreadId);
    }

    public void Add(IWindowInternal window)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (_windowMap.TryAdd(window.HWND, window))
        {
            _logger.LogWithHWnd(LogLevel.Information, "add window map", window.HWND, Environment.CurrentManagedThreadId);
        }
        else
        {
            //TODO handleが再利用されている？
            throw new WindowException($"failed add window map hwnd:[{window.HWND}]");
        }
    }

    public void Remove(IWindowInternal window)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (_windowMap.TryRemove(window.HWND, out var window_))
        {
            _logger.LogWithHWnd(LogLevel.Information, "remove window map", window_.HWND, Environment.CurrentManagedThreadId);
            window_.Dispose();
        }
        else
        {
            throw new WindowException($"failed remove window map hwnd:[{window.HWND}]");
        }
    }

    public bool TryGetWindow(User32.HWND hwnd, [MaybeNullWhen(false)] out IWindowInternal window)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        PrintWindowMap();

        if (_windowMap.TryGetValue(hwnd, out window))
        {
            if (_logger.IsEnabled(LogLevel.Trace))
            {
                _logger.LogWithHWnd(LogLevel.Trace, $"in window map [hash:{window.GetHashCode():X}][{window}]", hwnd, Environment.CurrentManagedThreadId);
            }
            return true;
        }
        return false;
    }

}
