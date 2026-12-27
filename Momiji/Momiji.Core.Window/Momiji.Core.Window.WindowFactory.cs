using Microsoft.Extensions.Logging;
using Momiji.Internal.Window;
using User32 = Momiji.Interop.User32.NativeMethods;

namespace Momiji.Core.Window;

internal interface IWindowFactoryInternal
{
    ValueTask<IWindowInternal> CreateNativeWindowAsync(
        IWindowFactory.CreateWindowParameter parameter
    );

    IWindowInternal CreateNativeSubclassWindow(
        User32.HWND childHWnd
    );
}

internal sealed partial class WindowFactoryInternal : IWindowFactoryInternal
{
    private readonly ILoggerFactory _loggerFactory;

    private readonly ILogger<WindowFactoryInternal> _logger;

    private readonly IWindowManager _windowManager;
    private readonly IWindowFunction _windowFunction;
    private readonly IWindowProcedure _windowProcedure;
    private readonly IWindowClassManager _windowClassManager;
    private readonly IWindowMessageHandler _windowMessageHandler;

    public WindowFactoryInternal(
        ILoggerFactory loggerFactory,
        IWindowManager windowManager,
        IWindowFunction windowFunction,
        IWindowProcedure windowProcedure,
        IWindowClassManager windowClassManager,
        IWindowMessageHandler windowMessageHandler
    )
    {
        ArgumentNullException.ThrowIfNull(loggerFactory);
        ArgumentNullException.ThrowIfNull(windowManager);
        ArgumentNullException.ThrowIfNull(windowFunction);
        ArgumentNullException.ThrowIfNull(windowProcedure);
        ArgumentNullException.ThrowIfNull(windowClassManager);
        ArgumentNullException.ThrowIfNull(windowMessageHandler);

        _loggerFactory = loggerFactory;
        _logger = _loggerFactory.CreateLogger<WindowFactoryInternal>();
        _windowManager = windowManager;
        _windowFunction = windowFunction;
        _windowProcedure = windowProcedure;
        _windowClassManager = windowClassManager;
        _windowMessageHandler = windowMessageHandler;
    }

    public async ValueTask<IWindowInternal> CreateNativeWindowAsync(
        IWindowFactory.CreateWindowParameter parameter
    )
    {
        _logger.LogWithLine(LogLevel.Trace, "CreateNativeWindow", Environment.CurrentManagedThreadId);
        var window = new NativeWindow(
            _loggerFactory,
            _windowManager,
            _windowFunction,
            _windowProcedure,
            _windowClassManager,
            _windowMessageHandler
        );

        var parameter_ = new NativeWindow.Parameter()
        {
            parameter = parameter
        };

        try
        {
            return await _windowManager.EnqueueAsync((window) =>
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
            _windowManager,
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
            return window;
        }
        catch (Exception e)
        {
            window.Dispose();
            _logger.LogWithLine(LogLevel.Error, e, "Initialize failed.", Environment.CurrentManagedThreadId);
            throw;
        }
    }

}


internal sealed partial class WindowFactory : IWindowFactory
{
    private readonly IWindowFactoryInternal _windowFactoryInternal;


    public WindowFactory(
        IWindowFactoryInternal windowFactoryInternal
    )
    {
        ArgumentNullException.ThrowIfNull(windowFactoryInternal);

        _windowFactoryInternal = windowFactoryInternal;
    }

    public async ValueTask<IWindow> CreateWindowAsync(
        IWindowFactory.CreateWindowParameter parameter
    )
    {
        return await _windowFactoryInternal.CreateNativeWindowAsync(parameter);
    }

}
