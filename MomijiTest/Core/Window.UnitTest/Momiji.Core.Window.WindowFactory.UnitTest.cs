using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Momiji.Core.Window;

namespace MomijiTest.Core.Window.UnitTest;

[TestClass]
[OSCondition(OperatingSystems.Windows)]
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
            services.AddSingleton<IDispatcherQueueSynchronizationContext, DispatcherQueueSynchronizationContext>();
            services.AddSingleton<IWindowManager, WindowManager>();
            services.AddSingleton<IWindowFactoryInternal, WindowFactoryInternal>();
            services.AddSingleton<IWindowCallStack, WindowCallStack>();
            services.AddSingleton<IWindowMessageHandler, WindowMessageHandler>();
            services.AddSingleton<IWindowMessageMapper, WindowMessageMapper>();
            services.AddSingleton<IWindowMap, WindowMap>();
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
        var windowFactoryInternal = host.Services.GetRequiredService<IWindowFactoryInternal>();

        var manager = new WindowFactory(
            windowFactoryInternal
        );

    }

    [TestMethod]
    public async Task TestCreateNativeWindowFail()
    {
        using var host = Setup();
        var windowFactoryInternal = host.Services.GetRequiredService<IWindowFactoryInternal>();

        var manager = new WindowFactory(
            windowFactoryInternal
        );

        var param = new IWindowFactory.CreateWindowParameter();

        try
        {
            using var window = await manager.CreateWindowAsync(param);
            Assert.Fail();
        }
        catch (Exception)
        {
            //OK
        }
    }

}
