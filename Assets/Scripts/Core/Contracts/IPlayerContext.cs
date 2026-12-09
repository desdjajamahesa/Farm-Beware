using System;
using System.Collections.Generic;
using UnityEngine;

namespace FarmBeware.Core.Runtime
{
    [Serializable]
    public readonly struct BuffSnapshotData
    {
        public readonly string BuffName;
        public readonly int BuffType;
        public readonly float Value;
        public readonly float Duration;
        public readonly float RemainingDuration;
        public readonly string Description;

        public BuffSnapshotData(string buffName, int buffType, float value, float duration, float remainingDuration, string description)
        {
            BuffName = buffName;
            BuffType = buffType;
            Value = value;
            Duration = duration;
            RemainingDuration = remainingDuration;
            Description = description;
        }
    }

    /// <summary>
    /// Decoupled contract for querying, clearing, and restoring runtime player food buffs across save/load boundaries.
    /// </summary>
    public interface IBuffStateService
    {
        int ActiveGastronomyBuffId { get; }
        float ActiveGastronomyBuffRemaining { get; }
        void ClearAllBuffs();
        void ExportBuffSnapshots(List<BuffSnapshotData> output);
        void RestoreFromBuffSnapshots(IReadOnlyList<BuffSnapshotData> snapshots);
        void RestoreGastronomyBuff(int buffTypeId, float fallbackDuration = -1f);
    }

    /// <summary>
    /// Role-focused contract for managing scoped player input lock tokens.
    /// </summary>
    public interface IPlayerInputLockService
    {
        bool IsInputLocked { get; set; }
        void SetControlLock(bool locked);
        void AddInputLock(string source);
        void RemoveInputLock(string source);
        void ClearAllInputLocks();
        bool HasInputLock(string source);
        bool HasLockOtherThan(string excludedSource);
    }

    /// <summary>
    /// Role-focused contract for player spatial transform, teleportation, knockback, and stun.
    /// </summary>
    public interface IPlayerLocomotionService
    {
        Transform Transform { get; }
        void StopMovement();
        void Teleport(Vector3 position, Quaternion rotation);
        void ApplyKnockback(Vector3 direction, float force);
        void ApplyStun(float duration);
    }

    /// <summary>
    /// Role-focused contract for reading and restoring player vitals and god-mode state.
    /// </summary>
    public interface IPlayerVitalsSnapshot
    {
        bool IsGodMode { get; }
        int Health { get; }
        float Stamina { get; }
        float Hunger { get; }
        float Thirst { get; }
        void RestoreStats(int health, float stamina, float hunger, float thirst);
    }

    /// <summary>
    /// Role-focused contract for triggering player action animations, visuals, and component queries.
    /// </summary>
    public interface IPlayerActionFeedback
    {
        void PlayAnimation(string triggerName);
        void TriggerPlantAnimation();
        void TriggerWaterAnimation();
        void TriggerHarvestAnimation();
        void CancelFarmAction();
        void UpdateEquipmentVisual(int slotIndex);
        T GetPlayerComponent<T>() where T : class;
    }

    /// <summary>
    /// Composite contract exposing player capabilities and state without coupling to concrete PlayerControl.
    /// Inherits role-focused ISP sub-interfaces while preserving full backward compatibility.
    /// </summary>
    public interface IPlayerContext :
        IPlayerInputLockService,
        IPlayerLocomotionService,
        IPlayerVitalsSnapshot,
        IPlayerActionFeedback
    {
    }
}
