using System;

namespace FeaturesFarming.Core
{
    public enum FarmlandActionKind : byte
    {
        None = 0,
        Till = 1,
        Plant = 2,
        Water = 3,
        GrowingInfo = 4,
        Harvest = 5
    }

    public readonly struct TileInteractionInput
    {
        public readonly bool IsLocked;
        public readonly int CurrentDay;
        public readonly bool IsNight;
        public readonly bool HasHoe;
        public readonly bool HasSeed;
        public readonly bool HasWaterer;
        public readonly float WatererLiters;

        public TileInteractionInput(
            bool isLocked,
            int currentDay,
            bool isNight,
            bool hasHoe,
            bool hasSeed,
            bool hasWaterer,
            float watererLiters)
        {
            IsLocked = isLocked;
            CurrentDay = currentDay;
            IsNight = isNight;
            HasHoe = hasHoe;
            HasSeed = hasSeed;
            HasWaterer = hasWaterer;
            WatererLiters = watererLiters;
        }
    }

    public enum TileDenyReason : byte
    {
        None = 0,
        Locked = 1,
        DayZero = 2,
        Night = 3,
        MissingHoe = 4
    }

    public readonly struct TileInteractionDecision
    {
        public readonly FarmlandActionKind Action;
        public readonly TileDenyReason DenyReason;

        public TileInteractionDecision(FarmlandActionKind action, TileDenyReason denyReason)
        {
            Action = action;
            DenyReason = denyReason;
        }
    }

    public readonly struct TileTickResult
    {
        public readonly bool Progressed;
        public readonly bool VisualStageChanged;
        public readonly bool TransitionedToReady;
        public readonly int VisualStage;
        public readonly float RemainingSeconds;

        public TileTickResult(
            bool progressed,
            bool visualStageChanged,
            bool transitionedToReady,
            int visualStage,
            float remainingSeconds)
        {
            Progressed = progressed;
            VisualStageChanged = visualStageChanged;
            TransitionedToReady = transitionedToReady;
            VisualStage = visualStage;
            RemainingSeconds = remainingSeconds;
        }
    }

    public readonly struct TileAdvanceDayResult
    {
        public readonly bool Progressed;
        public readonly bool TransitionedToReady;
        public readonly bool DriedOvernight;
        public readonly int VisualStage;
        public readonly float RemainingSeconds;

        public TileAdvanceDayResult(
            bool progressed,
            bool transitionedToReady,
            bool driedOvernight,
            int visualStage,
            float remainingSeconds)
        {
            Progressed = progressed;
            TransitionedToReady = transitionedToReady;
            DriedOvernight = driedOvernight;
            VisualStage = visualStage;
            RemainingSeconds = remainingSeconds;
        }
    }

    /// <summary>
    /// Immutable OCP descriptor governing per-TileState interaction eligibility, action kind,
    /// wither permission, and hover label formatting without switch chains.
    /// </summary>
    public readonly struct TileStateDescriptor
    {
        public readonly TileState State;
        public readonly FarmlandActionKind PrimaryAction;
        public readonly bool CanWither;
        public readonly Func<TileInteractionInput, bool> CanInteractRule;
        public readonly Func<FarmlandTileStateModel, TileInteractionInput, string, string, string> LabelFormatter;

        public TileStateDescriptor(
            TileState state,
            FarmlandActionKind primaryAction,
            bool canWither,
            Func<TileInteractionInput, bool> canInteractRule,
            Func<FarmlandTileStateModel, TileInteractionInput, string, string, string> labelFormatter)
        {
            State = state;
            PrimaryAction = primaryAction;
            CanWither = canWither;
            CanInteractRule = canInteractRule;
            LabelFormatter = labelFormatter;
        }
    }

