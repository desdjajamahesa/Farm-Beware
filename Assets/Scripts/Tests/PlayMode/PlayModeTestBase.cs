using System;
using System.Collections.Generic;
using System.Reflection;
using FarmBeware.Core.Runtime;
using NUnit.Framework;
using UnityEngine;

namespace FarmBeware.PlayModeTests
{
    /// <summary>
    /// Shared PlayMode test fixture base unifying log capture, object tracking,
    /// DDOL root snapshotting/teardown, singleton resets, and scene artifact cleanup.
    /// </summary>
    public abstract class PlayModeTestBase
    {
        protected const BindingFlags StaticAnyFlags = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

        protected readonly List<UnityEngine.Object> TrackedObjects = new List<UnityEngine.Object>();
        protected readonly List<string> UnexpectedErrorLogs = new List<string>();
        protected readonly HashSet<GameObject> PreExistingDdolRoots = new HashSet<GameObject>();
        private bool _capturingLogs;

        protected void BeginLogCapture()
        {
            UnexpectedErrorLogs.Clear();
            if (_capturingLogs) return;
            _capturingLogs = true;
            Application.logMessageReceived += HandleLogMessage;
        }

        protected void EndLogCapture()
        {
            if (!_capturingLogs) return;
            Application.logMessageReceived -= HandleLogMessage;
            _capturingLogs = false;
        }

        protected virtual void HandleLogMessage(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Assert || type == LogType.Exception)
                UnexpectedErrorLogs.Add($"[{type}] {condition}");
        }

        protected void AssertNoUnexpectedErrorLogs(string context = "PlayMode test")
        {
            Assert.IsEmpty(
                UnexpectedErrorLogs,
                $"Unexpected error/exception logs during {context}:\n{string.Join("\n", UnexpectedErrorLogs)}");
        }

        protected T Track<T>(T obj) where T : UnityEngine.Object
        {
            if (obj != null)
                TrackedObjects.Add(obj);
            return obj;
        }

        protected void DestroyTrackedObjects()
        {
            for (int i = TrackedObjects.Count - 1; i >= 0; i--)
            {
                if (TrackedObjects[i] != null)
                    UnityEngine.Object.DestroyImmediate(TrackedObjects[i]);
            }
            TrackedObjects.Clear();
        }

