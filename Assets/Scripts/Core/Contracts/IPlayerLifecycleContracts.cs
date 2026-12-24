namespace FarmBeware.Core.Runtime
{
    /// <summary>
    /// Decoupled contract for restoring player vitals (HP, stamina, and hydration) without SendMessage.
    /// </summary>
    public interface IPlayerVitalsAction
    {
        int MaxHealth { get; }
        float MaxStamina { get; }
        float BonusHealingReceived { get; }
        bool IsWellRestedActive { get; }
        void Heal(int amount);
        void RestoreStamina(float amount);
        void Eat(float amount);
        void Drink(float amount);
        void SetWellRestedActive(bool active);
    }

    /// <summary>
    /// Optional capability contract for querying whether the Dusk Warning bell has already triggered today.
    /// </summary>
    public interface IDuskStateProvider
    {
        bool IsDuskWarningTriggered { get; }
    }

    /// <summary>
    /// Decoupled contract allowing ranged projectiles to trigger Corn 5-pc Golden Ricochet without referencing PlayerEquipment.
    /// </summary>
    public interface IGoldenRicochetHandler
    {
        void TryTriggerGoldenRicochet(UnityEngine.Vector3 hitPoint, object primaryTarget = null);
    }

    /// <summary>
    /// Decoupled contract for ensuring the player starter kit is populated for a given day.
    /// </summary>
    public interface IStarterKitProvider
    {
        void EnsureStarterKit(int currentDay);
    }

    /// <summary>
    /// Decoupled contract for refreshing character stats UI displays.
    /// </summary>
    public interface IStatsDisplayRefreshable
    {
        void UpdateAllStats();
    }

    /// <summary>
    /// Decoupled contract for dismissing active narrative dialogue overlays.
    /// </summary>
    public interface IDialogueDismissible
    {
        void DismissDialogue();
    }

    /// <summary>
    /// Decoupled contract for clearing or refreshing held equipment visuals without referencing PlayerEquipment.
    /// </summary>
    public interface IEquipmentVisualService
    {
        bool IsHoldingWeapon => false;
        void DestroyCurrentWeapon();
        void UpdateEquipmentVisual(int hotbarIndex);
    }
}