    /// <summary>
    /// Pure C# domain model (Humble Object) managing farmland tile state transitions,
    /// growth timers, overnight credits, withering, and interaction evaluation.
    /// </summary>
    public sealed class FarmlandTileStateModel
    {
        // Indexed directly by (int)TileState [0..4] for O(1), Zero-GC OCP dispatch.
        private static readonly TileStateDescriptor[] Descriptors =
        {
            new TileStateDescriptor(
                TileState.Untilled,
                FarmlandActionKind.Till,
                canWither: false,
                canInteractRule: input => input.HasHoe,
                labelFormatter: (_, input, __, ___) =>
                    input.HasHoe ? "Till Soil" : "Wild Soil (Requires Hoe)"),

            new TileStateDescriptor(
                TileState.Tilled,
                FarmlandActionKind.Plant,
                canWither: false,
                canInteractRule: input => input.HasSeed,
                labelFormatter: (_, input, heldSeedName, ___) =>
                    input.HasSeed && !string.IsNullOrEmpty(heldSeedName)
                        ? $"Plant {heldSeedName}"
                        : "Tilled Soil (Select Seed in Hotbar)"),

            new TileStateDescriptor(
                TileState.PlantedDry,
                FarmlandActionKind.Water,
                canWither: true,
                canInteractRule: input => input.HasWaterer && input.WatererLiters >= CropGrowthMath.WaterRequiredPerCropLiters,
                labelFormatter: (_, input, __, plantedCropName) =>
                {
                    string crop = string.IsNullOrEmpty(plantedCropName) ? "Crop" : plantedCropName;
                    if (input.HasWaterer)
                    {
                        return $"Water {crop} (10L | {(int)Math.Floor(input.WatererLiters)}/100L)";
                    }
                    return $"Dry {crop} (Hold Plant Waterer)";
                }),

            new TileStateDescriptor(
                TileState.PlantedWatered,
                FarmlandActionKind.GrowingInfo,
                canWither: true,
                canInteractRule: _ => false,
                labelFormatter: (model, _, __, plantedCropName) =>
                {
                    float remaining = CropGrowthMath.CalculateRemainingSeconds(model.CurrentTimer, model.GrowthDuration);
                    return CropGrowthMath.FormatGrowthRemainingLabel(plantedCropName, remaining);
                }),

            new TileStateDescriptor(
                TileState.ReadyToHarvest,
                FarmlandActionKind.Harvest,
                canWither: true,
                canInteractRule: _ => true,
                labelFormatter: (_, __, ___, plantedCropName) =>
                    $"Harvest {(string.IsNullOrEmpty(plantedCropName) ? "Crop" : plantedCropName)}!")
        };

        public TileState CurrentState { get; private set; } = TileState.Untilled;
        public float CurrentTimer { get; private set; }
        public float GrowthDuration { get; private set; } = CropGrowthMath.DefaultGrowthDurationSeconds;
        public float GrowthProgress { get; private set; }
        public bool RipenedDuringOverdrive { get; private set; }
        public float MaturedTimestamp { get; private set; } = -1f;
        public bool HasMaturedTimestamp { get; private set; }
        public int LastVisualStage { get; private set; } = -1;

        /// <summary>
        /// Synchronizes model fields from serialized MonoBehaviour backing fields (supports reflection-based tests).
        /// </summary>
        public void SyncFromSnapshot(
            TileState state,
            float timer,
            float duration,
            float progress,
            bool ripenedOverdrive,
            float maturedTimestamp,
            bool hasMaturedTimestamp,
            int lastVisualStage)
        {
            CurrentState = state;
            CurrentTimer = timer;
            GrowthDuration = duration;
            GrowthProgress = progress;
            RipenedDuringOverdrive = ripenedOverdrive;
            MaturedTimestamp = maturedTimestamp;
            HasMaturedTimestamp = hasMaturedTimestamp;
            LastVisualStage = lastVisualStage;
        }

        public bool EvaluateCanInteract(in TileInteractionInput input)
        {
            if (input.IsLocked || input.CurrentDay == 0 || input.IsNight)
            {
                return false;
            }

            int idx = (int)CurrentState;
            if ((uint)idx >= (uint)Descriptors.Length) return false;
            return Descriptors[idx].CanInteractRule(input);
        }

