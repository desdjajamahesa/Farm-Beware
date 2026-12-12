using UnityEngine;
using FarmBeware.Core.Runtime;

namespace FeaturesInteraction
{
    // Bed acts only as a TRIGGER, not a UI controller.
    // Does not manage black screen/fade effects directly; visuals remain delegated to
    // other systems (e.g., future SleepScreen).
    public class BedInteractable : MonoBehaviour, IInteractable, IBedInteractable
    {
        public static event System.Action OnBedSleepExecuted;

        // Amount of HP restored when the player sleeps.
        [SerializeField] private int sleepHealAmount = 100;

        private WorldLabel worldLabel;
        private bool _isSleeping = false;
        public bool IsSleeping => _isSleeping;
        private IPlayerContext _lockedPlayerContext;
        private Coroutine _activeSleepCoroutine;

        private void Awake()
        {
            worldLabel = GetComponent<WorldLabel>();
        }

        private void OnEnable()
        {
            var timeService = ServiceLocator.Resolve<ITimeService>();
            if (timeService != null)
            {
                timeService.OnPhaseChanged += HandlePhaseChanged;
            }
            UpdateLabel();
        }

        private void OnDisable()
        {
            var timeService = ServiceLocator.Resolve<ITimeService>();
            if (timeService != null)
            {
                timeService.OnPhaseChanged -= HandlePhaseChanged;
            }
            CleanupSleepStateOnTeardown();
        }

        private void OnDestroy()
        {
            CleanupSleepStateOnTeardown();
        }

        private void CleanupSleepStateOnTeardown()
        {
            if (_activeSleepCoroutine != null)
            {
                StopCoroutine(_activeSleepCoroutine);
                _activeSleepCoroutine = null;
            }

            if (_isSleeping)
            {
                EndSleepTransitionLock();
            }
            else
            {
                UIModalHelper.RemovePauseMenuBlock("BedSleep");
            }
        }

        private static IPlayerContext ResolvePlayerContext(GameObject interactor)
        {
            var pc = interactor != null ? interactor.GetComponent<IPlayerContext>() : null;
            return pc ?? ServiceLocator.Resolve<IPlayerContext>();
        }

        private void BeginSleepTransitionLock(IPlayerContext pc)
        {
            _isSleeping = true;
            UIModalHelper.IsSleepTransitionInProgress = true;
            UIModalHelper.AddPauseMenuBlock("BedSleep");

            if (pc != null)
            {
                _lockedPlayerContext = pc;
                pc.AddInputLock("BedSleep");
                pc.StopMovement();
            }
        }

        private void EndSleepTransitionLock()
        {
            _isSleeping = false;
            UIModalHelper.IsSleepTransitionInProgress = false;
            UIModalHelper.RemovePauseMenuBlock("BedSleep");

            if (_lockedPlayerContext != null)
            {
                _lockedPlayerContext.RemoveInputLock("BedSleep");
                _lockedPlayerContext = null;
            }

            ServiceLocator.Resolve<IPlayerContext>()?.RemoveInputLock("BedSleep");
            _activeSleepCoroutine = null;
        }

        private void HandlePhaseChanged(int day, DayPhase newPhase)
        {
            UpdateLabel();
        }

        public void UpdateLabel()
        {
            if (worldLabel == null)
                worldLabel = GetComponent<WorldLabel>();

            if (worldLabel == null) return;

            var timeService = ServiceLocator.Resolve<ITimeService>();
            if (timeService == null) return;

            if (timeService.CurrentDay == 0)
            {
                worldLabel.displayName = "Sleep (Begin Day 1)";
            }
            else if (timeService.CurrentPhase != DayPhase.Night)
            {
                worldLabel.displayName = "Sleep (Start Night Phase)";
            }
            else
            {
                if (timeService.IsNightEncounterCleared)
                    worldLabel.displayName = "Sleep (Advance to Next Day)";
                else
                    worldLabel.displayName = "Bed (Monsters Lurking Outside!)";
            }
        }

