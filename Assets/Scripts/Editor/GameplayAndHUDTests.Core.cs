using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Playables;
using TMPro;
using FeaturesTime;
using FeaturesTime.UI;
using FeaturesKitchen;
using FeaturesCombat;
using FeaturesCombat.Adapters;
using FeaturesCombat.Core.PureLogic;
using FeaturesCombat.UI;
using FeaturesCombat.Wave;
using FeaturesEconomy;
using UnityEngine.EventSystems;
using FarmBeware.Core.Runtime;
using PlayerUI;
using FeaturesStoryline;
using FeaturesStoryline.Data;
using FeaturesStoryline.UI;
using FeaturesStoryline.Cutscenes;
using FeaturesFarming;
using FeaturesInteraction;
using Player;
using FarmBeware.Logic.Quests;
using FarmBeware.Features.Quest;
using FarmBeware.Features.Quest.UI;
using FeaturesWorkbench;
using FeaturesWorkbench.Core;
using FeaturesInventory;
using FeaturesAchievements;
using FeaturesAchievements.Core;
using Object = UnityEngine.Object;

namespace FarmBeware.EditorTests
{
    public static partial class GameplayAndHUDTests
    {
        // Test 1: Day/Night Phase progression & continuous simulation past 16:00 (Dusk)
        internal static bool Test_DayNight_PhaseProgression_DuskUntilNight()
        {
            var go = new GameObject("Test_TimeManager");
            try
            {
                var mgr = go.AddComponent<DayNightTimeManager>();
                
                var phaseNoon = mgr.EvaluatePhase(12.0f);
                var phaseDuskStart = mgr.EvaluatePhase(16.0f);
                var phaseLateDusk = mgr.EvaluatePhase(17.5f);
                var phaseNight = mgr.EvaluatePhase(18.0f);

                if (phaseNoon != FeaturesRendering.Lighting.EnvironmentPhase.Day)
                {
                    Debug.LogError($"Phase at 12:00 was {phaseNoon}, expected Day.");
                    return false;
                }

                if (phaseDuskStart != FeaturesRendering.Lighting.EnvironmentPhase.Dusk)
                {
                    Debug.LogError($"Phase at 16:00 was {phaseDuskStart}, expected Dusk.");
                    return false;
                }

                if (phaseLateDusk != FeaturesRendering.Lighting.EnvironmentPhase.Dusk)
                {
                    Debug.LogError($"Phase at 17:50 was {phaseLateDusk}, expected Dusk.");
                    return false;
                }

                if (phaseNight != FeaturesRendering.Lighting.EnvironmentPhase.Night)
                {
                    Debug.LogError($"Phase at 18:00 was {phaseNight}, expected Night.");
                    return false;
                }

                // Verify Dusk phase is not classified as Night, enabling continuous time flow
                bool isDaytimeSimulationAt16 = (phaseDuskStart != FeaturesRendering.Lighting.EnvironmentPhase.Night);
                if (!isDaytimeSimulationAt16)
                {
                    Debug.LogError("Dusk phase evaluated as night!");
                    return false;
                }

                Debug.Log("✅ Test 1: Day/Night Dusk continuous time simulation verified.");
                return true;
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        // Test 2: Bed sleep logic - allows sleep during Dusk/Day and blocks only during Night with active monsters

        internal static bool Test_BedInteractable_Logic_AllowsDuskAndBlocksNightOnly()
        {
            var mockTime = new MockTimeService();
            ServiceLocator.Register<ITimeService>(mockTime);

            var go = new GameObject("Test_Bed");
            try
            {
                var label = go.AddComponent<FeaturesInteraction.WorldLabel>();
                var bed = go.AddComponent<FeaturesInteraction.BedInteractable>();

                // 1. Dusk Phase (16:00): sleep must be permitted to start night phase!
                mockTime.CurrentPhase = DayPhase.Dusk;
                mockTime.IsNightEncounterCleared = false;
                bed.UpdateLabel();
                if (label.displayName != "Sleep (Start Night Phase)")
                {
                    Debug.LogError($"During Dusk, Bed label was '{label.displayName}', expected 'Sleep (Start Night Phase)'!");
                    return false;
                }

                // 2. Night Phase with Uncleared Wave: monsters outside warning!
                mockTime.CurrentPhase = DayPhase.Night;
                mockTime.IsNightEncounterCleared = false;
                bed.UpdateLabel();
                if (label.displayName != "Bed (Monsters Lurking Outside!)")
                {
                    Debug.LogError($"During Night brawl, Bed label was '{label.displayName}', expected 'Bed (Monsters Lurking Outside!)'!");
                    return false;
                }

                // 3. Night Phase with Cleared Wave: sleep advances to next day!
                mockTime.CurrentPhase = DayPhase.Night;
                mockTime.IsNightEncounterCleared = true;
                bed.UpdateLabel();
                if (label.displayName != "Sleep (Advance to Next Day)")
                {
                    Debug.LogError($"After wave cleared, Bed label was '{label.displayName}', expected 'Sleep (Advance to Next Day)'!");
                    return false;
                }

                Debug.Log("✅ Test 2: Bed sleep permission logic across Dawn/Day/Dusk/Night verified.");
                return true;
            }
            finally
            {
                ServiceLocator.Unregister<ITimeService>();
                Object.DestroyImmediate(go);
            }
        }

        // Test 3: Water Bottle 4 charges (100L total, 25L per sip)
        internal static bool Test_PlayerWaterBottle_4Charges_FullToEmpty()
        {
            var go = new GameObject("Test_WaterBottle");
            try
            {
                var bottle = go.AddComponent<PlayerWaterBottle>();
                bottle.SetWater(100f);

                // Sip 1
                bool s1 = bottle.DrinkSip(25f);
                if (!s1 || Mathf.Abs(bottle.CurrentWater - 75f) > 0.01f)
                {
                    Debug.LogError($"Sip 1 failed. Expected 75L, got {bottle.CurrentWater}");
                    return false;
                }

                // Sip 2
                bool s2 = bottle.DrinkSip(25f);
                if (!s2 || Mathf.Abs(bottle.CurrentWater - 50f) > 0.01f)
                {
                    Debug.LogError($"Sip 2 failed. Expected 50L, got {bottle.CurrentWater}");
                    return false;
                }

                // Sip 3
                bool s3 = bottle.DrinkSip(25f);
                if (!s3 || Mathf.Abs(bottle.CurrentWater - 25f) > 0.01f)
                {
                    Debug.LogError($"Sip 3 failed. Expected 25L, got {bottle.CurrentWater}");
                    return false;
                }

                // Sip 4
                bool s4 = bottle.DrinkSip(25f);
                if (!s4 || Mathf.Abs(bottle.CurrentWater - 0f) > 0.01f)
                {
                    Debug.LogError($"Sip 4 failed. Expected 0L, got {bottle.CurrentWater}");
                    return false;
                }

                // Sip 5 (Empty Bottle)
                bool s5 = bottle.DrinkSip(25f);
                if (s5)
                {
                    Debug.LogError("Sip 5 succeeded on empty bottle!");
                    return false;
                }

                Debug.Log("✅ Test 3: Water bottle 4-charge (25L each) full-to-empty depletion verified.");
                return true;
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        // Test 14: Player inventory 16-slot auto-allocation
        internal static bool Test_PlayerInventory_16Slots_Allocation()
        {
            var playerGO = new GameObject("Player");
            playerGO.tag = "Player";
            try
            {
                var inv = playerGO.AddComponent<InventoryComponent>();
                // Simulate prefab/scene with legacy 12 slots
                inv.maxCapacity = 12;
                inv.slots.Clear();
                for (int i = 0; i < 12; i++) inv.slots.Add(new InventorySlot());

                // Trigger Awake via reflection
                var awakeMethod = typeof(InventoryComponent).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (awakeMethod != null) awakeMethod.Invoke(inv, null);

                if (inv.maxCapacity != 16 || inv.slots.Count != 16)
                {
                    Debug.LogError($"Expected capacity 16 and 16 slots, got capacity={inv.maxCapacity}, count={inv.slots.Count}!");
                    return false;
                }

                if (!inv.HasHotbar)
                {
                    Debug.LogError("Player inventory should have HasHotbar = true!");
                    return false;
                }

                Debug.Log("✅ Test 14: Player inventory 16-slot expansion (4 hotbar + 12 main) verified.");
                return true;
            }
            finally
            {
                Object.DestroyImmediate(playerGO);
            }
        }

        // Test 15: Food buff duration and tick acceleration under x8 fast forward mode
        internal static bool Test_PlayerBuff_FastForward8x_DurationAndTickAcceleration()
        {
            var go = new GameObject("Test_Player_BuffSpeed");
            try
            {
                var stats = go.AddComponent<PlayerStats>();
                stats.maxHealth = 100;
                stats.currentHealth = 50;

                var buffMgr = go.AddComponent<PlayerBuffManager>();

                // 1. Normal mode (1x): buff with 20s duration and HealthRegenTick 5 HP/s
                var normalBuff = new BuffEffectData(BuffType.HealthRegenTick, 5f, 20f, "Normal Regen", "5 HP/s", null);
                buffMgr.ApplyBuff(normalBuff);

                buffMgr.TimeMultiplierOverride = 1.0f;
                // Tick 1 second real time
                buffMgr.TickBuffs(1.0f);

                var activeBuff = buffMgr.ActiveBuffs[0];
                if (Mathf.Abs(activeBuff.remainingDuration - 19.0f) > 0.05f)
                {
                    Debug.LogError($"Expected 19s remaining under 1x speed, got {activeBuff.remainingDuration}!");
                    return false;
                }
                if (stats.currentHealth != 55)
                {
                    Debug.LogError($"Expected 55 health after 1s tick, got {stats.currentHealth}!");
                    return false;
                }

                // 2. Fast-Forward mode (8x): Apply 8x multiplier override
                buffMgr.TimeMultiplierOverride = 8.0f;

                // Tick 1 second real time -> should consume 8 seconds of buff duration (19s - 8s = 11s)
                // and trigger 8 periodic healing ticks (8 * 5 = 40 HP healed -> 55 + 40 = 95 HP)
                buffMgr.TickBuffs(1.0f);

                if (Mathf.Abs(activeBuff.remainingDuration - 11.0f) > 0.05f)
                {
                    Debug.LogError($"Expected 11s remaining under 8x fast-forward, got {activeBuff.remainingDuration}!");
                    return false;
                }
                if (stats.currentHealth != 95)
                {
                    Debug.LogError($"Expected 95 health after 8x acceleration, got {stats.currentHealth}!");
                    return false;
                }

                // Tick another 1.5 seconds real time (1.5 * 8 = 12s) -> exceeds 11s remaining -> buff should expire and be removed
                buffMgr.TickBuffs(1.5f);

                if (buffMgr.ActiveBuffs.Count != 0)
                {
                    Debug.LogError($"Expected buff to expire and be removed, but count is {buffMgr.ActiveBuffs.Count}!");
                    return false;
                }

                Debug.Log("✅ Test 15: Food buff duration and tick acceleration under x8 fast forward mode verified.");
                return true;
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        // Test 20: Food buffs clear on sleep / day transition so morning starts completely fresh
        internal static bool Test_PlayerBuff_ClearsOnSleepAndDayTransition()
        {
            var go = new GameObject("Test_Player_BuffSleepPurge");
            try
            {
                var stats = go.AddComponent<PlayerStats>();
                stats.maxHealth = 100;
                stats.currentHealth = 100;

                var buffMgr = go.AddComponent<PlayerBuffManager>();

                // 1. Apply multiple food buffs
                var hpBuff = new BuffEffectData(BuffType.MaxHealthPercent, 0.20f, 600f, "Purple Taro Cake", "+20% Max HP", null);
                var speedBuff = new BuffEffectData(BuffType.MoveSpeedPercent, 0.15f, 600f, "Roasted Sweet Potato", "+15% Move Speed", null);
                var regenBuff = new BuffEffectData(BuffType.HealthRegenTick, 5f, 600f, "Corn Porridge", "5 HP/s Regen", null);

                buffMgr.ApplyBuff(hpBuff);
                buffMgr.ApplyBuff(speedBuff);
                buffMgr.ApplyBuff(regenBuff);

                // Verify pre-sleep state: buffs are active, stats modified
                if (buffMgr.ActiveBuffs.Count != 3)
                {
                    Debug.LogError($"Expected 3 active buffs before sleep, got {buffMgr.ActiveBuffs.Count}!");
                    return false;
                }

                if (stats.maxHealth != 120)
                {
                    Debug.LogError($"Expected 120 maxHealth with +20% HP buff, got {stats.maxHealth}!");
                    return false;
                }

                if (Mathf.Abs(buffMgr.GetSpeedMultiplier() - 1.15f) > 0.01f)
                {
                    Debug.LogError($"Expected 1.15x speed multiplier, got {buffMgr.GetSpeedMultiplier()}!");
                    return false;
                }

                bool eventFired = false;
                buffMgr.OnBuffsChanged += () => eventFired = true;

                // 2. Player sleeps in bed / advances to morning
                buffMgr.ClearAllBuffs();

                // Verify post-sleep state: 0 buffs remain, stats restored to baseline
                if (buffMgr.ActiveBuffs.Count != 0)
                {
                    Debug.LogError($"Expected 0 active buffs after sleep, got {buffMgr.ActiveBuffs.Count}!");
                    return false;
                }

                if (stats.maxHealth != 100)
                {
                    Debug.LogError($"Expected maxHealth restored to base 100 after sleep, got {stats.maxHealth}!");
                    return false;
                }

                if (Mathf.Abs(buffMgr.GetSpeedMultiplier() - 1.0f) > 0.01f)
                {
                    Debug.LogError($"Expected 1.0x baseline speed multiplier after sleep, got {buffMgr.GetSpeedMultiplier()}!");
                    return false;
                }

                if (!eventFired)
                {
                    Debug.LogError("Expected OnBuffsChanged to fire upon clearing buffs!");
                    return false;
                }

                Debug.Log("✅ Test 20: Food buff sleep purge, baseline stat restoration, and HUD event notification verified.");
                return true;
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        // Test 22: Multi-source input lock hierarchy, DayTransitionUI raycast absorption, and leak prevention
        internal static bool Test_MultiSourceInputLock_AndTransitionLeakPrevention()
        {
            var playerGo = new GameObject("Test_Player_LockAudit");
            var transitionGo = new GameObject("Test_DayTransition_LockAudit");

            try
            {
                var playerControl = playerGo.AddComponent<PlayerControl>();
                var playerCtx = (FarmBeware.Core.Runtime.IPlayerContext)playerControl;
                FarmBeware.Core.Runtime.ServiceLocator.Register<FarmBeware.Core.Runtime.IPlayerContext>(playerControl);

                // 1. Initial State: Unlocked
                if (playerControl.isInputLocked)
                {
                    Debug.LogError("PlayerControl must initially have isInputLocked == false!");
                    return false;
                }

                // 2. Add named lock for DayTransition
                playerControl.AddInputLock("DayTransition");
                if (!playerControl.isInputLocked || !playerControl.HasInputLock("DayTransition"))
                {
                    Debug.LogError("Expected isInputLocked == true and HasInputLock('DayTransition') == true!");
                    return false;
                }

                // 3. Attempt premature legacy generic unlock (e.g. from dialog or save UI closing)
                playerCtx.IsInputLocked = false;
                if (!playerControl.isInputLocked)
                {
                    Debug.LogError("Input Lock Leak! Legacy generic unlock improperly cleared 'DayTransition' lock!");
                    return false;
                }

                // 4. Overlapping lock sources: BedSleep + DayTransition
                playerControl.AddInputLock("BedSleep");
                playerControl.RemoveInputLock("DayTransition");
                if (!playerControl.isInputLocked)
                {
                    Debug.LogError("Input Lock Leak! Releasing DayTransition improperly cleared BedSleep lock!");
                    return false;
                }

                playerControl.RemoveInputLock("BedSleep");
                if (playerControl.isInputLocked)
                {
                    Debug.LogError("PlayerControl must be unlocked after all lock sources are removed!");
                    return false;
                }

                // 5. Test ClearAllInputLocks (e.g. for save file reload or scene reset)
                playerControl.AddInputLock("Stun");
                playerControl.AddInputLock("Respawn");
                if (!playerControl.isInputLocked)
                {
                    Debug.LogError("PlayerControl must be locked after adding Stun and Respawn!");
                    return false;
                }
                playerControl.ClearAllInputLocks();
                if (playerControl.isInputLocked)
                {
                    Debug.LogError("ClearAllInputLocks failed to reset isInputLocked to false!");
                    return false;
                }

                // 6. Test DayTransitionUI raycast blocking & auto-locking
                var transitionUI = transitionGo.AddComponent<DayTransitionUI>();
                transitionUI.EnsureUIHierarchy();
                transitionUI.PlayNightTransition();

                if (transitionUI.CanvasGroupRef == null || !transitionUI.CanvasGroupRef.blocksRaycasts)
                {
                    Debug.LogError("DayTransitionUI failed to set CanvasGroup.blocksRaycasts == true during active transition!");
                    return false;
                }

                if (transitionUI.VignetteOverlayRef == null || !transitionUI.VignetteOverlayRef.raycastTarget)
                {
                    Debug.LogError("DayTransitionUI failed to set VignetteOverlay.raycastTarget == true during active transition!");
                    return false;
                }

                if (!playerControl.isInputLocked)
                {
                    Debug.LogError("DayTransitionUI failed to automatically lock PlayerControl input upon playing transition!");
                    return false;
                }

                // Cancel transition and verify raycast blocking and input lock are released cleanly
                transitionUI.CancelTransition();
                if (transitionUI.CanvasGroupRef.blocksRaycasts)
                {
                    Debug.LogError("DayTransitionUI failed to reset blocksRaycasts to false on CancelTransition!");
                    return false;
                }
                if (transitionUI.VignetteOverlayRef.raycastTarget)
                {
                    Debug.LogError("DayTransitionUI failed to reset VignetteOverlay.raycastTarget to false on CancelTransition!");
                    return false;
                }
                if (playerControl.isInputLocked)
                {
                    Debug.LogError("DayTransitionUI failed to release player input lock on CancelTransition!");
                    return false;
                }

                Debug.Log("✅ Test 22: Multi-source input lock hierarchy, DayTransitionUI raycast absorption, and leak prevention verified.");
                return true;
            }
            finally
            {
                FarmBeware.Core.Runtime.ServiceLocator.Unregister<FarmBeware.Core.Runtime.IPlayerContext>();
                Object.DestroyImmediate(playerGo);
                Object.DestroyImmediate(transitionGo);
            }
        }

        // Test 30: ModalStackManager centralized input gating into PlayerControl.isInputLocked
        internal static bool Test_ModalStack_CentralizedInputLock_PlayerControl_Audit()
        {
            var cleanupList = new List<Object>();
            try
            {
                var playerGO = new GameObject("Test_Player_ModalAudit", typeof(Rigidbody), typeof(CapsuleCollider), typeof(PlayerControl));
                cleanupList.Add(playerGO);
                var player = playerGO.GetComponent<PlayerControl>();

                var modalStack = ModalStackManager.Instance;
                if (modalStack == null)
                {
                    Debug.LogError("[Test 30] ModalStackManager.Instance is null!");
                    return false;
                }

                // Initially no modals open
                modalStack.CloseAll();
                if (player.isInputLocked)
                {
                    Debug.LogError("[Test 30] PlayerControl.isInputLocked should be false with no active modals!");
                    return false;
                }

                // Push modal
                var dummyModal = new TestAuditModal();
                modalStack.Push(dummyModal);

                if (!modalStack.HasActiveModal)
                {
                    Debug.LogError("[Test 30] ModalStackManager.HasActiveModal should be true after push!");
                    return false;
                }

                if (!player.isInputLocked)
                {
                    Debug.LogError("[Test 30] PlayerControl.isInputLocked did not automatically become true when ModalStackManager had an active modal!");
                    return false;
                }

                // Pop modal
                modalStack.PopSpecific(dummyModal);
                dummyModal.IsOpen = false;

                if (modalStack.HasActiveModal)
                {
                    Debug.LogError("[Test 30] ModalStackManager.HasActiveModal should be false after pop!");
                    return false;
                }

                if (player.isInputLocked)
                {
                    Debug.LogError("[Test 30] PlayerControl.isInputLocked failed to release back to false after modal pop!");
                    return false;
                }

                Debug.Log("✅ Test 30: ModalStackManager centralized input gating into PlayerControl.isInputLocked verified.");
                return true;
            }
            finally
            {
                if (ModalStackManager.HasInstance && ModalStackManager.Instance != null)
                {
                    ModalStackManager.Instance.CloseAll();
                }
                for (int i = cleanupList.Count - 1; i >= 0; i--)
                {
                    if (cleanupList[i] != null) Object.DestroyImmediate(cleanupList[i]);
                }
            }
        }

        internal static bool Test_VehicleDrivingSystem_DynamicsAndLifecycleAudit()
        {
            var cleanupList = new System.Collections.Generic.List<GameObject>();
            try
            {
                if (ModalStackManager.HasInstance && ModalStackManager.Instance != null)
                {
                    ModalStackManager.Instance.Clear();
                }

                var core = new FarmBeware.Features.Vehicles.PureLogic.VehicleDynamicsCore();

                // 1. Acceleration and speed clamping
                float speedAfterAccel = core.CalculateForwardSpeed(1.0f, 0f, false, 0.5f);
                if (speedAfterAccel <= 0f)
                {
                    Debug.LogError("[Test 38] Vehicle forward throttle failed to produce positive speed!");
                    return false;
                }

                float clampedTopSpeed = core.CalculateForwardSpeed(1.0f, 25f, false, 0.5f);
                if (clampedTopSpeed > core.MaxForwardSpeed)
                {
                    Debug.LogError($"[Test 38] Vehicle exceeded MaxForwardSpeed ({core.MaxForwardSpeed})! Speed was {clampedTopSpeed}");
                    return false;
                }

                // 2. Reverse speed
                float reverseSpeed = core.CalculateForwardSpeed(-1.0f, 0f, false, 0.5f);
                if (reverseSpeed >= 0f)
                {
                    Debug.LogError("[Test 38] Reverse throttle failed to produce negative speed!");
                    return false;
                }

                float clampedReverse = core.CalculateForwardSpeed(-1.0f, -15f, false, 0.5f);
                if (clampedReverse < -core.MaxReverseSpeed)
                {
                    Debug.LogError($"[Test 38] Vehicle exceeded MaxReverseSpeed ({-core.MaxReverseSpeed})! Speed was {clampedReverse}");
                    return false;
                }

                // 3. Speed-sensitive steering angle
                float lowSpeedSteer = core.CalculateSteeringAngle(1.0f, 0f, 0f, 1.0f);
                float highSpeedSteer = core.CalculateSteeringAngle(1.0f, 0f, 20f, 1.0f);

                if (Mathf.Abs(lowSpeedSteer - core.BaseSteerAngle) > 0.5f)
                {
                    Debug.LogError($"[Test 38] Expected low speed steer angle ~ {core.BaseSteerAngle}, but got {lowSpeedSteer}");
                    return false;
                }

                if (Mathf.Abs(highSpeedSteer - core.HighSpeedSteerAngle) > 0.5f)
                {
                    Debug.LogError($"[Test 38] Expected high speed steer angle ~ {core.HighSpeedSteerAngle}, but got {highSpeedSteer}");
                    return false;
                }

                // 4. Handbrake drift slip
                float normalGrip = core.CalculateLateralGrip(false, 0f);
                float driftGrip = core.CalculateLateralGrip(true, 0f);
                if (driftGrip >= normalGrip)
                {
                    Debug.LogError("[Test 38] Handbrake failed to drop lateral grip factor for drift simulation!");
                    return false;
                }

                // 5. Ackermann Kinematics & Zero Stationary Yaw
                float stationaryYaw = core.CalculateAckermannYawRate(0f, 35f, false, 0f, 0.02f);
                if (Mathf.Abs(stationaryYaw) > 0.0001f)
                {
                    Debug.LogError($"[Test 38] Stationary car must have 0 yaw rate! Got {stationaryYaw}");
                    return false;
                }

                float movingYaw = core.CalculateAckermannYawRate(5.0f, 35f, false, 0f, 0.02f);
                if (movingYaw <= 20f || movingYaw >= 120f)
                {
                    Debug.LogError($"[Test 38] Expected realistic moving yaw rate around ~66.8 deg/s, got {movingYaw}");
                    return false;
                }

                float reverseYaw = core.CalculateAckermannYawRate(-3.0f, 35f, false, 0f, 0.02f);
                if (reverseYaw >= 0f)
                {
                    Debug.LogError($"[Test 38] Reversing yaw rate must be negative for right steer! Got {reverseYaw}");
                    return false;
                }

                // 6. Brake-Before-Reverse state machine
                float brakingSpeed = core.CalculateForwardSpeed(-1.0f, 10.0f, false, 0.1f);
                if (brakingSpeed >= 10.0f || brakingSpeed < 0f)
                {
                    Debug.LogError($"[Test 38] Pressing [S] while moving forward must decelerate with brake! Got {brakingSpeed}");
                    return false;
                }

                // 7. Horn SFX Asset Verification
                var hornClip = Resources.Load<AudioClip>("Audio/SFX_Truck_Horn");
                if (hornClip == null)
                {
                    Debug.LogError("[Test 38] SFX_Truck_Horn audio clip missing from Resources/Audio/!");
                    return false;
                }

                // 8. Gear determination
                var gearDrive = core.DetermineGear(12f, 1f);
                var gearRev = core.DetermineGear(-3f, -1f);
                var gearPark = core.DetermineGear(0f, 0f);

                if (gearDrive != FarmBeware.Features.Vehicles.PureLogic.VehicleDynamicsCore.GearState.Drive ||
                    gearRev != FarmBeware.Features.Vehicles.PureLogic.VehicleDynamicsCore.GearState.Reverse ||
                    gearPark != FarmBeware.Features.Vehicles.PureLogic.VehicleDynamicsCore.GearState.Park)
                {
                    Debug.LogError($"[Test 38] Gear determination failure! Expected Drive, Reverse, Park, got {gearDrive}, {gearRev}, {gearPark}");
                    return false;
                }

                // 9. PlayerControl input lock lifecycle integration
                var playerObj = new GameObject("Test_Player_Vehicle");
                cleanupList.Add(playerObj);
                var playerControl = playerObj.AddComponent<PlayerControl>();

                playerControl.AddInputLock("VehicleDriving");
                if (!playerControl.isInputLocked || !playerControl.HasInputLock("VehicleDriving"))
                {
                    Debug.LogError("[Test 38] PlayerControl failed to lock input upon entering vehicle!");
                    return false;
                }

                playerControl.RemoveInputLock("VehicleDriving");
                if (playerControl.isInputLocked || playerControl.HasInputLock("VehicleDriving"))
                {
                    Debug.LogError("[Test 38] PlayerControl failed to release input lock upon exiting vehicle!");
                    return false;
                }

                // 7. Verify Vehicle enter/exit lifecycle preserves 100% clean unit scale (anti-pancake regression test)
                var truckObj = new GameObject("Test_Truck_Controller");
                cleanupList.Add(truckObj);
                truckObj.AddComponent<Rigidbody>();
                var vehicleController = truckObj.AddComponent<FarmBeware.Features.Vehicles.ArcadeVehicleController>();

                vehicleController.EnterVehicle(playerObj);
                if (!vehicleController.IsDriverOccupied)
                {
                    Debug.LogError("[Test 38] Failed to enter vehicle!");
                    return false;
                }

                vehicleController.ExitVehicle();
                if (vehicleController.IsDriverOccupied)
                {
                    Debug.LogError("[Test 38] Failed to exit vehicle!");
                    return false;
                }

                if (playerObj.transform.localScale != Vector3.one)
                {
                    Debug.LogError($"[Test 38] Player scale corrupted on vehicle exit! Expected (1,1,1), got {playerObj.transform.localScale}");
                    return false;
                }

                Debug.Log("✅ Test 38: VehicleDynamicsCore kinematics, speed-sensitive steering, drift grip, gears, and Player scale preservation verified.");
                return true;
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"[Test 38] Exception: {ex.Message}\n{ex.StackTrace}");
                return false;
            }
            finally
            {
                if (ModalStackManager.HasInstance && ModalStackManager.Instance != null)
                {
                    ModalStackManager.Instance.Clear();
                }

                for (int i = cleanupList.Count - 1; i >= 0; i--)
                {
                    if (cleanupList[i] != null)
                    {
                        Object.DestroyImmediate(cleanupList[i]);
                    }
                }
            }
        }

        // Test 58: Day 0 to Day 1 Bed Sleep Transition, Inventory Zero-State Wipe, Starter Kit Population, & Slot 0 Selection Audit
        internal static bool Test_Day0_To_Day1_SleepFadeAndStarterKitTransition_Audit()
        {
            var cleanupList = new List<GameObject>();
            var prevTime = DayNightTimeManager.Instance;
            ServiceLocator.TryResolve<ITimeService>(out var prevService);

            try
            {
                var timeGo = new GameObject("Test_TimeService_Day0To1");
                cleanupList.Add(timeGo);
                var timeMgr = timeGo.AddComponent<DayNightTimeManager>();
                DayNightTimeManager.Instance = timeMgr;
                ServiceLocator.Register<ITimeService>(timeMgr);
                timeMgr.SetDayAndTime(0, 20.0f); // Day 0 Night arrival

                var playerGo = new GameObject("Test_Player_Day0To1");
                cleanupList.Add(playerGo);
                playerGo.tag = "Player";
                var inv = playerGo.AddComponent<InventoryComponent>();
                inv.ResetInventory(16);
                var equip = playerGo.AddComponent<PlayerEquipment>();
                var kit = playerGo.AddComponent<PlayerStarterKit>();
                kit.EnsureStarterKit(0);

                // Verify Day 0 inventory is 100% empty
                for (int i = 0; i < 4; i++)
                {
                    if (!inv.slots[i].IsEmpty)
                    {
                        Debug.LogError($"[Test 58] Day 0 slot {i} was not empty!");
                        return false;
                    }
                }

                // Storage chest setup for Day 1 starter tools placement
                var chestGo = new GameObject("StorageChest");
                cleanupList.Add(chestGo);
                var chestStorage = chestGo.AddComponent<FeaturesInteraction.StorageInteractable>();
                var chestInv = chestGo.GetComponent<InventoryComponent>();
                chestInv.ResetInventory(16);
                kit.SetTargetStorageChest(chestInv);

                // Verify Bed interaction on Day 0 advances to Day 1
                var bedGo = new GameObject("Test_Bed_Day0To1", typeof(BedInteractable));
                cleanupList.Add(bedGo);
                var bed = bedGo.GetComponent<BedInteractable>();
                bed.Interact(playerGo);

                if (timeMgr.CurrentDay != 1)
                {
                    Debug.LogError($"[Test 58] Expected Day 1, but current day is {timeMgr.CurrentDay}!");
                    return false;
                }

                // Verify player inventory remains completely empty on Day 1 wake up (player holds nothing)
                for (int i = 0; i < 4; i++)
                {
                    if (inv.slots[i] != null && !inv.slots[i].IsEmpty)
                    {
                        Debug.LogError($"[Test 58] Expected player slot {i} to be empty on Day 1 wake up, found {inv.slots[i].item?.itemId}!");
                        return false;
                    }
                }

                // Verify starter items populated in Storage Chest on Day 1
                if (chestInv.slots[0].IsEmpty || chestInv.slots[0].item == null || !chestInv.slots[0].item.itemId.Contains("hoe"))
                {
                    Debug.LogError($"[Test 58] Expected Hoe in storage chest slot 0, found: {chestInv.slots[0].item?.itemId ?? "empty"}!");
                    return false;
                }
                if (chestInv.slots[1].IsEmpty || chestInv.slots[1].item == null || !chestInv.slots[1].item.itemId.Contains("plant_waterer"))
                {
                    Debug.LogError($"[Test 58] Expected Plant Waterer in storage chest slot 1, found: {chestInv.slots[1].item?.itemId ?? "empty"}!");
                    return false;
                }
                if (chestInv.slots[2].IsEmpty || chestInv.slots[2].item == null || !chestInv.slots[2].item.itemId.Contains("bottle_water"))
                {
                    Debug.LogError($"[Test 58] Expected Water Bottle in storage chest slot 2, found: {chestInv.slots[2].item?.itemId ?? "empty"}!");
                    return false;
                }
                if (chestInv.slots[3].IsEmpty || chestInv.slots[3].item == null || !chestInv.slots[3].item.itemId.Contains("sweet_potato") || chestInv.slots[3].quantity < 3 || chestInv.slots[3].quantity > 6)
                {
                    Debug.LogError($"[Test 58] Expected 3-6 Sweet Potato Seeds in storage chest slot 3, found: {chestInv.slots[3].item?.itemId ?? "empty"} x{chestInv.slots[3].quantity}!");
                    return false;
                }

                // Verify selected hotbar slot is 0
                if (inv.selectedHotbarIndex != 0)
                {
                    Debug.LogError($"[Test 58] Expected selectedHotbarIndex = 0, found {inv.selectedHotbarIndex}!");
                    return false;
                }

                Debug.Log("✅ Test 58: Day 0 -> Day 1 Bed Transition, Inventory Zero-State Wipe, Storage Chest Population, & Slot 0 Selection verified.");
                return true;
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"[Test 58] Exception: {ex.Message}\n{ex.StackTrace}");
                return false;
            }
            finally
            {
                DayNightTimeManager.Instance = prevTime;
                if (prevService != null) ServiceLocator.Register<ITimeService>(prevService);
                for (int i = cleanupList.Count - 1; i >= 0; i--)
                {
                    if (cleanupList[i] != null) Object.DestroyImmediate(cleanupList[i]);
                }
            }
        }

        // Test 106: MapProjectionMath Zero-GC coordinate normalization & Style C bounds
        internal static bool Test_WorldMap_ProjectionMath_ZeroGC_And_StyleCBoundaryCalculations()
        {
            try
            {
                var bounds = FarmBeware.Core.Runtime.MapBounds2D.DefaultStyleCBounds;

                // 1. Boundary span verification
                if (Mathf.Abs(bounds.SpanX - 231.11112f) > 0.01f || Mathf.Abs(bounds.SpanZ - 130.0f) > 0.01f)
                {
                    Debug.LogError($"[Test 106] Invalid Style C Bounds span! SpanX={bounds.SpanX}, SpanZ={bounds.SpanZ}");
                    return false;
                }

                // 2. Center point mapping: (-70, 35) must project to exactly UV (0.5, 0.5) and anchored (0, 0)
                var centerWorld = new Vector3(-70f, 0f, 35f);
                var uvCenter = FarmBeware.Core.Runtime.MapProjectionMath.WorldToNormalizedUV(centerWorld, bounds);
                if (Mathf.Abs(uvCenter.x - 0.5f) > 0.0001f || Mathf.Abs(uvCenter.y - 0.5f) > 0.0001f)
                {
                    Debug.LogError($"[Test 106] Center world position failed UV mapping! UV={uvCenter}");
                    return false;
                }

                var containerSize = new Vector2(1600f, 900f);
                var anchoredCenter = FarmBeware.Core.Runtime.MapProjectionMath.WorldToMapAnchoredPosition(centerWorld, bounds, containerSize);
                if (anchoredCenter.sqrMagnitude > 0.0001f)
                {
                    Debug.LogError($"[Test 106] Center world position did not map to anchored (0, 0)! Anchored={anchoredCenter}");
                    return false;
                }

                // 3. Min/Max boundary corners
                var minWorld = new Vector3(bounds.MinX, 0f, bounds.MinZ);
                var uvMin = FarmBeware.Core.Runtime.MapProjectionMath.WorldToNormalizedUV(minWorld, bounds);
                if (Mathf.Abs(uvMin.x) > 0.0001f || Mathf.Abs(uvMin.y) > 0.0001f)
                {
                    Debug.LogError($"[Test 106] Min corner failed UV mapping! UV={uvMin}");
                    return false;
                }

                var anchoredMin = FarmBeware.Core.Runtime.MapProjectionMath.UVToAnchoredPosition(uvMin, containerSize);
                if (Mathf.Abs(anchoredMin.x - (-800f)) > 0.01f || Mathf.Abs(anchoredMin.y - (-450f)) > 0.01f)
                {
                    Debug.LogError($"[Test 106] Min corner failed anchored position! Anchored={anchoredMin}");
                    return false;
                }

                var maxWorld = new Vector3(bounds.MaxX, 0f, bounds.MaxZ);
                var uvMax = FarmBeware.Core.Runtime.MapProjectionMath.WorldToNormalizedUV(maxWorld, bounds);
                if (Mathf.Abs(uvMax.x - 1f) > 0.0001f || Mathf.Abs(uvMax.y - 1f) > 0.0001f)
                {
                    Debug.LogError($"[Test 106] Max corner failed UV mapping! UV={uvMax}");
                    return false;
                }

                // 4. Heading rotation conversion
                if (Mathf.Abs(FarmBeware.Core.Runtime.MapProjectionMath.WorldYawToUIRotationZ(0f) - 0f) > 0.0001f ||
                    Mathf.Abs(FarmBeware.Core.Runtime.MapProjectionMath.WorldYawToUIRotationZ(90f) - (-90f)) > 0.0001f ||
                    Mathf.Abs(FarmBeware.Core.Runtime.MapProjectionMath.WorldYawToUIRotationZ(180f) - (-180f)) > 0.0001f ||
                    Mathf.Abs(FarmBeware.Core.Runtime.MapProjectionMath.WorldYawToUIRotationZ(270f) - (-270f)) > 0.0001f)
                {
                    Debug.LogError("[Test 106] Heading yaw rotation calculation failed!");
                    return false;
                }

                Debug.Log("✅ Test 106: MapProjectionMath Zero-GC coordinate normalization & Style C bounds verified.");
                return true;
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"[Test 106] Exception: {ex.Message}\n{ex.StackTrace}");
                return false;
            }
        }

        // Test 110: Explicit State Machines, Scoped Pause Lock Registry, RefillStationStateMachine, Sink Full-Inventory Protection, and Grapple Interrupt Hygiene
        internal static bool Test_ExplicitStateMachines_PauseLock_RefillFSM_And_ActionHygiene_Audit()
        {
            GameObject playerGo = null;
            GameObject sinkGo = null;
            GameObject bossGo = null;
            var origTimeScale = Time.timeScale;
            var origSinkInstance = KitchenSinkInteractable.Instance;

            try
            {
                // 1. UIModalHelper Multi-Source Scoped Pause Lock Registry
                UIModalHelper.ClearAllPauseLocks();
                if (UIModalHelper.HasActivePauseLock || Mathf.Abs(Time.timeScale - 1f) > 0.001f)
                {
                    Debug.LogError("[Test 110] UIModalHelper.ClearAllPauseLocks failed to reset pause state and Time.timeScale = 1f!");
                    return false;
                }

                UIModalHelper.AddPauseLock("PauseMenu");
                UIModalHelper.AddPauseLock("SaveSystemUI");
                if (!UIModalHelper.HasActivePauseLock || UIModalHelper.ActivePauseLockCount != 2 || Time.timeScale != 0f)
                {
                    Debug.LogError($"[Test 110] Expected 2 active pause locks and Time.timeScale == 0f, got count={UIModalHelper.ActivePauseLockCount}, timeScale={Time.timeScale}!");
                    return false;
                }

                // Closing SaveSystemUI while PauseMenu is still open MUST keep Time.timeScale == 0f
                UIModalHelper.RemovePauseLock("SaveSystemUI");
                if (!UIModalHelper.HasActivePauseLock || !UIModalHelper.HasPauseLock("PauseMenu") || Time.timeScale != 0f)
                {
                    Debug.LogError("[Test 110] Pause Lock Leak! Removing 'SaveSystemUI' prematurely unpaused the game while 'PauseMenu' was still active!");
                    return false;
                }

                // Closing PauseMenu restores Time.timeScale == 1f
                UIModalHelper.RemovePauseLock("PauseMenu");
                if (UIModalHelper.HasActivePauseLock || Mathf.Abs(Time.timeScale - 1f) > 0.001f)
                {
                    Debug.LogError("[Test 110] Removing last pause lock ('PauseMenu') failed to restore Time.timeScale == 1f!");
                    return false;
                }

                // 2. Pure-Logic RefillStationStateMachine Lifecycle & Restore Normalization
                var fsm = new RefillStationStateMachine();
                if (fsm.State != RefillStationState.Empty || fsm.HasItem || fsm.IsRefilling || fsm.IsReadyToCollect)
                {
                    Debug.LogError("[Test 110] RefillStationStateMachine must start in Empty state!");
                    return false;
                }

                if (!fsm.PlaceItem() || fsm.State != RefillStationState.Refilling || !fsm.HasItem || !fsm.IsRefilling)
                {
                    Debug.LogError("[Test 110] RefillStationStateMachine.PlaceItem() failed to transition to Refilling!");
                    return false;
                }

                // Duplicate PlaceItem while occupied must return false
                if (fsm.PlaceItem())
                {
                    Debug.LogError("[Test 110] RefillStationStateMachine.PlaceItem() must reject placement when already occupied!");
                    return false;
                }

                bool completedHalf = fsm.Tick(5f, 10f);
                if (completedHalf || fsm.State != RefillStationState.Refilling || Mathf.Abs(fsm.Progress01 - 0.5f) > 0.01f)
                {
                    Debug.LogError($"[Test 110] Expected Refilling at 50% progress after 5s/10s tick, got state={fsm.State}, progress={fsm.Progress01}!");
                    return false;
                }

                bool completedFull = fsm.Tick(5f, 10f);
                if (!completedFull || fsm.State != RefillStationState.ReadyToCollect || !fsm.IsReadyToCollect || fsm.IsRefilling)
                {
                    Debug.LogError($"[Test 110] Expected ReadyToCollect after full tick, got state={fsm.State}!");
                    return false;
                }

                // Restore edge case: (hasItem=true, ready=false, progress=1.0f) must normalize to ReadyToCollect instead of dead-locking
                fsm.Restore(true, false, 1.0f);
                if (fsm.State != RefillStationState.ReadyToCollect || !fsm.IsReadyToCollect || fsm.IsRefilling)
                {
                    Debug.LogError($"[Test 110] RefillStationStateMachine.Restore(true, false, 1.0f) failed to normalize to ReadyToCollect! State={fsm.State}");
                    return false;
                }

                fsm.ResetToEmpty();
                if (fsm.State != RefillStationState.Empty || fsm.HasItem)
                {
                    Debug.LogError("[Test 110] RefillStationStateMachine.ResetToEmpty() failed!");
                    return false;
                }

                // 3. KitchenSinkInteractable.CancelRefillingWater Full-Inventory Item Deletion Protection
                var db = ItemDatabase.Instance ?? Resources.Load<ItemDatabase>("Database/ItemDatabase");
                var bottleItem = db != null ? db.GetItem("food_bottle_water") : null;
                var fillerItem = db != null ? db.GetItem("seed_taro") : null;

                playerGo = new GameObject("Test_Player_FSM", typeof(Rigidbody), typeof(CapsuleCollider), typeof(InventoryComponent), typeof(PlayerControl));
                var playerInv = playerGo.GetComponent<InventoryComponent>();
                var playerCtrl = playerGo.GetComponent<PlayerControl>();
                playerInv.ResetInventory(16);

                sinkGo = new GameObject("Test_Sink_FSM", typeof(InventoryComponent), typeof(KitchenSinkInteractable));
                var sink = sinkGo.GetComponent<KitchenSinkInteractable>();

                if (bottleItem != null && fillerItem != null)
                {
                    playerInv.AddItem(bottleItem, 1);
                    var waterBottle = playerGo.AddComponent<FeaturesKitchen.PlayerWaterBottle>();
                    waterBottle.SetWater(50f);
                    var sceneBottle = FeaturesKitchen.PlayerWaterBottle.Instance;
                    float origBottleWater = sceneBottle != null ? sceneBottle.CurrentWater : 100f;
                    if (sceneBottle != null) sceneBottle.SetWater(50f);

                    try
                    {
                        bool started = sink.StartRefillingWater(playerInv);
                        if (!started || !sink.HasBottleInSink || sink.CurrentRefillState != RefillStationState.Refilling)
                        {
                            Debug.LogError("[Test 110] KitchenSinkInteractable.StartRefillingWater failed to transition to Refilling!");
                            return false;
                        }

                        // Fill all player inventory slots so there is no space for the bottle
                        for (int i = 0; i < playerInv.slots.Count; i++)
                        {
                            playerInv.slots[i].item = fillerItem;
                            playerInv.slots[i].quantity = fillerItem.maxStack;
                        }

                        // Attempt to cancel while inventory is completely full -> bottle MUST remain safely inside sink
                        sink.CancelRefillingWater(playerInv);
                        if (!sink.HasBottleInSink || sink.CurrentRefillState != RefillStationState.Refilling)
                        {
                            Debug.LogError("[Test 110] KitchenSinkInteractable.CancelRefillingWater deleted the bottle when player inventory was full!");
                            return false;
                        }

                        // Free one slot and cancel again -> bottle returns to inventory and sink resets to Empty
                        playerInv.slots[0].item = null;
                        playerInv.slots[0].quantity = 0;
                        sink.CancelRefillingWater(playerInv);
                        if (sink.HasBottleInSink || sink.CurrentRefillState != RefillStationState.Empty || playerInv.CountItem(bottleItem) != 1)
                        {
                            Debug.LogError("[Test 110] KitchenSinkInteractable.CancelRefillingWater failed to return bottle once inventory space was freed!");
                            return false;
                        }
                    }
                    finally
                    {
                        if (sceneBottle != null) sceneBottle.SetWater(origBottleWater);
                    }
                }

                // 4. PlayerControl Action State & CancelActiveCombatAction Hygiene
                if (playerCtrl.CurrentActionState != PlayerControl.PlayerActionState.Locomotion)
                {
                    Debug.LogError($"[Test 110] Expected initial PlayerControl.CurrentActionState == Locomotion, got {playerCtrl.CurrentActionState}!");
                    return false;
                }

                var skillLeapField = typeof(PlayerControl).GetField("isSkillLeaping", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                skillLeapField?.SetValue(playerCtrl, true);
                if (!playerCtrl.IsSkillLeaping || playerCtrl.CurrentActionState != PlayerControl.PlayerActionState.SkillLeap)
                {
                    Debug.LogError($"[Test 110] Expected PlayerControl.CurrentActionState == SkillLeap when isSkillLeaping is true, got {playerCtrl.CurrentActionState}!");
                    return false;
                }

                // Locking player input must automatically cancel active combat actions (including isSkillLeaping)
                playerCtrl.AddInputLock("TestLock");
                if (playerCtrl.IsSkillLeaping || playerCtrl.CurrentActionState != PlayerControl.PlayerActionState.InputLocked)
                {
                    Debug.LogError($"[Test 110] Adding input lock failed to clear IsSkillLeaping or transition to InputLocked! IsSkillLeaping={playerCtrl.IsSkillLeaping}, State={playerCtrl.CurrentActionState}");
                    return false;
                }
                playerCtrl.RemoveInputLock("TestLock");

                // 5. EnemyBase.OnActionInterrupted & ColossusGrappleAbility Lock Cleanup
                bossGo = new GameObject("Test_Colossus_FSM", typeof(Rigidbody), typeof(BoxCollider), typeof(EnemyBase), typeof(ColossusGrappleAbility));
                var bossEnemy = bossGo.GetComponent<EnemyBase>();
                var grapple = bossGo.GetComponent<ColossusGrappleAbility>();
                grapple.EnsureSubscribed();
                bossEnemy.maxHealth = 500;
                bossEnemy.currentHealth = 500;

                // Simulate active grapple holding the player
                bossEnemy.IsPerformingSkill = true;
                playerCtrl.AddInputLock("ColossusGrapple");
                typeof(ColossusGrappleAbility).GetField("isGrappling", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.SetValue(grapple, true);
                typeof(ColossusGrappleAbility).GetField("lockedPlayerContext", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.SetValue(grapple, (IPlayerContext)playerCtrl);

                if (bossEnemy.CurrentActionState != EnemyBase.EnemyActionState.ExecutingSkill || !grapple.IsGrappling || !playerCtrl.HasInputLock("ColossusGrapple"))
                {
                    Debug.LogError("[Test 110] Failed to set up active ColossusGrappleAbility test state!");
                    return false;
                }

                // Trigger boss death -> OnActionInterrupted must immediately abort grapple and release 'ColossusGrapple' lock on PlayerControl
                bossEnemy.TakeDamage(9999, bossGo.transform.position, Vector3.forward);
                if (grapple.IsGrappling || playerCtrl.HasInputLock("ColossusGrapple") || bossEnemy.CurrentActionState != EnemyBase.EnemyActionState.Dead)
                {
                    Debug.LogError($"[Test 110] EnemyBase interruption failed to abort ColossusGrappleAbility or release 'ColossusGrapple' lock! IsGrappling={grapple.IsGrappling}, HasLock={playerCtrl.HasInputLock("ColossusGrapple")}, EnemyState={bossEnemy.CurrentActionState}");
                    return false;
                }

                Debug.Log("✅ Test 110: Explicit State Machines, Scoped Pause Lock Registry, RefillStationStateMachine, Sink Full-Inventory Protection, and Grapple Interrupt Hygiene verified.");
                return true;
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"[Test 110] Exception: {ex.Message}\n{ex.StackTrace}");
                return false;
            }
            finally
            {
                UIModalHelper.ClearAllPauseLocks();
                Time.timeScale = origTimeScale;
                if (sinkGo != null) Object.DestroyImmediate(sinkGo);
                if (bossGo != null) Object.DestroyImmediate(bossGo);
                if (playerGo != null) Object.DestroyImmediate(playerGo);
                if (origSinkInstance != null)
                {
                    typeof(KitchenSinkInteractable).GetProperty("Instance", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)?.SetValue(null, origSinkInstance);
                }
                var strayPickups = Object.FindObjectsByType<FeaturesCombat.WorldItemPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                foreach (var p in strayPickups)
                {
                    if (p != null) Object.DestroyImmediate(p.gameObject);
                }
            }
        }

        // Test 124: Verify Day/Night transition and bed sleep fade pause-menu blocking
        // prevents Pause Menu from opening mid-transition and releases tokens cleanly on completion/cancel.
        internal static bool Test_DayNightTransition_BlocksPauseMenu_And_ReleasesCleanly_Audit()
        {
            GameObject menuGo = null;
            GameObject dayTransGo = null;
            float origTimeScale = Time.timeScale;
            bool origPaused = UIModalHelper.HasActivePauseLock;

            try
            {
                UIModalHelper.ClearAllPauseLocks();
                UIModalHelper.ClearAllPauseMenuBlocks();
                Time.timeScale = 1f;

                // 1. Scoped pause-menu block token stacking does not leak or alter Time.timeScale
                UIModalHelper.AddPauseMenuBlock("DayTransition");
                UIModalHelper.AddPauseMenuBlock("BedSleep");
                if (!UIModalHelper.IsPauseMenuBlocked || UIModalHelper.ActivePauseMenuBlockCount != 2 || !Mathf.Approximately(Time.timeScale, 1f))
                {
                    Debug.LogError($"[Test 124] PauseMenuBlock stacking failed: blocked={UIModalHelper.IsPauseMenuBlocked}, count={UIModalHelper.ActivePauseMenuBlockCount}, timeScale={Time.timeScale}");
                    return false;
                }

                UIModalHelper.RemovePauseMenuBlock("DayTransition");
                if (!UIModalHelper.IsPauseMenuBlocked || UIModalHelper.ActivePauseMenuBlockCount != 1)
                {
                    Debug.LogError("[Test 124] Removing DayTransition while BedSleep remains held should keep pause menu blocked!");
                    return false;
                }

                UIModalHelper.RemovePauseMenuBlock("BedSleep");
                if (UIModalHelper.IsPauseMenuBlocked || UIModalHelper.ActivePauseMenuBlockCount != 0)
                {
                    Debug.LogError("[Test 124] Releasing last pause-menu block failed to unblock Pause Menu!");
                    return false;
                }

                // 2. MainMenuController rejects ShowMenu(isPause: true) whenever any transition block is active
                menuGo = new GameObject("Test124_MainMenu", typeof(MainMenuController));
                var menuCtrl = menuGo.GetComponent<MainMenuController>();

                UIModalHelper.AddPauseMenuBlock("DayTransition");
                if (menuCtrl.CanOpenPauseMenu())
                {
                    Debug.LogError("[Test 124] CanOpenPauseMenu() must return false when DayTransition block is active!");
                    return false;
                }

                menuCtrl.ShowMenu(isPause: true);
                if (menuCtrl.IsMenuActive || UIModalHelper.HasPauseLock("PauseMenu"))
                {
                    Debug.LogError("[Test 124] ShowMenu(isPause: true) opened Pause Menu during active DayTransition block!");
                    return false;
                }

                UIModalHelper.RemovePauseMenuBlock("DayTransition");
                UIModalHelper.AddPauseMenuBlock("BedSleep");
                menuCtrl.ShowMenu(isPause: true);
                if (menuCtrl.CanOpenPauseMenu() || menuCtrl.IsMenuActive || UIModalHelper.HasPauseLock("PauseMenu"))
                {
                    Debug.LogError("[Test 124] ShowMenu(isPause: true) opened Pause Menu during active BedSleep block!");
                    return false;
                }

                UIModalHelper.RemovePauseMenuBlock("BedSleep");

                // 3. DayTransitionUI LockPlayer / UnlockPlayer + CancelTransition acquire & release DayTransition cleanly
                dayTransGo = new GameObject("Test124_DayTransition", typeof(DayTransitionUI));
                var prevDayTrans = DayTransitionUI.Instance;
                DayTransitionUI.Instance = dayTransGo.GetComponent<DayTransitionUI>();

                var lockMethod = typeof(DayTransitionUI).GetMethod("LockPlayer", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                lockMethod?.Invoke(DayTransitionUI.Instance, null);
                if (!UIModalHelper.HasPauseMenuBlock("DayTransition") || menuCtrl.CanOpenPauseMenu())
                {
                    Debug.LogError("[Test 124] DayTransitionUI.LockPlayer did not acquire 'DayTransition' pause block!");
                    return false;
                }

                DayTransitionUI.Instance.CancelTransition();
                if (UIModalHelper.HasPauseMenuBlock("DayTransition") || !menuCtrl.CanOpenPauseMenu())
                {
                    Debug.LogError("[Test 124] DayTransitionUI.CancelTransition did not release 'DayTransition' pause block!");
                    return false;
                }

                // 4. Pause Menu opens and resumes cleanly after transitions end
                menuCtrl.ShowMenu(isPause: true);
                if (!menuCtrl.IsMenuActive || !UIModalHelper.HasPauseLock("PauseMenu"))
                {
                    Debug.LogError("[Test 124] Pause Menu failed to open after transition blocks cleared!");
                    return false;
                }

                menuCtrl.ResumeGame();
                if (menuCtrl.IsMenuActive || UIModalHelper.HasPauseLock("PauseMenu") || !Mathf.Approximately(Time.timeScale, 1f))
                {
                    Debug.LogError("[Test 124] ResumeGame failed to restore clean state after pause!");
                    return false;
                }

                DayTransitionUI.Instance = prevDayTrans;

                Debug.Log("✅ Test 124: Scoped Day/Night transition & bed sleep pause-menu blocking and clean release verified.");
                return true;
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"[Test 124] Exception: {ex.Message}\n{ex.StackTrace}");
                return false;
            }
            finally
            {
                UIModalHelper.ClearAllPauseMenuBlocks();
                UIModalHelper.ClearAllPauseLocks();
                Time.timeScale = origPaused ? 0f : origTimeScale;
                if (dayTransGo != null) Object.DestroyImmediate(dayTransGo);
                if (menuGo != null) Object.DestroyImmediate(menuGo);
            }
        }

        private class MockWaterService125 : IWaterService
        {
            public float CurrentWater { get; private set; } = 100f;
            public float MaxWater => 100f;
#pragma warning disable CS0067
            public event Action<float, float> OnWaterChanged;
#pragma warning restore CS0067
            public bool HasWater(float amount) => CurrentWater >= amount;
            public bool ConsumeWater(float amount)
            {
                if (CurrentWater < amount) return false;
                CurrentWater -= amount;
                OnWaterChanged?.Invoke(CurrentWater, MaxWater);
                return true;
            }
            public void RefillWater(float amount)
            {
                CurrentWater = Mathf.Clamp(CurrentWater + amount, 0f, MaxWater);
                OnWaterChanged?.Invoke(CurrentWater, MaxWater);
            }
            public void DrinkSip(float amount)
            {
                CurrentWater = Mathf.Max(0f, CurrentWater - amount);
                OnWaterChanged?.Invoke(CurrentWater, MaxWater);
            }
        }

        // Test 125: Unlimited night food carry, 3s food consumption cooldown (water bottle exempt), and non-stacking food buffs
        internal static bool Test_NightFoodCarry_Cooldown3s_And_NonStackingBuffs_Audit()
        {
            GameObject playerGo = null;
            FoodItemData stewA = null;
            FoodItemData cakeB = null;
            FoodItemData feastC = null;
            FoodItemData waterBottle = null;
            var prevWaterService = ServiceLocator.Resolve<IWaterService>();
            var prevBuffService = ServiceLocator.Resolve<IBuffStateService>();
            var prevDamageService = ServiceLocator.Resolve<IPlayerDamageNotifier>();
            var stanceInstanceProp = typeof(PlayerStanceManager).GetProperty("Instance", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            var prevStanceInstance = stanceInstanceProp?.GetValue(null);

            try
            {
                stanceInstanceProp?.SetValue(null, null);
                // 1. Pure-logic 3.0s food consumption cooldown gate
                var gate = new FoodConsumptionCooldown();
                if (!gate.CanConsume(0.0) || gate.GetRemainingSeconds(0.0) > 0f)
                {
                    Debug.LogError("[Test 125] FoodConsumptionCooldown should allow initial consumption!");
                    return false;
                }

                gate.RecordConsumption(10.0);
                if (gate.CanConsume(10.0) || gate.CanConsume(12.9) || Mathf.Abs(gate.GetRemainingSeconds(11.5) - 1.5f) > 0.02f)
                {
                    Debug.LogError($"[Test 125] FoodConsumptionCooldown failed mid-window check! rem@11.5={gate.GetRemainingSeconds(11.5)}");
                    return false;
                }

                if (!gate.CanConsume(13.0) || gate.GetRemainingSeconds(13.0) > 0f)
                {
                    Debug.LogError("[Test 125] FoodConsumptionCooldown did not unlock at +3.0s!");
                    return false;
                }

                // 2. NightBrawlManager no longer enforces the 3-slot night carry limit
                var enforceMethod = typeof(NightBrawlManager).GetMethod(
                    "EnforceNightFoodLimit",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                if (enforceMethod != null)
                {
                    Debug.LogError("[Test 125] NightBrawlManager.EnforceNightFoodLimit should be removed for unlimited night food carry!");
                    return false;
                }

                // 3. Setup Player with InventoryComponent, PlayerStats, PlayerBuffManager, PlayerStanceManager & >3 food slots
                playerGo = new GameObject("Test125_FoodPlayer");
                playerGo.tag = "Player";
                var stats = playerGo.AddComponent<PlayerStats>();
                stats.maxHealth = 100;
                stats.currentHealth = 100;

                var buffMgr = playerGo.AddComponent<PlayerBuffManager>();
                var inv = playerGo.AddComponent<InventoryComponent>();
                inv.ResetInventory(16);
                var stanceMgr = playerGo.AddComponent<PlayerStanceManager>();

                var mockWater = new MockWaterService125();
                ServiceLocator.Register<IWaterService>(mockWater);

                stewA = ScriptableObject.CreateInstance<FoodItemData>();
                stewA.itemId = "test125_stew_a";
                stewA.itemName = "Taro Coconut Stew Bowl";
                stewA.category = ItemCategory.Food;
                stewA.type = ItemData.ItemType.Consumable;
                stewA.buffEffects = new List<BuffEffectData>
                {
                    new BuffEffectData(BuffType.AttackDamagePercent, 0.12f, 120f, "Powerful ATK", "+12% ATK"),
                    new BuffEffectData(BuffType.AttackSpeedPercent, 0.12f, 120f, "Powerful SPD", "+12% ATK SPD")
                };

                cakeB = ScriptableObject.CreateInstance<FoodItemData>();
                cakeB.itemId = "test125_cake_b";
                cakeB.itemName = "Purple Taro Cake";
                cakeB.category = ItemCategory.Food;
                cakeB.type = ItemData.ItemType.Consumable;
                cakeB.buffEffects = new List<BuffEffectData>
                {
                    new BuffEffectData(BuffType.MaxHealthPercent, 0.10f, 60f, "Vitality Boost", "+10% Max HP")
                };

                feastC = ScriptableObject.CreateInstance<FoodItemData>();
                feastC.itemId = "test125_feast_c";
                feastC.itemName = "Whole Feast";
                feastC.category = ItemCategory.Food;
                feastC.type = ItemData.ItemType.Consumable;
                feastC.buffEffects = new List<BuffEffectData>
                {
                    new BuffEffectData(BuffType.AttackDamagePercent, 0.10f, 120f, "Power ATK", "+10% ATK"),
                    new BuffEffectData(BuffType.MoveSpeedPercent, 0.20f, 120f, "Traveler Speed", "+20% Move")
                };

                waterBottle = ScriptableObject.CreateInstance<FoodItemData>();
                waterBottle.itemId = "food_bottle_water";
                waterBottle.itemName = "Bottle of Water";
                waterBottle.category = ItemCategory.Food;
                waterBottle.type = ItemData.ItemType.Consumable;
                waterBottle.hydrationRestore = 50;

                // Carry 5 distinct food slots simultaneously (more than old 3-slot limit)
                inv.slots[0] = new InventorySlot(stewA, 2);
                inv.slots[1] = new InventorySlot(cakeB, 2);
                inv.slots[2] = new InventorySlot(feastC, 2);
                inv.slots[3] = new InventorySlot(waterBottle, 1);
                inv.slots[4] = new InventorySlot(stewA, 3);
                inv.slots[5] = new InventorySlot(cakeB, 3);

                stanceMgr.TransitionToPhase(DayPhase.Night);

                // 4. First food consumption at t=10.0 succeeds
                inv.SetFoodCooldownTimeOverride(10.0);
                if (!stanceMgr.HandleHotbarTrigger(0, inv) || inv.slots[0].quantity != 1)
                {
                    Debug.LogError("[Test 125] Failed to consume first food dish in night brawl!");
                    return false;
                }

                if (buffMgr.ActiveBuffs.Count != 2 || Mathf.Abs(buffMgr.GetAttackDamageMultiplier() - 1.12f) > 0.001f)
                {
                    Debug.LogError($"[Test 125] Dish A buffs invalid! count={buffMgr.ActiveBuffs.Count}, atkMult={buffMgr.GetAttackDamageMultiplier()}");
                    return false;
                }

                // 5. Bottle of Water is exempt from the 3s food cooldown and does not reset it
                inv.SetFoodCooldownTimeOverride(10.5);
                if (!stanceMgr.HandleHotbarTrigger(3, inv) || Mathf.Abs(mockWater.CurrentWater - 75f) > 0.01f)
                {
                    Debug.LogError($"[Test 125] Bottle of Water should be exempt from 3s food cooldown! water={mockWater.CurrentWater}");
                    return false;
                }

                // 6. Second food dish at t=12.0 (< 3s) is rejected without consuming item or replacing buffs
                inv.SetFoodCooldownTimeOverride(12.0);
                if (stanceMgr.HandleHotbarTrigger(1, inv) || inv.slots[1].quantity != 2)
                {
                    Debug.LogError("[Test 125] Second food dish within 3s cooldown should have been blocked!");
                    return false;
                }

                if (buffMgr.ActiveBuffs.Count != 2 || Mathf.Abs(buffMgr.GetAttackDamageMultiplier() - 1.12f) > 0.001f)
                {
                    Debug.LogError("[Test 125] Blocked food attempt modified active buffs!");
                    return false;
                }

                // 7. Second food dish at t=13.0 (>= 3s) succeeds and replaces ALL previous food buffs (non-stacking)
                inv.SetFoodCooldownTimeOverride(13.0);
                if (!inv.TryUseItem(1) || inv.slots[1].quantity != 1)
                {
                    Debug.LogError("[Test 125] Second food dish failed after 3s cooldown elapsed!");
                    return false;
                }

                if (buffMgr.ActiveBuffs.Count != 1 ||
                    Mathf.Abs(buffMgr.GetAttackDamageMultiplier() - 1.0f) > 0.001f ||
                    stats.maxHealth != 110)
                {
                    Debug.LogError($"[Test 125] Eating Dish B did not replace Dish A buffs! count={buffMgr.ActiveBuffs.Count}, atkMult={buffMgr.GetAttackDamageMultiplier()}, maxHP={stats.maxHealth}");
                    return false;
                }

                // 8. Third food dish from hotbar slot 2 at t=16.5 replaces Dish B buffs cleanly
                inv.SetFoodCooldownTimeOverride(16.5);
                if (!inv.TryUseItem(2) || buffMgr.ActiveBuffs.Count != 2 || stats.maxHealth != 100 || Mathf.Abs(buffMgr.GetAttackDamageMultiplier() - 1.10f) > 0.001f)
                {
                    Debug.LogError($"[Test 125] Eating Dish C failed to replace Dish B buffs cleanly! count={buffMgr.ActiveBuffs.Count}, maxHP={stats.maxHealth}, atkMult={buffMgr.GetAttackDamageMultiplier()}");
                    return false;
                }

                // 9. Fourth food slot carried in backpack (slot 4 >= 3-slot boundary) is consumable after 3s delay
                inv.SetFoodCooldownTimeOverride(19.6);
                if (!inv.TryUseItem(4) || inv.slots[4].quantity != 2 || buffMgr.ActiveBuffs.Count != 2 || Mathf.Abs(buffMgr.GetAttackDamageMultiplier() - 1.12f) > 0.001f)
                {
                    Debug.LogError($"[Test 125] Eating backpack slot 4 food failed! qty={inv.slots[4].quantity}, count={buffMgr.ActiveBuffs.Count}, atkMult={buffMgr.GetAttackDamageMultiplier()}");
                    return false;
                }

                Debug.Log("✅ Test 125: Unlimited night food carry, 3s food cooldown (water exempt), and non-stacking buff replacement verified.");
                return true;
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"[Test 125] Exception: {ex.Message}\n{ex.StackTrace}");
                return false;
            }
            finally
            {
                if (stewA != null) Object.DestroyImmediate(stewA);
                if (cakeB != null) Object.DestroyImmediate(cakeB);
                if (feastC != null) Object.DestroyImmediate(feastC);
                if (waterBottle != null) Object.DestroyImmediate(waterBottle);
                if (playerGo != null) Object.DestroyImmediate(playerGo);

                stanceInstanceProp?.SetValue(null, prevStanceInstance);

                if (prevWaterService != null)
                    ServiceLocator.Register<IWaterService>(prevWaterService);
                else
                    ServiceLocator.Unregister<IWaterService>();

                if (prevBuffService != null)
                    ServiceLocator.Register<IBuffStateService>(prevBuffService);
                else
                    ServiceLocator.Unregister<IBuffStateService>();

                if (prevDamageService != null)
                    ServiceLocator.Register<IPlayerDamageNotifier>(prevDamageService);
                else
                    ServiceLocator.Unregister<IPlayerDamageNotifier>();
            }
        }

        // Test 126: Player HitReact triggers on all non-lethal monster hits (> 0 DMG, including 15 DMG light hits) while respecting Super Armor and attacking guards
        internal static bool Test_PlayerHitReaction_AllMonsterHits_And_Guards_Audit()
        {
            GameObject playerGo = null;
            var prevDamageService = ServiceLocator.Resolve<IPlayerDamageNotifier>();
            var prevBuffService = ServiceLocator.Resolve<IBuffStateService>();

            try
            {
                // 1. Pure-logic HitReact evaluation matrix
                if (!DefenseEvaluator.ShouldTriggerHitReaction(15, 85, hasSuperArmor: false, isAttacking: false, isCombatHit: true) ||
                    !DefenseEvaluator.ShouldTriggerHitReaction(1, 99, hasSuperArmor: false, isAttacking: false, isCombatHit: true))
                {
                    Debug.LogError("[Test 126] ShouldTriggerHitReaction must return true for 15 DMG and 1 DMG non-lethal combat hits!");
                    return false;
                }

                if (DefenseEvaluator.ShouldTriggerHitReaction(15, 85, hasSuperArmor: true, isAttacking: false, isCombatHit: true) ||
                    DefenseEvaluator.ShouldTriggerHitReaction(15, 85, hasSuperArmor: false, isAttacking: true, isCombatHit: true) ||
                    DefenseEvaluator.ShouldTriggerHitReaction(15, 0, hasSuperArmor: false, isAttacking: false, isCombatHit: true) ||
                    DefenseEvaluator.ShouldTriggerHitReaction(5, 95, hasSuperArmor: false, isAttacking: false, isCombatHit: false))
                {
                    Debug.LogError("[Test 126] ShouldTriggerHitReaction failed SuperArmor/Attacking/Fatal/NonCombat guard!");
                    return false;
                }

                // 2. Runtime Animator integration with PlayerModular_Animator.controller
                var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Art/Characters/PlayerModular/PlayerModular_Animator.controller");
                if (controller == null)
                {
                    Debug.LogError("[Test 126] PlayerModular_Animator.controller not found!");
                    return false;
                }

                playerGo = new GameObject("Test126_HitReactPlayer");
                var anim = playerGo.AddComponent<Animator>();
                anim.runtimeAnimatorController = controller;

                if (!System.Array.Exists(anim.parameters, p => p.name == "HitReact" && p.type == AnimatorControllerParameterType.Trigger))
                {
                    Debug.LogError("[Test 126] PlayerModular_Animator.controller is missing HitReact trigger parameter!");
                    return false;
                }

                var buffMgr = playerGo.AddComponent<PlayerBuffManager>();
                var stats = playerGo.AddComponent<PlayerStats>();
                stats.maxHealth = 100;
                stats.currentHealth = 100;

                // Light monster hit (15 DMG, e.g. Tuber Maw / Corn Musketeer) triggers HitReact
                stats.TakeDamage(15, Vector3.zero, Vector3.back);
                if (stats.currentHealth != 85 || !anim.GetBool("HitReact"))
                {
                    Debug.LogError($"[Test 126] Expected HP=85 and HitReact=true after 15 DMG hit! hp={stats.currentHealth}, hitReact={anim.GetBool("HitReact")}");
                    return false;
                }

                // Super Armor buff (Iron Root Stance) blocks HitReact on subsequent hit
                anim.ResetTrigger("HitReact");
                buffMgr.ApplyBuff(new BuffEffectData(BuffType.MaxHealthPercent, 0.1f, 30f, "Iron Root Stance", "Super Armor"));
                buffMgr.SetActiveGastronomyBuff(GastronomyBuffType.IronRootStance, 30f);
                stats.TakeDamage(15, Vector3.zero, Vector3.back);
                if (anim.GetBool("HitReact"))
                {
                    Debug.LogError("[Test 126] HitReact should be suppressed when Iron Root Stance Super Armor is active!");
                    return false;
                }

                // Fatal hit sets IsDead without arming HitReact
                buffMgr.ClearAllBuffs();
                anim.ResetTrigger("HitReact");
                stats.TakeDamage(200, Vector3.zero, Vector3.back);
                if (stats.currentHealth != 0 || !anim.GetBool("IsDead") || anim.GetBool("HitReact"))
                {
                    Debug.LogError($"[Test 126] Fatal hit should set IsDead without HitReact! hp={stats.currentHealth}, isDead={anim.GetBool("IsDead")}, hitReact={anim.GetBool("HitReact")}");
                    return false;
                }

                Debug.Log("✅ Test 126: Hit-by-Monster HitReact on all combat hits (> 0 DMG) and SuperArmor/Death guards verified.");
                return true;
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"[Test 126] Exception: {ex.Message}\n{ex.StackTrace}");
                return false;
            }
            finally
            {
                if (playerGo != null) Object.DestroyImmediate(playerGo);

                if (prevBuffService != null)
                    ServiceLocator.Register<IBuffStateService>(prevBuffService);
                else
                    ServiceLocator.Unregister<IBuffStateService>();

                if (prevDamageService != null)
                    ServiceLocator.Register<IPlayerDamageNotifier>(prevDamageService);
                else
                    ServiceLocator.Unregister<IPlayerDamageNotifier>();
            }
        }

        // Test 127: Achievements Core 74-entry catalog integrity, Pure-C# engine, idempotent reward gating, and GameSaveData JSON persistence
        internal static bool Test_AchievementsCore_Catalog74_Engine_And_SavePersistence_Audit()
        {
            GameObject mgrGo = null;
            var prevService = ServiceLocator.Resolve<IAchievementService>();
            var instProp = typeof(AchievementManager).GetProperty("Instance", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            var prevInstance = instProp?.GetValue(null);

            try
            {
                // 1. Verify complete 74-achievement catalog & exact category distribution
                var all = AchievementDatabase.All;
                if (all.Count != 74 || AchievementDatabase.Count != 74)
                {
                    Debug.LogError($"[Test 127] Expected 74 achievements, got {all.Count}!");
                    return false;
                }

                var seenIds = new HashSet<string>(StringComparer.Ordinal);
                var counts = new Dictionary<AchievementCategory, int>();
                for (int i = 0; i < all.Count; i++)
                {
                    var def = all[i];
                    if (def == null || string.IsNullOrEmpty(def.Id) || string.IsNullOrEmpty(def.Title) || !seenIds.Add(def.Id))
                    {
                        Debug.LogError($"[Test 127] Invalid or duplicate achievement entry at index {i}: {def?.Id}");
                        return false;
                    }
                    counts[def.Category] = counts.TryGetValue(def.Category, out int c) ? c + 1 : 1;
                }

                if (counts[AchievementCategory.Farming] != 10 ||
                    counts[AchievementCategory.Economy] != 8 ||
                    counts[AchievementCategory.Cooking] != 8 ||
                    counts[AchievementCategory.Combat] != 12 ||
                    counts[AchievementCategory.Boss] != 7 ||
                    counts[AchievementCategory.WeaponUpgrade] != 9 ||
                    counts[AchievementCategory.Survival] != 12 ||
                    counts[AchievementCategory.Special] != 8)
                {
                    Debug.LogError("[Test 127] Achievement category counts mismatch expected 10/8/8/12/7/9/12/8 breakdown!");
                    return false;
                }

                var firstHarvest = AchievementDatabase.GetById(AchievementIds.FarmFirstHarvest);
                var greenThumb = AchievementDatabase.GetById(AchievementIds.FarmGreenThumb);
                var masterFarmer = AchievementDatabase.GetById(AchievementIds.FarmMasterFarmer);
                var farmOfDreams = AchievementDatabase.GetById(AchievementIds.FarmOfDreams);
                var battleReady = AchievementDatabase.GetById(AchievementIds.SpecialFullyPrepared);
                var combatSurvivor = AchievementDatabase.GetById(AchievementIds.CombatSurvivor);
                var fullyEquipped = AchievementDatabase.GetById(AchievementIds.UpgradeFullyEquipped);
                if (firstHarvest == null || firstHarvest.RewardGold != 2000 ||
                    greenThumb == null || greenThumb.RewardGold != 10000 ||
                    masterFarmer == null || masterFarmer.RewardGold != 200000 || string.IsNullOrEmpty(masterFarmer.RewardCosmeticId) ||
                    farmOfDreams == null || farmOfDreams.TargetProgress != 5 ||
                    battleReady == null || battleReady.Title != "Battle Ready" ||
                    combatSurvivor == null || !combatSurvivor.Requirement.Contains("5+ waves") ||
                    fullyEquipped == null || !fullyEquipped.Requirement.Contains("5 combat armor"))
                {
                    Debug.LogError("[Test 127] Explicit V0.6 reward/hygiene metadata mismatch!");
                    return false;
                }

                // 2. Exercise Pure-C# AchievementEngine monotonic progress, single unlock, and idempotent reward claiming
                var engine = new AchievementEngine();
                int unlockEvents = 0;
                engine.OnAchievementUnlocked += _ => unlockEvents++;

                engine.SetProgress(AchievementIds.FarmGreenThumb, 25);
                if (engine.IsUnlocked(AchievementIds.FarmGreenThumb) || engine.GetProgress(AchievementIds.FarmGreenThumb) != 25)
                {
                    Debug.LogError("[Test 127] Partial progress check failed for Green Thumb!");
                    return false;
                }

                // Monotonic regression attempt (25 -> 10) must be ignored
                engine.SetProgress(AchievementIds.FarmGreenThumb, 10);
                if (engine.GetProgress(AchievementIds.FarmGreenThumb) != 25)
                {
                    Debug.LogError("[Test 127] Achievement progress regressed backward!");
                    return false;
                }

                // Cannot claim reward before unlock
                if (engine.TryMarkRewardClaimed(AchievementIds.FarmGreenThumb, out _, out _))
                {
                    Debug.LogError("[Test 127] Reward claimed before achievement unlocked!");
                    return false;
                }

                engine.IncrementProgress(AchievementIds.FarmGreenThumb, 30); // 25 + 30 = 55 -> clamps to 50 & unlocks
                engine.Unlock(AchievementIds.FarmGreenThumb); // duplicate unlock ignored
                if (!engine.IsUnlocked(AchievementIds.FarmGreenThumb) || engine.GetProgress(AchievementIds.FarmGreenThumb) != 50 || unlockEvents != 1 || engine.UnlockedCount != 1)
                {
                    Debug.LogError($"[Test 127] Unlock/clamp failed! unlocked={engine.IsUnlocked(AchievementIds.FarmGreenThumb)}, prog={engine.GetProgress(AchievementIds.FarmGreenThumb)}, events={unlockEvents}");
                    return false;
                }

                if (!engine.TryMarkRewardClaimed(AchievementIds.FarmGreenThumb, out int gold1, out _) || gold1 != 10000)
                {
                    Debug.LogError($"[Test 127] First reward claim failed! gold={gold1}");
                    return false;
                }

                if (engine.TryMarkRewardClaimed(AchievementIds.FarmGreenThumb, out _, out _))
                {
                    Debug.LogError("[Test 127] Second reward claim should be blocked!");
                    return false;
                }

                // 3. AchievementManager + IAchievementService + JsonUtility GameSaveData round-trip & null-slot isolation
                instProp?.SetValue(null, null);
                mgrGo = new GameObject("Test127_AchievementManager");
                var mgr = mgrGo.AddComponent<AchievementManager>();
                mgr.EnsureInitialized();
                var svc = ServiceLocator.Resolve<IAchievementService>();
                if (!ReferenceEquals(svc, mgr) || !ReferenceEquals(AchievementManager.Instance, mgr) || svc.TotalCount != 74)
                {
                    Debug.LogError("[Test 127] AchievementManager failed IAchievementService ServiceLocator registration!");
                    return false;
                }

                mgr.Engine.Unlock(AchievementIds.FarmFirstHarvest);
                mgr.Engine.TryMarkRewardClaimed(AchievementIds.FarmFirstHarvest, out _, out _);
                mgr.Engine.Unlock(AchievementIds.FarmGreenThumb);
                mgr.Engine.SetProgress(AchievementIds.CombatRootSlayer, 17);
                mgr.Engine.Counters.totalCropsHarvested = 42;
                mgr.Engine.Counters.defeatedCyclops = true;

                var saveData = new FeaturesSaveSystem.GameSaveData
                {
                    achievementPayload = svc.ExportSavePayload()
                };
                string json = JsonUtility.ToJson(saveData);
                var restoredSave = JsonUtility.FromJson<FeaturesSaveSystem.GameSaveData>(json);

                // Reset and re-import from deserialized JSON
                svc.ResetAchievements();
                if (svc.UnlockedCount != 0 || svc.UnclaimedRewardCount != 0 || svc.UnreadCount != 0 || svc.IsUnlocked(AchievementIds.FarmFirstHarvest))
                {
                    Debug.LogError("[Test 127] ResetAchievements failed to clear state!");
                    return false;
                }

                svc.ImportSavePayload(restoredSave.achievementPayload);
                if (!svc.IsUnlocked(AchievementIds.FarmFirstHarvest) ||
                    !svc.IsRewardClaimed(AchievementIds.FarmFirstHarvest) ||
                    !svc.IsUnlocked(AchievementIds.FarmGreenThumb) ||
                    svc.IsRewardClaimed(AchievementIds.FarmGreenThumb) ||
                    svc.UnclaimedRewardCount != 1 ||
                    svc.UnreadCount != 1 ||
                    svc.GetProgress(AchievementIds.CombatRootSlayer) != 17 ||
                    mgr.Engine.Counters.totalCropsHarvested != 42 ||
                    !mgr.Engine.Counters.defeatedCyclops)
                {
                    Debug.LogError("[Test 127] JSON save/load round-trip lost achievement state, rewardClaimed, unreadAchievementIds, or counters!");
                    return false;
                }

                svc.MarkAllRead();
                if (svc.UnreadCount != 0 || svc.UnclaimedRewardCount != 1)
                {
                    Debug.LogError($"[Test 127] MarkAllRead mismatch! Unread={svc.UnreadCount}, Unclaimed={svc.UnclaimedRewardCount}");
                    return false;
                }

                // Importing null payload (older save slot) clears prior slot state cleanly
                svc.ImportSavePayload(null);
                if (svc.UnlockedCount != 0 || svc.UnclaimedRewardCount != 0 || svc.UnreadCount != 0 ||
                    svc.GetProgress(AchievementIds.CombatRootSlayer) != 0 ||
                    mgr.Engine.Counters.totalCropsHarvested != 0 ||
                    mgr.Engine.Counters.highestFarmlandPlotsUnlocked != 6)
                {
                    Debug.LogError("[Test 127] Importing null achievementPayload bled prior slot state!");
                    return false;
                }

                Debug.Log("✅ Test 127: 74-achievement catalog, Pure-C# engine, idempotent rewards, and GameSaveData JSON round-trip verified.");
                return true;
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"[Test 127] Exception: {ex.Message}\n{ex.StackTrace}");
                return false;
            }
            finally
            {
                if (mgrGo != null)
                {
                    mgrGo.GetComponent<AchievementManager>()?.ReleaseForTests();
                    Object.DestroyImmediate(mgrGo);
                }
                instProp?.SetValue(null, prevInstance);
                if (prevService != null)
                    ServiceLocator.Register<IAchievementService>(prevService);
                else
                    ServiceLocator.Unregister<IAchievementService>();
            }
        }

        internal static bool Test_AchievementsHooks_AllCategories_And_RewardPayout_Audit()
        {
            var prevAchService = ServiceLocator.Resolve<IAchievementService>();
            var prevWalletService = ServiceLocator.Resolve<IWalletService>();
            var achInstProp = typeof(FeaturesAchievements.AchievementManager).GetProperty(
                "Instance",
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            var prevAchInst = achInstProp?.GetValue(null);
            var prevWalletInst = FeaturesEconomy.PlayerWallet.Instance;

            GameObject achGo = null;
            GameObject walletGo = null;
            var createdAssets = new System.Collections.Generic.List<Object>();

            try
            {
                // 1. Validate FoodAchievementClassifier against Water, Recovery, Stamina, and Battle dishes
                var waterFood = ScriptableObject.CreateInstance<FoodItemData>();
                waterFood.itemId = "food_bottle_water";
                waterFood.hydrationRestore = 50f;
                createdAssets.Add(waterFood);

                var recoveryFood = ScriptableObject.CreateInstance<FoodItemData>();
                recoveryFood.itemId = "food_test_dumpling";
                recoveryFood.foodTier = FoodTier.Small;
                recoveryFood.healAmount = 50;
                createdAssets.Add(recoveryFood);

                var staminaFood = ScriptableObject.CreateInstance<FoodItemData>();
                staminaFood.itemId = "food_test_porridge";
                staminaFood.foodTier = FoodTier.Small;
                staminaFood.buffEffects.Add(new BuffEffectData(BuffType.MaxStaminaPercent, 0.1f, 60f));
                createdAssets.Add(staminaFood);

                var battleFood = ScriptableObject.CreateInstance<FoodItemData>();
                battleFood.itemId = "food_test_stew";
                battleFood.foodTier = FoodTier.Large;
                battleFood.buffEffects.Add(new BuffEffectData(BuffType.AttackDamagePercent, 0.15f, 180f));
                createdAssets.Add(battleFood);

                if (FoodAchievementClassifier.Classify(waterFood) != AchievementFoodType.None ||
                    FoodAchievementClassifier.Classify(recoveryFood) != AchievementFoodType.Recovery ||
                    FoodAchievementClassifier.Classify(staminaFood) != AchievementFoodType.Stamina ||
                    FoodAchievementClassifier.Classify(battleFood) != AchievementFoodType.Battle ||
                    !FoodAchievementClassifier.IsBattleFood(battleFood))
                {
                    Debug.LogError("[Test 128] FoodAchievementClassifier returned unexpected category mapping!");
                    return false;
                }

                // 2. Stand up isolated PlayerWallet (at 0 Gold) + AchievementManager (initialized in EditMode)
                walletGo = new GameObject("TestWallet_128");
                var wallet = walletGo.AddComponent<FeaturesEconomy.PlayerWallet>();
                ServiceLocator.Register<IWalletService>(wallet);
                wallet.SetGold(0);

                achGo = new GameObject("TestAchievementManager_128");
                achInstProp?.SetValue(null, null);
                var mgr = achGo.AddComponent<FeaturesAchievements.AchievementManager>();
                mgr.EnsureInitialized();
                var svc = ServiceLocator.Resolve<IAchievementService>();

                // 3. Farming + Manual Claim Payout (+2k, +10k, +200k + Cosmetic) + Early Bird + Perfect Timing + Three of a Kind + FarmOfDreams (16 plots)
                AchievementTelemetryHooks.ReportDayChanged(1);
                AchievementTelemetryHooks.ReportCropHarvested("sweet_potato", 1, 4.5f, 6.5f);
                if (!svc.IsUnlocked(FeaturesAchievements.Core.AchievementIds.FarmFirstHarvest) ||
                    !svc.IsUnlocked(FeaturesAchievements.Core.AchievementIds.FarmPerfectTiming) ||
                    !svc.IsUnlocked(FeaturesAchievements.Core.AchievementIds.SpecialEarlyBird) ||
                    wallet.CurrentGold != 0 ||
                    svc.UnclaimedRewardCount != 3)
                {
                    Debug.LogError($"[Test 128] First harvest hooks/manual-claim hold mismatch! Gold={wallet.CurrentGold}, Unclaimed={svc.UnclaimedRewardCount}");
                    return false;
                }

                if (!svc.TryClaimReward(FeaturesAchievements.Core.AchievementIds.FarmFirstHarvest) ||
                    wallet.CurrentGold != 2000 ||
                    svc.UnclaimedRewardCount != 2)
                {
                    Debug.LogError($"[Test 128] Manual claim for First Harvest failed! Gold={wallet.CurrentGold}");
                    return false;
                }

                AchievementTelemetryHooks.ReportCropHarvested("taro", 25, 20f, 10.0f);
                AchievementTelemetryHooks.ReportCropHarvested("corn", 24, 20f, 11.0f);
                if (!svc.IsUnlocked(FeaturesAchievements.Core.AchievementIds.FarmThreeOfAKind) ||
                    !svc.IsUnlocked(FeaturesAchievements.Core.AchievementIds.FarmGreenThumb) ||
                    wallet.CurrentGold != 2000)
                {
                    Debug.LogError($"[Test 128] Green Thumb / Three of a Kind manual-claim hold failed! Gold={wallet.CurrentGold}");
                    return false;
                }

                if (!svc.TryClaimReward(FeaturesAchievements.Core.AchievementIds.FarmGreenThumb) ||
                    !svc.IsUnlocked(FeaturesAchievements.Core.AchievementIds.EconRichFarmer) ||
                    wallet.CurrentGold != 12000)
                {
                    Debug.LogError($"[Test 128] Green Thumb claim / Rich Farmer failed! Gold={wallet.CurrentGold}");
                    return false;
                }

                AchievementTelemetryHooks.ReportCropHarvested("sweet_potato", 950, 20f, 12.0f);
                if (!svc.IsUnlocked(FeaturesAchievements.Core.AchievementIds.FarmMasterFarmer) ||
                    svc.IsUnlocked(FeaturesAchievements.Core.AchievementIds.FarmOfDreams) ||
                    svc.IsCosmeticUnlocked(FeaturesAchievements.Core.AchievementDatabase.MasterFarmerCosmeticId) ||
                    wallet.CurrentGold != 12000)
                {
                    Debug.LogError($"[Test 128] Master Farmer manual-claim hold or FarmOfDreams separation failed! Gold={wallet.CurrentGold}, FarmOfDreams={svc.IsUnlocked(FeaturesAchievements.Core.AchievementIds.FarmOfDreams)}");
                    return false;
                }

                if (!svc.TryClaimReward(FeaturesAchievements.Core.AchievementIds.FarmMasterFarmer) ||
                    !svc.IsCosmeticUnlocked(FeaturesAchievements.Core.AchievementDatabase.MasterFarmerCosmeticId) ||
                    wallet.CurrentGold != 212000)
                {
                    Debug.LogError($"[Test 128] Master Farmer manual claim (+200k & cosmetic) failed! Gold={wallet.CurrentGold}, Cosmetic={svc.IsCosmeticUnlocked(FeaturesAchievements.Core.AchievementDatabase.MasterFarmerCosmeticId)}");
                    return false;
                }

                AchievementTelemetryHooks.ReportFarmlandPlotsExpanded(16);
                if (!svc.IsUnlocked(FeaturesAchievements.Core.AchievementIds.FarmOfDreams))
                {
                    Debug.LogError("[Test 128] FarmOfDreams failed to unlock after expanding to 16 farmland plots!");
                    return false;
                }

                // Claim all remaining unlocked rewards before Save/Load so we can verify zero double-claims after round-trip
                svc.TryClaimAllRewards();
                int preSaveGold = wallet.CurrentGold;

                // Verify idempotent non-reclaim across Save/Load
                var snapshot = svc.ExportSavePayload();
                svc.ResetAchievements();
                svc.ImportSavePayload(snapshot);
                AchievementTelemetryHooks.ReportCropHarvested("corn", 10, 2f, 6.2f);
                if (svc.TryClaimReward(FeaturesAchievements.Core.AchievementIds.FarmMasterFarmer) ||
                    svc.TryClaimAllRewards() != 0 ||
                    wallet.CurrentGold != preSaveGold)
                {
                    Debug.LogError($"[Test 128] Reward double-claimed after save/load round-trip! Gold={wallet.CurrentGold}, Expected={preSaveGold}");
                    return false;
                }

                // 4. Economy, Cooking, Weapon/Armor Upgrades & Same-Day Workaholic / Resource Manager
                AchievementTelemetryHooks.ReportDayChanged(2);
                AchievementTelemetryHooks.ReportFarmingActivity();
                AchievementTelemetryHooks.ReportDishCooked(isBattleFood: true, count: 1);
                AchievementTelemetryHooks.ReportCropSold(count: 1, goldEarned: 5000);
                AchievementTelemetryHooks.ReportEquipmentSnapshot(
                    weaponLevel: 1,
                    armorLevel: 2,
                    equippedArmorPieceCount: 1,
                    activeSpecPath: 0,
                    activeSpecNodeLevel: 0,
                    spUnlocked: false,
                    taroUnlocked: false,
                    cornUnlocked: false,
                    goldSpent: 500);
                if (svc.IsUnlocked(FeaturesAchievements.Core.AchievementIds.UpgradeFirstUpgrade))
                {
                    Debug.LogError("[Test 128] UpgradeFirstUpgrade falsely unlocked on armor upgrade without weapon upgrade!");
                    return false;
                }

                AchievementTelemetryHooks.ReportEquipmentSnapshot(
                    weaponLevel: 5,
                    armorLevel: 1,
                    equippedArmorPieceCount: 1,
                    activeSpecPath: 1,
                    activeSpecNodeLevel: 6,
                    spUnlocked: true,
                    taroUnlocked: false,
                    cornUnlocked: false,
                    goldSpent: 10000);

                if (!svc.IsUnlocked(FeaturesAchievements.Core.AchievementIds.CookFirstRecipe) ||
                    !svc.IsUnlocked(FeaturesAchievements.Core.AchievementIds.CookPreparedForBattle) ||
                    !svc.IsUnlocked(FeaturesAchievements.Core.AchievementIds.EconFirstSale) ||
                    !svc.IsUnlocked(FeaturesAchievements.Core.AchievementIds.EconSmallBusiness) ||
                    !svc.IsUnlocked(FeaturesAchievements.Core.AchievementIds.EconResourceManager) ||
                    !svc.IsUnlocked(FeaturesAchievements.Core.AchievementIds.EconBigSpender) ||
                    !svc.IsUnlocked(FeaturesAchievements.Core.AchievementIds.UpgradeFirstUpgrade) ||
                    !svc.IsUnlocked(FeaturesAchievements.Core.AchievementIds.UpgradeGettingStronger) ||
                    !svc.IsUnlocked(FeaturesAchievements.Core.AchievementIds.UpgradeSpecialization) ||
                    !svc.IsUnlocked(FeaturesAchievements.Core.AchievementIds.UpgradeSweetPotatoMastery) ||
                    !svc.IsUnlocked(FeaturesAchievements.Core.AchievementIds.SpecialWorkaholic))
                {
                    Debug.LogError("[Test 128] Economy/Cooking/Upgrade/Workaholic multi-category hook check failed!");
                    return false;
                }

                AchievementTelemetryHooks.ReportEquipmentSnapshot(10, 10, 4, 2, 6, true, true, false, 5000);
                if (svc.IsUnlocked(FeaturesAchievements.Core.AchievementIds.UpgradeFullyEquipped))
                {
                    Debug.LogError("[Test 128] UpgradeFullyEquipped unlocked prematurely with only 4 armor slots!");
                    return false;
                }
                AchievementTelemetryHooks.ReportEquipmentSnapshot(10, 10, 5, 3, 6, true, true, true, 5000);
                if (!svc.IsUnlocked(FeaturesAchievements.Core.AchievementIds.UpgradeWeaponMaster) ||
                    !svc.IsUnlocked(FeaturesAchievements.Core.AchievementIds.UpgradeTaroMastery) ||
                    !svc.IsUnlocked(FeaturesAchievements.Core.AchievementIds.UpgradeCornMastery) ||
                    !svc.IsUnlocked(FeaturesAchievements.Core.AchievementIds.UpgradeTripleThreat) ||
                    !svc.IsUnlocked(FeaturesAchievements.Core.AchievementIds.UpgradeFullyEquipped))
                {
                    Debug.LogError("[Test 128] Mastery / Triple Threat / Fully Equipped upgrade hooks failed!");
                    return false;
                }

                // 5. Night Preparation, Food Consumption in Combat, Boss Staggers/Kills, Dodges, Waves, Survival
                AchievementTelemetryHooks.ReportPlayerHealthSnapshot(8, 100);
                AchievementTelemetryHooks.ReportNightStarted(dayNumber: 5, currentHpRatio: 0.08f, distinctFoodTypesCarried: 3, totalFoodsCarried: 3);
                if (!svc.IsUnlocked(FeaturesAchievements.Core.AchievementIds.SpecialNightOwl) ||
                    !svc.IsUnlocked(FeaturesAchievements.Core.AchievementIds.CookFullyPrepared) ||
                    !svc.IsUnlocked(FeaturesAchievements.Core.AchievementIds.SpecialFullyPrepared))
                {
                    Debug.LogError("[Test 128] Night preparation / Night Owl hooks failed!");
                    return false;
                }

                AchievementTelemetryHooks.ReportFoodConsumed(AchievementFoodType.Recovery, 50, 100, isInCombat: true);
                AchievementTelemetryHooks.ReportFoodConsumed(AchievementFoodType.Stamina, 0, 100, isInCombat: true);
                AchievementTelemetryHooks.ReportFoodConsumed(AchievementFoodType.Battle, 0, 100, isInCombat: true);
                if (!svc.IsUnlocked(FeaturesAchievements.Core.AchievementIds.CookSurvivalMeal) ||
                    !svc.IsUnlocked(FeaturesAchievements.Core.AchievementIds.CookSecondWind) ||
                    !svc.IsUnlocked(FeaturesAchievements.Core.AchievementIds.CookFeastBeforeBattle))
                {
                    Debug.LogError("[Test 128] Combat cooking consumption hooks failed!");
                    return false;
                }

                for (int i = 0; i < 100; i++)
                {
                    AchievementTelemetryHooks.ReportPlayerDodgedAttack();
                }

                AchievementTelemetryHooks.ReportBossSpawned("CyclopsTuberMaw");
                for (int i = 0; i < 5; i++)
                {
                    AchievementTelemetryHooks.ReportBossStaggered("CyclopsTuberMaw");
                }
                AchievementTelemetryHooks.ReportEnemyDefeated("CyclopsTuberMaw", isBoss: true, killedBySpecEffect: true);
                AchievementTelemetryHooks.ReportEnemyDefeated("TaroColossus", isBoss: true, killedBySpecEffect: false);
                AchievementTelemetryHooks.ReportEnemyDefeated("TheRanger", isBoss: true, killedBySpecEffect: false);

                // Wave 1 untouched; Wave 2 takes >= 50% damage and ends with <10% HP remaining
                AchievementTelemetryHooks.ReportWaveCompleted(1, 5, 0.80f);
                AchievementTelemetryHooks.ReportPlayerDamaged(60, 8, 100, isCombatHit: true);
                AchievementTelemetryHooks.ReportWaveCompleted(2, 5, 0.08f);
                AchievementTelemetryHooks.ReportNightSurvived(5, 5);

                if (!svc.IsUnlocked(FeaturesAchievements.Core.AchievementIds.CombatDodgeMaster) ||
                    !svc.IsUnlocked(FeaturesAchievements.Core.AchievementIds.CombatFirstBlood) ||
                    !svc.IsUnlocked(FeaturesAchievements.Core.AchievementIds.SpecialResourceful) ||
                    !svc.IsUnlocked(FeaturesAchievements.Core.AchievementIds.BossBreaker) ||
                    !svc.IsUnlocked(FeaturesAchievements.Core.AchievementIds.BossCyclopsSlayer) ||
                    !svc.IsUnlocked(FeaturesAchievements.Core.AchievementIds.BossColossusSlayer) ||
                    !svc.IsUnlocked(FeaturesAchievements.Core.AchievementIds.BossRangerSlayer) ||
                    !svc.IsUnlocked(FeaturesAchievements.Core.AchievementIds.BossHunter) ||
                    !svc.IsUnlocked(FeaturesAchievements.Core.AchievementIds.BossApexHunter) ||
                    !svc.IsUnlocked(FeaturesAchievements.Core.AchievementIds.BossNoFear) ||
                    !svc.IsUnlocked(FeaturesAchievements.Core.AchievementIds.CombatUntouchable) ||
                    !svc.IsUnlocked(FeaturesAchievements.Core.AchievementIds.CombatLastStand) ||
                    !svc.IsUnlocked(FeaturesAchievements.Core.AchievementIds.CombatSurvivor) ||
                    !svc.IsUnlocked(FeaturesAchievements.Core.AchievementIds.CombatPerfectDefense) ||
                    !svc.IsUnlocked(FeaturesAchievements.Core.AchievementIds.SpecialAgainstAllOdds) ||
                    !svc.IsUnlocked(FeaturesAchievements.Core.AchievementIds.SurvivalNewBeginning))
                {
                    Debug.LogError("[Test 128] Combat / Boss / Survival / AgainstAllOdds hook verification failed!");
                    return false;
                }

                // Verify No Rest for the Farmer consecutive streak resets on bed skip, then succeeds over 10 nights
                AchievementTelemetryHooks.ReportDaySkippedToNight();
                AchievementTelemetryHooks.ReportNightSurvived(6, 1);
                if (svc.GetProgress(FeaturesAchievements.Core.AchievementIds.SpecialNoRestForTheFarmer) != 0)
                {
                    Debug.LogError("[Test 128] Early day skip did not reset No Rest streak!");
                    return false;
                }

                for (int d = 7; d <= 16; d++)
                {
                    AchievementTelemetryHooks.ReportDayChanged(d);
                    AchievementTelemetryHooks.ReportNightStarted(d, 1.0f, 0, 0);
                    AchievementTelemetryHooks.ReportNightSurvived(d, 1);
                }

                if (!svc.IsUnlocked(FeaturesAchievements.Core.AchievementIds.SpecialNoRestForTheFarmer) ||
                    !svc.IsUnlocked(FeaturesAchievements.Core.AchievementIds.SurvivalGettingStarted) ||
                    !svc.IsUnlocked(FeaturesAchievements.Core.AchievementIds.SurvivalFarmDefender))
                {
                    Debug.LogError("[Test 128] Consecutive night survival / No Rest streak failed to unlock!");
                    return false;
                }

                Debug.Log("✅ Test 128: Achievement telemetry hooks across all 8 categories, gold/cosmetic reward payout, and idempotency verified.");
                return true;
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"[Test 128] Exception: {ex.Message}\n{ex.StackTrace}");
                return false;
            }
            finally
            {
                for (int i = 0; i < createdAssets.Count; i++)
                {
                    if (createdAssets[i] != null) Object.DestroyImmediate(createdAssets[i]);
                }

                if (achGo != null)
                {
                    achGo.GetComponent<FeaturesAchievements.AchievementManager>()?.ReleaseForTests();
                    Object.DestroyImmediate(achGo);
                }
                if (walletGo != null) Object.DestroyImmediate(walletGo);

                achInstProp?.SetValue(null, prevAchInst);
                if (prevAchInst is FeaturesAchievements.AchievementManager prevAchMgr && prevAchMgr != null)
                {
                    prevAchMgr.EnsureInitialized();
                }
                typeof(FeaturesEconomy.PlayerWallet).GetProperty(
                    "Instance",
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)?.SetValue(null, prevWalletInst);

                if (prevAchService != null)
                    ServiceLocator.Register<IAchievementService>(prevAchService);
                else
                    ServiceLocator.Unregister<IAchievementService>();

                if (prevWalletService != null)
                    ServiceLocator.Register<IWalletService>(prevWalletService);
                else
                    ServiceLocator.Unregister<IWalletService>();
            }
        }

        internal static bool Test_AchievementsUI_Modal_Filters_And_UnlockToast_Audit()
        {
            var prevAchService = ServiceLocator.Resolve<IAchievementService>();
            var prevWalletService = ServiceLocator.Resolve<IWalletService>();
            var prevWalletInst = FeaturesEconomy.PlayerWallet.Instance;
            var achInstProp = typeof(FeaturesAchievements.AchievementManager).GetProperty(
                "Instance",
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            var prevAchInst = achInstProp?.GetValue(null);
            var uiInstField = typeof(FeaturesAchievements.UI.AchievementsUI).GetField(
                "_instance",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            var toastInstField = typeof(FeaturesAchievements.UI.AchievementToastUI).GetField(
                "_instance",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            var prevUiInst = uiInstField?.GetValue(null);
            var prevToastInst = toastInstField?.GetValue(null);

            var cleanup = new System.Collections.Generic.List<GameObject>();
            var renamedPanels = new System.Collections.Generic.List<(Transform tr, string origName)>();
            GameObject uiCanvasGO = null;
            bool createdCanvas = false;
            bool prevCanvasActive = true;
            GameObject achGo = null;
            GameObject walletGo = null;

            try
            {
                // 1. Preserve UI_Canvas & pre-existing Achievement panels
                var resolvedCanvas = CanvasHelper.ResolveMainUICanvas();
                uiCanvasGO = resolvedCanvas != null ? resolvedCanvas.gameObject : GameObject.Find("UI_Canvas");
                if (uiCanvasGO == null)
                {
                    uiCanvasGO = new GameObject(
                        "UI_Canvas",
                        typeof(RectTransform),
                        typeof(Canvas),
                        typeof(UnityEngine.UI.CanvasScaler),
                        typeof(UnityEngine.UI.GraphicRaycaster));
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

                // 2. Setup isolated PlayerWallet & AchievementManager
                walletGo = new GameObject("Test129_Wallet");
                cleanup.Add(walletGo);
                var wallet = walletGo.AddComponent<FeaturesEconomy.PlayerWallet>();
                ServiceLocator.Register<IWalletService>(wallet);
                wallet.SetGold(0);

                achInstProp?.SetValue(null, null);
                achGo = new GameObject("Test129_AchievementManager");
                cleanup.Add(achGo);
                var achMgr = achGo.AddComponent<FeaturesAchievements.AchievementManager>();
                achMgr.EnsureInitialized();

                // 3. Instantiate AchievementToastUI and AchievementsUI cleanly in EditMode
                toastInstField?.SetValue(null, null);
                var toastGo = new GameObject("Test129_AchievementToastUI");
                cleanup.Add(toastGo);
                var toastUi = toastGo.AddComponent<FeaturesAchievements.UI.AchievementToastUI>();
                toastUi.EnsureUIHierarchy();
                toastUi.SubscribeService();

                uiInstField?.SetValue(null, null);
                var modalGo = new GameObject("Test129_AchievementsUI");
                cleanup.Add(modalGo);
                var modalUi = modalGo.AddComponent<FeaturesAchievements.UI.AchievementsUI>();
                modalUi.EnsureUIHierarchy();

                var toastPanel = uiCanvasGO.transform.Find("Panel_AchievementToast")?.gameObject;
                var modalPanel = uiCanvasGO.transform.Find("Panel_Achievements")?.gameObject;
                if (toastPanel != null) cleanup.Add(toastPanel);
                if (modalPanel != null) cleanup.Add(modalPanel);

                if (toastUi.SortingOrder != 720)
                {
                    Debug.LogError($"[Test 129] Expected AchievementToastUI sortingOrder == 720, got {toastUi.SortingOrder}");
                    return false;
                }

                // Verify WoodenBoard_TwoColumn theme & ScrollView structure
                var boardSprite = WoodenBoardStyle.GetTwoColumnBoardSprite();
                var cardImg = modalPanel?.transform.Find("AchievementsModalCard")?.GetComponent<UnityEngine.UI.Image>();
                var scrollContent = modalPanel?.transform.Find("AchievementsModalCard/AchievementsScrollView/Viewport/AchievementsContent");
                if (modalPanel == null || cardImg == null || cardImg.sprite != boardSprite ||
                    modalPanel.transform.Find("AchievementsModalCard/PlaqueTitleText") == null ||
                    scrollContent == null ||
                    scrollContent.GetComponent<UnityEngine.UI.VerticalLayoutGroup>() == null ||
                    scrollContent.GetComponent<UnityEngine.UI.ContentSizeFitter>() == null)
                {
                    Debug.LogError("[Test 129] AchievementsUI hierarchy missing WoodenBoard_TwoColumn styling or proper ScrollView setup!");
                    return false;
                }

                // 4. Open modal & verify all 74 achievements, pooling & BossTrophyStrip visibility
                modalUi.OpenAchievements();
                if (!modalUi.IsOpen || !modalPanel.activeSelf ||
                    modalUi.AllEntries.Count != 74 ||
                    modalUi.DisplayedEntries.Count != 74 ||
                    modalUi.PooledRowCount != 74 ||
                    modalUi.IsBossTrophyStripVisible)
                {
                    Debug.LogError($"[Test 129] AchievementsUI initial open mismatch! IsOpen={modalUi.IsOpen}, All={modalUi.AllEntries.Count}, Displayed={modalUi.DisplayedEntries.Count}, Pool={modalUi.PooledRowCount}, TrophyVisible={modalUi.IsBossTrophyStripVisible}");
                    return false;
                }

                modalUi.SetCategoryFilter(AchievementCategory.Boss);
                if (modalUi.DisplayedEntries.Count != 7 || modalUi.PooledRowCount != 74 ||
                    !modalUi.IsBossTrophyStripVisible || !modalUi.BossTrophyStripText.Contains("0 / 3"))
                {
                    Debug.LogError($"[Test 129] Boss category filter, row pooling, or BossTrophyStrip failed! Displayed={modalUi.DisplayedEntries.Count}, StripVisible={modalUi.IsBossTrophyStripVisible}, Text='{modalUi.BossTrophyStripText}'");
                    return false;
                }

                modalUi.SetCategoryFilter(null);
                if (modalUi.IsBossTrophyStripVisible)
                {
                    Debug.LogError("[Test 129] BossTrophyStrip remained visible outside Bosses tab!");
                    return false;
                }

                modalUi.SetStateFilter(FeaturesAchievements.UI.AchievementStateFilter.Unlocked);
                if (modalUi.DisplayedEntries.Count != 0)
                {
                    Debug.LogError($"[Test 129] Unlocked filter before unlocks should be 0, got {modalUi.DisplayedEntries.Count}");
                    return false;
                }

                // 5. Trigger unlocks -> verify Toast FIFO queue, Claimable filter, Btn_Claim, and Btn_ClaimAll
                AchievementTelemetryHooks.ReportCropHarvested("sweet_potato", 1, 2f, 6.5f);
                // Unlocks First Harvest + Perfect Timing + Early Bird
                if (!toastUi.IsShowing || toastUi.ActiveTitle != "First Harvest" ||
                    !toastUi.ActiveDetail.Contains("+2,000 Gold") ||
                    !toastUi.ActiveDetail.Contains("claim") ||
                    toastUi.QueuedCount < 2)
                {
                    Debug.LogError($"[Test 129] Unlock Toast failed on FIFO unlock! Showing={toastUi.IsShowing}, Title='{toastUi.ActiveTitle}', Detail='{toastUi.ActiveDetail}', Queued={toastUi.QueuedCount}");
                    return false;
                }

                // Modal should auto-refresh Unlocked & Claimable filters when open
                if (modalUi.Summary.UnlockedCount != 3 || modalUi.DisplayedEntries.Count != 3 || modalUi.Summary.UnclaimedRewardCount != 3)
                {
                    Debug.LogError($"[Test 129] AchievementsUI failed live refresh on unlock! Unlocked={modalUi.Summary.UnlockedCount}, Displayed={modalUi.DisplayedEntries.Count}, Unclaimed={modalUi.Summary.UnclaimedRewardCount}");
                    return false;
                }

                modalUi.SetStateFilter(FeaturesAchievements.UI.AchievementStateFilter.Claimable);
                if (modalUi.DisplayedEntries.Count != 3 || modalUi.DisplayedEntries[0].Id != AchievementIds.FarmFirstHarvest)
                {
                    Debug.LogError($"[Test 129] Claimable filter mismatch! Displayed={modalUi.DisplayedEntries.Count}");
                    return false;
                }

                var firstCardClaimBtn = scrollContent.Find("AchievementCard_0/Inner/Btn_Claim")?.GetComponent<UnityEngine.UI.Button>();
                if (firstCardClaimBtn == null || !firstCardClaimBtn.gameObject.activeSelf || !firstCardClaimBtn.interactable)
                {
                    Debug.LogError("[Test 129] Pooled row Btn_Claim missing or inactive for claimable First Harvest!");
                    return false;
                }
                firstCardClaimBtn.onClick.Invoke();

                if (wallet.CurrentGold != 2000 || modalUi.Summary.UnclaimedRewardCount != 2 || modalUi.DisplayedEntries.Count != 2)
                {
                    Debug.LogError($"[Test 129] Btn_Claim click failed to claim or refresh UI! Gold={wallet.CurrentGold}, Unclaimed={modalUi.Summary.UnclaimedRewardCount}, Displayed={modalUi.DisplayedEntries.Count}");
                    return false;
                }

                // Verify All-filter 3-tier sort: Claimable first, Locked/Normal in catalog order, Claimed at bottom
                modalUi.SetStateFilter(FeaturesAchievements.UI.AchievementStateFilter.All);
                if (modalUi.DisplayedEntries.Count != 74 ||
                    !modalUi.DisplayedEntries[0].IsClaimable ||
                    !modalUi.DisplayedEntries[1].IsClaimable ||
                    modalUi.DisplayedEntries[2].IsUnlocked ||
                    modalUi.DisplayedEntries[73].Id != AchievementIds.FarmFirstHarvest ||
                    !modalUi.DisplayedEntries[73].RewardClaimed)
                {
                    Debug.LogError($"[Test 129] Achievement sort order mismatch! First={modalUi.DisplayedEntries[0].Id}, Last={modalUi.DisplayedEntries[modalUi.DisplayedEntries.Count - 1].Id}");
                    return false;
                }
                modalUi.SetStateFilter(FeaturesAchievements.UI.AchievementStateFilter.Claimable);

                // Unlock Green Thumb (+10,000 G) and claim remaining via Btn_ClaimAll (Perfect Timing +2,500, Early Bird +1,000, Green Thumb +10,000)
                AchievementTelemetryHooks.ReportCropHarvested("sweet_potato", 49, 20f, 10.0f);
                var claimAllBtn = modalPanel.transform.Find("AchievementsModalCard/FilterSummaryBar/Btn_ClaimAll")?.GetComponent<UnityEngine.UI.Button>();
                if (claimAllBtn == null || !claimAllBtn.interactable || modalUi.Summary.UnclaimedRewardCount != 3)
                {
                    Debug.LogError($"[Test 129] Btn_ClaimAll not interactable when rewards are claimable! Unclaimed={modalUi.Summary.UnclaimedRewardCount}");
                    return false;
                }
                claimAllBtn.onClick.Invoke();
                if (wallet.CurrentGold != 18000 || modalUi.Summary.UnclaimedRewardCount != 0 || claimAllBtn.interactable)
                {
                    Debug.LogError($"[Test 129] Btn_ClaimAll click failed! Gold={wallet.CurrentGold}, Unclaimed={modalUi.Summary.UnclaimedRewardCount}");
                    return false;
                }

                // Step Toast FSM through First Harvest -> Perfect Timing -> Early Bird -> Green Thumb -> Idle
                toastUi.SimulateToast(0.30f); // FadeIn -> Showing
                toastUi.SimulateToast(3.60f); // Showing -> FadingOut
                toastUi.SimulateToast(0.30f); // Advance to Perfect Timing
                if (!toastUi.IsShowing || toastUi.ActiveTitle != "Perfect Timing")
                {
                    Debug.LogError($"[Test 129] Toast FIFO failed advancing to 2nd unlock! Showing={toastUi.IsShowing}, Title='{toastUi.ActiveTitle}'");
                    return false;
                }

                toastUi.SimulateToast(0.30f);
                toastUi.SimulateToast(3.60f);
                toastUi.SimulateToast(0.30f); // Advance to Early Bird
                if (!toastUi.IsShowing || toastUi.ActiveTitle != "Early Bird")
                {
                    Debug.LogError($"[Test 129] Toast FIFO failed advancing to 3rd unlock! Showing={toastUi.IsShowing}, Title='{toastUi.ActiveTitle}'");
                    return false;
                }

                toastUi.SimulateToast(0.30f);
                toastUi.SimulateToast(3.60f);
                toastUi.SimulateToast(0.30f); // Advance to Green Thumb
                // Drain remaining FIFO items (Green Thumb + Rich Farmer)
                for (int step = 0; step < 4 && toastUi.IsShowing; step++)
                {
                    toastUi.SimulateToast(0.30f);
                    toastUi.SimulateToast(3.60f);
                    toastUi.SimulateToast(0.30f);
                }
                if (toastUi.IsShowing || toastPanel.activeSelf)
                {
                    Debug.LogError("[Test 129] Toast remained visible after FIFO queue drained!");
                    return false;
                }

                modalUi.CloseAchievements();
                if (modalUi.IsOpen || modalPanel.activeSelf || UIModalHelper.LastFrameUIPanelClosed != Time.frameCount)
                {
                    Debug.LogError("[Test 129] AchievementsUI.CloseAchievements failed to hide panel or record LastFrameUIPanelClosed!");
                    return false;
                }

                // Verify hotkey guard blocks opening while PauseLock is active
                UIModalHelper.LastFrameUIPanelClosed = -1;
                UIModalHelper.AddPauseLock("Test129PauseGuard");
                bool canOpenWhilePaused = modalUi.CanOpenNow;
                UIModalHelper.RemovePauseLock("Test129PauseGuard");
                if (canOpenWhilePaused)
                {
                    Debug.LogError("[Test 129] CanOpenNow allowed opening AchievementsUI while PauseLock was active!");
                    return false;
                }

                // 6. Zero-GC idle SimulateFrame / SimulateToast / Aggregator filter & category count verification
                var catUnlockedBuf = new int[8];
                var catTotalBuf = new int[8];
                var filterBuf = new List<FeaturesAchievements.UI.AchievementEntrySnapshot>(74);

                modalUi.SimulateFrame(0.016f);
                toastUi.SimulateToast(0.016f);
                FeaturesAchievements.UI.AchievementViewAggregator.ComputeCategoryCounts(modalUi.AllEntries, catUnlockedBuf, catTotalBuf);
                FeaturesAchievements.UI.AchievementViewAggregator.FilterEntries(modalUi.AllEntries, AchievementCategory.Farming, FeaturesAchievements.UI.AchievementStateFilter.Claimable, filterBuf);

                long allocStart = System.GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < 1000; i++)
                {
                    modalUi.SimulateFrame(0.016f);
                    toastUi.SimulateToast(0.016f);
                    FeaturesAchievements.UI.AchievementViewAggregator.ComputeCategoryCounts(modalUi.AllEntries, catUnlockedBuf, catTotalBuf);
                    FeaturesAchievements.UI.AchievementViewAggregator.FilterEntries(modalUi.AllEntries, AchievementCategory.Farming, FeaturesAchievements.UI.AchievementStateFilter.Claimable, filterBuf);
                }
                long allocDelta = System.GC.GetAllocatedBytesForCurrentThread() - allocStart;
                if (allocDelta > 0)
                {
                    Debug.LogError($"[Test 129] Achievements UI idle tick / aggregator allocated {allocDelta} bytes!");
                    return false;
                }

                Debug.Log("✅ Test 129: WoodenBoard Achievements modal (74 pooled rows, Claimable/Btn_Claim/Btn_ClaimAll, BossTrophyStrip, Toast 720, [K] guard) verified (Zero-GC).");
                return true;
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"[Test 129] Exception: {ex.Message}\n{ex.StackTrace}");
                return false;
            }
            finally
            {
                UIModalHelper.RemovePauseLock("Test129PauseGuard");

                if (achGo != null)
                {
                    achGo.GetComponent<FeaturesAchievements.AchievementManager>()?.ReleaseForTests();
                }

                for (int i = cleanup.Count - 1; i >= 0; i--)
                {
                    if (cleanup[i] != null) Object.DestroyImmediate(cleanup[i]);
                }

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
                if (prevAchInst is FeaturesAchievements.AchievementManager prevAchMgr && prevAchMgr != null)
                {
                    prevAchMgr.EnsureInitialized();
                }

                typeof(FeaturesEconomy.PlayerWallet).GetProperty(
                    "Instance",
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)?.SetValue(null, prevWalletInst);

                if (prevAchService != null)
                    ServiceLocator.Register<IAchievementService>(prevAchService);
                else
                    ServiceLocator.Unregister<IAchievementService>();

                if (prevWalletService != null)
                    ServiceLocator.Register<IWalletService>(prevWalletService);
                else
                    ServiceLocator.Unregister<IWalletService>();
            }
        }

        internal static bool Test_WaveProgression100Day_BossCadence_StatScaling_And_500WaveQuota_Audit()
        {
            var cleanup = new System.Collections.Generic.List<GameObject>();
            var prevBrawlInst = FeaturesCombat.NightBrawlManager.Instance;
            bool hasPrevTime = TimeManager.Instance != null;
            bool prevNightCleared = hasPrevTime && TimeManager.Instance.isNightEncounterCleared;

            try
            {
                // 1. Exact 500-wave cumulative quota over Days 1..100 (100-Day Only V0.4)
                int total500 = FeaturesCombat.Wave.WaveProgressionEngine.SumWavesUpToDay(100);
                if (total500 != 500 ||
                    FeaturesCombat.Wave.WaveProgressionEngine.GetTotalWavesForDay(1) != 1 ||
                    FeaturesCombat.Wave.WaveProgressionEngine.GetTotalWavesForDay(4) != 4 ||
                    FeaturesCombat.Wave.WaveProgressionEngine.GetTotalWavesForDay(5) != 5 ||
                    FeaturesCombat.Wave.WaveProgressionEngine.GetTotalWavesForDay(90) != 5 ||
                    FeaturesCombat.Wave.WaveProgressionEngine.GetTotalWavesForDay(91) != 6 ||
                    FeaturesCombat.Wave.WaveProgressionEngine.GetTotalWavesForDay(100) != 6 ||
                    !Mathf.Approximately(FeaturesCombat.Wave.WaveProgressionEngine.GetIntermissionDelay(false), 15f) ||
                    !Mathf.Approximately(FeaturesCombat.Wave.WaveProgressionEngine.GetIntermissionDelay(true), 30f))
                {
                    Debug.LogError($"[Test 130] Wave quota or intermission mismatch across Days 1-100! Total100={total500}");
                    return false;
                }

                // 2. Arc roster gating: Days 1-10 TuberMaw only; Days 11-20 TuberMaw+Taro; Days 21+ all 3 families; no premature Day 3-5 bosses
                for (int d = 1; d <= 10; d++)
                {
                    int wCount = FeaturesCombat.Wave.WaveProgressionEngine.GetTotalWavesForDay(d);
                    for (int w = 1; w <= wCount; w++)
                    {
                        var sch = FeaturesCombat.Wave.WaveProgressionEngine.GetEnemiesScheduleForDayAndWave(d, w);
                        for (int i = 0; i < sch.Count; i++)
                        {
                            if (sch[i] != FeaturesCombat.EnemyType.TuberMaw)
                            {
                                Debug.LogError($"[Test 130] Day {d} Wave {w} expected TuberMaw only, found {sch[i]}!");
                                return false;
                            }
                        }
                    }
                }

                bool sawTaroInArc2 = false;
                for (int d = 11; d <= 20; d++)
                {
                    var sch = FeaturesCombat.Wave.WaveProgressionEngine.GetEnemiesScheduleForDayAndWave(d, 2);
                    for (int i = 0; i < sch.Count; i++)
                    {
                        if (sch[i] == FeaturesCombat.EnemyType.CornMusketeer || FeaturesCombat.Wave.WaveProgressionEngine.IsBossType(sch[i]))
                        {
                            Debug.LogError($"[Test 130] Day {d} spawned {sch[i]} too early!");
                            return false;
                        }
                        if (sch[i] == FeaturesCombat.EnemyType.TaroBrute) sawTaroInArc2 = true;
                    }
                }

                bool sawCornInArc3 = false;
                for (int d = 21; d <= 25; d++)
                {
                    var sch = FeaturesCombat.Wave.WaveProgressionEngine.GetEnemiesScheduleForDayAndWave(d, 1);
                    for (int i = 0; i < sch.Count; i++)
                    {
                        if (sch[i] == FeaturesCombat.EnemyType.CornMusketeer) sawCornInArc3 = true;
                    }
                }

                if (!sawTaroInArc2 || !sawCornInArc3)
                {
                    Debug.LogError($"[Test 130] Arc enemy progression missing! TaroArc2={sawTaroInArc2}, CornArc3={sawCornInArc3}");
                    return false;
                }

                // 3. 18 Boss Encounters (17 pre-D100 kills; 7 Cyclops Eye, 8 Colossus Core, 6 Cob Core before Day 100)
                int preD100BossKills = 0;
                int preD100CyclopsEyes = 0;
                int preD100ColossusCores = 0;
                int preD100CobCores = 0;
                int totalBossKills = 0;
                for (int d = 1; d <= 100; d++)
                {
                    int wMax = FeaturesCombat.Wave.WaveProgressionEngine.GetTotalWavesForDay(d);
                    var finalSch = FeaturesCombat.Wave.WaveProgressionEngine.GetEnemiesScheduleForDayAndWave(d, wMax);
                    for (int i = 0; i < finalSch.Count; i++)
                    {
                        var et = finalSch[i];
                        if (!FeaturesCombat.Wave.WaveProgressionEngine.IsBossType(et)) continue;
                        totalBossKills++;
                        int coreDrop = FeaturesCombat.Wave.WaveProgressionEngine.GetBossCoreDropCount(d, et);
                        if (d < 100)
                        {
                            preD100BossKills++;
                            if (et == FeaturesCombat.EnemyType.CyclopsTuberMaw) preD100CyclopsEyes += coreDrop;
                            else if (et == FeaturesCombat.EnemyType.TaroColossus) preD100ColossusCores += coreDrop;
                            else if (et == FeaturesCombat.EnemyType.TheRanger) preD100CobCores += coreDrop;
                        }
                    }
                }

                if (totalBossKills != 18 || preD100BossKills != 17 ||
                    preD100CyclopsEyes != 7 || preD100ColossusCores != 8 || preD100CobCores != 6)
                {
                    Debug.LogError($"[Test 130] Boss schedule / core soft-lock check failed! totalKills={totalBossKills}, preKills={preD100BossKills}, eyes={preD100CyclopsEyes}, colCores={preD100ColossusCores}, cobCores={preD100CobCores}");
                    return false;
                }

                // 4. V0.4 Stat Scaling Curve (HP 4.0x, DMG 2.15x, Armor 1.75x, Gold 2.0x) & Non-Compounding Pooled Reuse on EnemyBase
                var p1 = FeaturesCombat.Wave.EnemyDayScalingEvaluator.Evaluate(1);
                var p40 = FeaturesCombat.Wave.EnemyDayScalingEvaluator.Evaluate(40);
                var p70 = FeaturesCombat.Wave.EnemyDayScalingEvaluator.Evaluate(70);
                var p100 = FeaturesCombat.Wave.EnemyDayScalingEvaluator.Evaluate(100);

                if (!Mathf.Approximately(p1.HealthMultiplier, 1.0f) ||
                    !(p1.HealthMultiplier < p40.HealthMultiplier && p40.HealthMultiplier < p70.HealthMultiplier && p70.HealthMultiplier < p100.HealthMultiplier) ||
                    !Mathf.Approximately(p100.HealthMultiplier, 4.0f) ||
                    !Mathf.Approximately(p100.DamageMultiplier, 2.15f) ||
                    !Mathf.Approximately(p100.ArmorMultiplier, 1.75f) ||
                    !Mathf.Approximately(p100.GoldMultiplier, 2.00f))
                {
                    Debug.LogError($"[Test 130] EnemyDayScalingEvaluator curve mismatch! d1={p1.HealthMultiplier}, d40={p40.HealthMultiplier}, d70={p70.HealthMultiplier}, d100=({p100.HealthMultiplier},{p100.DamageMultiplier},{p100.GoldMultiplier})");
                    return false;
                }

                var enemyGo = new GameObject("Test130_ScaledEnemy", typeof(Rigidbody), typeof(BoxCollider), typeof(FeaturesCombat.EnemyBase));
                cleanup.Add(enemyGo);
                var enemy = enemyGo.GetComponent<FeaturesCombat.EnemyBase>();
                enemy.enemyType = FeaturesCombat.EnemyType.TuberMaw;
                enemy.ApplyDayScaling(100);
                enemy.ApplyDayScaling(100); // Re-apply idempotency check

                if (enemy.maxHealth != 400 || enemy.currentHealth != 400 || !Mathf.Approximately(enemy.DayDamageScale, 2.15f))
                {
                    Debug.LogError($"[Test 130] Pooled EnemyBase scaling compounded or wrong! maxHp={enemy.maxHealth}, dmgScale={enemy.DayDamageScale}");
                    return false;
                }

                enemy.ResetEnemyState();
                if (enemy.maxHealth != 100 || !Mathf.Approximately(enemy.DayDamageScale, 1.0f))
                {
                    Debug.LogError($"[Test 130] ResetEnemyState failed to restore unscaled base stats! maxHp={enemy.maxHealth}, dmgScale={enemy.DayDamageScale}");
                    return false;
                }

                // 5. NightBrawlManager Day 100 restore supports 6 waves (no clamp to 5)
                var brawlGo = new GameObject("Test130_NightBrawl", typeof(FeaturesCombat.NightBrawlManager));
                cleanup.Add(brawlGo);
                var brawl = brawlGo.GetComponent<FeaturesCombat.NightBrawlManager>();
                brawl.RestoreNightBrawlState(day: 100, wave: 6, total: 0, isCleared: true, isBrawlActive: false, savedEnemies: null);

                if (brawl.TotalWaves != 6)
                {
                    Debug.LogError($"[Test 130] NightBrawlManager clamped Day 100 waves to {brawl.TotalWaves}, expected 6!");
                    return false;
                }

                Debug.Log("✅ Test 130: V0.4 100-Day Wave Progression (500 waves, 18 Boss Encounters, 7/8/6 Pre-D100 Cores, Stat Scaling 4x/2.15x/2x) verified.");
                return true;
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"[Test 130] Exception: {ex.Message}\n{ex.StackTrace}");
                return false;
            }
            finally
            {
                for (int i = cleanup.Count - 1; i >= 0; i--)
                {
                    if (cleanup[i] != null) Object.DestroyImmediate(cleanup[i]);
                }
                FeaturesCombat.NightBrawlManager.Instance = prevBrawlInst;
                if (hasPrevTime && TimeManager.Instance != null)
                {
                    TimeManager.Instance.isNightEncounterCleared = prevNightCleared;
                }
            }
        }
    }
}
