using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Momiji.Core.Buffer;
using Momiji.Core.Window;
using User32 = Momiji.Interop.User32.NativeMethods;

namespace MomijiTest.Core.Window.UnitTest;

[TestClass]
[OSCondition(OperatingSystems.Windows)]
public partial class WindowManagerUnitTest
{
    public WindowManagerUnitTest()
    {
    }

    [TestCleanup]
    public void TestCleanup()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
    }

    private static IHost Setup()
    {
        var builder = Host.CreateDefaultBuilder(default);

        builder.UseContentRoot(AppContext.BaseDirectory);
        builder.UseConsoleLifetime();
        builder.ConfigureServices((hostContext, services) =>
        {
            services.AddSingleton<IUIThreadActivator, UIThreadActivator>();
            services.AddSingleton<IUIThreadShutdownCoodinator, UIThreadShutdownCoodinator>();
            services.AddSingleton<IOnUnhandledExceptionHandler, OnUnhandledExceptionHandler>();
            services.AddSingleton<IDispatcherQueue, DummyDispatcherQueue>();
            services.AddSingleton<IDispatcherQueueSynchronizationContext, DummyDispatcherQueueSynchronizationContext>();
            services.AddSingleton<IWindowProcedure, DummyWindowProcedure>();
            services.AddSingleton<IWindowFunction, DummyWindowFunction>();
            services.AddSingleton<IWindowMessageHandler, WindowMessageHandler>();
            services.AddSingleton<IWindowFactory, WindowFactory>();
            services.AddSingleton<IWindowClass, DummyWindowClass>();
            services.AddSingleton<IWindowClassManager, DummyWindowClassManager>();
            services.AddSingleton<IWindowManager, WindowManager>();
            services.AddSingleton<IWindowFactoryInternal, WindowFactoryInternal>();
            services.AddSingleton<IWindowMap, WindowMap>();
            services.AddSingleton<IWindowMessageMapper, WindowMessageMapper>();
            services.AddSingleton<IWindowCallStack, WindowCallStack>();
            services.AddKeyedTransient<IWindowInternal, NativeWindow>(NativeWindow.Type);

        });

        return builder.Build();
    }

    private partial class DummyDispatcherQueue : IDispatcherQueue
    {
        public WaitHandle WaitHandle => throw new NotImplementedException();

        public int Count => throw new NotImplementedException();

        public void Dispatch(SendOrPostCallback callback, object? param) => throw new NotImplementedException();
        public async ValueTask<TResult> EnqueueAsync<TResult>(Func<TResult> func)
        {
            await Task.Yield();
            return func();
        }
        public void DispatchQueue() => throw new NotImplementedException();
        public void Dispose()
        {
        }

        public void Enqueue(SendOrPostCallback callback, object? param) => throw new NotImplementedException();
        public void Enqueue(Action action) => throw new NotImplementedException();
        public void ResetEvent() => throw new NotImplementedException();
        public bool TryDequeue([MaybeNullWhen(false)] out object item) => throw new NotImplementedException();
        public void Reset() => throw new NotImplementedException();
    }

    private partial class DummyWindowProcedure : IWindowProcedure
    {
        public nint FunctionPointer => throw new NotImplementedException();

        public nint SubFunctionPointer => throw new NotImplementedException();
    }

    private partial class DummyWindowFunction : IWindowFunction
    {
        public void PostMessage(User32.HWND hwnd, uint nMsg, nint wParam, nint lParam)
        {
        }
        public nint SendMessage(User32.HWND hwnd, uint nMsg, nint wParam, nint lParam)
        {
            return lParam;
        }
        public User32.HWND CreateWindow(User32.WS_EX dwExStyle, nint lpszClassName, string windowTitle, User32.WS style, int x, int y, int width, int height, User32.HWND hwndParent, nint hMenu, nint hInst)
        {
            return User32.HWND.None;
        }

        public bool MoveWindow(User32.HWND hwnd, int x, int y, int width, int height, bool repaint) => throw new NotImplementedException();
        public bool ShowWindow(User32.HWND hwnd, int cmdShow) => throw new NotImplementedException();
        public bool SetWindowStyle(User32.HWND hwnd, int style) => throw new NotImplementedException();
        public (nint, Win32Exception) SetWindowLong(User32.HWND hwnd, int nIndex, nint dwNewLong) => throw new NotImplementedException();
        public void Setup() => throw new NotImplementedException();
        public uint MsgWaitForMultipleObjectsEx(uint handleCount, PinnedBuffer<nint[]> waitHandlesPin) => throw new NotImplementedException();
        User32.HWND IWindowFunction.DestroyWindow(User32.HWND hwnd) => throw new NotImplementedException();
        bool IWindowFunction.IsCurrentThreadWindow(User32.HWND hwnd) => throw new NotImplementedException();
        void IWindowFunction.DefWindowProc(User32.HWND hwnd, IWindowFactory.IMessage message) => throw new NotImplementedException();
        void IWindowFunction.TranslateMessage(ref User32.MSG msg) => throw new NotImplementedException();
        void IWindowFunction.DispatchMessage(ref User32.MSG msg) => throw new NotImplementedException();
        bool IWindowFunction.ReplyMessage(nint lResult) => throw new NotImplementedException();
    }

    private partial class DummyWindowClass : IWindowClass
    {
        public nint ClassName => nint.Zero;

        public nint HInstance => nint.Zero;

        public void CallOriginalWindowProc(User32.HWND hwnd, IWindowFactory.IMessage message) => throw new NotImplementedException();
        public void Dispose() => throw new NotImplementedException();
        public void Initialize(User32.WNDCLASSEX.CS classStyle, string className) => throw new NotImplementedException();
    }

    private partial class DummyWindowClassManager : IWindowClassManager
    {
        public void Dispose()
        {
        }
        public IWindowClass QueryWindowClass(string className, User32.WNDCLASSEX.CS classStyle) => new DummyWindowClass();
    }



    private partial class DummyDispatcherQueueSynchronizationContext : IDispatcherQueueSynchronizationContext
    {
        public SynchronizationContext SynchronizationContext => throw new NotImplementedException();
    }


    [TestMethod]
    public void TestConstruct()
    {
        using var host = Setup();
        var windowManager = host.Services.GetRequiredService<IWindowManager>();

    }

    [TestMethod]
    public async Task TestCreateWindow()
    {
        using var host = Setup();
        var loggerFactory = host.Services.GetRequiredService<ILoggerFactory>();
        var logger = loggerFactory.CreateLogger<WindowManagerUnitTest>();
        var windowFactory = host.Services.GetRequiredService<IWindowFactory>();
        var shutdown = host.Services.GetRequiredService<IUIThreadShutdownCoodinator>();

        var window = await windowFactory.CreateWindowAsync(new() { 
            onMessage = (sender, message) => {
                if (message.Msg == 0)
                {
                    if (message.WParam == 1)
                    {
                        message.Result = message.LParam;
                        message.Handled = true;
                    }
                
                }
            }
        });

        {
            var result = window.SendMessage(0, 1, 2);
            Assert.AreEqual(2, result);
        }

        //メッセージポンプが無いので動作しない
        window.PostMessage(0, 0, 0);

        //全部クローズ
        shutdown.GracefulShutdown();

        //個別のcloseは失敗するが許している
        window.Close();
    }



}
