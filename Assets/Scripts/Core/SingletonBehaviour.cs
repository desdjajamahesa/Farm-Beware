using System;
using System.Collections.Generic;
using UnityEngine;

namespace FarmBeware.Core.Runtime
{
    /// <summary>
    /// Non-generic registry that resets closed generic SingletonBehaviour&lt;T&gt; static state
    /// on SubsystemRegistration (safe with Domain Reload disabled).
    /// </summary>
    public static class SingletonRegistry
    {
        private static readonly List<Action> _resetCallbacks = new List<Action>();

        internal static void Register(Action resetAction)
        {
            if (resetAction != null && !_resetCallbacks.Contains(resetAction))
                _resetCallbacks.Add(resetAction);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetAllRegisteredSingletons()
        {
            for (int i = 0; i < _resetCallbacks.Count; i++)
                _resetCallbacks[i]?.Invoke();
        }
    }

    /// <summary>
    /// Shared singleton MonoBehaviour base encapsulating instance lookup, duplicate teardown,
    /// quit-guard handling, optional DontDestroyOnLoad persistence, and Domain-Reload-safe resets.
    /// </summary>
    public abstract class SingletonBehaviour<T> : MonoBehaviour where T : SingletonBehaviour<T>
    {
        private static T _instance;
        private static bool _isQuitting;

        static SingletonBehaviour()
        {
            SingletonRegistry.Register(ResetSingletonState);
        }

        public static bool HasInstance => _instance != null && (!_isQuitting || !Application.isPlaying);

        protected static T RawInstance
        {
            get => _instance;
            set => _instance = value;
        }

        protected static bool IsQuitting
        {
            get => _isQuitting;
            set => _isQuitting = value;
        }

        protected static void ResetSingletonState()
        {
            _instance = null;
            _isQuitting = false;
        }

        protected static T FindOrCreateSingleton(
            bool autoCreate,
            bool persistAcrossScenes,
            bool respectQuitGuard,
            string fallbackObjectName = null,
            bool includeInactive = false)
        {
            if (!Application.isPlaying) _isQuitting = false;
            if (respectQuitGuard && _isQuitting) return null;

            if (_instance == null)
            {
                _instance = includeInactive
                    ? FindFirstObjectByType<T>(FindObjectsInactive.Include)
                    : FindFirstObjectByType<T>();

                if (_instance == null && autoCreate && (!respectQuitGuard || !_isQuitting))
                {
                    var go = new GameObject(string.IsNullOrEmpty(fallbackObjectName) ? typeof(T).Name : fallbackObjectName);
                    _instance = go.AddComponent<T>();
                    if (persistAcrossScenes && Application.isPlaying)
                        DontDestroyOnLoad(go);
                }
            }
            return _instance;
        }

        protected bool ClaimSingleton(bool persistAcrossScenes = false, bool destroyGameObjectOnDuplicate = true, bool unparentBeforeDontDestroy = false)
        {
            _isQuitting = false;
            if (_instance != null && _instance != this)
            {
                if (destroyGameObjectOnDuplicate)
                    RuntimeUnityHelpers.SafeDestroy(gameObject);
                else
                    RuntimeUnityHelpers.SafeDestroy(this);
                return false;
            }

            _instance = (T)this;
            if (persistAcrossScenes && Application.isPlaying)
            {
                if (unparentBeforeDontDestroy && transform.parent != null)
                    transform.SetParent(null);
                DontDestroyOnLoad(gameObject);
            }
            return true;
        }

        protected void ReleaseSingleton()
        {
            if (_instance == this)
                _instance = null;
        }

        protected virtual void OnApplicationQuit()
        {
            _isQuitting = true;
        }

        protected virtual void OnDestroy()
        {
            ReleaseSingleton();
        }
    }
}