        public void Interact(GameObject interactor)
        {
            if (_isSleeping || UIModalHelper.IsSleepTransitionInProgress)
            {
                return;
            }

            var timeService = ServiceLocator.Resolve<ITimeService>();
            if (timeService == null)
            {
                Debug.LogWarning("ITimeService tidak ditemukan via ServiceLocator!");
                return;
            }

            var pc = ResolvePlayerContext(interactor);
            var floatingText = ServiceLocator.Resolve<IFloatingTextService>();

            // 0. Interaction on Day 0 (Arrival Day): Sleep immediately to advance to Day 1 without Night Brawl
            if (timeService.CurrentDay == 0)
            {
                ExecuteDay0Sleep(timeService, interactor);
                return;
            }

            // 1. Interaction before night (Day / Dusk / Dawn): triggers night phase (Night Brawl)
            if (timeService.CurrentPhase != DayPhase.Night)
            {
                var farmingService = ServiceLocator.Resolve<IFarmingService>();
                string cropWarning = null;
                if (farmingService != null)
                {
                    farmingService.HasCropsAboutToRipen(180f, out cropWarning);
                }

                BedSleepConfirmationUI.Show(cropWarning, () =>
                {
                    if (_isSleeping || UIModalHelper.IsSleepTransitionInProgress) return;
                    BeginSleepTransitionLock(ResolvePlayerContext(interactor));
                    _activeSleepCoroutine = StartCoroutine(RoutineDaytimeSleep(timeService, interactor));
                });
                return;
            }

            // 2. Interaction during night:
            // Check whether the enemy wave has been cleared
            if (!timeService.IsNightEncounterCleared)
            {
                Debug.Log("[BedInteractable] Monsters are still lurking outside! Clear the wave first.");
                if (floatingText != null && interactor != null)
                {
                    floatingText.SpawnText(
                        transform.position + Vector3.up * 1.2f,
                        "Monsters are still outside! Clear the wave first.",
                        new Color(1f, 0.4f, 0.4f));
                }
                UpdateLabel();
                return;
            }

            // Clear all active food buffs when the player sleeps (so morning starts buff-free)
            if (interactor != null)
            {
                SafeClearBuffs(interactor);

                // Night complete: restore player HP if PlayerStats component is available.
                SafeHeal(interactor, sleepHealAmount);
            }

            ExecuteNightSleep(timeService, interactor);
        }

        private void ExecuteNightSleep(ITimeService timeService, GameObject interactor)
        {
            if (_isSleeping || UIModalHelper.IsSleepTransitionInProgress) return;
            BeginSleepTransitionLock(ResolvePlayerContext(interactor));

            if (!Application.isPlaying)
            {
                ExecuteNightSleepInstant(timeService, interactor);
                return;
            }

            _activeSleepCoroutine = StartCoroutine(RoutineNightSleep(timeService, interactor));
        }

        private void ExecuteNightSleepInstant(ITimeService timeService, GameObject interactor)
        {
            var pc = ResolvePlayerContext(interactor);
            BeginSleepTransitionLock(pc);

            try
            {
                if (interactor != null)
                {
                    SafeClearBuffs(interactor);
                    SafeHeal(interactor, sleepHealAmount);
                }

                OnBedSleepExecuted?.Invoke();
                timeService.AdvanceToNextDay();
            }
            finally
            {
                EndSleepTransitionLock();
                UpdateLabel();
            }
        }

