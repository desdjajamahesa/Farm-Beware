using System;
using UnityEngine;

namespace FarmBeware.Core.Runtime
{
    /// <summary>
    /// Contract defining fluid management and water consumption/refill capabilities.
    /// </summary>
    public interface IWaterService
    {
        float CurrentWater { get; }
        float MaxWater { get; }
        event Action<float, float> OnWaterChanged;
        bool HasWater(float amount);
        bool ConsumeWater(float amount);
        void RefillWater(float amount);
        void DrinkSip(float amount);
    }

    /// <summary>
    /// Shared Zero-coupling formatter for Bottle of Water remaining capacity & sips.
    /// </summary>
    public static class WaterBottleStatusFormatter
    {
        public static string Format(IWaterService waterService)
        {
            float current = waterService != null ? waterService.CurrentWater : 0f;
            float max = waterService != null && waterService.MaxWater > 0f ? waterService.MaxWater : 100f;
            int curL = Mathf.Clamp(Mathf.RoundToInt(current), 0, Mathf.CeilToInt(max));
            int maxL = Mathf.CeilToInt(max);
            int maxSips = Mathf.Max(1, Mathf.RoundToInt(max / 25f));
            int curSips = current < 1f ? 0 : Mathf.Clamp(Mathf.CeilToInt(current / 25f), 1, maxSips);

            if (curL <= 0)
            {
                return $"<color=#F87171><b>Water: 0/{maxL} L (Empty — Refill at Sink)</b></color>";
            }

            string hex = (current / max) <= 0.25f ? "#FBBF24" : "#38BDF8";
            return $"<color={hex}><b>Water: {curL}/{maxL} L ({curSips}/{maxSips} Sips)</b></color>";
        }
    }
}
