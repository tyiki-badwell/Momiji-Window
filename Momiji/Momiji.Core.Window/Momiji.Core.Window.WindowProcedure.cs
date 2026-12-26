using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using Momiji.Internal.Window;
using Comctl32 = Momiji.Interop.Comctl32.NativeMethods;
using User32 = Momiji.Interop.User32.NativeMethods;

namespace Momiji.Core.Window;

internal interface IWindowProcedure
{
    nint FunctionPointer { get; }
    nint SubFunctionPointer { get; }
}

internal sealed partial class WindowProcedure : IWindowProcedure
{
    private readonly ILogger<WindowProcedure> _logger;

    private readonly IWindowMessageHandler _windowMessageHandler;

    private readonly User32.WNDPROC _wndProc;
    private readonly nint _functionPointer;
    public nint FunctionPointer => _functionPointer;

    private readonly Comctl32.SUBCLASSPROC _subWndProc;
    private readonly nint _subFunctionPointer;
    public nint SubFunctionPointer => _subFunctionPointer;

    public WindowProcedure(
        ILogger<WindowProcedure> logger,
        IWindowMessageHandler windowMessageHandler
    )
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(windowMessageHandler);

        _logger = logger;
        _windowMessageHandler = windowMessageHandler;

        _wndProc = new(WndProc);
        _functionPointer = Marshal.GetFunctionPointerForDelegate(_wndProc);
        _subWndProc = new(SubWndProc);
        _subFunctionPointer = Marshal.GetFunctionPointerForDelegate(_subWndProc);
    }

    private nint WndProc(
        User32.HWND hwnd, 
        uint msg, 
        nint wParam, 
        nint lParam
    )
    {
        var message = new Message()
        {
            Msg = (int)msg,
            WParam = wParam,
            LParam = lParam
        };
        _logger.LogWithMsg(LogLevel.Trace, "WndProc", hwnd, message, Environment.CurrentManagedThreadId);

        _windowMessageHandler.DoWindowMessage(hwnd, message);

        if (message.Handled)
        {
            return message.Result;
        }
 
        return User32.DefWindowProcW(hwnd, msg, wParam, lParam);
    }

    private nint SubWndProc(
        User32.HWND hwnd,
        uint msg,
        nint wParam,
        nint lParam,
        nuint uIdSubclass,
        nint dwRefData
    )
    {
        var message = new Message()
        {
            Msg = (int)msg,
            WParam = wParam,
            LParam = lParam
        };
        _logger.LogWithMsg(LogLevel.Trace, "SubWndProc", hwnd, message, Environment.CurrentManagedThreadId);

        _windowMessageHandler.DoWindowMessage(hwnd, message);

        return message.Result;
    }
}