        private System.Collections.IEnumerator RoutineNightSleep(ITimeService timeService, GameObject interactor)
        {
            var pc = ResolvePlayerContext(interactor);
            BeginSleepTransitionLock(pc);

            try
            {
                // 1. Smooth Fade In to black screen
                var fadeService = ServiceLocator.Resolve<IFadeService>();
                float fadeDuration = 0.5f;
                if (fadeService != null)
                {
                    fadeService.FadeIn(fadeDuration);
                    yield return new WaitForSecondsRealtime(fadeDuration + 0.05f);
                }
                else
                {
                    yield return null;
                }

                // Trigger night-cleared dream sequence strictly during night sleep behind the black curtain
                OnBedSleepExecuted?.Invoke();
                while (ServiceLocator.TryResolve<IStorylineService>(out var storySvc) && storySvc != null && storySvc.IsDreamPlaying)
                {
                    yield return null;
                }

                // 2. Perform day advance behind the black curtain
                if (interactor != null)
                {
                    SafeClearBuffs(interactor);
                    SafeHeal(interactor, sleepHealAmount);
                }

                timeService.AdvanceToNextDay();

                // 3. Smooth Fade Out from black screen back to morning before showing Daily Report
                if (fadeService != null)
                {
                    fadeService.FadeOut(fadeDuration);
                    yield return new WaitForSecondsRealtime(fadeDuration + 0.05f);
                }

                // Optional: Daily report if available
                var dailyReport = ServiceLocator.Resolve<IDailyReportService>();
                if (dailyReport != null)
                {
                    bool reportClosed = false;
                    dailyReport.ShowReport(timeService.CurrentDay - 1, () => reportClosed = true);
                    while (!reportClosed) yield return null;
                }
            }
            finally
            {
                EndSleepTransitionLock();
                UpdateLabel();
            }
        }

        private void ExecuteDay0Sleep(ITimeService timeService, GameObject interactor)
        {
            if (_isSleeping || UIModalHelper.IsSleepTransitionInProgress) return;
            BeginSleepTransitionLock(ResolvePlayerContext(interactor));

            if (!Application.isPlaying)
            {
                ExecuteDay0SleepInstant(timeService, interactor);
                return;
            }

            _activeSleepCoroutine = StartCoroutine(RoutineDay0Sleep(timeService, interactor));
        }

        private void ExecuteDay0SleepInstant(ITimeService timeService, GameObject interactor)
        {
            var pc = ResolvePlayerContext(interactor);
            BeginSleepTransitionLock(pc);

            try
            {
                if (interactor != null)
                {
                    SafeClearBuffs(interactor);
                    SafeHeal(interactor, sleepHealAmount);
                }

                if (ServiceLocator.TryResolve<INarrativeFactBoard>(out var factsInstant) && factsInstant != null)
                {
                    factsInstant.SetFact(NarrativeFactKey.IntroCutsceneCompleted, 1);
                }
                if (ServiceLocator.TryResolve<IStorylineService>(out var storyInstant) && storyInstant != null)
                {
                    storyInstant.RecordBeatTriggered("PROLOGUE");
                }

                timeService.AdvanceToNextDay();

                var playerObj = interactor != null ? interactor : GameObject.FindWithTag("Player");
                if (playerObj != null)
                {
                    SafeEnsureStarterKit(playerObj, 1);
                }
            }
            finally
            {
                EndSleepTransitionLock();
                UpdateLabel();
            }
        }

        private System.Collections.IEnumerator RoutineDay0Sleep(ITimeService timeService, GameObject interactor)
        {
            var pc = ResolvePlayerContext(interactor);
            BeginSleepTransitionLock(pc);

            try
            {
                // 1. Smooth Fade Out to solid black screen (Day 0 arrival sleep never plays night dreams)
                var fadeService = ServiceLocator.Resolve<IFadeService>();
                float fadeDuration = 0.5f;
                if (fadeService != null)
                {
                    fadeService.FadeIn(fadeDuration);
                    yield return new WaitForSecondsRealtime(fadeDuration + 0.05f);
                }
                else
                {
                    yield return null;
                }

                // 2. Perform day advance and health/buff updates behind the black curtain
                if (interactor != null)
                {
                    SafeClearBuffs(interactor);
                    SafeHeal(interactor, sleepHealAmount);
                }

                if (ServiceLocator.TryResolve<INarrativeFactBoard>(out var facts) && facts != null)
                {
                    facts.SetFact(NarrativeFactKey.IntroCutsceneCompleted, 1);
                }
                if (ServiceLocator.TryResolve<IStorylineService>(out var storySvc) && storySvc != null)
                {
                    storySvc.RecordBeatTriggered("PROLOGUE");
                }

                timeService.AdvanceToNextDay();

                // 3. Guarantee Starter Kit on Day 1
                var targetPlayer = interactor != null ? interactor : GameObject.FindWithTag("Player");
                if (targetPlayer != null)
                {
                    SafeEnsureStarterKit(targetPlayer, 1);
                }

                // Small pause behind black screen allowing atmosphere and shadow maps to settle
                yield return new WaitForSecondsRealtime(0.25f);

                // 5. Smooth Fade In from black to reveal the sunlit homestead
                if (fadeService != null)
                {
                    fadeService.FadeOut(fadeDuration);
                    yield return new WaitForSecondsRealtime(fadeDuration + 0.05f);
                }
            }
            finally
            {
                // 6. Release input lock & pause block and update bed interaction label
                EndSleepTransitionLock();
                UpdateLabel();
            }
        }

