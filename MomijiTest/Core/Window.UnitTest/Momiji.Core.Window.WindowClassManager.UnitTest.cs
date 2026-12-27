using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Momiji.Core.Window;

namespace MomijiTest.Core.Window.UnitTest;

[TestClass]
[OSCondition(OperatingSystems.Windows)]
public partial class WindowClassManagerUnitTest
{
    public WindowClassManagerUnitTest()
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
            services.AddSingleton<IWindowMessageMapper, WindowMessageMapper>();
            services.AddSingleton<IWindowFunction, WindowFunction>();
            services.AddSingleton<IWindowMap, WindowMap>();
            services.AddSingleton<IWindowCallStack, WindowCallStack>();
            services.AddSingleton<IDispatcherQueue, DispatcherQueue>();
            services.AddSingleton<IDispatcherQueueSynchronizationContext, DispatcherQueueSynchronizationContext>();
            services.AddSingleton<IWindowProcedure, WindowProcedure>();
        });

        return builder.Build();
    }

    [TestMethod]
    public async Task TestConstructor()
    {
        using var host = Setup();
        var loggerFactory = host.Services.GetRequiredService<ILoggerFactory>();
        var procedure = host.Services.GetRequiredService<IWindowProcedure>();

        using var manager = new WindowClassManager(
            loggerFactory,
            procedure
        );
    }

    [TestMethod]
    public async Task TestFinalizer()
    {
        {
            using var host = Setup();
            var loggerFactory = host.Services.GetRequiredService<ILoggerFactory>();

            void run()
            {
                var procedure = host.Services.GetRequiredService<IWindowProcedure>();

                var _ = new WindowClassManager(
                    loggerFactory,
                    procedure
                );
            }

            run();
        }

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
    }

    [TestMethod]
    public async Task TestDoubleDestruct()
    {
        using var host = Setup();
        var loggerFactory = host.Services.GetRequiredService<ILoggerFactory>();
        var procedure = host.Services.GetRequiredService<IWindowProcedure>();

        var manager = new WindowClassManager(
            loggerFactory,
            procedure
        );
        manager.Dispose();
        manager.Dispose();
    }

    [TestMethod]
    public async Task TestQueryWindowClass()
    {
        using var host = Setup();
        var loggerFactory = host.Services.GetRequiredService<ILoggerFactory>();
        var procedure = host.Services.GetRequiredService<IWindowProcedure>();

        using var manager = new WindowClassManager(
            loggerFactory,
            procedure
        );

        manager.QueryWindowClass("BUTTON", Momiji.Interop.User32.NativeMethods.WNDCLASSEX.CS.CLASSDC);

        try
        {
            manager.QueryWindowClass("BUTTON?", Momiji.Interop.User32.NativeMethods.WNDCLASSEX.CS.CLASSDC);
            Assert.Fail();
        }
        catch (Exception)
        {
            //OK
        }
    }


}
