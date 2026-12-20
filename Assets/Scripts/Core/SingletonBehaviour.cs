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

    /// <summary>
    /// Composition-based singleton state slot for MonoBehaviours that already inherit
    /// from another base class (e.g., CutsceneDirectorBase). Registers automatic resets
    /// with SingletonRegistry so Domain Reload Disabled runs remain deterministic.
    /// </summary>
    public static class SingletonSlot<T> where T : MonoBehaviour
    {
        private static T _instance;
        private static int _lastSearchedSceneHandle = -1;
        private static bool _isQuitting;

        static SingletonSlot()
        {
            SingletonRegistry.Register(Reset);
        }

        public static T RawInstance
        {
            get => _instance;
            set => _instance = value;
        }

        public static bool IsQuitting
        {
            get => _isQuitting;
            set => _isQuitting = value;
        }

        public static void Reset()
        {
            _instance = null;
            _lastSearchedSceneHandle = -1;
            _isQuitting = false;
        }

        public static bool HasInstanceInActiveScene()
        {
            if (_instance != null) return true;
            int activeHandle = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
            if (_lastSearchedSceneHandle != activeHandle)
            {
                _lastSearchedSceneHandle = activeHandle;
                _instance = UnityEngine.Object.FindFirstObjectByType<T>(FindObjectsInactive.Include);
            }
            return _instance != null;
        }

        public static T ResolveOrCreateUnderParent(string objectName, string parentName = "_SYSTEMS", string skipSceneName = "MainMenuScene")
        {
            if (!Application.isPlaying) _isQuitting = false;
            if (_instance == null)
            {
                _instance = UnityEngine.Object.FindFirstObjectByType<T>(FindObjectsInactive.Include);
                if (_instance == null && Application.isPlaying && !_isQuitting)
                {
                    var activeScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
                    if (activeScene.isLoaded && (string.IsNullOrEmpty(skipSceneName) || activeScene.name != skipSceneName))
                    {
                        var parent = !string.IsNullOrEmpty(parentName) ? GameObject.Find(parentName) : null;
                        var go = new GameObject(objectName);
                        if (parent != null) go.transform.SetParent(parent.transform, false);
                        _instance = go.AddComponent<T>();
                    }
                }
            }
            return _instance;
        }

        public static bool Claim(T self)
        {
            _isQuitting = false;
            if (_instance != null && _instance != self)
            {
                RuntimeUnityHelpers.SafeDestroy(self.gameObject);
                return false;
            }
            _instance = self;
            return true;
        }

        public static void Release(T self)
        {
            if (_instance == self) _instance = null;
        }
    }
}
