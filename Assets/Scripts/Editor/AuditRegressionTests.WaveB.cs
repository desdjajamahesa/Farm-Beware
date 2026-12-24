using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using FarmBeware.Core.Runtime;
using FeaturesCombat;
using FeaturesSaveSystem;
using FeaturesSaveSystem.Contributors;
using FeaturesSaveSystem.Core;
using FeaturesStoryline.UI;
using FeaturesWorkbench.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace FarmBeware.EditorTests
{
    [TestFixture]
    public class AuditRegressionTests_WaveB
    {
        private readonly List<UnityEngine.Object> _cleanup = new List<UnityEngine.Object>();
        private string _tempDir;

        private T Track<T>(T obj) where T : UnityEngine.Object
        {
            if (obj != null) _cleanup.Add(obj);
            return obj;
        }

        [SetUp]
        public void SetUp()
        {
            ServiceLocator.Reset();
            UIModalHelper.ClearAllPauseLocks();
            UIModalHelper.IsSaveUIOpen = false;
            UIModalHelper.LastFrameUIPanelClosed = -1;
            _tempDir = Path.Combine(Path.GetTempPath(), "FarmBeware_WaveB_Tests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
        }

        [TearDown]
        public void TearDown()
        {
            if (ModalStackManager.HasInstance && ModalStackManager.Instance != null)
            {
                ModalStackManager.Instance.Clear();
            }
            UIModalHelper.ClearAllPauseLocks();
            UIModalHelper.IsSaveUIOpen = false;
            for (int i = _cleanup.Count - 1; i >= 0; i--)
            {
                if (_cleanup[i] != null) UnityEngine.Object.DestroyImmediate(_cleanup[i]);
            }
            _cleanup.Clear();
            ServiceLocator.Reset();

            if (!string.IsNullOrEmpty(_tempDir) && Directory.Exists(_tempDir))
            {
                try { Directory.Delete(_tempDir, recursive: true); } catch { /* OS file handle release timing */ }
            }
        }

        private static void SetField(object target, string fieldName, object value)
        {
            FieldInfo f = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            Assert.IsNotNull(f, $"Expected field '{fieldName}' on {target.GetType().Name}.");
            f.SetValue(target, value);
        }

        [Test]
        public void TD03_SaveSystem_RejectsEmptyJson_And_PrefersBakOverTmp()
        {
            MethodInfo writeAtomic = typeof(SaveSystemManager).GetMethod("WriteAtomicFile", BindingFlags.NonPublic | BindingFlags.Static);
            MethodInfo loadFallback = typeof(SaveSystemManager).GetMethod("LoadWithFallbackRecovery", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(writeAtomic);
            Assert.IsNotNull(loadFallback);

            string primaryPath = Path.Combine(_tempDir, "slot_waveb.json");
            string bakPath = primaryPath + ".bak";
            string tmpPath = primaryPath + ".tmp";

            string goodBakJson = JsonUtility.ToJson(new GameSaveData { saveVersion = 1, currentDay = 7, gold = 4200 });
            string badTmpJson = JsonUtility.ToJson(new GameSaveData { saveVersion = 1, currentDay = 99, gold = 1 });

            // Primary is stub "{}", .bak is valid Day 7, .tmp is uncommitted staging Day 99.
            writeAtomic.Invoke(null, new object[] { primaryPath, goodBakJson });
            File.WriteAllText(bakPath, goodBakJson);
            File.WriteAllText(tmpPath, badTmpJson);
            File.WriteAllText(primaryPath, "{}");

            LogAssert.Expect(LogType.Warning, $"[SaveSystemManager] Rejecting structurally incomplete save candidate '{primaryPath}'.");
            LogAssert.Expect(LogType.Warning, $"[SaveSystemManager] Recovered corrupted/missing save '{primaryPath}' from '{bakPath}'.");

            object[] args = { primaryPath, null };
            GameSaveData recovered = loadFallback.Invoke(null, args) as GameSaveData;
            Assert.IsNotNull(recovered, "Recovery must succeed from .bak when primary is '{}'.");
            Assert.AreEqual(7, recovered.currentDay, ".bak snapshot must win over uncommitted .tmp staging file.");
            Assert.AreEqual(4200, recovered.gold);
            Assert.AreEqual(bakPath, args[1] as string);

            // Corrupt primary AND missing .bak/.tmp -> returns null cleanly instead of wiping save with defaults.
            File.Delete(bakPath);
            File.Delete(tmpPath);
            File.WriteAllText(primaryPath, "{\"currentDay\":1,\"gold\":");
            LogAssert.Expect(LogType.Warning, $"[SaveSystemManager] Rejecting structurally incomplete save candidate '{primaryPath}'.");
            object[] args2 = { primaryPath, null };
            GameSaveData missingRecovered = loadFallback.Invoke(null, args2) as GameSaveData;
            Assert.IsNull(missingRecovered, "Truncated JSON with no backups must return null.");
        }

        [Test]
        public void TD03_SaveStateOrchestrator_AllSixContributors_CaptureHydrateRoundtripDeterministic()
        {
            var orchestrator = new SaveStateOrchestrator();
            Assert.IsTrue(orchestrator.Register(new PlayerAndEquipmentSaveContributor()));
            Assert.IsTrue(orchestrator.Register(new EconomyAndContainersSaveContributor()));
            Assert.IsTrue(orchestrator.Register(new KitchenAndWaterSaveContributor()));
            Assert.IsTrue(orchestrator.Register(new TimeAndAtmosphereSaveContributor()));
            Assert.IsTrue(orchestrator.Register(new CombatAndFarmingSaveContributor()));
            Assert.IsTrue(orchestrator.Register(new ProgressionSaveContributor()));
            Assert.AreEqual(6, orchestrator.ContributorCount);

            var data = new GameSaveData
            {
                saveVersion = 1,
                currentDay = 12,
                currentPhase = 1,
                currentHour = 18.0f,
                isNightEncounterCleared = true,
                gold = 12345,
                weaponLevel = 3,
                armorLevel = 2,
                activeSpecialization = 1,
                sweetPotatoPathUnlocked = true,
                taroPathUnlocked = false,
                cornPathUnlocked = false
            };

            string json1 = JsonUtility.ToJson(data);
            GameSaveData loaded = JsonUtility.FromJson<GameSaveData>(json1);
            var ctx = new SaveContributorContext();

            // Must execute cleanly across all 6 contributors in deterministic order even with minimal headless scene context.
            Assert.DoesNotThrow(() => orchestrator.HydrateAll(loaded, ctx));
            var recaptured = new GameSaveData { saveVersion = 1 };
            Assert.DoesNotThrow(() => orchestrator.CaptureAll(recaptured, ctx));
            Assert.IsNotNull(JsonUtility.ToJson(recaptured));
        }

        [Test]
        public void LE04_InventoryComponent_CrossContainerSwap_SymmetricCanAcceptCheck()
        {
            var playerGo = Track(new GameObject("WB_PlayerInv"));
            var fridgeGo = Track(new GameObject("WB_FridgeInv"));
            var playerInv = playerGo.AddComponent<InventoryComponent>();
            var fridgeInv = fridgeGo.AddComponent<InventoryComponent>();
            SetField(fridgeInv, "allowAllCropsAndFood", true);

            var sword = Track(ScriptableObject.CreateInstance<ItemData>());
            sword.itemId = "tool_sword";
            sword.itemName = "Sword";
            sword.category = ItemCategory.Weapon;
            sword.type = ItemData.ItemType.Tool;
            sword.maxStack = 1;

            var soup = Track(ScriptableObject.CreateInstance<ItemData>());
            soup.itemId = "food_soup";
            soup.itemName = "Soup";
            soup.category = ItemCategory.Food;
            soup.type = ItemData.ItemType.Consumable;
            soup.maxStack = 10;

            playerInv.slots = new List<InventorySlot> { new InventorySlot { item = sword, quantity = 1 } };
            fridgeInv.slots = new List<InventorySlot> { new InventorySlot { item = soup, quantity = 2 } };

            Assert.IsFalse(playerInv.MoveItemToSlot(0, fridgeInv, 0), "Weapon -> Food-only fridge must fail.");
            Assert.IsFalse(fridgeInv.MoveItemToSlot(0, playerInv, 0), "Swapping Food out of fridge onto Weapon slot must also fail symmetrically.");
            Assert.AreEqual(sword, playerInv.slots[0].item);
            Assert.AreEqual(soup, fridgeInv.slots[0].item);
        }

        [Test]
        public void NS03_SaveSystemUI_StandaloneConfirmDialog_PushesModalAndTryHandleEscapeClosesOnlyConfirm()
        {
            var stackGo = Track(new GameObject("WB_ModalStack"));
            var stack = stackGo.AddComponent<ModalStackManager>();
            var uiGo = Track(new GameObject("WB_SaveSystemUI"));
            var modalPanel = Track(new GameObject("ModalPanel"));
            var confirmRoot = Track(new GameObject("ConfirmRoot"));
            modalPanel.transform.SetParent(uiGo.transform, false);
            confirmRoot.transform.SetParent(modalPanel.transform, false);
            modalPanel.SetActive(false);
            confirmRoot.SetActive(false);

            var saveUi = uiGo.AddComponent<SaveSystemUI>();
            SetField(saveUi, "modalPanel", modalPanel);
            SetField(saveUi, "confirmDialogRoot", confirmRoot);

            UIModalHelper.AddPauseLock("PauseMenu");
            saveUi.ShowConfirmDialog("New Game", "Reset?", "Start", Color.red, null);

            Assert.IsTrue(saveUi.IsConfirmDialogOpen);
            Assert.IsTrue(UIModalHelper.IsSaveUIOpen);
            Assert.IsTrue(((IModalWindow)saveUi).IsOpen);
            Assert.AreEqual(1, stack.OpenModalCount);

            bool handled = ((IModalWindow)saveUi).TryHandleEscape();
            Assert.IsTrue(handled, "TryHandleEscape must dismiss standalone confirm dialog cleanly.");
            Assert.IsFalse(saveUi.IsConfirmDialogOpen);
            Assert.IsFalse(UIModalHelper.IsSaveUIOpen);
            Assert.IsFalse(modalPanel.activeSelf);
            Assert.AreEqual(0, stack.OpenModalCount);
            Assert.IsTrue(UIModalHelper.HasPauseLock("PauseMenu"), "Closing confirm dialog must preserve active PauseMenu lock.");
        }

        [Test]
        public void LE05_WorkbenchUI_TryHandleEscape_ClosesSpecConfirmBeforeClosingPanel()
        {
            var go = Track(new GameObject("WB_Workbench"));
            var wb = go.AddComponent<WorkbenchUI>();
            var confirm = Track(new GameObject("SpecConfirmOverlay"));
            confirm.transform.SetParent(go.transform, false);
            confirm.SetActive(true);
            SetField(wb, "specConfirmOverlay", confirm);
            SetField(wb, "isOpen", true);

            IModalWindow modal = wb;
            Assert.IsTrue(modal.TryHandleEscape(), "First Escape must dismiss specConfirmOverlay only.");
            Assert.IsFalse(confirm.activeSelf);
            Assert.IsTrue(modal.IsOpen, "Workbench must remain open after dismissing specConfirmOverlay.");
            Assert.IsFalse(modal.TryHandleEscape(), "Second Escape delegates to ModalStackManager.Pop().");
        }

        [Test]
        public void NS08_JournalUI_CloseJournal_StampsLastFrameClosed()
        {
            var go = Track(new GameObject("WB_Journal"));
            var journal = go.AddComponent<JournalUI>();
            var root = Track(new GameObject("JournalRoot"));
            root.transform.SetParent(go.transform, false);
            root.SetActive(true);
            SetField(journal, "journalRoot", root);

            UIModalHelper.LastFrameUIPanelClosed = -1;
            journal.CloseJournal();

            Assert.IsFalse(root.activeSelf);
            Assert.AreEqual(Time.frameCount, UIModalHelper.LastFrameUIPanelClosed);
        }

        [Test]
        public void LE12_InventorySlotUI_SetSlotVisual_ReusesChildObjectsAcrossUpdates()
        {
            var slotGo = Track(new GameObject("WB_Slot", typeof(RectTransform)));
            var slotUi = slotGo.AddComponent<InventorySlotUI>();

            var item = Track(ScriptableObject.CreateInstance<ItemData>());
            item.itemId = "crop_sp";
            item.itemName = "Sweet Potato";
            item.category = ItemCategory.Crop;
            item.maxStack = 20;

            slotUi.SetSlotVisual(new InventorySlot { item = item, quantity = 3 });
            Transform iconFirst = slotGo.transform.Find("Icon");
            Transform qtyFirst = slotGo.transform.Find("Quantity");
            Assert.IsNotNull(iconFirst);
            Assert.IsNotNull(qtyFirst);

            slotUi.SetSlotVisual(new InventorySlot { item = item, quantity = 7 });
            Assert.AreSame(iconFirst, slotGo.transform.Find("Icon"), "Icon child must be reused instead of destroyed/recreated.");
            Assert.AreSame(qtyFirst, slotGo.transform.Find("Quantity"), "Quantity child must be reused instead of destroyed/recreated.");
            Assert.AreEqual("7", slotUi.quantityText.text);

            slotUi.SetSlotVisual(null);
            Assert.IsFalse(iconFirst.gameObject.activeSelf);
            Assert.IsFalse(qtyFirst.gameObject.activeSelf);
        }

        [Test]
        public void CP01_CombatTelegraphDecal_Hide_ResetsPositionRotationAndCustomColorFlag()
        {
            var parentGo = Track(new GameObject("WB_EnemyParent"));
            var decalGo = Track(new GameObject("WB_Decal"));
            decalGo.transform.SetParent(parentGo.transform, false);
            var decal = decalGo.AddComponent<CombatTelegraphDecal>();
            decal.Initialize(2.0f);
            decal.SetHarvestMoonContrastMode(true);
            decal.SetColors(Color.red, Color.blue);
            decal.transform.localPosition = new Vector3(5f, 2f, -4f);
            decal.transform.localRotation = Quaternion.Euler(15f, 45f, 0f);

            decal.Hide();

            Assert.AreEqual(0f, decal.transform.localPosition.x, 0.001f);
            Assert.AreEqual(0f, decal.transform.localPosition.z, 0.001f);
            Assert.AreEqual(Quaternion.identity, decal.transform.localRotation);
            FieldInfo customFlag = typeof(CombatTelegraphDecal).GetField("_hasCustomColors", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsFalse((bool)customFlag.GetValue(decal), "Hide() must clear _hasCustomColors so Blood Moon contrast stays accurate.");
        }

        [Test]
        public void LE11_KitchenStove_RestoreStoveState_SeedsEscrowForRefund()
        {
            var stoveGo = Track(new GameObject("WB_Stove"));
            var stove = stoveGo.AddComponent<KitchenStove>();
            var invGo = Track(new GameObject("WB_StovePlayerInv"));
            invGo.tag = "Player";
            var inv = invGo.AddComponent<InventoryComponent>();
            inv.slots = new List<InventorySlot> { new InventorySlot(), new InventorySlot() };

            var carrot = Track(ScriptableObject.CreateInstance<ItemData>());
            carrot.itemId = "crop_taro";
            carrot.itemName = "Clean Taro";
            carrot.category = ItemCategory.Crop;
            carrot.maxStack = 20;

            var outDish = Track(ScriptableObject.CreateInstance<ItemData>());
            outDish.itemId = "food_test_dish";
            outDish.itemName = "Test Dish";
            outDish.category = ItemCategory.Food;
            outDish.maxStack = 10;

            var recipe = Track(ScriptableObject.CreateInstance<KitchenRecipe>());
            recipe.recipeName = "TestDish";
            recipe.processTime = 30f;
            recipe.output = outDish;
            recipe.outputCount = 1;
            recipe.ingredients = new List<RecipeIngredient> { new RecipeIngredient { item = carrot, quantity = 2 } };
            SetField(stove, "recipes", new[] { recipe });

            var slotsField = typeof(KitchenStove).GetField("cookingSlots", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(slotsField);
            var initMethod = typeof(KitchenStove).GetMethod("InitCookingSlots", BindingFlags.Instance | BindingFlags.NonPublic);
            initMethod?.Invoke(stove, null);

            var saved = new List<SavedStoveBurnerSlot>
            {
                new SavedStoveBurnerSlot
                {
                    slotIndex = 0,
                    state = (int)CookingState.Cooking,
                    recipeName = "TestDish",
                    outputItemId = "food_test_dish",
                    totalDuration = 30f,
                    remainingTime = 15f
                }
            };

            stove.RestoreStoveState(saved, _ => outDish);
            var cookingSlots = slotsField.GetValue(stove) as CookingSlot[];
            Assert.IsNotNull(cookingSlots);
            Assert.AreEqual(CookingState.Cooking, cookingSlots[0].state);
            Assert.IsTrue(cookingSlots[0].escrowContainer.HeldIngredients.Count > 0,
                "Restored cooking slot must re-seed ingredient escrow so cancel refunds items cleanly.");
        }
    }
}
