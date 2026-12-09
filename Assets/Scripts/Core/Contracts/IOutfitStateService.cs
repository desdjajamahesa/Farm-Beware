namespace FarmBeware.Core.Runtime
{
    /// <summary>
    /// Decoupled read-only contract exposing the player's current wardrobe/hat equip state
    /// across asmdef boundaries (e.g. Farming <-> Wardrobe).
    /// </summary>
    public interface IOutfitStateService
    {
        bool IsHatEquipped { get; }
        bool IsFarmerSuitEquipped { get; }
    }

    /// <summary>
    /// Decoupled read-only contract exposing whether the player has combat chest armor equipped.
    /// </summary>
    public interface IChestArmorStateProvider
    {
        bool HasCombatChestArmorEquipped { get; }
    }
}
