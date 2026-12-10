using System;
using UnityEngine;

namespace FarmBeware.Core.Runtime
{
    /// <summary>
    /// Zero-GC lazy service cache wrapper around ServiceLocator.TryGet&lt;T&gt;.
    /// Automatically invalidates destroyed UnityEngine.Object references cleanly without UNT0007/UNT0008.
    /// Do not mark CachedServiceRef&lt;T&gt; fields readonly so cached instances persist across calls.
    /// </summary>
    public struct CachedServiceRef<T> where T : class
    {
        private T _cached;

        /// <summary>
        /// Returns true if a non-null, non-destroyed instance is currently cached.
        /// </summary>
        public bool HasLiveValue
        {
            get
            {
                if (_cached == null) return false;
                if (_cached is UnityEngine.Object unityObj && unityObj == null) return false;
                return true;
            }
        }

        /// <summary>
        /// Resolves the service lazily via ServiceLocator.TryGet&lt;T&gt; and validates UnityEngine.Object liveness.
        /// </summary>
        public T Resolve()
        {
            if (_cached is UnityEngine.Object unityObj && unityObj == null)
            {
                _cached = null;
            }

            if (_cached == null)
            {
                ServiceLocator.TryGet(out _cached);
            }

            return _cached;
        }

        /// <summary>
        /// Attempts to resolve a live service instance via ServiceLocator.
        /// </summary>
        public bool TryResolve(out T service)
        {
            service = Resolve();
            return service != null;
        }

        /// <summary>
        /// Resolves via ServiceLocator first, then invokes the fallback provider if unregistered.
        /// </summary>
        public T ResolveOrFallback(Func<T> fallback)
        {
            T service = Resolve();
            if (service != null)
            {
                return service;
            }

            if (fallback != null)
            {
                T resolved = fallback();
                if (resolved != null && !(resolved is UnityEngine.Object u && u == null))
                {
                    _cached = resolved;
                }
                return _cached;
            }

            return null;
        }

        /// <summary>
        /// Explicitly sets or overrides the cached service reference.
        /// </summary>
        public void Set(T value)
        {
            if (value is UnityEngine.Object unityObj && unityObj == null)
            {
                _cached = null;
                return;
            }

            _cached = value;
        }

        /// <summary>
        /// Clears the cached reference so stale instances are not retained across teardown/reload.
        /// </summary>
        public void Clear()
        {
            _cached = null;
        }
    }
}
