namespace FeaturesInventory
{
    /// <summary>
    /// Pure-C# Zero-GC gate tracking the cooldown window between consecutive food dish consumptions.
    /// </summary>
    public sealed class FoodConsumptionCooldown
    {
        public const float DefaultCooldownSeconds = 3.0f;

        private readonly float _cooldownSeconds;
        private double _lastConsumeTimeSeconds = double.NegativeInfinity;

        public float CooldownSeconds => _cooldownSeconds;

        public FoodConsumptionCooldown(float cooldownSeconds = DefaultCooldownSeconds)
        {
            _cooldownSeconds = cooldownSeconds > 0f ? cooldownSeconds : 0f;
        }

        public bool CanConsume(double currentTimeSeconds)
        {
            return GetRemainingSeconds(currentTimeSeconds) <= 0f;
        }

        public float GetRemainingSeconds(double currentTimeSeconds)
        {
            if (_cooldownSeconds <= 0f || double.IsNegativeInfinity(_lastConsumeTimeSeconds))
                return 0f;

            double elapsed = currentTimeSeconds - _lastConsumeTimeSeconds;
            if (elapsed < 0.0)
                return 0f;

            double remaining = _cooldownSeconds - elapsed;
            return remaining > 0.0 ? (float)remaining : 0f;
        }

        public void RecordConsumption(double currentTimeSeconds)
        {
            _lastConsumeTimeSeconds = currentTimeSeconds;
        }

        public void Reset()
        {
            _lastConsumeTimeSeconds = double.NegativeInfinity;
        }
    }
}
