using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Momiji.Core.Window;
using User32 = Momiji.Interop.User32.NativeMethods;

namespace MomijiTest.Core.Window.UnitTest;

[TestClass]
[OSCondition(OperatingSystems.Windows)]
public partial class WindowProcedureUnitTest
{
    public WindowProcedureUnitTest()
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
            services.AddSingleton<IOnUnhandledExceptionHandler, OnUnhandledExceptionHandler>();
            services.AddSingleton<IWindowMessageHandler, WindowMessageHandler>();
            services.AddSingleton<IWindowMessageMapper, WindowMessageMapper>();
            services.AddSingleton<IWindowFunction, WindowFunction>();
            services.AddSingleton<IWindowCallStack, WindowCallStack>();
            services.AddSingleton<IWindowMap, WindowMap>();
            services.AddSingleton<IDispatcherQueue, DispatcherQueue>();
            services.AddSingleton<IUIThreadActivator, UIThreadActivator>();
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

        var procedure = new WindowProcedure(
            loggerFactory.CreateLogger<WindowProcedure>(),
            handler
        );

        procedure.FunctionPointer.ToString();
        procedure.SubFunctionPointer.ToString();
    }
}
