// 
// Copyright SmartFormat Project maintainers and contributors.
// Licensed under the MIT license.

using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using SmartFormat.Core.Settings;

namespace SmartFormat.Pooling.ObjectPools;

/// <summary>
/// Generic, thread-safe object pool implementation.
/// </summary>
/// <typeparam name="T"><see langword="type"/> of the object pool elements.</typeparam>
internal class ObjectPoolConcurrent<T> : ObjectPool<T> where T : class
{
    private readonly ConcurrentStack<T> _stack;
    // Lock-free fast path for the most recently returned element, avoids the stack and its node allocation for the common case
    private T? _lastReturned;
    private int _countStack;
    private int _countAll;

    ///<inheritdoc/>
    public ObjectPoolConcurrent(PoolPolicy<T> poolPolicy) : base(poolPolicy)
    {
        _stack = new ConcurrentStack<T>();
    }

    ///<inheritdoc/>
    public override bool IsThreadSafeMode => true;

    ///<inheritdoc/>
    public override int CountAll => Volatile.Read(ref _countAll);

    ///<inheritdoc/>
    public override IReadOnlyList<T> PoolItems
    {
        get
        {
            var items = _stack.ToList();
            if (Volatile.Read(ref _lastReturned) is { } last) items.Add(last);
            return items.AsReadOnly();
        }
    }

    ///<inheritdoc/>
    public override int CountInactive
        => Volatile.Read(ref _countStack) + (Volatile.Read(ref _lastReturned) is null ? 0 : 1);

    ///<inheritdoc/>
    public override T Get()
    {
        // Always just create a new instance, if pooling is disabled
        if (!PoolSettings.IsPoolingEnabled) return PoolPolicy.FunctionOnCreate();

        var element = Interlocked.Exchange(ref _lastReturned, null) ?? PopFromStack();
        if (element is null)
        {
            element = PoolPolicy.FunctionOnCreate();
            Interlocked.Increment(ref _countAll);
            return element;
        }

        PoolPolicy.ActionOnGet?.Invoke(element);
        return element;
    }

    ///<inheritdoc/>
    public override void Return(T element)
    {
        // Never put an instance to the stack, if pooling is disabled
        if (!PoolSettings.IsPoolingEnabled) return;
            
        // This is a safe, but expensive check
        if (PoolSettings.CheckReturnedObjectsExistInPool && ContainsInPool(element))
            throw new PoolingException(
                $"Trying to return an object of type '{element.GetType()}', that has already been returned to the pool.", GetType());

        PoolPolicy.ActionOnReturn?.Invoke(element);

        // Fast path: store in the free slot without a lock
        if (Interlocked.CompareExchange(ref _lastReturned, element, null) is null) return;

        // Overflow goes to the stack; the count is a soft limit, as it was before
        if (Volatile.Read(ref _countStack) + 1 < PoolPolicy.MaximumPoolSize)
        {
            Interlocked.Increment(ref _countStack);
            _stack.Push(element);
        }
        else
            PoolPolicy.ActionOnDestroy?.Invoke(element);
    }

    ///<inheritdoc/>
    public override void Clear()
    {
        var items = _stack.ToList();
        if (Interlocked.Exchange(ref _lastReturned, null) is { } last) items.Add(last);
        _stack.Clear();
        Interlocked.Exchange(ref _countStack, 0);
        Interlocked.Exchange(ref _countAll, 0);

        if (PoolPolicy.ActionOnDestroy != null)
            foreach (var item in items)
                PoolPolicy.ActionOnDestroy(item);
    }

    private T? PopFromStack()
    {
        if (!_stack.TryPop(out var element)) return null;
        Interlocked.Decrement(ref _countStack);
        return element;
    }

    private bool ContainsInPool(T element)
    {
        if (ReferenceEquals(Volatile.Read(ref _lastReturned), element)) return true;
        return _stack.Contains(element);
    }
}
