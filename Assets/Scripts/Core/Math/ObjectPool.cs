using System;
using System.Collections.Generic;

namespace Technomancer.Core
{
    /// <summary>
    /// Allocation-free (after warm-up) pool for simulation objects such as enemies and projectiles.
    /// </summary>
    public sealed class ObjectPool<T> where T : class
    {
        private readonly Stack<T> _free;
        private readonly Func<T> _factory;

        public int CreatedCount { get; private set; }
        public int FreeCount => _free.Count;

        public ObjectPool(Func<T> factory, int prewarm = 0)
        {
            _factory = factory ?? throw new ArgumentNullException(nameof(factory));
            _free = new Stack<T>(Math.Max(16, prewarm));
            for (int i = 0; i < prewarm; i++)
            {
                _free.Push(_factory());
                CreatedCount++;
            }
        }

        public T Get()
        {
            if (_free.Count > 0) return _free.Pop();
            CreatedCount++;
            return _factory();
        }

        public void Release(T item)
        {
            if (item == null) return;
            _free.Push(item);
        }
    }
}
