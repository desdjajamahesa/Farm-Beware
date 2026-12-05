using System;

namespace FeaturesCombat.Wave
{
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
    /// Pure-C# Zero-GC curve evaluating day-based enemy stat scaling across Days 1-100 (Greenhollow & Heartroot V0.4).
    /// Non-compounding multipliers applied from unscaled enemy base stats:
    /// HP 1.00x->4.00x, DMG 1.00x->2.15x, Armor 1.00x->1.75x, Gold 1.00x->2.00x.
    /// </summary>
    public static class EnemyDayScalingEvaluator
    {
        public static EnemyDayScalingProfile Evaluate(int day)
        {
            if (day <= 1)
            {
                return new EnemyDayScalingProfile(1.00f, 1.00f, 1.00f, 1.00f);
            }

            if (day <= 10)
            {
                float t = (day - 1) / 9.0f;
                return new EnemyDayScalingProfile(
                    Lerp(1.00f, 1.25f, t),
                    Lerp(1.00f, 1.12f, t),
                    1.00f,
                    Lerp(1.00f, 1.10f, t));
            }

            if (day <= 40)
            {
                float t = (day - 10) / 30.0f;
                return new EnemyDayScalingProfile(
                    Lerp(1.25f, 2.15f, t),
                    Lerp(1.12f, 1.45f, t),
                    Lerp(1.00f, 1.25f, t),
                    Lerp(1.10f, 1.50f, t));
            }

            if (day <= 70)
            {
                float t = (day - 40) / 30.0f;
                return new EnemyDayScalingProfile(
                    Lerp(2.15f, 3.05f, t),
                    Lerp(1.45f, 1.80f, t),
                    Lerp(1.25f, 1.50f, t),
                    Lerp(1.50f, 1.80f, t));
            }

            if (day <= 100)
            {
                float t = (day - 70) / 30.0f;
                return new EnemyDayScalingProfile(
                    Lerp(3.05f, 4.00f, t),
                    Lerp(1.80f, 2.15f, t),
                    Lerp(1.50f, 1.75f, t),
                    Lerp(1.80f, 2.00f, t));
            }

            int extraDays = day - 100;
            return new EnemyDayScalingProfile(
                Math.Min(5.50f, 4.00f + extraDays * 0.02f),
                Math.Min(2.80f, 2.15f + extraDays * 0.01f),
                Math.Min(2.00f, 1.75f + extraDays * 0.005f),
                Math.Min(2.50f, 2.00f + extraDays * 0.008f));
        }

        public static bool IsHarvestMoonDay(int day)
        {
            return day >= 25 && day % 25 == 0;
        }

        public static bool IsEliteSurgeDay(int day)
        {
            return day >= 15 && day % 5 == 0 && !WaveProgressionEngine.IsBossNight(day);
        }

        private static float Lerp(float a, float b, float t)
        {
            if (t <= 0f) return a;
            if (t >= 1f) return b;
            return a + (b - a) * t;
        }
    }
}
