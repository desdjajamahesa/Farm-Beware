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

        private float currentNormalizedNight;
        private float startNormalizedNight;

        public List<OutdoorGardenLamp> OutdoorLamps => outdoorLamps;

        protected override void Start()
        {
            if (outdoorLamps == null || outdoorLamps.Count == 0 || outdoorLamps.Contains(null))
                FindAllLampsInScene();
            base.Start();
        }

        private void ApplyNormalizedNight(float value)
        {
            currentNormalizedNight = value;
            for (int i = 0; i < outdoorLamps.Count; i++)
            {
                if (outdoorLamps[i] != null) outdoorLamps[i].SetNormalizedNight(value);
            }
        }

        protected override void OnTransitionPrepare(bool isNight) => startNormalizedNight = currentNormalizedNight;
        protected override void OnTransitionStep(bool isNight, float t) => ApplyNormalizedNight(Mathf.Lerp(startNormalizedNight, isNight ? 1f : 0f, t));
        protected override void OnTransitionFinalize(bool isNight) => ApplyNormalizedNight(isNight ? 1f : 0f);
        protected override bool ShouldRunFlicker(bool isNight) => isNight && Application.isPlaying;

        protected override IEnumerator FlickerRoutine()
        {
            while (true)
            {
                float time = Time.time;
                for (int i = 0; i < outdoorLamps.Count; i++)
                {
                    var lamp = outdoorLamps[i];
                    if (lamp != null && lamp.EnableFlicker)
                        lamp.SetNormalizedNight(currentNormalizedNight, lamp.EvaluateFlicker(time));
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
