using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using FarmBeware.Core.Runtime;
using FeaturesAchievements;
using FeaturesAchievements.Core;
using FeaturesAchievements.UI;
using FeaturesEconomy;
using FeaturesFarming;
using FeaturesInteraction;
using FeaturesSaveSystem;
using FeaturesWorkbench;
using FeaturesWorkbench.Core;
using FeaturesWorkbench.UI;
using Object = UnityEngine.Object;

namespace FarmBeware.EditorTests
{
    public static partial class GameplayAndHUDTests
    {
        private sealed class TestV06TimeStub : ITimeService
        {
            public int CurrentDay { get; set; } = 1;
            public float TimeOfDay { get; set; } = 14f;
            public float CurrentHour { get; set; } = 14f;
            public DayPhase CurrentPhase { get; set; } = DayPhase.Day;
            public bool IsNight { get; set; }
            public bool IsNightEncounterCleared { get; set; }
            public bool UseContinuousTime { get; set; } = true;
            public event Action<int> OnMinuteChanged { add { } remove { } }
            public event Action<int, DayPhase> OnPhaseChanged { add { } remove { } }
            public event Action<int> OnDayChanged { add { } remove { } }
            public void StartNightPhase() { CurrentPhase = DayPhase.Night; IsNight = true; }
            public void AdvanceToNextDay() { CurrentDay++; CurrentPhase = DayPhase.Day; IsNight = false; }
        }

        private sealed class TestV06CutsceneStub : ICutsceneService
        {
            public bool IsCutscenePlaying { get; set; }
            public bool IsBossFocusActive { get; set; }
            public event Action OnCutsceneStarted { add { } remove { } }
            public event Action OnCutsceneEnded { add { } remove { } }
            public void PlayCutscene(CutsceneId cutsceneId, Action onComplete = null) => onComplete?.Invoke();
            public void PlayOpeningCutscene(Action onComplete = null) => onComplete?.Invoke();
            public void PlayNight1Cutscene(Action onComplete = null) => onComplete?.Invoke();
            public void SkipCurrentCutscene() { IsCutscenePlaying = false; IsBossFocusActive = false; }
        }

        private sealed class TestV06TrophyStub : ITrophyService
        {
            public bool IsInTrophyMode { get; set; }
        }

        private sealed class TestV06FactBoardStub : INarrativeFactBoard
        {
            private readonly int[] _facts = new int[(int)NarrativeFactKey.MaxCount];
            public event Action<NarrativeFactKey, int> OnFactChanged;

            public int GetFact(NarrativeFactKey key) => _facts[(int)key];

            public void SetFact(NarrativeFactKey key, int value)
            {
                _facts[(int)key] = value;
                OnFactChanged?.Invoke(key, value);
            }

            public void AddFact(NarrativeFactKey key, int delta) => SetFact(key, _facts[(int)key] + delta);
            public void MaxFact(NarrativeFactKey key, int candidate) => SetFact(key, Math.Max(_facts[(int)key], candidate));
            public bool EvaluateConditions(ReadOnlySpan<NarrativeFactCondition> conditions, out int specificityScore) { specificityScore = 0; return true; }
            public void ApplyMutation(NarrativeFactMutation mutation) { }
            public void CopyRawFacts(int[] destination) { if (destination != null) Array.Copy(_facts, destination, Math.Min(_facts.Length, destination.Length)); }
            public void LoadRawFacts(int[] source) { if (source != null) Array.Copy(source, _facts, Math.Min(_facts.Length, source.Length)); }
            public void ResetFacts() => Array.Clear(_facts, 0, _facts.Length);
        }

        private sealed class TestV06StorylineStub : IStorylineService
        {
            public int CurrentChapter => 1;
            public int UnlockedJournalCount => 0;
            public bool IsStoryComplete => false;
            public bool IsJournalOpen => false;
            public bool IsBlockingDialogueActive => false;
            public bool IsDreamPlaying => false;
            public bool HasCompletedDay100Ending => false;
            public IReadOnlyCollection<string> TriggeredBeatIds => Array.Empty<string>();
            public IReadOnlyCollection<string> UnlockedJournalIds => Array.Empty<string>();
            public IReadOnlyCollection<string> ReadJournalIds => Array.Empty<string>();
            public int UnreadJournalCount { get; set; } = 2;
            public bool HasUnreadJournals => UnreadJournalCount > 0;
            public INarrativeFactBoard FactBoard => null;
            public event Action<string> OnStoryBeatTriggered { add { } remove { } }
            public event Action<string> OnJournalEntryUnlocked { add { } remove { } }
            public event Action<int> OnUnreadJournalCountChanged { add { } remove { } }
            public event Action<int> OnChapterChanged { add { } remove { } }
            public event Action OnStoryCompleted { add { } remove { } }
            public bool HasTriggered(string beatId) => false;
            public bool RecordBeatTriggered(string beatId) => false;
            public bool TriggerBeat(string beatId) => false;
            public bool HasJournalEntry(string entryId) => false;
            public void ShowJournal() { }
            public void HideJournal() { }
            public void MarkJournalRead(string entryId) { }
            public void RestoreState(int chapter, IEnumerable<string> beats, IEnumerable<string> journals, bool isComplete) { }
            public void RestoreState(int chapter, IEnumerable<string> beats, IEnumerable<string> journals, bool isComplete, int[] rawFacts, IList<string> lastPlayedKeys, IList<int> lastPlayedDays) { }
            public void RestoreState(int chapter, IEnumerable<string> beats, IEnumerable<string> journals, bool isComplete, int[] rawFacts, IList<string> lastPlayedKeys, IList<int> lastPlayedDays, IList<string> pendingModalBeatIds) { }
            public void RestoreState(int chapter, IEnumerable<string> beats, IEnumerable<string> journals, bool isComplete, int[] rawFacts, IList<string> lastPlayedKeys, IList<int> lastPlayedDays, IList<string> pendingModalBeatIds, IEnumerable<string> readJournals, bool hasCompletedDay100Ending) { }
            public void SyncAfterSaveLoad(int currentDay, int activeCombatThreats) { }
            public void ExportCooldowns(out List<string> keys, out List<int> days) { keys = new List<string>(); days = new List<int>(); }
            public void ExportPendingModals(out List<string> pendingBeats) { pendingBeats = new List<string>(); }
            public void ResetStorylineState() { }
        }

