using System.Collections.Generic;
using UnityEngine;
using FarmBeware.Core.Runtime;
using FeaturesCombat;
using FeaturesFarming;
using FeaturesSaveSystem.Core;
using FeaturesWorkbench;

namespace FeaturesSaveSystem.Contributors
{
    /// <summary>
    /// Captures and hydrates narrative storyline state, quests, achievements,
    /// and V0.5/V0.6 telemetry reconciliation using narrow M0.3 ISP sub-interfaces.
    /// Executes last (HydrationOrder 600) so Day/Time, combat threats, farmland plots,
    /// and equipment upgrades are already settled before reconciliation.
    /// </summary>
    public sealed class ProgressionSaveContributor : ISaveStateContributor
    {
        public string ContributorId => "Progression";
        public int CaptureOrder => 600;
        public int HydrationOrder => 600;

        public void Capture(GameSaveData data, SaveContributorContext context)
        {
            if (data == null)
            {
                return;
            }

            CaptureStoryline(data);

            if (ServiceLocator.TryResolve<INarrativeObjectiveService>(out var questService) && questService != null)
            {
                data.questPayload = questService.ExportSavePayload();
            }

            IAchievementPersistence achPersist = ResolveAchievementPersistence();
            if (achPersist != null)
            {
                data.achievementPayload = achPersist.ExportSavePayload();
            }
        }

        public void Hydrate(GameSaveData data, SaveContributorContext context)
        {
            if (data == null || context == null)
            {
                return;
            }

            HydrateStoryline(data, context);
            HydrateQuests(data);

            IAchievementPersistence achPersist = ResolveAchievementPersistence();
            if (achPersist != null)
            {
                achPersist.ImportSavePayload(data.achievementPayload);
            }

            ReconcileV06Progress(data, context);
        }

        public void ClearCaches()
        {
        }

        private static IAchievementPersistence ResolveAchievementPersistence()
        {
            if (ServiceLocator.TryResolve<IAchievementPersistence>(out var persist) && persist != null)
            {
                return persist;
            }

            ServiceLocator.TryResolve<IAchievementService>(out var composite);
            return composite;
        }

        private static void CaptureStoryline(GameSaveData data)
        {
            ServiceLocator.TryResolve<IStorylineQuery>(out var storyQuery);
            ServiceLocator.TryResolve<IStorylineJournalService>(out var storyJournal);
            ServiceLocator.TryResolve<IStorylinePersistence>(out var storyPersist);

            if (storyQuery == null || storyJournal == null || storyPersist == null)
            {
                if (ServiceLocator.TryResolve<IStorylineService>(out var composite) && composite != null)
                {
                    if (storyQuery == null) storyQuery = composite;
                    if (storyJournal == null) storyJournal = composite;
                    if (storyPersist == null) storyPersist = composite;
                }
            }

            if (storyQuery != null)
            {
                data.storyChapter = storyQuery.CurrentChapter;
                data.triggeredStoryBeats = new List<string>(storyQuery.TriggeredBeatIds);
                data.isStoryComplete = storyQuery.IsStoryComplete;
                data.hasCompletedDay100Ending = storyQuery.HasCompletedDay100Ending;

                if (storyQuery.FactBoard != null)
                {
                    data.narrativeFacts = new int[(int)NarrativeFactKey.MaxCount];
                    storyQuery.FactBoard.CopyRawFacts(data.narrativeFacts);
                }
            }

            if (storyJournal != null)
            {
                data.unlockedJournalEntries = new List<string>(storyJournal.UnlockedJournalIds);
                data.readJournalIds = new List<string>(storyJournal.ReadJournalIds);
            }

            if (storyPersist != null)
            {
                storyPersist.ExportCooldowns(out data.lastPlayedBeatKeys, out data.lastPlayedDays);
                storyPersist.ExportPendingModals(out data.pendingModalBeatIds);
            }
        }

        private static void HydrateStoryline(GameSaveData data, SaveContributorContext context)
        {
            ServiceLocator.TryResolve<IStorylinePersistence>(out var storyPersist);
            if (storyPersist == null)
            {
                if (ServiceLocator.TryResolve<IStorylineService>(out var composite) && composite != null)
                {
                    storyPersist = composite;
                }
            }

            if (storyPersist == null)
            {
                return;
            }

            storyPersist.RestoreState(
                data.storyChapter,
                data.triggeredStoryBeats ?? new List<string>(),
                data.unlockedJournalEntries ?? new List<string>(),
                data.isStoryComplete,
                data.narrativeFacts,
                data.lastPlayedBeatKeys,
                data.lastPlayedDays,
                data.pendingModalBeatIds,
                data.readJournalIds,
                data.hasCompletedDay100Ending);

            NightBrawlManager brawl = context.ResolveNightBrawl();
            int activeThreats = brawl != null
                ? brawl.ActiveEnemiesCount
                : (data.activeEnemies != null ? data.activeEnemies.Count : 0);

            storyPersist.SyncAfterSaveLoad(data.currentDay, activeThreats);
        }

        private static void HydrateQuests(GameSaveData data)
        {
            if (!ServiceLocator.TryResolve<INarrativeObjectiveService>(out var loadedQuestService) ||
                loadedQuestService == null)
            {
                return;
            }

            bool isEmptyLegacyPayload = data.questPayload == null ||
                (string.IsNullOrEmpty(data.questPayload.activeQuestId) &&
                 data.questPayload.currentStage == 0 &&
                 data.questPayload.plantedCount == 0 &&
                 data.questPayload.wateredCount == 0 &&
                 !data.questPayload.isCompleted &&
                 (data.questPayload.activeStoryObjectives == null || data.questPayload.activeStoryObjectives.Count == 0));

            if (isEmptyLegacyPayload)
            {
                if (loadedQuestService is IResettableQuestService resettableQuests)
                {
                    resettableQuests.ResetQuests();
                }
            }
            else
            {
                loadedQuestService.ImportSavePayload(data.questPayload);
            }
        }

        private static void ReconcileV06Progress(GameSaveData data, SaveContributorContext context)
        {
            FarmlandExpansionManager expansion = context.ResolveFarmlandExpansion();
            int reconciledPlots = expansion != null
                ? expansion.UnlockedPlotCount
                : Mathf.Max(6, data.unlockedFarmlandPlots);
            AchievementTelemetryHooks.ReportFarmlandPlotsExpanded(reconciledPlots);

            PlayerWeaponUpgradeState wu = context.ResolveWeaponUpgradeState();
            PlayerArmorUpgradeState au = context.ResolveArmorUpgradeState();
            if (wu == null && au == null)
            {
                return;
            }

            int armorPieces = au != null ? au.GetAggregatedArmorStats().EquippedArmorPieceCount : 0;
            AchievementTelemetryHooks.ReportEquipmentSnapshot(
                wu != null ? wu.weaponLevel : 1,
                au != null ? au.armorLevel : 1,
                armorPieces,
                wu != null ? (int)wu.activeSpecialization : 0,
                wu != null ? wu.specializationNodeLevel : 0,
                wu != null && (wu.hasEverUnlockedSweetPotato || wu.sweetPotatoPathUnlocked),
                wu != null && (wu.hasEverUnlockedTaro || wu.taroPathUnlocked),
                wu != null && (wu.hasEverUnlockedCorn || wu.cornPathUnlocked),
                goldSpent: 0);
        }
    }
}