        private System.Collections.IEnumerator RoutineDaytimeSleep(ITimeService timeService, GameObject interactor)
        {
            var pc = ResolvePlayerContext(interactor);
            BeginSleepTransitionLock(pc);

            try
            {
                // 1. Smooth Fade Out to solid black screen (Early daytime rest never triggers night dreams)
                var fadeService = ServiceLocator.Resolve<IFadeService>();
                float fadeDuration = 0.5f;
                if (fadeService != null)
                {
                    fadeService.FadeIn(fadeDuration);
                    yield return new WaitForSecondsRealtime(fadeDuration + 0.05f);
                }
                else
                {
                    yield return null;
                }

                // 2. Clear buffs and transition to Night phase behind the black screen
                bool isEarlySleepBeforeDusk = timeService is IDuskStateProvider duskProvider
                    ? !duskProvider.IsDuskWarningTriggered
                    : timeService.CurrentHour < 16f;

                if (interactor != null)
                {
                    SafeClearBuffs(interactor);
                    if (isEarlySleepBeforeDusk)
                    {
                        interactor.GetComponent<IPlayerVitalsAction>()?.SetWellRestedActive(true);
                    }
                }

                if (timeService.CurrentHour < 12f)
                {
                    AchievementTelemetryHooks.ReportDaySkippedToNight();
                }
                timeService.StartNightPhase();

                if (isEarlySleepBeforeDusk)
                {
                    var ft = ServiceLocator.Resolve<IFloatingTextService>();
                    ft?.SpawnText(
                        transform.position + Vector3.up * 1.6f,
                        "Well-Rested! (+10% Stamina Regen Wave 1)",
                        new Color(0.4f, 0.95f, 0.75f));
                }

                // Small pause behind black screen allowing lighting and atmosphere to settle
                yield return new WaitForSecondsRealtime(0.25f);

                // 3. Smooth Fade In from black to night
                if (fadeService != null)
                {
                    fadeService.FadeOut(fadeDuration);
                    yield return new WaitForSecondsRealtime(fadeDuration + 0.05f);
                }

                var floatingText = ServiceLocator.Resolve<IFloatingTextService>();
                if (floatingText != null && interactor != null)
                {
                    floatingText.SpawnText(
                        transform.position + Vector3.up * 1.2f,
                        "Nightfall begins! Prepare for battle!",
                        new Color(1f, 0.45f, 0.45f));
                }
            }
            finally
            {
                // 4. Release input lock & pause block and update bed interaction label
                EndSleepTransitionLock();
                UpdateLabel();
            }
        }

        private static void SafeClearBuffs(GameObject target)
        {
            if (target == null) return;
            var buffSvc = target.GetComponent<IBuffStateService>();
            if (buffSvc != null)
            {
                buffSvc.ClearAllBuffs();
            }
            else if (ServiceLocator.TryResolve<IBuffStateService>(out var globalBuffSvc))
            {
                globalBuffSvc.ClearAllBuffs();
            }
        }

        private static void SafeHeal(GameObject target, int amount)
        {
            if (target == null) return;
            target.GetComponent<IPlayerVitalsAction>()?.Heal(amount);
        }

        private static void SafeEnsureStarterKit(GameObject target, int day)
        {
            if (target == null) return;
            target.GetComponent<IStarterKitProvider>()?.EnsureStarterKit(day);
        }
    }
}