        private sealed class TestV06ModalStub : IModalWindow
        {
            public bool IsOpen { get; set; }
            public bool CanDismissWithEscape => true;
            public void OpenModal() => IsOpen = true;
            public void CloseModal() => IsOpen = false;
        }

        // Test 137: V0.6 Manual Claim Flow, Backward-Safe V0.5 Save Reconciliation, and Zero Gold-Leak to EconMillionaireFarmer
        internal static bool Test_V06_Achievements_ManualClaim_BackwardSave_And_GoldNoLeak_Audit()
        {
            var prevAchService = ServiceLocator.Resolve<IAchievementService>();
            var prevWalletService = ServiceLocator.Resolve<IWalletService>();
            var prevWalletInst = PlayerWallet.Instance;
            var achInstProp = typeof(AchievementManager).GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
            var prevAchInst = achInstProp?.GetValue(null);

            GameObject walletGo = null;
            GameObject achGo = null;

            try
            {
                walletGo = new GameObject("TestV06_Wallet_137");
                var wallet = walletGo.AddComponent<PlayerWallet>();
                ServiceLocator.Register<IWalletService>(wallet);
                wallet.SetGold(0);

                achInstProp?.SetValue(null, null);
                achGo = new GameObject("TestV06_AchievementManager_137");
                var mgr = achGo.AddComponent<AchievementManager>();
                mgr.EnsureInitialized();
                var svc = ServiceLocator.Resolve<IAchievementService>();

                // 1. Unlock First Harvest (+2k), Green Thumb (+10k), Dedicated Farmer (+2.5k), Master Farmer (+200k + cosmetic),
                //    Sweet Potato Specialist (+2.5k)
                AchievementTelemetryHooks.ReportDayChanged(1);
                AchievementTelemetryHooks.ReportCropHarvested("sweet_potato", 1000, 15f, 10f);

                if (wallet.CurrentGold != 0 ||
                    svc.UnclaimedRewardCount != 5 ||
                    svc.UnreadCount < 5 ||
                    svc.IsCosmeticUnlocked(AchievementDatabase.MasterFarmerCosmeticId))
                {
                    Debug.LogError($"[Test V06-1] Rewards were auto-granted or unread/unclaimed mismatch! Gold={wallet.CurrentGold}, Unclaimed={svc.UnclaimedRewardCount}, Unread={svc.UnreadCount}");
                    return false;
                }

                // 2. Single claim + idempotency + Claim All (also unlocks & claims EconRichFarmer +2.5k when gold crosses 10k)
                if (!svc.TryClaimReward(AchievementIds.FarmFirstHarvest) ||
                    wallet.CurrentGold != 2000 ||
                    svc.TryClaimReward(AchievementIds.FarmFirstHarvest))
                {
                    Debug.LogError($"[Test V06-1] Single manual claim or idempotency failed! Gold={wallet.CurrentGold}");
                    return false;
                }

                int claimedRest = svc.TryClaimAllRewards();
                if (claimedRest != 5 ||
                    wallet.CurrentGold != 219500 ||
                    !svc.IsCosmeticUnlocked(AchievementDatabase.MasterFarmerCosmeticId) ||
                    svc.UnclaimedRewardCount != 0)
                {
                    Debug.LogError($"[Test V06-1] TryClaimAllRewards failed! Claimed={claimedRest}, Gold={wallet.CurrentGold}, Cosmetic={svc.IsCosmeticUnlocked(AchievementDatabase.MasterFarmerCosmeticId)}, Unclaimed={svc.UnclaimedRewardCount}");
                    return false;
                }

                // 3. Zero Gold-Leak into EconMillionaireFarmer
                if (svc.GetProgress(AchievementIds.EconMillionaireFarmer) != 0)
                {
                    Debug.LogError($"[Test V06-1] Achievement reward gold leaked into EconMillionaireFarmer! Progress={svc.GetProgress(AchievementIds.EconMillionaireFarmer)}");
                    return false;
                }

                wallet.AddGold(5000);
                if (svc.GetProgress(AchievementIds.EconMillionaireFarmer) != 5000)
                {
                    Debug.LogError($"[Test V06-1] Normal wallet.AddGold failed to advance EconMillionaireFarmer! Progress={svc.GetProgress(AchievementIds.EconMillionaireFarmer)}");
                    return false;
                }

                // 4. Backward-Safe V0.5 Save Import + End-of-Load Reconciliation
                var legacyPayload = new AchievementSavePayload
                {
                    schemaVersion = 1,
                    unreadAchievementIds = null,
                    counters = new AchievementCountersSaveData
                    {
                        totalCropsHarvested = 10,
                        highestFarmlandPlotsUnlocked = 0 // Simulate missing V0.6 field in old JSON
                    },
                    entries = new List<AchievementSaveEntry>
                    {
                        new AchievementSaveEntry { id = AchievementIds.FarmFirstHarvest, currentProgress = 1, isUnlocked = true, rewardClaimed = true },
                        new AchievementSaveEntry { id = AchievementIds.CombatFirstBlood, currentProgress = 1, isUnlocked = true, rewardClaimed = false }
                    }
                };
                string legacyJson = JsonUtility.ToJson(new GameSaveData { achievementPayload = legacyPayload });
                var deserializedLegacy = JsonUtility.FromJson<GameSaveData>(legacyJson);

                svc.ImportSavePayload(deserializedLegacy.achievementPayload);

                if (!svc.IsRewardClaimed(AchievementIds.FarmFirstHarvest) ||
                    svc.TryClaimReward(AchievementIds.FarmFirstHarvest) ||
                    svc.UnclaimedRewardCount != 1 ||
                    svc.UnreadCount != 0 ||
                    mgr.Engine.Counters.highestFarmlandPlotsUnlocked != 6)
                {
                    Debug.LogError($"[Test V06-1] Legacy V0.5 save import failed defensive guards! Claimed={svc.IsRewardClaimed(AchievementIds.FarmFirstHarvest)}, Unclaimed={svc.UnclaimedRewardCount}, Unread={svc.UnreadCount}, Plots={mgr.Engine.Counters.highestFarmlandPlotsUnlocked}");
                    return false;
                }

                // Reconcile hooks (matching end of SaveSystemManager.ApplyLoadedGameState)
                AchievementTelemetryHooks.ReportFarmlandPlotsExpanded(16);
                AchievementTelemetryHooks.ReportEquipmentSnapshot(10, 10, 5, 1, 6, true, false, false, 0);
                if (!svc.IsUnlocked(AchievementIds.FarmOfDreams) || !svc.IsUnlocked(AchievementIds.UpgradeFullyEquipped))
                {
                    Debug.LogError($"[Test V06-1] Post-load V0.5 reconciliation failed! FarmOfDreams={svc.IsUnlocked(AchievementIds.FarmOfDreams)}, FullyEquipped={svc.IsUnlocked(AchievementIds.UpgradeFullyEquipped)}");
                    return false;
                }

                Debug.Log("✅ Test V06-1: Manual Claim, Zero Gold-Leak, Backward-Safe V0.5 Save, and Post-Load Reconciliation verified.");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[Test V06-1] Exception: {ex.Message}\n{ex.StackTrace}");
                return false;
            }
            finally
            {
                if (achGo != null)
                {
                    achGo.GetComponent<AchievementManager>()?.ReleaseForTests();
                    Object.DestroyImmediate(achGo);
                }
                if (walletGo != null) Object.DestroyImmediate(walletGo);

                achInstProp?.SetValue(null, prevAchInst);
                if (prevAchInst is AchievementManager prevMgr && prevMgr != null) prevMgr.EnsureInitialized();

                typeof(PlayerWallet).GetProperty("Instance", BindingFlags.Public | BindingFlags.Static)?.SetValue(null, prevWalletInst);

                if (prevAchService != null) ServiceLocator.Register<IAchievementService>(prevAchService);
                else ServiceLocator.Unregister<IAchievementService>();

                if (prevWalletService != null) ServiceLocator.Register<IWalletService>(prevWalletService);
                else ServiceLocator.Unregister<IWalletService>();
            }
        }

