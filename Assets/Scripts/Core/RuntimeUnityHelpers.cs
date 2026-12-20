using System.Collections.Generic;
using UnityEngine;

namespace FarmBeware.Core.Runtime
{
    /// <summary>
    /// Shared zero-TMP Unity lifecycle, lookup, audio, animator, and ServiceLocator convenience helpers
    /// consolidating repeated boilerplate across runtime modules.
    /// </summary>
    public static class RuntimeUnityHelpers
    {
        private static readonly Dictionary<int, HashSet<int>> AnimatorParamCache = new Dictionary<int, HashSet<int>>();
        private static Transform _cachedPlayerTransform;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            AnimatorParamCache.Clear();
            _cachedPlayerTransform = null;
        }

        public static void SafeDestroy(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Object.Destroy(obj);
            else Object.DestroyImmediate(obj);
        }

        public static void ClearChildren(Transform parent)
        {
            if (parent == null) return;
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                Transform child = parent.GetChild(i);
                if (child != null)
                {
                    child.SetParent(null, false);
                    SafeDestroy(child.gameObject);
                }
            }
        }

        public static T EnsureComponent<T>(GameObject go) where T : Component
        {
            if (go == null) return null;
            if (!go.TryGetComponent(out T component))
            {
                component = go.AddComponent<T>();
            }
            return component;
        }

        public static AudioSource EnsureAudioSource(
            GameObject go, bool playOnAwake = false, float spatialBlend = 0f, float volume = 1f)
        {
            if (go == null) return null;
            AudioSource source = EnsureComponent<AudioSource>(go);
            source.playOnAwake = playOnAwake;
            source.spatialBlend = spatialBlend;
            source.volume = volume;
            return source;
        }

        public static T FindOnColliderOrParent<T>(Collider col) where T : class
        {
            if (col == null) return null;
            if (col.TryGetComponent(out T direct)) return direct;
            return col.GetComponentInParent<T>();
        }

        public static bool HasAnimatorParameter(Animator animator, int paramHash)
        {
            if (animator == null) return false;
            int id = animator.GetInstanceID();
            if (!AnimatorParamCache.TryGetValue(id, out HashSet<int> hashes))
            {
                hashes = new HashSet<int>();
                AnimatorControllerParameter[] parameters = animator.parameters;
                for (int i = 0; i < parameters.Length; i++)
                {
                    hashes.Add(parameters[i].nameHash);
                }
                AnimatorParamCache[id] = hashes;
            }
            return hashes.Contains(paramHash);
        }

        public static bool HasAnimatorParameter(Animator animator, string paramName)
        {
            if (animator == null || string.IsNullOrEmpty(paramName)) return false;
            return HasAnimatorParameter(animator, Animator.StringToHash(paramName));
        }

        public static void InvalidateAnimatorCache(Animator animator)
        {
            if (animator == null) return;
            AnimatorParamCache.Remove(animator.GetInstanceID());
        }

        public static Transform ResolvePlayerTransform()
        {
            if (ServiceLocator.TryResolve(out IPlayerLocomotionService locomotion) &&
                locomotion != null && locomotion.Transform != null)
            {
                _cachedPlayerTransform = locomotion.Transform;
                return _cachedPlayerTransform;
            }

            if (ServiceLocator.TryResolve(out IPlayerContext ctx) &&
                ctx != null && ctx.Transform != null)
            {
                _cachedPlayerTransform = ctx.Transform;
                return _cachedPlayerTransform;
            }

            if (_cachedPlayerTransform != null) return _cachedPlayerTransform;

            GameObject tagged = GameObject.FindWithTag("Player");
            if (tagged != null)
            {
                _cachedPlayerTransform = tagged.transform;
                return _cachedPlayerTransform;
            }

            GameObject named = GameObject.Find("Player");
            if (named != null)
            {
                _cachedPlayerTransform = named.transform;
            }
            return _cachedPlayerTransform;
        }

        public static void ShowPlayerFloatingText(string message, Color color, float yOffset = 1.5f)
        {
            if (!ServiceLocator.TryResolve(out IFloatingTextService floatingText) || floatingText == null) return;
            Transform player = ResolvePlayerTransform();
            Vector3 pos = player != null ? player.position + Vector3.up * yOffset : Vector3.up * yOffset;
            floatingText.SpawnText(pos, message, color);
        }

        public static int ResolveCurrentDay(int fallback = 1)
        {
            if (ServiceLocator.TryResolve(out ITimeService time) && time != null)
            {
                return time.CurrentDay;
            }
            return fallback;
        }

        public static bool ResolveIsNight(bool fallback = false)
        {
            if (ServiceLocator.TryResolve(out ITimeService time) && time != null)
            {
                return time.IsNight;
            }
            return fallback;
        }
    }
}