        public TileInteractionDecision EvaluateInteraction(in TileInteractionInput input)
        {
            if (input.IsLocked) return new TileInteractionDecision(FarmlandActionKind.None, TileDenyReason.Locked);
            if (input.CurrentDay == 0) return new TileInteractionDecision(FarmlandActionKind.None, TileDenyReason.DayZero);
            if (input.IsNight) return new TileInteractionDecision(FarmlandActionKind.None, TileDenyReason.Night);

            if (CurrentState == TileState.Untilled && !input.HasHoe)
            {
                return new TileInteractionDecision(FarmlandActionKind.None, TileDenyReason.MissingHoe);
            }

            int idx = (int)CurrentState;
            if ((uint)idx >= (uint)Descriptors.Length)
            {
                return new TileInteractionDecision(FarmlandActionKind.None, TileDenyReason.None);
            }

            return new TileInteractionDecision(Descriptors[idx].PrimaryAction, TileDenyReason.None);
        }

        public string FormatLabel(in TileInteractionInput input, string heldSeedName, string plantedCropName)
        {
            if (input.IsLocked) return "[Locked Plot] Expand at Workbench (2,500 G)";
            if (input.CurrentDay == 0) return "Farmland (Rest First)";
            if (input.IsNight) return "Can only farm during the day";

            int idx = (int)CurrentState;
            if ((uint)idx >= (uint)Descriptors.Length) return string.Empty;
            return Descriptors[idx].LabelFormatter(this, input, heldSeedName, plantedCropName);
        }

        public void SetState(TileState newState, float currentTime)
        {
            if (newState == TileState.ReadyToHarvest && CurrentState != TileState.ReadyToHarvest)
            {
                MaturedTimestamp = currentTime;
                HasMaturedTimestamp = true;
            }
            else if (newState != TileState.ReadyToHarvest)
            {
                MaturedTimestamp = -1f;
                HasMaturedTimestamp = false;
            }

            CurrentState = newState;
            LastVisualStage = -1;
        }

        public bool Till(float currentTime)
        {
            if (CurrentState != TileState.Untilled) return false;
            SetState(TileState.Tilled, currentTime);
            return true;
        }

        public void Plant(float seedBaseDuration, float currentTime)
        {
            GrowthDuration = CropGrowthMath.ResolveSafeDuration(seedBaseDuration);
            CurrentTimer = 0f;
            GrowthProgress = 0f;
            RipenedDuringOverdrive = false;
            SetState(TileState.PlantedDry, currentTime);
        }

        public void Water(float effectiveGrowthDuration, float currentTime)
        {
            if (CurrentTimer <= 0f && effectiveGrowthDuration > 0f)
            {
                GrowthDuration = effectiveGrowthDuration;
            }

            SetState(TileState.PlantedWatered, currentTime);
        }

        public TileTickResult TickGrowth(
            float deltaTime,
            float timeMultiplier,
            bool isNight,
            bool isHarvestMoonActive,
            float nightOverdriveDelta,
            float currentTime)
        {
            if (CurrentState != TileState.PlantedWatered)
            {
                return default;
            }

            if (!isNight)
            {
                CurrentTimer += CropGrowthMath.CalculateDayGrowthDelta(deltaTime, timeMultiplier, isHarvestMoonActive);
            }
            else if (nightOverdriveDelta > 0f)
            {
                CurrentTimer += nightOverdriveDelta;
                RipenedDuringOverdrive = true;
            }

            GrowthProgress = CropGrowthMath.CalculateProgress(CurrentTimer, GrowthDuration);

            int stage = CropGrowthMath.EvaluateVisualStage(GrowthProgress);
            bool stageChanged = stage != LastVisualStage;
            if (stageChanged)
            {
                LastVisualStage = stage;
            }

            bool transitioned = false;
            if (CurrentTimer >= GrowthDuration)
            {
                GrowthProgress = 1f;
                SetState(TileState.ReadyToHarvest, currentTime);
                transitioned = true;
            }

            float remaining = CropGrowthMath.CalculateRemainingSeconds(CurrentTimer, GrowthDuration);
            return new TileTickResult(true, stageChanged, transitioned, stage, remaining);
        }

