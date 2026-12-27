using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using Momiji.Internal.Window;
using User32 = Momiji.Interop.User32.NativeMethods;

namespace Momiji.Core.Window;

internal interface IWindowDispatcher
{
    void DispatchMessage();
}

internal sealed partial class WindowDispatcher : IWindowDispatcher, IDisposable
{
    private bool _disposed;
    private readonly ILogger<WindowDispatcher> _logger;
    private readonly IWindowFunction _windowFunction;
    private readonly IWindowMessageMapper _windowMessageMapper;
    private readonly IWindowMessageHandler _windowMessageHandler;
    private readonly IUIThreadActivator _uiThreadActivator;
    private readonly IWindowMap _windowMap;
    private readonly IWindowFactoryInternal _windowFactoryInternal;

    public WindowDispatcher(
        ILogger<WindowDispatcher> logger,
        IWindowFunction windowFunction,
        IWindowMap windowMap,
        IWindowMessageMapper windowMessageMapper,
        IWindowMessageHandler windowMessageHandler,
        IWindowFactoryInternal windowFactoryInternal,
        IUIThreadActivator uiThreadActivator
    )
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(windowFunction);
        ArgumentNullException.ThrowIfNull(windowMap);
        ArgumentNullException.ThrowIfNull(windowMessageMapper);
        ArgumentNullException.ThrowIfNull(windowMessageHandler);
        ArgumentNullException.ThrowIfNull(windowFactoryInternal);
        ArgumentNullException.ThrowIfNull(uiThreadActivator);

        _logger = logger;
        _windowFunction = windowFunction;
        _windowMap = windowMap;
        _windowMessageMapper = windowMessageMapper;
        _windowMessageHandler = windowMessageHandler;
        _windowFactoryInternal = windowFactoryInternal;
        _uiThreadActivator = uiThreadActivator;

        _windowMessageMapper.AddWndProc(
            0x0081, //WM_NCCREATE
            beforeHandler: OnWM_NCCREATE_Before,
            afterHandler: OnWM_NCCREATE_After,
            errorHandler: OnWM_NCCREATE_Error
        );

        _windowMessageMapper.AddWndProc(
            0x0001, //WM_CREATE
            errorHandler: OnWM_CREATE_Error
        );

        _windowMessageMapper.AddWndProc(
            0x0082, //WM_NCDESTROY
            afterHandler: OnWM_NCDESTROY_After
        );

