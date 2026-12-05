using System;

namespace FeaturesCombat.Wave
{
    public enum WaveCampaignMode : byte
    {
        HundredDayGreenhollow = 0,
        FiveDayMvp = 1
    }

    public readonly struct EnemyDayScalingProfile
    {
        public readonly float HealthMultiplier;
        public readonly float DamageMultiplier;
        public readonly float ArmorMultiplier;
        public readonly float GoldMultiplier;

        public EnemyDayScalingProfile(
            float healthMultiplier,
            float damageMultiplier,
            float armorMultiplier,
            float goldMultiplier)
        {
            HealthMultiplier = healthMultiplier;
            DamageMultiplier = damageMultiplier;
            ArmorMultiplier = armorMultiplier;
            GoldMultiplier = goldMultiplier;
        }
    }

    /// <summary>
    /// Pure-C# Zero-GC curve evaluating day-based enemy stat scaling across Days 1-100.
    /// Keeps 5-Day MVP stats at 1.0x while scaling HP, DMG, Armor, and Gold for the 100-day campaign.
    /// </summary>
    public static class EnemyDayScalingEvaluator
    {
        public static EnemyDayScalingProfile Evaluate(int day, WaveCampaignMode mode)
        {
            if (mode == WaveCampaignMode.FiveDayMvp || day <= 1)
            {
                return new EnemyDayScalingProfile(1.0f, 1.0f, 1.0f, 1.0f);
            }

            if (day <= 10)
            {
                float t = (day - 1) / 9.0f;
                return new EnemyDayScalingProfile(
                    Lerp(1.00f, 1.25f, t),
                    Lerp(1.00f, 1.15f, t),
                    1.00f,
                    Lerp(1.00f, 1.15f, t));
            }

            if (day <= 40)
            {
                float t = (day - 10) / 30.0f;
                return new EnemyDayScalingProfile(
                    Lerp(1.25f, 2.15f, t),
                    Lerp(1.15f, 1.55f, t),
                    Lerp(1.00f, 1.25f, t),
                    Lerp(1.15f, 1.60f, t));
            }

            if (day <= 70)
            {
                float t = (day - 40) / 30.0f;
                return new EnemyDayScalingProfile(
                    Lerp(2.15f, 3.05f, t),
                    Lerp(1.55f, 1.95f, t),
                    Lerp(1.25f, 1.50f, t),
                    Lerp(1.60f, 2.10f, t));
            }

            if (day <= 100)
            {
                float t = (day - 70) / 30.0f;
                return new EnemyDayScalingProfile(
                    Lerp(3.05f, 4.00f, t),
                    Lerp(1.95f, 2.35f, t),
                    Lerp(1.50f, 1.75f, t),
                    Lerp(2.10f, 2.75f, t));
            }

            int extraDays = day - 100;
            return new EnemyDayScalingProfile(
                Math.Min(5.50f, 4.00f + extraDays * 0.02f),
                Math.Min(3.00f, 2.35f + extraDays * 0.01f),
                Math.Min(2.00f, 1.75f + extraDays * 0.005f),
                Math.Min(3.50f, 2.75f + extraDays * 0.01f));
        }

        private static float Lerp(float a, float b, float t)
        {
            if (t <= 0f) return a;
            if (t >= 1f) return b;
            return a + (b - a) * t;
        }
    }
}
