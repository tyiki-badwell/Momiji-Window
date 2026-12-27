using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Momiji.Internal.Window;

namespace Momiji.Core.Window;

internal interface IWindowManager
{
    ValueTask<TResult> EnqueueAsync<TResult>(Func<IWindowInternal, TResult> item, IWindowInternal window);
    int GenerateChildId(IWindowInternal window);
    nuint GenerateSubclassId();
}

internal sealed partial class WindowManager : IWindowManager
{
    private readonly ILogger<WindowManager> _logger;
    private readonly IDispatcherQueue _dispatcherQueue;
    private readonly IWindowCallStack _windowCallStack;
    private readonly ConcurrentDictionary<int, WeakReference<IWindowInternal>> _childIdMap = [];
    private int childId;
    private uint subclassId;

    public WindowManager(
        ILogger<WindowManager> logger,
        IDispatcherQueue dispatcherQueue,
        IWindowCallStack windowCallStack
    )
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(dispatcherQueue);
        ArgumentNullException.ThrowIfNull(windowCallStack);

        _logger = logger;

        _dispatcherQueue = dispatcherQueue;
        _windowCallStack = windowCallStack;
    }

    public async ValueTask<TResult> EnqueueAsync<TResult>(Func<IWindowInternal, TResult> item, IWindowInternal window)
    {
        _logger.LogWithLine(LogLevel.Trace, "EnqueueAsync", Environment.CurrentManagedThreadId);

        TResult func()
        {
            return _windowCallStack.InvokeWithContext(item, window);
        }

        return await _dispatcherQueue.EnqueueAsync(func);
    }

    public int GenerateChildId(IWindowInternal window)
    {
        var id = Interlocked.Increment(ref childId);
        _childIdMap.TryAdd(id, new(window));
        return id;
    }

    public nuint GenerateSubclassId()
    {
        var id = Interlocked.Increment(ref subclassId);
        return id;
    }
}

