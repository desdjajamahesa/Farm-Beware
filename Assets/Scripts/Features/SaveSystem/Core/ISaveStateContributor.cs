using FeaturesSaveSystem;

namespace FeaturesSaveSystem.Core
{
    /// <summary>
    /// Modular state capture and hydration contract for save/load subsystems.
    /// Execution order is deterministically governed by <see cref="CaptureOrder"/>
    /// and <see cref="HydrationOrder"/> rather than Awake lifecycle order.
    /// </summary>
    public interface ISaveStateContributor
    {
        string ContributorId { get; }
        int CaptureOrder { get; }
        int HydrationOrder { get; }
        void Capture(GameSaveData data, SaveContributorContext context);
        void Hydrate(GameSaveData data, SaveContributorContext context);
        void ClearCaches();
    }
}
