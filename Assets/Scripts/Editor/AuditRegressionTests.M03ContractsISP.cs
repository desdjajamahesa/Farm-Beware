using System;
using System.Collections.Generic;
using System.Reflection;
using FarmBeware.Core.Runtime;
using FeaturesAchievements;
using FeaturesRendering.Lighting;
using FeaturesStoryline;
using FeaturesTime;
using NUnit.Framework;
using UnityEngine;

namespace FarmBeware.EditorTests
{
    [TestFixture]
    public class AuditRegressionTests_M03ContractsISP
    {
        private sealed class StorylineCompositeStub : IStorylineService
        {
            public int CurrentChapter => 1;
            public bool HasTriggered(string beatId) => false;
            public bool IsStoryComplete => false;
            public bool IsBlockingDialogueActive => false;
            public bool IsDreamPlaying => false;
            public bool HasCompletedDay100Ending => false;
            public IReadOnlyCollection<string> TriggeredBeatIds => Array.Empty<string>();
            public INarrativeFactBoard FactBoard => null;
            public bool HasJournalEntry(string entryId) => false;
            public int UnlockedJournalCount => 0;
            public void ShowJournal() { }
            public void HideJournal() { }
            public bool IsJournalOpen => false;
            public IReadOnlyCollection<string> UnlockedJournalIds => Array.Empty<string>();
            public IReadOnlyCollection<string> ReadJournalIds => Array.Empty<string>();
            public int UnreadJournalCount => 0;
            public bool HasUnreadJournals => false;
            public void MarkJournalRead(string entryId) { }
            public event Action<string> OnJournalEntryUnlocked { add { } remove { } }
            public event Action<int> OnUnreadJournalCountChanged { add { } remove { } }
            public bool RecordBeatTriggered(string beatId) => false;
            public bool TriggerBeat(string beatId) => false;
            public event Action<string> OnStoryBeatTriggered { add { } remove { } }
            public event Action<int> OnChapterChanged { add { } remove { } }
            public event Action OnStoryCompleted { add { } remove { } }
            public void RestoreState(int chapter, IEnumerable<string> beats, IEnumerable<string> journals, bool isComplete) { }
            public void RestoreState(int chapter, IEnumerable<string> beats, IEnumerable<string> journals, bool isComplete, int[] rawFacts, IList<string> lastPlayedKeys, IList<int> lastPlayedDays) { }
            public void RestoreState(int chapter, IEnumerable<string> beats, IEnumerable<string> journals, bool isComplete, int[] rawFacts, IList<string> lastPlayedKeys, IList<int> lastPlayedDays, IList<string> pendingModalBeatIds) { }
            public void RestoreState(int chapter, IEnumerable<string> beats, IEnumerable<string> journals, bool isComplete, int[] rawFacts, IList<string> lastPlayedKeys, IList<int> lastPlayedDays, IList<string> pendingModalBeatIds, IEnumerable<string> readJournals, bool hasCompletedDay100Ending) { }
            public void SyncAfterSaveLoad(int currentDay, int activeCombatThreats) { }
            public void ExportCooldowns(out List<string> keys, out List<int> days) { keys = new List<string>(); days = new List<int>(); }
            public void ExportPendingModals(out List<string> pendingBeats) { pendingBeats = new List<string>(); }
            public void ResetStorylineState() { }
        }

        private sealed class PlayerContextCompositeStub : IPlayerContext
        {
            public bool IsInputLocked { get; set; }
            public void SetControlLock(bool locked) => IsInputLocked = locked;
            public void AddInputLock(string source) { }
            public void RemoveInputLock(string source) { }
            public void ClearAllInputLocks() { }
            public bool HasInputLock(string source) => false;
            public bool HasLockOtherThan(string excludedSource) => false;
            public Transform Transform => null;
            public void StopMovement() { }
            public void Teleport(Vector3 position, Quaternion rotation) { }
            public void ApplyKnockback(Vector3 direction, float force) { }
            public void ApplyStun(float duration) { }
            public bool IsGodMode => false;
            public int Health => 100;
            public float Stamina => 100f;
            public float Hunger => 100f;
            public float Thirst => 100f;
            public void RestoreStats(int health, float stamina, float hunger, float thirst) { }
            public void PlayAnimation(string triggerName) { }
            public void TriggerPlantAnimation() { }
            public void TriggerWaterAnimation() { }
            public void TriggerHarvestAnimation() { }
            public void CancelFarmAction() { }
            public void UpdateEquipmentVisual(int slotIndex) { }
            public T GetPlayerComponent<T>() where T : class => null;
        }

