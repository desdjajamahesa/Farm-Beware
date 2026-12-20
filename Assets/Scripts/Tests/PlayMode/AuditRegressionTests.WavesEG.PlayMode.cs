using System.Collections;
using FarmBeware.Core.Runtime;
using FeaturesCommon.UI;
using FeaturesFarming;
using FeaturesInteraction;
using FeaturesKitchen;
using FeaturesSaveSystem;
using FeaturesTime.Atmosphere;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace FarmBeware.PlayModeTests
{
    /// <summary>
    /// PlayMode integration tests verifying base classes and helpers extracted across Waves E-G:
    /// WorldSpaceProgressBarUI, UIInteractiveButtonAnimator, PhaseLightingControllerBase,
    /// InventoryComponent stack cap, and SaveSystemManager homestead round-trip.
    /// </summary>
    [TestFixture]
    public class AuditRegressionTests_WavesEG_PlayMode : PlayModeTestBase
    {
        [SetUp]
        public void SetUp()
        {
            BeginLogCapture();
            ResetModalStateDefaults();
            CanvasHelper.ClearCache();
            ServiceLocator.Reset();
        }

        [TearDown]
        public void TearDown()
        {
            EndLogCapture();
            DestroyTrackedObjects();
            DestroyCanvasesNamed("CropHUD_ScreenCanvas");
            DestroyCanvasesNamed("WaterRefillHUD_Canvas");
            DestroyCanvasesNamed("UI_Canvas");
            ResetModalStateDefaults();
            ServiceLocator.Reset();
            CanvasHelper.ClearCache();
            AssertNoUnexpectedErrorLogs("WavesEG PlayMode test");
        }

        [UnityTest]
        public IEnumerator WorldSpaceProgressBarUI_CropAndWaterRefill_LifecycleAndSafeDestroy()
        {
            GameObject camGo = Track(new GameObject("EG_Cam", typeof(Camera)));
            camGo.tag = "MainCamera";
            camGo.transform.position = new Vector3(0f, 5f, -5f);
            camGo.transform.LookAt(Vector3.zero);
            CameraCacheUtility.Invalidate();

            GameObject cropGo = Track(new GameObject("EG_CropCountdown"));
            CropGrowthCountdownUI cropUi = cropGo.AddComponent<CropGrowthCountdownUI>();
            GameObject refillGo = Track(new GameObject("EG_WaterRefill"));
            WaterRefillProgressUI refillUi = refillGo.AddComponent<WaterRefillProgressUI>();
            yield return null;

            cropUi.UpdateTileState(TileState.PlantedWatered, 0.5f, 12.2f, "Sweet Potato");
            Assert.AreEqual(13, cropUi.LastDisplayedSeconds);
            cropUi.UpdateTileState(TileState.Untilled, 0f, 0f, null);
            Assert.AreEqual(-1, cropUi.LastDisplayedSeconds);

            refillUi.UpdateRefillState(active: true, progress01: 0.4f, remainingSeconds: 6f, isReadyToCollect: false, customTitle: "WATER");
            yield return null;
            refillUi.UpdateRefillState(active: false, progress01: 1f, remainingSeconds: 0f, isReadyToCollect: false);

            // Destruction must clean up screen-space indicator children without errors
            Object.DestroyImmediate(cropGo);
            Object.DestroyImmediate(refillGo);
            yield return null;
        }

        [UnityTest]
        public IEnumerator UIInteractiveButtonAnimator_PointerFlowAndTeardown_NoErrors()
        {
            GameObject btnGo = Track(new GameObject("EG_SettingsBtn", typeof(RectTransform), typeof(Image)));
            SettingsButtonAnimator anim = btnGo.AddComponent<SettingsButtonAnimator>();
            anim.SetAudioFeedbackType(SettingsButtonAnimator.AudioFeedbackType.None);
            yield return null;

            Vector3 startScale = btnGo.transform.localScale;
            var eventData = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };

            anim.OnPointerEnter(eventData);
            yield return null;
            anim.OnPointerDown(eventData);
            yield return null;
            anim.OnPointerUp(eventData);
            yield return null;
            anim.OnPointerExit(eventData);
            yield return null;

            Assert.Greater(btnGo.transform.localScale.magnitude, 0.1f, "Scale must stay valid through pointer transitions.");
            Assert.AreEqual(startScale.magnitude, btnGo.transform.localScale.magnitude, 0.5f);

            // Destroy mid-punch coroutine must not throw
            anim.TriggerPunchBounce();
            Object.DestroyImmediate(btnGo);
            yield return null;
        }

        [UnityTest]
        public IEnumerator PhaseLightingControllerBase_HouseAndOutdoor_DayNightDayInstantTransitions()
        {
            GameObject houseGo = Track(new GameObject("EG_HouseLighting"));
            HouseSafeZoneLighting house = houseGo.AddComponent<HouseSafeZoneLighting>();
            Light downlight = Track(new GameObject("EG_Downlight", typeof(Light))).GetComponent<Light>();
            Light fillLight = Track(new GameObject("EG_FillLight", typeof(Light))).GetComponent<Light>();

            house.Rooms.Add(new HouseSafeZoneLighting.RoomLightingGroup
            {
                roomName = "Kitchen",
                downlight = downlight,
                fillLight = fillLight,
                nightDownlightIntensity = 4.5f,
                nightFillIntensity = 1.2f,
                dayDownlightIntensity = 0f,
                dayFillIntensity = 0f
            });

            GameObject outdoorGo = Track(new GameObject("EG_OutdoorLighting"));
            OutdoorLightingController outdoor = outdoorGo.AddComponent<OutdoorLightingController>();
            yield return null;

            house.ApplyInstant(TimeManager.DayPhase.Night);
            outdoor.ApplyInstant(TimeManager.DayPhase.Night);
            Assert.AreEqual(4.5f, downlight.intensity, 0.05f);
            Assert.AreEqual(1.2f, fillLight.intensity, 0.05f);

            house.ApplyInstant(TimeManager.DayPhase.Day);
            outdoor.ApplyInstant(TimeManager.DayPhase.Day);
            Assert.AreEqual(0f, downlight.intensity, 0.05f);
            Assert.AreEqual(0f, fillLight.intensity, 0.05f);
        }

        [UnityTest]
        public IEnumerator InventoryStackCap20_And_HomesteadWaterSaveRestoreRoundTrip()
        {
            // 1. Inventory stack cap invariant (default stack cap = 20)
            GameObject invGo = Track(new GameObject("EG_Inv", typeof(InventoryComponent)));
            InventoryComponent inv = invGo.GetComponent<InventoryComponent>();
            ItemData stackItem = Track(ScriptableObject.CreateInstance<ItemData>());
            stackItem.itemId = "eg_crop_test";
            stackItem.itemName = "EG Test Crop";
            stackItem.maxStack = 20;

            inv.slots.Clear();
            inv.slots.Add(new InventorySlot(null, 0));
            inv.slots.Add(new InventorySlot(null, 0));
            Assert.IsTrue(inv.AddItem(stackItem, 25));
            Assert.AreEqual(20, inv.slots[0].quantity, "First stack must clamp at maxStack=20.");
            Assert.AreEqual(5, inv.slots[1].quantity, "Overflow must roll cleanly into the second slot.");

            // 2. Homestead water/level save restore across WaterContainerBase + stations
            GameObject sinkGo = Track(new GameObject("EG_Sink", typeof(InventoryComponent), typeof(KitchenSinkInteractable)));
            KitchenSinkInteractable sink = sinkGo.GetComponent<KitchenSinkInteractable>();
            GameObject stoveGo = Track(new GameObject("EG_Stove", typeof(InventoryComponent), typeof(KitchenStove)));
            KitchenStove stove = stoveGo.GetComponent<KitchenStove>();
            GameObject bottleGo = Track(new GameObject("EG_Bottle", typeof(PlayerWaterBottle)));
            PlayerWaterBottle bottle = bottleGo.GetComponent<PlayerWaterBottle>();
            GameObject watererGo = Track(new GameObject("EG_Waterer", typeof(PlantWaterer)));
            PlantWaterer waterer = watererGo.GetComponent<PlantWaterer>();
            yield return null;

            GameSaveData saveData = new GameSaveData
            {
                kitchenSinkLevel = 2,
                kitchenStoveLevel = 2,
                waterBottleLevel = 2,
                plantWatererLevel = 2,
                waterBottleAmount = 75f,
                plantWatererAmount = 60f
            };

            SaveSystemManager.RestoreV04HomesteadLevelsAndWater(saveData, sink, stove, bottle, waterer);
            Assert.AreEqual(2, sink.SinkLevel);
            Assert.AreEqual(2, stove.StoveLevel);
            Assert.AreEqual(2, bottle.BottleLevel);
            Assert.AreEqual(2, waterer.WatererLevel);
            Assert.AreEqual(75f, bottle.CurrentWater, 0.01f);
            Assert.AreEqual(60f, waterer.CurrentWater, 0.01f);
        }
    }
}