        public void CompleteHarvest(float currentTime)
        {
            CurrentTimer = 0f;
            GrowthProgress = 0f;
            RipenedDuringOverdrive = false;
            SetState(TileState.Tilled, currentTime);
        }

        public TileAdvanceDayResult AdvanceDay(float seedBaseDuration, string seedIdOrName, float currentTime)
        {
            if (CurrentState != TileState.PlantedWatered)
            {
                return default;
            }

            float credit = CropGrowthMath.CalculateOvernightGrowthCredit(seedBaseDuration, GrowthDuration, seedIdOrName);
            CurrentTimer += credit;
            GrowthProgress = CropGrowthMath.CalculateProgress(CurrentTimer, GrowthDuration);

            bool transitionedToReady = CurrentTimer >= GrowthDuration;
            bool driedOvernight = !transitionedToReady;

            if (transitionedToReady)
            {
                GrowthProgress = 1f;
                CurrentTimer = GrowthDuration;
                SetState(TileState.ReadyToHarvest, currentTime);
            }
            else
            {
                SetState(TileState.PlantedDry, currentTime);
            }

            int stage = CropGrowthMath.EvaluateVisualStage(GrowthProgress);
            LastVisualStage = stage;
            float remaining = CropGrowthMath.CalculateRemainingSeconds(CurrentTimer, GrowthDuration);
            return new TileAdvanceDayResult(true, transitionedToReady, driedOvernight, stage, remaining);
        }

        public bool TryWither(float currentTime)
        {
            int idx = (int)CurrentState;
            if ((uint)idx >= (uint)Descriptors.Length || !Descriptors[idx].CanWither)
            {
                return false;
            }

            GrowthProgress = 0f;
            CurrentTimer = 0f;
            RipenedDuringOverdrive = false;
            SetState(TileState.Untilled, currentTime);
            return true;
        }

        public void ForceInstantHarvestReady(float currentTime)
        {
            CurrentTimer = GrowthDuration;
            GrowthProgress = 1f;
            SetState(TileState.ReadyToHarvest, currentTime);
        }

        public void Reset(float currentTime)
        {
            CurrentTimer = 0f;
            GrowthProgress = 0f;
            GrowthDuration = CropGrowthMath.DefaultGrowthDurationSeconds;
            RipenedDuringOverdrive = false;
            MaturedTimestamp = -1f;
            HasMaturedTimestamp = false;
            LastVisualStage = -1;
            SetState(TileState.Untilled, currentTime);
        }

        public void Restore(TileState state, float progress, float timer, float duration, float seedBaseDuration)
        {
            CurrentState = state;
            GrowthDuration = duration > 0f ? duration : CropGrowthMath.ResolveSafeDuration(seedBaseDuration);
            GrowthProgress = progress <= 0f ? 0f : (progress >= 1f ? 1f : progress);
            CurrentTimer = timer < 0f ? 0f : (timer > GrowthDuration ? GrowthDuration : timer);
            MaturedTimestamp = -1f;
            HasMaturedTimestamp = false;
            LastVisualStage = -1;
        }

        public void RestorePerfectTimingRemaining(float remainingSeconds, float currentTime)
        {
            MaturedTimestamp = CropGrowthMath.CalculateMaturedTimestampFromRemaining(
                CurrentState,
                remainingSeconds,
                currentTime,
                out bool hasMatured);
            HasMaturedTimestamp = hasMatured;
        }

        public float GetRemainingPerfectTimingSeconds(float currentTime)
        {
            return CropGrowthMath.CalculateRemainingPerfectTiming(
                CurrentState,
                HasMaturedTimestamp,
                MaturedTimestamp,
                currentTime);
        }
    }
}