        protected static void DestroyAllOfType<T>() where T : Component
        {
            T[] found = UnityEngine.Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < found.Length; i++)
            {
                if (found[i] != null)
                    UnityEngine.Object.DestroyImmediate(found[i].gameObject);
            }
        }

        protected static void DestroyCanvasesNamed(string canvasName)
        {
            Canvas[] canvases = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < canvases.Length; i++)
            {
                if (canvases[i] != null && canvases[i].gameObject.name == canvasName)
                    UnityEngine.Object.DestroyImmediate(canvases[i].gameObject);
            }
        }

        protected static FieldInfo FindStaticField(Type type, string fieldName)
        {
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.DeclaredOnly;
            for (Type cur = type; cur != null; cur = cur.BaseType)
            {
                FieldInfo field = cur.GetField(fieldName, flags);
                if (field != null) return field;
            }
            return null;
        }

        protected static MethodInfo FindSubsystemResetMethod(Type type)
        {
            if (type == null) return null;
            MethodInfo named = type.GetMethod("ResetStaticState", StaticAnyFlags);
            if (named != null) return named;

            MethodInfo[] methods = type.GetMethods(StaticAnyFlags);
            for (int i = 0; i < methods.Length; i++)
            {
                var attr = methods[i].GetCustomAttribute<RuntimeInitializeOnLoadMethodAttribute>();
                if (attr != null && attr.loadType == RuntimeInitializeLoadType.SubsystemRegistration && methods[i].GetParameters().Length == 0)
                    return methods[i];
            }
            return null;
        }

        protected static void InvokeSubsystemResetIfPresent(Type type, string methodName = null)
        {
            if (type == null) return;
            MethodInfo mi = !string.IsNullOrEmpty(methodName)
                ? type.GetMethod(methodName, StaticAnyFlags)
                : FindSubsystemResetMethod(type);
            mi?.Invoke(null, null);
        }

        protected static void InvokeSubsystemResets(params Type[] types)
        {
            if (types == null) return;
            for (int i = 0; i < types.Length; i++)
                InvokeSubsystemResetIfPresent(types[i]);
        }

        protected static void ResetModalStateDefaults()
        {
            InvokeSubsystemResetIfPresent(typeof(UIModalHelper));
            UIModalHelper.ClearAllPauseLocks();
            UIModalHelper.ClearAllPauseMenuBlocks();
            UIModalHelper.IsSaveUIOpen = false;
            Time.timeScale = 1f;
        }

        protected static void EnsureAfterSceneLoadService<TService, TManager>()
            where TService : class
            where TManager : Component
        {
            if (ServiceLocator.Resolve<TService>() != null) return;
            DestroyAllOfType<TManager>();
            InvokeSubsystemResetIfPresent(typeof(TManager), "ResetStaticState");
            InvokeSubsystemResetIfPresent(typeof(TManager), "AutoBootstrap");
        }

        protected static void CaptureDdolRoots(HashSet<GameObject> target)
        {
            if (target == null) return;
            GameObject probe = new GameObject("__DDOL_Probe__");
            UnityEngine.Object.DontDestroyOnLoad(probe);
            var ddolScene = probe.scene;
            UnityEngine.Object.DestroyImmediate(probe);
            if (!ddolScene.IsValid() || !ddolScene.isLoaded) return;

            GameObject[] roots = ddolScene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i] != null)
                    target.Add(roots[i]);
            }
        }

        protected static void DestroyNewDdolRoots(HashSet<GameObject> preExisting)
        {
            if (preExisting == null) return;
            GameObject probe = new GameObject("__DDOL_CleanupProbe__");
            UnityEngine.Object.DontDestroyOnLoad(probe);
            var ddolScene = probe.scene;
            UnityEngine.Object.DestroyImmediate(probe);
            if (!ddolScene.IsValid() || !ddolScene.isLoaded) return;

            GameObject[] roots = ddolScene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                GameObject root = roots[i];
                if (root == null || preExisting.Contains(root) || IsTestRunnerObject(root))
                    continue;
                UnityEngine.Object.Destroy(root);
            }
        }

        protected static bool IsTestRunnerObject(GameObject root)
        {
            if (root.name.IndexOf("tests runner", StringComparison.OrdinalIgnoreCase) >= 0)
                return true;

            MonoBehaviour[] components = root.GetComponentsInChildren<MonoBehaviour>(true);
            for (int i = 0; i < components.Length; i++)
            {
                if (components[i] == null) continue;
                string typeName = components[i].GetType().Name;
                if (typeName.IndexOf("PlaymodeTestsController", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    typeName.IndexOf("TestRunner", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }
            return false;
        }

        protected static void InvokeRuntimeStaticResets()
        {
            const BindingFlags flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int a = 0; a < assemblies.Length; a++)
            {
                string asmName = assemblies[a].GetName().Name;
                if (!asmName.StartsWith("FarmBeware.", StringComparison.Ordinal) ||
                    asmName.Contains("Tests") ||
                    asmName.Contains("Editor"))
                {
                    continue;
                }

                Type[] types = assemblies[a].GetTypes();
                for (int t = 0; t < types.Length; t++)
                {
                    MethodInfo resetA = types[t].GetMethod("ResetStaticState", flags, null, Type.EmptyTypes, null);
                    if (resetA != null) resetA.Invoke(null, null);
                    MethodInfo resetB = types[t].GetMethod("ResetStatics", flags, null, Type.EmptyTypes, null);
                    if (resetB != null) resetB.Invoke(null, null);
                }
            }
        }
    }
}
