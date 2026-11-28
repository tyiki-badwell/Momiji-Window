using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Momiji.Core.Window;
using User32 = Momiji.Interop.User32.NativeMethods;

namespace MomijiTest.Core.Window.UnitTest;

[TestClass]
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
            services.AddSingleton<IUIThreadActivator, UIThreadActivator>();
            services.AddSingleton<IOnUnhandledExceptionHandler, OnUnhandledExceptionHandler>();
            services.AddSingleton<IWindowMessageHandler, WindowMessageHandler>();
            services.AddSingleton<IDispatcherQueue, DispatcherQueue>();
            services.AddSingleton<IDispatcherQueueSynchronizationContext, DispatcherQueueSynchronizationContext>();
        });

        return builder.Build();
    }

    [TestMethod]
    public async Task TestConstructor()
    {
        using var host = Setup();
        var loggerFactory = host.Services.GetRequiredService<ILoggerFactory>();
        var handler = host.Services.GetRequiredService<IWindowMessageHandler>();
        var uiThreadActivator = host.Services.GetRequiredService<IUIThreadActivator>();

        var dispatcher = new WindowDispatcher(
            loggerFactory.CreateLogger<WindowDispatcher>(),
            handler,
            uiThreadActivator
        );
    }

    [TestMethod]
    public async Task TestDispatchMessage()
    {
        using var host = Setup();
        var loggerFactory = host.Services.GetRequiredService<ILoggerFactory>();
        var handler = host.Services.GetRequiredService<IWindowMessageHandler>();
        var uiThreadActivator = host.Services.GetRequiredService<IUIThreadActivator>();
        
        var active = uiThreadActivator.Activate();

        var dispathcer = new WindowDispatcher(
            loggerFactory.CreateLogger<WindowDispatcher>(),
            handler,
            uiThreadActivator
        );

        var windowFunction = new WindowFunction(
            loggerFactory.CreateLogger<WindowFunction>(),
            uiThreadActivator,
            handler
        );

        windowFunction.PostMessage(User32.HWND.None, 0, 0, 0);
        windowFunction.PostMessage(User32.HWND.BROADCAST, 0, 0, 0);

        dispathcer.DispatchMessage();
    }


}
