using System;
using System.Collections.Generic;
using UnityEngine;

namespace FarmBeware.Core.Runtime
{
    /// <summary>
    /// Lightweight, type-safe service locator for decoupling subsystems without concrete dependencies.
    /// Thread-safe registry for single service providers conforming to core contracts.
    /// </summary>
    public static class ServiceLocator
    {
        private static readonly Dictionary<Type, object> _services = new Dictionary<Type, object>();
        private static readonly Dictionary<Type, Type[]> _inheritedInterfaceCache = new Dictionary<Type, Type[]>();
        private static readonly object _lock = new object();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reset()
        {
            lock (_lock)
            {
                _services.Clear();
            }
        }

        private static Type[] GetInheritedInterfaces(Type serviceType)
        {
            if (!serviceType.IsInterface)
            {
                return Array.Empty<Type>();
            }

            if (!_inheritedInterfaceCache.TryGetValue(serviceType, out var inherited))
            {
                inherited = serviceType.GetInterfaces();
                _inheritedInterfaceCache[serviceType] = inherited;
            }

            return inherited;
        }

        public static void Register<T>(T service) where T : class
        {
            if (service == null) throw new ArgumentNullException(nameof(service));
            lock (_lock)
            {
                Type key = typeof(T);
                _services[key] = service;

                Type[] subInterfaces = GetInheritedInterfaces(key);
                for (int i = 0; i < subInterfaces.Length; i++)
                {
                    _services[subInterfaces[i]] = service;
                }
            }
        }

        public static T Resolve<T>() where T : class
        {
            lock (_lock)
            {
                if (_services.TryGetValue(typeof(T), out var service))
                {
                    if (service is UnityEngine.Object uObj && uObj == null)
                    {
                        _services.Remove(typeof(T));
                        return null;
                    }
                    return (T)service;
                }
                return null;
            }
        }

        public static T Get<T>() where T : class => Resolve<T>();

        public static bool TryGet<T>(out T service) where T : class => TryResolve(out service);

        public static bool TryResolve<T>(out T service) where T : class
        {
            service = Resolve<T>();
            return service != null;
        }

        public static void Unregister<T>() where T : class
        {
            lock (_lock)
            {
                Type key = typeof(T);
                if (!_services.TryGetValue(key, out var existing))
                {
                    return;
                }

                _services.Remove(key);

                Type[] subInterfaces = GetInheritedInterfaces(key);
                for (int i = 0; i < subInterfaces.Length; i++)
                {
                    Type sub = subInterfaces[i];
                    if (_services.TryGetValue(sub, out var subExisting) && ReferenceEquals(subExisting, existing))
                    {
                        _services.Remove(sub);
                    }
                }
            }
        }
    }
}