        private sealed class DayNightCompositeStub : IDayNightTimeService
        {
            public float CurrentHour => 6f;
            public int CurrentHourInt => 6;
            public int CurrentMinuteInt => 0;
            public int CurrentDay => 1;
            public EnvironmentPhase CurrentPhase => EnvironmentPhase.Day;
            public float NormalizedTime => 0.25f;
            public bool IsPaused => false;
            public float DaytimeRemainingSeconds => 1080f;
            public event Action<int> OnHourChanged { add { } remove { } }
            public event Action<int> OnMinuteChanged { add { } remove { } }
            public event Action<EnvironmentPhase> OnTimePhaseChanged { add { } remove { } }
            public event Action OnDuskWarning { add { } remove { } }
            public event Action OnAutoSleepTriggered { add { } remove { } }
            public event Action<int> OnDayChanged { add { } remove { } }
            public event Action<float> OnNormalizedTimeChanged { add { } remove { } }
            public void SetTime(float hour) { }
            public void SetPaused(bool paused) { }
            public void AdvanceHour(float hours) { }
            public void AdvanceToNextDay() { }
        }

        private sealed class AchievementCompositeStub : IAchievementService
        {
            public int TotalCount => 74;
            public int UnlockedCount => 0;
            public int UnclaimedRewardCount => 0;
            public int UnreadCount => 0;
            public bool IsUnlocked(string achievementId) => false;
            public bool IsRewardClaimed(string achievementId) => false;
            public int GetProgress(string achievementId) => 0;
            public bool IsCosmeticUnlocked(string cosmeticId) => false;
            public event Action<string> OnAchievementUnlocked { add { } remove { } }
            public event Action OnAchievementsChanged { add { } remove { } }
            public event Action OnNotificationCountChanged { add { } remove { } }
            public bool TryClaimReward(string achievementId) => false;
            public int TryClaimAllRewards() => 0;
            public void MarkAllRead() { }
            public void ShowAchievements() { }
            public AchievementSavePayload ExportSavePayload() => new AchievementSavePayload();
            public void ImportSavePayload(AchievementSavePayload payload) { }
            public void ResetAchievements() { }
        }

        [Test]
        public void M03_CompositeContracts_InheritAllRoleSubInterfaces()
        {
            AssertCompositeHierarchy(typeof(IStorylineService), typeof(StorylineManager),
                typeof(IStorylineQuery), typeof(IStorylineJournalService), typeof(IStorylineDispatcher), typeof(IStorylinePersistence));

            AssertCompositeHierarchy(typeof(IPlayerContext), typeof(PlayerControl),
                typeof(IPlayerInputLockService), typeof(IPlayerLocomotionService), typeof(IPlayerVitalsSnapshot), typeof(IPlayerActionFeedback));

            AssertCompositeHierarchy(typeof(IDayNightTimeService), typeof(DayNightTimeManager),
                typeof(IDayNightClockReader), typeof(IDayNightClockEvents), typeof(IDayNightClockController));

            AssertCompositeHierarchy(typeof(IAchievementService), typeof(AchievementManager),
                typeof(IAchievementQuery), typeof(IAchievementRewardActions), typeof(IAchievementPersistence));
        }