        // Test 138: V0.6 Rules Hygiene, Per-Doctrine Mastery (No Cross-Pollution), Workbench Switch/Reset UI, Bed <12:00, and Farmland Perfect Timing
        internal static bool Test_V06_Achievements_RulesHygiene_PerDoctrineMastery_And_WorkbenchRespec_Audit()
        {
            var prevAchService = ServiceLocator.Resolve<IAchievementService>();
            var prevWalletService = ServiceLocator.Resolve<IWalletService>();
            var prevTimeService = ServiceLocator.Resolve<ITimeService>();
            var prevFadeService = ServiceLocator.Resolve<IFadeService>();
            var prevWalletInst = PlayerWallet.Instance;
            var prevExpansionInst = FarmlandExpansionManager.Instance;
            var prevWeaponInst = PlayerWeaponUpgradeState.Instance;
            var prevArmorInst = PlayerArmorUpgradeState.Instance;
            var prevWbInst = WorkbenchUI.Instance;
            var achInstProp = typeof(AchievementManager).GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
            var prevAchInst = achInstProp?.GetValue(null);

            var cleanup = new List<GameObject>();
            var createdAssets = new List<Object>();
            GameObject achGo = null;

            try
            {
                achInstProp?.SetValue(null, null);
                achGo = new GameObject("TestV06_AchievementManager_138");
                cleanup.Add(achGo);
                var mgr = achGo.AddComponent<AchievementManager>();
                mgr.EnsureInitialized();
                var svc = ServiceLocator.Resolve<IAchievementService>();

                var walletGo = new GameObject("TestV06_Wallet_138");
                cleanup.Add(walletGo);
                var wallet = walletGo.AddComponent<PlayerWallet>();
                ServiceLocator.Register<IWalletService>(wallet);
                wallet.SetGold(2000000);

                // 1. Setup Player Inventory, Weapon & Armor Upgrade State
                var playerGo = new GameObject("TestV06_Player_138");
                playerGo.tag = "Player";
                cleanup.Add(playerGo);
                var inv = playerGo.AddComponent<InventoryComponent>();
                inv.ResetInventory(24);
                var weaponState = playerGo.AddComponent<PlayerWeaponUpgradeState>();
                var armorState = playerGo.AddComponent<PlayerArmorUpgradeState>();

                var db = Resources.Load<ItemDatabase>("Database/ItemDatabase");
                void AddMat(string id, int count)
                {
                    var item = db?.GetItem(id);
                    if (item != null) inv.AddItem(item, count);
                }

                AddMat("tool_weapon_root_cleaver", 1);
                AddMat(EquipmentUpgradeEvaluator.MatMutatedRoot, 20);
                AddMat(EquipmentUpgradeEvaluator.MatHardenedRoot, 20);
                AddMat(EquipmentUpgradeEvaluator.MatKernelShrapnel, 20);
                AddMat(EquipmentUpgradeEvaluator.MatCyclopsEye, 20);
                AddMat(EquipmentUpgradeEvaluator.MatColossusCore, 20);
                AddMat(EquipmentUpgradeEvaluator.MatCobCore, 20);
                weaponState.totalBossesDefeated = 5;

                // 2. Per-Doctrine Mastery (No Cross-Pollution): SP Node 1 -> Switch Taro -> Taro Node 6
                if (!weaponState.SelectSpecialization(SpecializationPath.SweetPotato, inv))
                {
                    Debug.LogError("[Test V06-2] Failed to select Sweet Potato Node 1!");
                    return false;
                }
                if (svc.GetProgress(AchievementIds.UpgradeSweetPotatoMastery) != 1)
                {
                    Debug.LogError($"[Test V06-2] Expected SP Mastery progress 1, got {svc.GetProgress(AchievementIds.UpgradeSweetPotatoMastery)}");
                    return false;
                }

                if (!weaponState.SwitchSpecialization(SpecializationPath.Taro, inv))
                {
                    Debug.LogError("[Test V06-2] SwitchSpecialization to Taro failed!");
                    return false;
                }
                for (int n = 2; n <= 6; n++)
                {
                    if (!weaponState.UpgradeActiveSpecialization(inv))
                    {
                        Debug.LogError($"[Test V06-2] Failed upgrading Taro node {n}!");
                        return false;
                    }
                }

                if (!svc.IsUnlocked(AchievementIds.UpgradeTaroMastery) ||
                    svc.IsUnlocked(AchievementIds.UpgradeSweetPotatoMastery) ||
                    svc.GetProgress(AchievementIds.UpgradeSweetPotatoMastery) != 1 ||
                    svc.IsUnlocked(AchievementIds.UpgradeCornMastery))
                {
                    Debug.LogError($"[Test V06-2] Cross-pollution detected! Taro={svc.IsUnlocked(AchievementIds.UpgradeTaroMastery)}, SP={svc.GetProgress(AchievementIds.UpgradeSweetPotatoMastery)}/6, Corn={svc.GetProgress(AchievementIds.UpgradeCornMastery)}/6");
                    return false;
                }

                // 3. WorkbenchUI Switch & Reset + SpecConfirmOverlay Cleanup
                var wbGo = new GameObject("TestV06_WorkbenchUI_138");
                cleanup.Add(wbGo);
                var wb = wbGo.AddComponent<WorkbenchUI>();

                typeof(WorkbenchUI).GetMethod("BuildUIHierarchyIfNeeded", BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(wb, null);
                typeof(WorkbenchUI).GetField("playerInventory", BindingFlags.NonPublic | BindingFlags.Instance)?.SetValue(wb, inv);
                typeof(WorkbenchUI).GetField("weaponState", BindingFlags.NonPublic | BindingFlags.Instance)?.SetValue(wb, weaponState);
                typeof(WorkbenchUI).GetField("armorState", BindingFlags.NonPublic | BindingFlags.Instance)?.SetValue(wb, armorState);
                typeof(WorkbenchUI).GetField("inspectedPath", BindingFlags.NonPublic | BindingFlags.Instance)?.SetValue(wb, SpecializationPath.Corn);

                wb.OnClickRequestSwitchSpecialization();
                if (!wb.IsSpecConfirmOpen)
                {
                    Debug.LogError("[Test V06-2] WorkbenchUI SpecConfirmOverlay did not open on Switch request!");
                    return false;
                }

                wb.Close();
                if (wb.IsSpecConfirmOpen)
                {
                    Debug.LogError("[Test V06-2] WorkbenchUI.Close() failed to hide/reset SpecConfirmOverlay!");
                    return false;
                }

                typeof(WorkbenchUI).GetField("inspectedPath", BindingFlags.NonPublic | BindingFlags.Instance)?.SetValue(wb, SpecializationPath.Corn);
                wb.OnClickRequestSwitchSpecialization();
                wb.OnClickConfirmSpecAction();
                if (weaponState.activeSpecialization != SpecializationPath.Corn ||
                    wb.IsSpecConfirmOpen ||
                    !svc.IsUnlocked(AchievementIds.UpgradeTripleThreat))
                {
                    Debug.LogError($"[Test V06-2] WorkbenchUI Switch confirmation failed! Active={weaponState.activeSpecialization}, ConfirmOpen={wb.IsSpecConfirmOpen}, TripleThreat={svc.IsUnlocked(AchievementIds.UpgradeTripleThreat)}");
                    return false;
                }

                wb.OnClickRequestResetSpecialization();
                if (!wb.IsSpecConfirmOpen)
                {
                    Debug.LogError("[Test V06-2] WorkbenchUI SpecConfirmOverlay did not open on Reset request!");
                    return false;
                }
                wb.OnClickConfirmSpecAction();
                if (weaponState.activeSpecialization != SpecializationPath.None || wb.IsSpecConfirmOpen)
                {
                    Debug.LogError($"[Test V06-2] WorkbenchUI Reset confirmation failed! Active={weaponState.activeSpecialization}");
                    return false;
                }

                // 4. UpgradeFirstUpgrade (Weapon-only) & UpgradeFullyEquipped (Lv.10 + Lv.10 + 5 armor slots)
                var eqDummy = ScriptableObject.CreateInstance<EquipmentItemData>();
                eqDummy.itemId = "eq_test_piece";
                eqDummy.setName = "Sweet Potato";
                createdAssets.Add(eqDummy);

                armorState.EquipItem(EquipmentSlotType.Helmet, eqDummy, out _);
                if (!armorState.UpgradeArmor(wallet, inv) || svc.IsUnlocked(AchievementIds.UpgradeFirstUpgrade))
                {
                    Debug.LogError("[Test V06-2] UpgradeFirstUpgrade falsely unlocked on armor-only upgrade!");
                    return false;
                }

                if (!weaponState.UpgradeBaseLevel(inv) || !svc.IsUnlocked(AchievementIds.UpgradeFirstUpgrade))
                {
                    Debug.LogError("[Test V06-2] UpgradeFirstUpgrade did not unlock on weapon upgrade!");
                    return false;
                }

                while (weaponState.weaponLevel < 10) weaponState.UpgradeBaseLevel(inv);
                while (armorState.armorLevel < 10) armorState.UpgradeArmor(wallet, inv);
                armorState.EquipItem(EquipmentSlotType.Chest, eqDummy, out _);
                armorState.EquipItem(EquipmentSlotType.Gloves, eqDummy, out _);
                armorState.EquipItem(EquipmentSlotType.Pants, eqDummy, out _);
                if (svc.IsUnlocked(AchievementIds.UpgradeFullyEquipped))
                {
                    Debug.LogError("[Test V06-2] UpgradeFullyEquipped unlocked prematurely with 4 armor pieces!");
                    return false;
                }

                armorState.EquipItem(EquipmentSlotType.Boots, eqDummy, out _);
                if (!svc.IsUnlocked(AchievementIds.UpgradeFullyEquipped))
                {
                    Debug.LogError("[Test V06-2] UpgradeFullyEquipped failed to unlock after equipping 5th armor slot at Lv.10/Lv.10!");
                    return false;
                }

                // 5. FarmOfDreams (16 plots via FarmlandExpansionManager, NOT 1,000 crops)
                AchievementTelemetryHooks.ReportCropHarvested("corn", 1000, 20f, 10f);
                if (svc.IsUnlocked(AchievementIds.FarmOfDreams))
                {
                    Debug.LogError("[Test V06-2] FarmOfDreams falsely unlocked from 1,000 crops!");
                    return false;
                }

                var expGo = new GameObject("TestV06_FarmlandExpansion_138");
                cleanup.Add(expGo);
                var expansionMgr = expGo.AddComponent<FarmlandExpansionManager>();
                for (int d = 0; d < 5; d++)
                {
                    if (!expansionMgr.TryExpand(wallet))
                    {
                        Debug.LogError($"[Test V06-2] FarmlandExpansionManager.TryExpand failed at deed {d + 1}!");
                        return false;
                    }
                }
                if (!svc.IsUnlocked(AchievementIds.FarmOfDreams))
                {
                    Debug.LogError("[Test V06-2] FarmOfDreams failed to unlock after 5 Land Expansion Deeds (16 plots)!");
                    return false;
                }

                // 6. BossApexHunter reset on player death vs BossHunter lifetime preserved
                AchievementTelemetryHooks.ReportEnemyDefeated("CyclopsTuberMaw", isBoss: true, killedBySpecEffect: false);
                AchievementTelemetryHooks.ReportEnemyDefeated("TaroColossus", isBoss: true, killedBySpecEffect: false);
                AchievementTelemetryHooks.ReportPlayerDied(isDuringNight: true);
                if (svc.GetProgress(AchievementIds.BossApexHunter) != 0 || svc.GetProgress(AchievementIds.BossHunter) != 2)
                {
                    Debug.LogError($"[Test V06-2] BossApexHunter death reset mismatch! Apex={svc.GetProgress(AchievementIds.BossApexHunter)}, Hunter={svc.GetProgress(AchievementIds.BossHunter)}");
                    return false;
                }

                AchievementTelemetryHooks.ReportEnemyDefeated("TheRanger", isBoss: true, killedBySpecEffect: false);
                if (!svc.IsUnlocked(AchievementIds.BossHunter) || svc.IsUnlocked(AchievementIds.BossApexHunter) || svc.GetProgress(AchievementIds.BossApexHunter) != 1)
                {
                    Debug.LogError($"[Test V06-2] BossHunter vs BossApexHunter separation failed! Hunter={svc.IsUnlocked(AchievementIds.BossHunter)}, Apex={svc.GetProgress(AchievementIds.BossApexHunter)}");
                    return false;
                }

                // 7. BedInteractable daytime sleep < 12:00 vs >= 12:00 (Well-Rested window)
                ServiceLocator.Unregister<IFadeService>();
                var timeStub = new TestV06TimeStub();
                ServiceLocator.Register<ITimeService>(timeStub);

                var bedGo = new GameObject("TestV06_Bed_138");
                cleanup.Add(bedGo);
                var bed = bedGo.AddComponent<BedInteractable>();
                var routineMethod = typeof(BedInteractable).GetMethod("RoutineDaytimeSleep", BindingFlags.NonPublic | BindingFlags.Instance);
                if (routineMethod == null)
                {
                    Debug.LogError("[Test V06-2] BedInteractable.RoutineDaytimeSleep method missing!");
                    return false;
                }

                AchievementTelemetryHooks.ReportDayChanged(1);
                AchievementTelemetryHooks.ReportNightSurvived(1, 1);
                if (svc.GetProgress(AchievementIds.SpecialNoRestForTheFarmer) != 1)
                {
                    Debug.LogError("[Test V06-2] NoRestForTheFarmer did not increment to 1 after Night 1!");
                    return false;
                }

                // Afternoon sleep (14:00) for Well-Rested must NOT break streak
                timeStub.CurrentHour = 14f;
                var enum14 = (IEnumerator)routineMethod.Invoke(bed, new object[] { timeStub, playerGo });
                enum14.MoveNext();
                enum14.MoveNext();
                UIModalHelper.RemovePauseMenuBlock("BedSleep");
                if (svc.GetProgress(AchievementIds.SpecialNoRestForTheFarmer) != 1)
                {
                    Debug.LogError($"[Test V06-2] Afternoon Well-Rested sleep at 14:00 reset NoRestForTheFarmer streak! Progress={svc.GetProgress(AchievementIds.SpecialNoRestForTheFarmer)}");
                    return false;
                }

                // Early morning skip (< 12:00, e.g. 09:00) MUST reset streak
                timeStub.CurrentHour = 9f;
                var enum09 = (IEnumerator)routineMethod.Invoke(bed, new object[] { timeStub, playerGo });
                enum09.MoveNext();
                enum09.MoveNext();
                UIModalHelper.RemovePauseMenuBlock("BedSleep");
                if (svc.GetProgress(AchievementIds.SpecialNoRestForTheFarmer) != 0)
                {
                    Debug.LogError($"[Test V06-2] Early sleep at 09:00 failed to reset NoRestForTheFarmer streak! Progress={svc.GetProgress(AchievementIds.SpecialNoRestForTheFarmer)}");
                    return false;
                }

                // 8. FarmlandTile Perfect Timing save/load guard
                var tileGo = new GameObject("TestV06_Tile_138");
                cleanup.Add(tileGo);
                var tile = tileGo.AddComponent<FarmlandTile>();
                var testSeed = ScriptableObject.CreateInstance<SeedItemData>();
                testSeed.itemId = "seed_sweet_potato";
                testSeed.growthDuration = 30f;
                createdAssets.Add(testSeed);

                tile.RestoreCropState(TileState.ReadyToHarvest, testSeed, 1f, 30f, 30f);
                tile.RestorePerfectTimingRemaining(-1f);
                if (tile.RemainingPerfectTimingSeconds >= 0f)
                {
                    Debug.LogError($"[Test V06-2] Old save (-1f) produced active PerfectTimingSeconds={tile.RemainingPerfectTimingSeconds}");
                    return false;
                }

                tile.RestorePerfectTimingRemaining(5f);
                if (tile.RemainingPerfectTimingSeconds <= 0f || tile.RemainingPerfectTimingSeconds > 5.1f)
                {
                    Debug.LogError($"[Test V06-2] Valid 5s PerfectTiming restoration failed! Remaining={tile.RemainingPerfectTimingSeconds}");
                    return false;
                }

                Debug.Log("✅ Test V06-2: Per-Doctrine Mastery (no cross-pollution), WorkbenchUI Switch/Reset + Overlay cleanup, V0.6 Rules Hygiene, Bed <12:00, and Farmland Perfect Timing guard verified.");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[Test V06-2] Exception: {ex.Message}\n{ex.StackTrace}");
                return false;
            }
            finally
            {
                UIModalHelper.RemovePauseMenuBlock("BedSleep");
                UIModalHelper.ClearAllPauseLocks();

                for (int i = 0; i < createdAssets.Count; i++)
                {
                    if (createdAssets[i] != null) Object.DestroyImmediate(createdAssets[i]);
                }

                if (achGo != null)
                {
                    achGo.GetComponent<AchievementManager>()?.ReleaseForTests();
                }

                for (int i = cleanup.Count - 1; i >= 0; i--)
                {
                    if (cleanup[i] != null) Object.DestroyImmediate(cleanup[i]);
                }

                achInstProp?.SetValue(null, prevAchInst);
                if (prevAchInst is AchievementManager prevMgr && prevMgr != null) prevMgr.EnsureInitialized();

                typeof(PlayerWallet).GetProperty("Instance", BindingFlags.Public | BindingFlags.Static)?.SetValue(null, prevWalletInst);
                FarmlandExpansionManager.Instance = prevExpansionInst;
                typeof(PlayerWeaponUpgradeState).GetProperty("Instance", BindingFlags.Public | BindingFlags.Static)?.SetValue(null, prevWeaponInst);
                typeof(PlayerArmorUpgradeState).GetProperty("Instance", BindingFlags.Public | BindingFlags.Static)?.SetValue(null, prevArmorInst);
                typeof(WorkbenchUI).GetProperty("Instance", BindingFlags.Public | BindingFlags.Static)?.SetValue(null, prevWbInst);

                if (prevAchService != null) ServiceLocator.Register<IAchievementService>(prevAchService);
                else ServiceLocator.Unregister<IAchievementService>();

                if (prevWalletService != null) ServiceLocator.Register<IWalletService>(prevWalletService);
                else ServiceLocator.Unregister<IWalletService>();

                if (prevTimeService != null) ServiceLocator.Register<ITimeService>(prevTimeService);
                else ServiceLocator.Unregister<ITimeService>();

                if (prevFadeService != null) ServiceLocator.Register<IFadeService>(prevFadeService);
                else ServiceLocator.Unregister<IFadeService>();
            }
        }

        // Test 139: V0.6 AchievementToastUI Guards & Queue Retention, Single-ESC ModalStack, BossTrophyStrip Bitmask, and MainMenuController PauseSidePanel
        internal static bool Test_V06_AchievementUI_ToastGuards_SingleEsc_BossTrophyStrip_And_PauseSidePanel_Audit()
        {
            var prevAchService = ServiceLocator.Resolve<IAchievementService>();
            var prevCutsceneService = ServiceLocator.Resolve<ICutsceneService>();
            var prevTrophyService = ServiceLocator.Resolve<ITrophyService>();
            var prevFactBoard = ServiceLocator.Resolve<INarrativeFactBoard>();
            var prevStoryService = ServiceLocator.Resolve<IStorylineService>();

            var achInstProp = typeof(AchievementManager).GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
            var prevAchInst = achInstProp?.GetValue(null);
            var uiInstField = typeof(AchievementsUI).GetField("_instance", BindingFlags.NonPublic | BindingFlags.Static);
            var toastInstField = typeof(AchievementToastUI).GetField("_instance", BindingFlags.NonPublic | BindingFlags.Static);
            var prevUiInst = uiInstField?.GetValue(null);
            var prevToastInst = toastInstField?.GetValue(null);

            var cleanup = new List<GameObject>();
            var renamedPanels = new List<(Transform tr, string origName)>();
            GameObject uiCanvasGO = null;
            bool createdCanvas = false;
            bool prevCanvasActive = true;
            GameObject achGo = null;
            Sprite dummyPlankSprite = null;
            Texture2D dummyTex = null;

            try
            {
                // 1. Setup Canvas & preserve pre-existing Achievement panels
                var resolvedCanvas = CanvasHelper.ResolveMainUICanvas();
                uiCanvasGO = resolvedCanvas != null ? resolvedCanvas.gameObject : GameObject.Find("UI_Canvas");
                if (uiCanvasGO == null)
                {
                    uiCanvasGO = new GameObject("UI_Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                    uiCanvasGO.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
                    createdCanvas = true;
                    cleanup.Add(uiCanvasGO);
                }
                else
                {
                    prevCanvasActive = uiCanvasGO.activeSelf;
                    if (!prevCanvasActive) uiCanvasGO.SetActive(true);
                }

                string[] panelNames = { "Panel_Achievements", "Panel_AchievementToast" };
                foreach (var pName in panelNames)
                {
                    var pre = uiCanvasGO.transform.Find(pName);
                    if (pre != null)
                    {
                        renamedPanels.Add((pre, pName));
                        pre.name = "__PreExisting_" + pName;
                    }
                }

                // 2. Register Stubs + Isolated AchievementManager + UIs
                var cutsceneStub = new TestV06CutsceneStub();
                var trophyStub = new TestV06TrophyStub();
                var factStub = new TestV06FactBoardStub();
                var storyStub = new TestV06StorylineStub();
                ServiceLocator.Register<ICutsceneService>(cutsceneStub);
                ServiceLocator.Register<ITrophyService>(trophyStub);
                ServiceLocator.Register<INarrativeFactBoard>(factStub);
                ServiceLocator.Register<IStorylineService>(storyStub);

                achInstProp?.SetValue(null, null);
                achGo = new GameObject("TestV06_AchievementManager_139");
                cleanup.Add(achGo);
                var mgr = achGo.AddComponent<AchievementManager>();
                mgr.EnsureInitialized();

                toastInstField?.SetValue(null, null);
                var toastGo = new GameObject("TestV06_AchievementToastUI_139");
                cleanup.Add(toastGo);
                var toastUi = toastGo.AddComponent<AchievementToastUI>();
                toastUi.EnsureUIHierarchy();
                toastUi.SubscribeService();

                uiInstField?.SetValue(null, null);
                var modalGo = new GameObject("TestV06_AchievementsUI_139");
                cleanup.Add(modalGo);
                var modalUi = modalGo.AddComponent<AchievementsUI>();
                modalUi.EnsureUIHierarchy();

                var toastPanel = uiCanvasGO.transform.Find("Panel_AchievementToast")?.gameObject;
                var modalPanel = uiCanvasGO.transform.Find("Panel_Achievements")?.gameObject;
                if (toastPanel != null) cleanup.Add(toastPanel);
                if (modalPanel != null) cleanup.Add(modalPanel);

                // 3. Toast Layering, ICutsceneSuppressibleHud, FIFO Queue Retention & Click Guards
                if (toastUi.SortingOrder != 720 || !(toastUi is ICutsceneSuppressibleHud suppressible))
                {
                    Debug.LogError($"[Test V06-3] Toast sortingOrder ({toastUi.SortingOrder}) != 720 or missing ICutsceneSuppressibleHud!");
                    return false;
                }

                AchievementTelemetryHooks.ReportCropHarvested("sweet_potato", 1, 2f, 6.5f); // Unlocks 3 items (1 showing, 2 queued)
                if (!toastUi.IsShowing || toastUi.QueuedCount < 2)
                {
                    Debug.LogError($"[Test V06-3] Initial toast queue check failed! Showing={toastUi.IsShowing}, Queued={toastUi.QueuedCount}");
                    return false;
                }

                cutsceneStub.IsCutscenePlaying = true;
                suppressible.SnapHidden();
                toastUi.SimulateToast(0.5f);
                AchievementTelemetryHooks.ReportCropHarvested("taro", 49, 20f, 10f); // Enqueue 4th during cutscene
                if (toastUi.IsShowing || toastPanel.activeSelf || toastUi.QueuedCount < 3 || AchievementToastUI.CanOpenFromToast())
                {
                    Debug.LogError($"[Test V06-3] Cutscene suppression or queue retention failed! Showing={toastUi.IsShowing}, Active={toastPanel.activeSelf}, Queued={toastUi.QueuedCount}, CanOpen={AchievementToastUI.CanOpenFromToast()}");
                    return false;
                }

                cutsceneStub.IsCutscenePlaying = false;
                cutsceneStub.IsBossFocusActive = true;
                if (AchievementToastUI.CanOpenFromToast())
                {
                    Debug.LogError("[Test V06-3] CanOpenFromToast allowed click during BossFocusActive!");
                    return false;
                }
                cutsceneStub.IsBossFocusActive = false;

                toastUi.SimulateToast(0.1f);
                if (!toastUi.IsShowing || !toastPanel.activeSelf)
                {
                    Debug.LogError("[Test V06-3] Suppressed toast failed to resume after cutscene ended!");
                    return false;
                }

                trophyStub.IsInTrophyMode = true;
                if (AchievementToastUI.CanOpenFromToast())
                {
                    Debug.LogError("[Test V06-3] CanOpenFromToast allowed click during TrophyMode!");
                    return false;
                }
                trophyStub.IsInTrophyMode = false;

                // 4. Single-ESC via ModalStackManager (zero double-close on lower modal)
                var lowerModal = new TestV06ModalStub { IsOpen = true };
                ModalStackManager.Instance.Clear();
                ModalStackManager.Instance.Push(lowerModal);

                if (AchievementToastUI.CanOpenFromToast())
                {
                    Debug.LogError("[Test V06-3] CanOpenFromToast allowed click while ModalStack had active modal!");
                    return false;
                }

                modalUi.OpenAchievements();
                if (!modalUi.IsOpen || ModalStackManager.Instance.OpenModalCount != 2)
                {
                    Debug.LogError($"[Test V06-3] ModalStack did not stack AchievementsUI on top! Count={ModalStackManager.Instance.OpenModalCount}");
                    return false;
                }

                ModalStackManager.Instance.Pop();
                if (modalUi.IsOpen || !lowerModal.IsOpen || ModalStackManager.Instance.OpenModalCount != 1 || UIModalHelper.LastFrameUIPanelClosed != Time.frameCount)
                {
                    Debug.LogError($"[Test V06-3] Single-ESC Pop caused double-close or missed LastFrameUIPanelClosed! AchOpen={modalUi.IsOpen}, LowerOpen={lowerModal.IsOpen}, Stack={ModalStackManager.Instance.OpenModalCount}");
                    return false;
                }
                ModalStackManager.Instance.Clear();

                // 5. BossTrophyStrip synced with INarrativeFactBoard.TrophyUnlockedBitmask
                factStub.SetFact(NarrativeFactKey.TrophyUnlockedBitmask, 1 | 4); // Cyclops + Ranger
                modalUi.OpenAchievements();
                modalUi.SetCategoryFilter(AchievementCategory.Boss);
                if (!modalUi.IsBossTrophyStripVisible ||
                    !modalUi.BossTrophyStripText.Contains("2 / 3") ||
                    !modalUi.BossTrophyStripText.Contains("Cyclops") ||
                    !modalUi.BossTrophyStripText.Contains("The Ranger"))
                {
                    Debug.LogError($"[Test V06-3] BossTrophyStrip bitmask sync failed! Visible={modalUi.IsBossTrophyStripVisible}, Text='{modalUi.BossTrophyStripText}'");
                    return false;
                }

                modalUi.SetCategoryFilter(AchievementCategory.Farming);
                if (modalUi.IsBossTrophyStripVisible)
                {
                    Debug.LogError("[Test V06-3] BossTrophyStrip visible on Farming tab!");
                    return false;
                }
                modalUi.CloseAchievements();

                // 6. MainMenuController PauseSidePanel (WoodenBoardStyle, Btn_Journal & Btn_Achievements, LIFO)
                var menuCanvasGo = new GameObject("TestV06_MenuRoot_139", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
                cleanup.Add(menuCanvasGo);
                var mainMenuPanel = new GameObject("MainMenuPanel", typeof(RectTransform), typeof(Image));
                mainMenuPanel.transform.SetParent(menuCanvasGo.transform, false);

                dummyTex = new Texture2D(4, 4);
                dummyPlankSprite = Sprite.Create(dummyTex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));
                dummyPlankSprite.name = "Btn_Setting_Plank";

                var settingsBtnGo = new GameObject("SettingsButton", typeof(RectTransform), typeof(Image), typeof(Button));
                settingsBtnGo.transform.SetParent(mainMenuPanel.transform, false);
                settingsBtnGo.GetComponent<Image>().sprite = dummyPlankSprite;

                var titleGo = new GameObject("GameTitle", typeof(RectTransform), typeof(TextMeshProUGUI));
                titleGo.transform.SetParent(menuCanvasGo.transform, false);

                var menuCtrl = menuCanvasGo.AddComponent<MainMenuController>();
                typeof(MainMenuController).GetMethod("Awake", BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(menuCtrl, null);

                menuCtrl.ShowMenu(isPause: true);
                var sidePanel = mainMenuPanel.transform.Find("PauseSidePanel")?.gameObject;
                var btnJournal = sidePanel?.transform.Find("Btn_Journal")?.GetComponent<Button>();
                var btnAchievements = sidePanel?.transform.Find("Btn_Achievements")?.GetComponent<Button>();
                var btnAchLabel = btnAchievements?.GetComponentInChildren<TextMeshProUGUI>(true);

                if (sidePanel == null || !sidePanel.activeSelf ||
                    btnJournal == null || btnAchievements == null ||
                    btnJournal.GetComponent<Image>().sprite == dummyPlankSprite ||
                    btnAchievements.GetComponent<Image>().sprite == dummyPlankSprite ||
                    btnAchLabel == null || !btnAchLabel.text.Contains("CLAIM"))
                {
                    Debug.LogError($"[Test V06-3] PauseSidePanel structure/styling/badge check failed! SidePanel={sidePanel != null}, Active={sidePanel?.activeSelf}, AchLabel='{btnAchLabel?.text}'");
                    return false;
                }

                // LIFO OnAchievementsClicked -> ResumeGame() -> ShowAchievements()
                menuCtrl.OnAchievementsClicked();
                if (menuCtrl.IsMenuActive || sidePanel.activeSelf || !modalUi.IsOpen)
                {
                    Debug.LogError($"[Test V06-3] OnAchievementsClicked LIFO failed! MenuActive={menuCtrl.IsMenuActive}, SidePanelActive={sidePanel.activeSelf}, AchOpen={modalUi.IsOpen}");
                    return false;
                }
                modalUi.CloseAchievements();

                // MainMenu mode (isPause == false) must keep PauseSidePanel hidden
                menuCtrl.ShowMenu(isPause: false);
                if (sidePanel.activeSelf)
                {
                    Debug.LogError("[Test V06-3] PauseSidePanel remained visible in Main Menu (isPause=false)!");
                    return false;
                }

                Debug.Log("✅ Test V06-3: AchievementToastUI (720 + suppression + guards), Single-ESC ModalStack, BossTrophyStrip, and PauseSidePanel LIFO verified.");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[Test V06-3] Exception: {ex.Message}\n{ex.StackTrace}");
                return false;
            }
            finally
            {
                UIModalHelper.ClearAllPauseLocks();
                UIModalHelper.ClearAllPauseMenuBlocks();
                UIModalHelper.IsSaveUIOpen = false;
                if (ModalStackManager.HasInstance && ModalStackManager.Instance != null)
                {
                    ModalStackManager.Instance.Clear();
                }

                if (achGo != null)
                {
                    achGo.GetComponent<AchievementManager>()?.ReleaseForTests();
                }

                for (int i = cleanup.Count - 1; i >= 0; i--)
                {
                    if (cleanup[i] != null) Object.DestroyImmediate(cleanup[i]);
                }

                if (dummyPlankSprite != null) Object.DestroyImmediate(dummyPlankSprite);
                if (dummyTex != null) Object.DestroyImmediate(dummyTex);

                for (int i = 0; i < renamedPanels.Count; i++)
                {
                    if (renamedPanels[i].tr != null) renamedPanels[i].tr.name = renamedPanels[i].origName;
                }

                if (!createdCanvas && uiCanvasGO != null && !prevCanvasActive)
                {
                    uiCanvasGO.SetActive(false);
                }

                uiInstField?.SetValue(null, prevUiInst);
                toastInstField?.SetValue(null, prevToastInst);
                achInstProp?.SetValue(null, prevAchInst);
                if (prevAchInst is AchievementManager prevMgr && prevMgr != null) prevMgr.EnsureInitialized();

                if (prevAchService != null) ServiceLocator.Register<IAchievementService>(prevAchService);
                else ServiceLocator.Unregister<IAchievementService>();

                if (prevCutsceneService != null) ServiceLocator.Register<ICutsceneService>(prevCutsceneService);
                else ServiceLocator.Unregister<ICutsceneService>();

                if (prevTrophyService != null) ServiceLocator.Register<ITrophyService>(prevTrophyService);
                else ServiceLocator.Unregister<ITrophyService>();

                if (prevFactBoard != null) ServiceLocator.Register<INarrativeFactBoard>(prevFactBoard);
                else ServiceLocator.Unregister<INarrativeFactBoard>();

                if (prevStoryService != null) ServiceLocator.Register<IStorylineService>(prevStoryService);
                else ServiceLocator.Unregister<IStorylineService>();
            }
        }
    }
}
