using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using FeaturesRendering.Lighting;

namespace FeaturesTime.Atmosphere
{
    /// <summary>
    /// Manages all outdoor garden lamps across the yard and garden areas.
    /// </summary>
    [DisallowMultipleComponent]
    public class OutdoorLightingController : PhaseLightingControllerBase
    {
        [Header("Managed Lamps")]
        [SerializeField] private List<OutdoorGardenLamp> outdoorLamps = new List<OutdoorGardenLamp>();

        private struct AccentLightEntry
        {
            public Light Light;
            public float BaseIntensity;
            public Color BaseColor;
        }

        private readonly List<AccentLightEntry> _accentLights = new List<AccentLightEntry>(24);
        private bool _accentLightsCached;
        private float currentNormalizedNight;
        private float startNormalizedNight;
        private bool _hasThemeOverride;
        private Color _activeTint = Color.white;
        private float _activeMultiplier = 1.0f;
        private bool _allowThemeFlicker;

        public List<OutdoorGardenLamp> OutdoorLamps => outdoorLamps;

        protected override void Start()
        {
            if (outdoorLamps == null || outdoorLamps.Count == 0 || outdoorLamps.Contains(null))
                FindAllLampsInScene();
            CacheAccentLights();
            base.Start();
        }

        private void CacheAccentLights()
        {
            if (_accentLightsCached) return;
            _accentLightsCached = true;
            _accentLights.Clear();

            var lampLightSet = new HashSet<Light>();
            for (int i = 0; i < outdoorLamps.Count; i++)
            {
                var l = outdoorLamps[i];
                if (l == null) continue;
                if (l.LampLight != null) lampLightSet.Add(l.LampLight);
                if (l.DownLight != null) lampLightSet.Add(l.DownLight);
            }

            // Exclude all lights owned by HouseSafeZoneLighting or ShelterLanternController
            var safeZones = FindObjectsByType<HouseSafeZoneLighting>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int s = 0; s < safeZones.Length; s++)
            {
                var sz = safeZones[s];
                if (sz == null) continue;
                var rooms = sz.Rooms;
                for (int r = 0; r < rooms.Count; r++)
                {
                    if (rooms[r] == null) continue;
                    if (rooms[r].downlight != null) lampLightSet.Add(rooms[r].downlight);
                    if (rooms[r].fillLight != null) lampLightSet.Add(rooms[r].fillLight);
                }
            }

            var shelterLanterns = FindObjectsByType<ShelterLanternController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int sl = 0; sl < shelterLanterns.Length; sl++)
            {
                if (shelterLanterns[sl] != null && shelterLanterns[sl].LanternLight != null)
                    lampLightSet.Add(shelterLanterns[sl].LanternLight);
            }

            var allLights = FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < allLights.Length; i++)
            {
                var light = allLights[i];
                if (light == null || light.type == LightType.Directional) continue;
                if (lampLightSet.Contains(light)) continue;

                string n = light.name;
                // Exclude player, vehicle headlights, interior safe-zone lamps, shelter lantern, and campfire (owned separately)
                if (n.StartsWith("InteriorLamp_") || n.StartsWith("Headlight_Beam_") || n == "PlayerLantern" || n == "Campfire_PointLight" || n == "ShelterLantern")
                    continue;

                _accentLights.Add(new AccentLightEntry
                {
                    Light = light,
                    BaseIntensity = light.intensity,
                    BaseColor = light.color
                });
            }
        }

        public void ApplyThemeState(Color tint, float relativeMultiplier, bool enableFlicker)
        {
            if (outdoorLamps == null || outdoorLamps.Count == 0) FindAllLampsInScene();
            CacheAccentLights();

            _hasThemeOverride = true;
            _activeTint = tint;
            _activeMultiplier = Mathf.Max(0f, relativeMultiplier);
            _allowThemeFlicker = enableFlicker;

            StopActiveCoroutines();
            ApplyNormalizedNight(_activeMultiplier);
            if (_allowThemeFlicker && Application.isPlaying && gameObject.activeInHierarchy)
            {
                flickerCoroutine = StartCoroutine(FlickerRoutine());
            }
        }

        private void ApplyNormalizedNight(float value)
        {
            currentNormalizedNight = value;
            for (int i = 0; i < outdoorLamps.Count; i++)
            {
                if (outdoorLamps[i] == null) continue;
                if (_hasThemeOverride)
                    outdoorLamps[i].ApplyThemeModulation(_activeTint, value);
                else
                    outdoorLamps[i].SetNormalizedNight(value);
            }

            for (int i = 0; i < _accentLights.Count; i++)
            {
                var entry = _accentLights[i];
                if (entry.Light == null) continue;
                float mult = _hasThemeOverride ? value : Mathf.Lerp(0.10f, 1.0f, Mathf.Clamp01(value));
                entry.Light.color = _hasThemeOverride ? _activeTint : entry.BaseColor;
                float targetInt = entry.BaseIntensity * mult;
                entry.Light.intensity = targetInt;
                entry.Light.enabled = targetInt > 0.001f;
            }
        }

        protected override void OnTransitionPrepare(bool isNight) => startNormalizedNight = currentNormalizedNight;
        protected override void OnTransitionStep(bool isNight, float t) => ApplyNormalizedNight(Mathf.Lerp(startNormalizedNight, isNight ? 1f : 0f, t));
        protected override void OnTransitionFinalize(bool isNight) => ApplyNormalizedNight(_hasThemeOverride ? _activeMultiplier : (isNight ? 1f : 0f));
        protected override bool ShouldRunFlicker(bool isNight) => (_allowThemeFlicker || isNight) && Application.isPlaying;

        protected override IEnumerator FlickerRoutine()
        {
            while (true)
            {
                float time = Time.time;
                for (int i = 0; i < outdoorLamps.Count; i++)
                {
                    var lamp = outdoorLamps[i];
                    if (lamp != null && lamp.EnableFlicker)
                    {
                        float flk = lamp.EvaluateFlicker(time);
                        if (_hasThemeOverride)
                            lamp.ApplyThemeModulation(_activeTint, currentNormalizedNight, flk);
                        else
                            lamp.SetNormalizedNight(currentNormalizedNight, flk);
                    }
                }
                yield return null;
            }
        }

        [ContextMenu("Find All Scene Lamps")]
        public void FindAllLampsInScene()
        {
            outdoorLamps.Clear();
            outdoorLamps.AddRange(FindObjectsByType<OutdoorGardenLamp>(FindObjectsSortMode.None));
            Debug.Log($"[OutdoorLightingController] Found {outdoorLamps.Count} outdoor garden lamps in scene.");
        }
    }
}