        [Test]
        public void M03_ServiceLocator_ResolvesAndUnregistersSubInterfacesConsistently()
        {
            VerifyCompositeRoundTrip<IStorylineService>(
                new StorylineCompositeStub(),
                () => Assert.AreSame(ServiceLocator.Get<IStorylineService>(), ServiceLocator.Get<IStorylineQuery>()),
                () =>
                {
                    Assert.IsTrue(ServiceLocator.TryGet<IStorylineJournalService>(out var j));
                    Assert.IsTrue(ServiceLocator.TryGet<IStorylineDispatcher>(out var d));
                    Assert.IsTrue(ServiceLocator.TryGet<IStorylinePersistence>(out var p));
                    Assert.AreSame(ServiceLocator.Get<IStorylineService>(), j);
                    Assert.AreSame(ServiceLocator.Get<IStorylineService>(), d);
                    Assert.AreSame(ServiceLocator.Get<IStorylineService>(), p);
                },
                () =>
                {
                    Assert.IsNull(ServiceLocator.Get<IStorylineQuery>());
                    Assert.IsFalse(ServiceLocator.TryGet<IStorylineJournalService>(out _));
                    Assert.IsFalse(ServiceLocator.TryGet<IStorylineDispatcher>(out _));
                    Assert.IsFalse(ServiceLocator.TryGet<IStorylinePersistence>(out _));
                });

            VerifyCompositeRoundTrip<IPlayerContext>(
                new PlayerContextCompositeStub(),
                () => Assert.AreSame(ServiceLocator.Get<IPlayerContext>(), ServiceLocator.Get<IPlayerInputLockService>()),
                () =>
                {
                    Assert.IsTrue(ServiceLocator.TryGet<IPlayerLocomotionService>(out var l));
                    Assert.IsTrue(ServiceLocator.TryGet<IPlayerVitalsSnapshot>(out var v));
                    Assert.IsTrue(ServiceLocator.TryGet<IPlayerActionFeedback>(out var a));
                    Assert.AreSame(ServiceLocator.Get<IPlayerContext>(), l);
                    Assert.AreSame(ServiceLocator.Get<IPlayerContext>(), v);
                    Assert.AreSame(ServiceLocator.Get<IPlayerContext>(), a);
                },
                () =>
                {
                    Assert.IsNull(ServiceLocator.Get<IPlayerInputLockService>());
                    Assert.IsFalse(ServiceLocator.TryGet<IPlayerLocomotionService>(out _));
                    Assert.IsFalse(ServiceLocator.TryGet<IPlayerVitalsSnapshot>(out _));
                    Assert.IsFalse(ServiceLocator.TryGet<IPlayerActionFeedback>(out _));
                });

            VerifyCompositeRoundTrip<IDayNightTimeService>(
                new DayNightCompositeStub(),
                () => Assert.AreSame(ServiceLocator.Get<IDayNightTimeService>(), ServiceLocator.Get<IDayNightClockReader>()),
                () =>
                {
                    Assert.IsTrue(ServiceLocator.TryGet<IDayNightClockEvents>(out var e));
                    Assert.IsTrue(ServiceLocator.TryGet<IDayNightClockController>(out var c));
                    Assert.AreSame(ServiceLocator.Get<IDayNightTimeService>(), e);
                    Assert.AreSame(ServiceLocator.Get<IDayNightTimeService>(), c);
                },
                () =>
                {
                    Assert.IsNull(ServiceLocator.Get<IDayNightClockReader>());
                    Assert.IsFalse(ServiceLocator.TryGet<IDayNightClockEvents>(out _));
                    Assert.IsFalse(ServiceLocator.TryGet<IDayNightClockController>(out _));
                });

            VerifyCompositeRoundTrip<IAchievementService>(
                new AchievementCompositeStub(),
                () => Assert.AreSame(ServiceLocator.Get<IAchievementService>(), ServiceLocator.Get<IAchievementQuery>()),
                () =>
                {
                    Assert.IsTrue(ServiceLocator.TryGet<IAchievementRewardActions>(out var r));
                    Assert.IsTrue(ServiceLocator.TryGet<IAchievementPersistence>(out var p));
                    Assert.AreSame(ServiceLocator.Get<IAchievementService>(), r);
                    Assert.AreSame(ServiceLocator.Get<IAchievementService>(), p);
                },
                () =>
                {
                    Assert.IsNull(ServiceLocator.Get<IAchievementQuery>());
                    Assert.IsFalse(ServiceLocator.TryGet<IAchievementRewardActions>(out _));
                    Assert.IsFalse(ServiceLocator.TryGet<IAchievementPersistence>(out _));
                });
        }

        [Test]
        public void M03_SavePayloads_PreserveJsonUtilitySerializableFields()
        {
            Assert.IsTrue(typeof(QuestSavePayload).IsSerializable, "QuestSavePayload must remain [Serializable].");
            Assert.IsTrue(typeof(AchievementSavePayload).IsSerializable, "AchievementSavePayload must remain [Serializable].");

            string[] questFields = { "activeQuestId", "currentStage", "activeStoryObjectives" };
            for (int i = 0; i < questFields.Length; i++)
            {
                Assert.IsNotNull(
                    typeof(QuestSavePayload).GetField(questFields[i], BindingFlags.Public | BindingFlags.Instance),
                    $"QuestSavePayload missing protected field '{questFields[i]}'.");
            }

            string[] achFields = { "schemaVersion", "entries", "counters", "unlockedCosmetics", "unreadAchievementIds" };
            for (int i = 0; i < achFields.Length; i++)
            {
                Assert.IsNotNull(
                    typeof(AchievementSavePayload).GetField(achFields[i], BindingFlags.Public | BindingFlags.Instance),
                    $"AchievementSavePayload missing protected field '{achFields[i]}'.");
            }
        }

        private static void AssertCompositeHierarchy(Type composite, Type implementer, params Type[] subInterfaces)
        {
            for (int i = 0; i < subInterfaces.Length; i++)
            {
                Type sub = subInterfaces[i];
                Assert.IsTrue(sub.IsAssignableFrom(composite), $"{composite.Name} must inherit {sub.Name}.");
                Assert.IsTrue(sub.IsAssignableFrom(implementer), $"{implementer.Name} must implement {sub.Name}.");
            }
            Assert.IsTrue(composite.IsAssignableFrom(implementer), $"{implementer.Name} must implement {composite.Name}.");
        }

        private static void VerifyCompositeRoundTrip<TComposite>(
            TComposite stub,
            Action assertPrimary,
            Action assertSubs,
            Action assertCleared) where TComposite : class
        {
            TComposite previous = ServiceLocator.Resolve<TComposite>();
            try
            {
                ServiceLocator.Register<TComposite>(stub);
                assertPrimary();
                assertSubs();

                ServiceLocator.Unregister<TComposite>();
                Assert.IsNull(ServiceLocator.Resolve<TComposite>());
                assertCleared();
            }
            finally
            {
                if (previous != null) ServiceLocator.Register<TComposite>(previous);
                else ServiceLocator.Unregister<TComposite>();
            }
        }
    }
}
