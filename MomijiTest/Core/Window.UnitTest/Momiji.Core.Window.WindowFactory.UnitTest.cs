using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Momiji.Core.Window;
using User32 = Momiji.Interop.User32.NativeMethods;

namespace MomijiTest.Core.Window.UnitTest;

[TestClass]
public partial class WindowFactoryUnitTest
{
    public WindowFactoryUnitTest()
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
            services.AddSingleton<IDispatcherQueue, DispatcherQueue>();
            services.AddSingleton<IWindowMap, WindowMap>();
            services.AddSingleton<IWindowMessageHandler, WindowMessageHandler>();
            services.AddSingleton<IUIThreadActivator, UIThreadActivator>();
            services.AddSingleton<IWindowFunction, WindowFunction>();
            services.AddSingleton<IWindowProcedure, WindowProcedure>();
            services.AddSingleton<IWindowClassManager, WindowClassManager>();
        });

        return builder.Build();
    }

    [TestMethod]
    public async Task TestConstructor()
    {
        using var host = Setup();
        var loggerFactory = host.Services.GetRequiredService<ILoggerFactory>();
        var windowMap = host.Services.GetRequiredService<IWindowMap>();
        var windowFunction = host.Services.GetRequiredService<IWindowFunction>();
        var windowProcedure = host.Services.GetRequiredService<IWindowProcedure>();
        var windowClassManager = host.Services.GetRequiredService<IWindowClassManager>();

        var manager = new WindowFactory(
            loggerFactory,
            windowMap,
            windowFunction,
            windowProcedure,
            windowClassManager
        );

    }

    [TestMethod]
    public async Task TestCreateNativeWindowFail()
    {
        using var host = Setup();
        var loggerFactory = host.Services.GetRequiredService<ILoggerFactory>();
        var windowMap = host.Services.GetRequiredService<IWindowMap>();
        var windowFunction = host.Services.GetRequiredService<IWindowFunction>();
        var windowProcedure = host.Services.GetRequiredService<IWindowProcedure>();
        var windowClassManager = host.Services.GetRequiredService<IWindowClassManager>();

        var manager = new WindowFactory(
            loggerFactory,
            windowMap,
            windowFunction,
            windowProcedure,
            windowClassManager
        );

        var param = new IWindowManager.CreateWindowParameter();

        try
        {
            using var window = await manager.CreateNativeWindowAsync(param);
            Assert.Fail();
        }
        catch (Exception e)
        {
            //OK
        }
    }

    [TestMethod]
    public async Task TestCreateNativeSubclassWindowFail()
    {
        using var host = Setup();
        var loggerFactory = host.Services.GetRequiredService<ILoggerFactory>();
        var windowMap = host.Services.GetRequiredService<IWindowMap>();
        var windowFunction = host.Services.GetRequiredService<IWindowFunction>();
        var windowProcedure = host.Services.GetRequiredService<IWindowProcedure>();
        var windowClassManager = host.Services.GetRequiredService<IWindowClassManager>();

        var manager = new WindowFactory(
            loggerFactory,
            windowMap,
            windowFunction,
            windowProcedure,
            windowClassManager
        );

        var param = User32.HWND.None;
        try
        {
            using var window = manager.CreateNativeSubclassWindow(param);
            Assert.Fail();
        }
        catch (Exception e)
        {
            //OK        
        }
    }

}