        _windowMessageMapper.AddWndProc(
            0x0210, //WM_PARENTNOTIFY
            beforeHandler: OnWM_PARENTNOTIFY_Before
        );
    }

    ~WindowDispatcher()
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
            _windowMessageMapper.RemoveWndProc(
                0x0081, //WM_NCCREATE
                beforeHandler: OnWM_NCCREATE_Before,
                afterHandler: OnWM_NCCREATE_After,
                errorHandler: OnWM_NCCREATE_Error
            );

            _windowMessageMapper.RemoveWndProc(
                0x0001, //WM_CREATE
                errorHandler: OnWM_CREATE_Error
            );

            _windowMessageMapper.RemoveWndProc(
                0x0082, //WM_NCDESTROY
                afterHandler: OnWM_NCDESTROY_After
            );

            _windowMessageMapper.RemoveWndProc(
                0x0210, //WM_PARENTNOTIFY
                beforeHandler: OnWM_PARENTNOTIFY_Before
            );
        }
    }

    public void DispatchMessage()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        //UIスレッドで呼び出す必要アリ
        _uiThreadActivator.ThrowIfCalledFromOtherThread();

        var msg = new User32.MSG();

        while (true)
        {
            _logger.LogWithLine(LogLevel.Trace, "PeekMessage", Environment.CurrentManagedThreadId);
            if (!User32.PeekMessageW(
                    ref msg,
                    User32.HWND.None,
                    0,
                    0,
                    0x0001 // PM_REMOVE
            ))
            {
                _logger.LogWithLine(LogLevel.Trace, "PeekMessage NONE", Environment.CurrentManagedThreadId);
                return;
            }
            if (_logger.IsEnabled(LogLevel.Trace))
            {
                _logger.LogWithHWnd(LogLevel.Trace, $"MSG {msg.ToString()}", msg.hwnd, Environment.CurrentManagedThreadId);
            }

            //TODO フックがあればココで流す


            if (msg.hwnd.Handle == User32.HWND.None.Handle)
            {
                //msg.hwnd がnullのとき(= thread宛メッセージ)は、↓以降はバイパスしてthread宛メッセージを処理する
                _logger.LogWithHWnd(LogLevel.Trace, "hwnd is none", msg.hwnd, Environment.CurrentManagedThreadId);

                var message = new Message()
                {
                    Msg = (int)msg.message,
                    WParam = msg.wParam,
                    LParam = msg.lParam
                };

                _windowMessageHandler.DoThreadMessage(message);

                continue;
            }


            //TODO Windowに直接配信するのもアリ？

            _windowFunction.TranslateMessage(ref msg);

            _windowFunction.DispatchMessage(ref msg);
        }
    }

    private void OnWM_NCCREATE_Before(User32.HWND hwnd, IWindowFactory.IMessage message)
    {
        //TODO トップレベルウインドウだったときのみ呼び出す
        if (!User32.EnableNonClientDpiScaling(hwnd))
        {
            var error = new Win32Exception();
            _logger.LogWithHWndAndError(LogLevel.Error, "EnableNonClientDpiScaling failed", hwnd, error.ToString(), Environment.CurrentManagedThreadId);
        }
    }

    private void OnWM_CREATE_Error(User32.HWND hwnd, IWindowFactory.IMessage message)
    {
        _logger.LogWithHWnd(LogLevel.Error, "WM_CREATE error", hwnd, Environment.CurrentManagedThreadId);
        message.Result = -1;
        message.Handled = true;
    }

    private void OnWM_NCCREATE_Error(User32.HWND hwnd, IWindowFactory.IMessage message)
    {
        _logger.LogWithHWnd(LogLevel.Error, "WM_NCCREATE error", hwnd, Environment.CurrentManagedThreadId);
        message.Result = -1;
        message.Handled = true;
    }

    /*
    private void OnWM_COMMAND(User32.HWND hwnd, nint wParam, nint lParam)
    {
        //WParam 上位ワード　0：メニュー／1：アクセラレータ／その他：ボタン識別子　下位ワード　識別子
        //LParam ウインドウハンドル
        var wParamHi = (wParam & 0xFFFF0000) >> 16;
        var childId = (int)(wParam & 0xFFFF);
        var childHWnd = (User32.HWND)lParam;
        _logger.LogWithHWnd(LogLevel.Trace, $"WM_COMMAND [wParamHi:{wParamHi:X}][childId:{childId}] [childHWnd:{childHWnd}]", hwnd, Environment.CurrentManagedThreadId);

        if (_childIdMap.TryGetValue(childId, out var window))
        {
            //管理下にあるコントロール

            if (_windowMap.TryGetValue(childHWnd, out var window2))
            {
                //既に管理対象のwindowだった
                _logger.LogWithHWnd(LogLevel.Trace, $"is managed window childHWnd:[{childHWnd}][{window2.Handle:X}]", hwnd, Environment.CurrentManagedThreadId);
            }
            else
            {
                //TODO windowに、HWNDのアサインとWndProcの差し替えを設ける

                //最速でHWNDを受け取る
                window._hWindow = childHWnd;
                if (_windowMap.TryAdd(childHWnd, window))
                {
                    _logger.LogWithHWnd(LogLevel.Information, "add window map", childHWnd, Environment.CurrentManagedThreadId);
                }
                else
                {
                    throw new WindowException($"failed add window map hwnd:[{childHWnd}]");
                }

                BindWndProc(hwnd, childHWnd);
            }
        }

    }
    */

    private void OnWM_PARENTNOTIFY_Before(User32.HWND hwnd, IWindowFactory.IMessage message)
    {
        //WParam 子のウインドウメッセージ
        //LParam 下位ワード　X座標／上位ワード　Y座標

        var msg = message.WParam & 0xFFFF;
        var childId = (message.WParam & 0xFFFF0000) >> 16;
        if (_logger.IsEnabled(LogLevel.Trace))
        {
            _logger.LogWithHWnd(LogLevel.Trace, $"WM_PARENTNOTIFY [msg:{msg:X}][childId:{childId}] {message.WParam:X}", hwnd, Environment.CurrentManagedThreadId);
        }

        switch (msg)
        {
            case 0x0001: //WM_CREATE
                {
                    if (_logger.IsEnabled(LogLevel.Trace))
                    {
                        _logger.LogWithHWnd(LogLevel.Trace, $"WM_PARENTNOTIFY WM_CREATE {message.WParam:X}", hwnd, Environment.CurrentManagedThreadId);
                    }
                    var childHWnd = (User32.HWND)message.LParam;

                    if (_windowMap.TryGetWindow(childHWnd, out var childWindow))
                    {
                        //既に管理対象のwindowだった
                        if (_logger.IsEnabled(LogLevel.Trace))
                        {
                            _logger.LogWithHWnd(LogLevel.Trace, $"is managed window childHWnd:[{childHWnd}][{childWindow.Handle:X}]", hwnd, Environment.CurrentManagedThreadId);
                        }
                    }
                    else
                    {
                        var window = _windowFactoryInternal.CreateNativeSubclassWindow(childHWnd);
                        _windowMap.Add(window);
                    }

                    break;
                }
            case 0x0002: //WM_DESTROY
                {
                    if (_logger.IsEnabled(LogLevel.Trace))
                    {
                        _logger.LogWithHWnd(LogLevel.Trace, $"WM_PARENTNOTIFY WM_DESTROY {message.WParam:X}", hwnd, Environment.CurrentManagedThreadId);
                    }
                    var childHWnd = (User32.HWND)message.LParam;

                    if (_windowMap.TryGetWindow(childHWnd, out var childWindow))
                    {
                        //既に管理対象のwindowだった
                        if (_logger.IsEnabled(LogLevel.Trace))
                        {
                            _logger.LogWithHWnd(LogLevel.Trace, $"is managed window childHWnd:[{childHWnd}][{childWindow.Handle:X}]", hwnd, Environment.CurrentManagedThreadId);
                        }

                        _windowMap.Remove(childWindow);
                    }
                    else
                    {
                        //UnbindWndProc(hwnd, childHWnd);
                    }
                    break;
                }
        }
    }


    private void OnWM_NCCREATE_After(IWindowInternal window, IWindowFactory.IMessage message)
    {
        _logger.LogWithHWnd(LogLevel.Trace, "WM_NCCREATE After", window.HWND, Environment.CurrentManagedThreadId);
        //作成に成功してからWindowMapに入れる
        _windowMap.Add(window);
    }

    private void OnWM_NCDESTROY_After(IWindowInternal window, IWindowFactory.IMessage message)
    {
        _logger.LogWithHWnd(LogLevel.Trace, "WM_NCDESTROY After", window.HWND, Environment.CurrentManagedThreadId);
        //destory済としてマーク
        //TODO 他の表現にする
        //window.HWND = User32.HWND.None;
        _windowMap.Remove(window);
    }
}
