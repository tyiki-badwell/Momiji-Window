using Microsoft.Extensions.Logging;
using Momiji.Internal.Window;
using User32 = Momiji.Interop.User32.NativeMethods;

namespace Momiji.Core.Window;

internal interface IWindowFactory
{
    ValueTask<IWindowInternal> CreateNativeWindowAsync(
        IWindowManager.CreateWindowParameter parameter
    );

    IWindowInternal CreateNativeSubclassWindow(
        User32.HWND childHWnd
    );
}

internal sealed partial class WindowFactory : IWindowFactory
{
    private readonly ILoggerFactory _loggerFactory;

    private readonly ILogger<WindowFactory> _logger;

    private readonly IWindowMap _windowMap;
    private readonly IWindowFunction _windowFunction;
    private readonly IWindowProcedure _windowProcedure;
    private readonly IWindowClassManager _windowClassManager;

    public WindowFactory(
        ILoggerFactory loggerFactory,
        IWindowMap windowMap,
        IWindowFunction windowFunction,
        IWindowProcedure windowProcedure,
        IWindowClassManager windowClassManager
    )
    {
        ArgumentNullException.ThrowIfNull(loggerFactory);
        ArgumentNullException.ThrowIfNull(windowMap);
        ArgumentNullException.ThrowIfNull(windowFunction);
        ArgumentNullException.ThrowIfNull(windowProcedure);
        ArgumentNullException.ThrowIfNull(windowClassManager);

        _loggerFactory = loggerFactory;
        _logger = _loggerFactory.CreateLogger<WindowFactory>();
        _windowMap = windowMap;
        _windowFunction = windowFunction;
        _windowProcedure = windowProcedure;
        _windowClassManager = windowClassManager;
    }

    public async ValueTask<IWindowInternal> CreateNativeWindowAsync(
        IWindowManager.CreateWindowParameter parameter
    )
    {
        _logger.LogWithLine(LogLevel.Trace, "CreateNativeWindow", Environment.CurrentManagedThreadId);
        var window = new NativeWindow(
            _loggerFactory,
            _windowMap,
            _windowFunction,
            _windowProcedure,
            _windowClassManager
        );
        var parameter_ = new NativeWindow.Parameter()
        {
            parameter = parameter
        };
        try
        {
            return await _windowMap.EnqueueAsync((window) =>
            {
                window.Initialize(parameter_);
                return window;
            }, window);
        }
        catch (Exception e)
        {
            _logger.LogWithLine(LogLevel.Error, e, "Initialize failed.", Environment.CurrentManagedThreadId);
            window.Dispose();
            throw;
        }
    }

    public IWindowInternal CreateNativeSubclassWindow(
        User32.HWND childHWnd
    )
    {
        _logger.LogWithLine(LogLevel.Trace, "CreateNativeSubclassWindow", Environment.CurrentManagedThreadId);
        var window = new SubClassNativeWindow2(
            _loggerFactory,
            _windowMap,
            _windowFunction,
            _windowProcedure
        );

        var parameter_ = new SubClassNativeWindow2.Parameter()
        {
            childHWnd = childHWnd
        };
        try
        {
            window.Initialize(parameter_);
        }
        catch (Exception e)
        {
            window.Dispose();
            _logger.LogWithLine(LogLevel.Error, e, "Initialize failed.", Environment.CurrentManagedThreadId);
            throw;
        }

        _windowMap.Add(window);

        return window;
    }

}
