using System;
using FarmBeware.Core.Runtime;
using UnityEngine;

namespace FarmBeware.EditorTests
{
    internal sealed class MockTimeService : ITimeService
    {
        public int CurrentDay { get; set; } = 1;
        public float TimeOfDay { get; set; } = 16.0f;
        public float CurrentHour { get; set; } = 16.0f;
        public DayPhase CurrentPhase { get; set; } = DayPhase.Dusk;
        public bool IsNight => CurrentPhase == DayPhase.Night;
        public bool IsNightEncounterCleared { get; set; } = false;
        public bool UseContinuousTime => true;
#pragma warning disable CS0067
        public event Action<int> OnMinuteChanged;
        public event Action<int, DayPhase> OnPhaseChanged;
        public event Action<int> OnDayChanged;
#pragma warning restore CS0067
        public void StartNightPhase() => CurrentPhase = DayPhase.Night;
        public void AdvanceToNextDay() { CurrentDay++; CurrentPhase = DayPhase.Day; }
    }

    internal sealed class MockKitchenStation : KitchenStation
    {
        protected override KitchenRecipe FindRecipeFor(ItemData item, int slotIndex) => null;
    }

    internal sealed class TestAuditModal : IModalWindow
    {
        public bool IsOpen { get; set; } = true;
        public void OpenModal() => IsOpen = true;
        public void CloseModal() => IsOpen = false;
    }

    internal sealed class MockCameraService : ICameraService
    {
        public CameraMode CurrentMode { get; private set; } = CameraMode.Gameplay;
        public Camera MainCamera => null;
        public Camera TrophyCamera => null;
        public Camera WardrobeCamera => null;
        public void SetMode(CameraMode mode, Transform contextRoot = null) => CurrentMode = mode;
        public void PositionPlayerBehindTrophyCamera() { }
    }

    internal sealed class MockCutsceneService : ICutsceneService
    {
        public bool IsCutscenePlaying { get; set; }
        public bool IsBossFocusActive { get; set; }
        public bool EmitEvents { get; set; }
        public event Action OnCutsceneStarted;
        public event Action OnCutsceneEnded;

        public void SetPlaying(bool playing)
        {
            IsCutscenePlaying = playing;
            if (!EmitEvents) return;
            if (playing) OnCutsceneStarted?.Invoke();
            else OnCutsceneEnded?.Invoke();
        }

        public void PlayCutscene(CutsceneId cutsceneId, Action onComplete = null)
        {
            SetPlaying(true);
            onComplete?.Invoke();
            SetPlaying(false);
        }

        public void PlayOpeningCutscene(Action onComplete = null) => PlayCutscene(CutsceneId.Day0Opening, onComplete);
        public void PlayNight1Cutscene(Action onComplete = null) => PlayCutscene(CutsceneId.Night1FirstRaid, onComplete);

        public void SkipCurrentCutscene()
        {
            SetPlaying(false);
            IsBossFocusActive = false;
        }
    }
}
