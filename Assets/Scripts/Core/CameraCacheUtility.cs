using UnityEngine;

namespace FarmBeware.Core.Runtime
{
    /// <summary>
    /// Stateless cached lookup for <see cref="Camera.main"/> with automatic validity checks
    /// and Fast Enter Play Mode domain-reload-disabled reset support.
    /// </summary>
    public static class CameraCacheUtility
    {
        private static Camera _cachedMain;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _cachedMain = null;
        }

        /// <summary>
        /// Returns the cached active main camera, refreshing from <see cref="Camera.main"/>
        /// only when the cached reference is null, destroyed, or inactive.
        /// </summary>
        public static Camera Main
        {
            get
            {
                if (_cachedMain != null && _cachedMain.isActiveAndEnabled)
                {
                    return _cachedMain;
                }

                _cachedMain = Camera.main;
                return _cachedMain;
            }
        }

        /// <summary>
        /// Clears the cached main camera reference so the next access re-queries <see cref="Camera.main"/>.
        /// </summary>
        public static void Invalidate()
        {
            _cachedMain = null;
        }
    }
}
