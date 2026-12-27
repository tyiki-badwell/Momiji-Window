using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Momiji.Core.Window;
using User32 = Momiji.Interop.User32.NativeMethods;

namespace MomijiTest.Core.Window.UnitTest;

[TestClass]
[OSCondition(OperatingSystems.Windows)]
public partial class WindowDispatcherUnitTest
{
    public WindowDispatcherUnitTest()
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
            services.AddSingleton<IWindowFunction, WindowFunction>();
            services.AddSingleton<IWindowManager, WindowManager>();
            services.AddSingleton<IWindowProcedure, WindowProcedure>();
            services.AddSingleton<IWindowClassManager, WindowClassManager>();
            services.AddSingleton<IWindowMap, WindowMap>();
            services.AddSingleton<IWindowCallStack, WindowCallStack>();
            services.AddSingleton<IWindowMessageHandler, WindowMessageHandler>();
            services.AddSingleton<IWindowMessageMapper, WindowMessageMapper>();
            services.AddSingleton<IWindowFactoryInternal, WindowFactoryInternal>();
            services.AddSingleton<IUIThreadActivator, UIThreadActivator>();
            services.AddSingleton<IOnUnhandledExceptionHandler, OnUnhandledExceptionHandler>();
            services.AddSingleton<IDispatcherQueue, DispatcherQueue>();
            services.AddSingleton<IDispatcherQueueSynchronizationContext, DispatcherQueueSynchronizationContext>();
        });

        return builder.Build();
    }

    [TestMethod]
    public async Task TestConstructor()
    {
        using var host = Setup();
        var logger = host.Services.GetRequiredService<ILogger<WindowDispatcher>>();
        var windowFunction = host.Services.GetRequiredService<IWindowFunction>();
        var windowMap = host.Services.GetRequiredService<IWindowMap>();
        var messageMapper = host.Services.GetRequiredService<IWindowMessageMapper>();
        var handler = host.Services.GetRequiredService<IWindowMessageHandler>();
        var factory = host.Services.GetRequiredService<IWindowFactoryInternal>();
        var uiThreadActivator = host.Services.GetRequiredService<IUIThreadActivator>();

        var dispatcher = new WindowDispatcher(
            logger,
            windowFunction,
            windowMap,
            messageMapper,
            handler,
            factory,
            uiThreadActivator
        );
    }

    [TestMethod]
    public async Task TestDispatchMessage()
    {
        using var host = Setup();
        var loggerFactory = host.Services.GetRequiredService<ILoggerFactory>();
        var windowFunction = host.Services.GetRequiredService<IWindowFunction>();
        var windowMap = host.Services.GetRequiredService<IWindowMap>();
        var messageMapper = host.Services.GetRequiredService<IWindowMessageMapper>();
        var handler = host.Services.GetRequiredService<IWindowMessageHandler>();
        var factory = host.Services.GetRequiredService<IWindowFactoryInternal>();
        var uiThreadActivator = host.Services.GetRequiredService<IUIThreadActivator>();

        var active = uiThreadActivator.Activate();

        var dispatcher = new WindowDispatcher(
            loggerFactory.CreateLogger<WindowDispatcher>(),
            windowFunction,
            windowMap,
            messageMapper,
            handler,
            factory,
            uiThreadActivator
        );

        windowFunction.PostMessage(User32.HWND.None, 0, 0, 0);
        windowFunction.PostMessage(User32.HWND.BROADCAST, 0, 0, 0);

        dispatcher.DispatchMessage();
    }


}
