using System;
using System.Collections.Generic;
using UnityEngine;
using FarmBeware.Core.Runtime;
using FeaturesCamera;
using FeaturesInteraction;
using FeaturesSaveSystem.Core;
using FeaturesWardrobe;
using FeaturesWorkbench;

namespace FeaturesSaveSystem.Contributors
{
    /// <summary>
    /// Captures and hydrates player transform, vitals, inventory, buffs, outfit, and weapon/armor upgrades.
    /// Restores weapon/armor upgrades and buffs BEFORE player vitals so max health/stamina clamps match bonuses.
    /// </summary>
    public sealed class PlayerAndEquipmentSaveContributor : ISaveStateContributor
    {
        public string ContributorId => "PlayerAndEquipment";
        public int CaptureOrder => 100;
        public int HydrationOrder => 100;

        public void Capture(GameSaveData data, SaveContributorContext context)
        {
            if (data == null || context == null)
            {
                return;
            }

            CapturePlayerCoreState(data, context);
            CaptureWardrobeAndEquipment(data, context);
        }

        public void Hydrate(GameSaveData data, SaveContributorContext context)
        {
            if (data == null || context == null)
            {
                return;
            }

            GameObject player = context.GetPlayerObject();
            if (player != null)
            {
                IPlayerContext playerCtx = ResolvePlayerContext();
                HydratePlayerTransform(data, player, playerCtx);
                HydratePlayerInventory(data, context, player, playerCtx);
                HydrateWeaponAndArmorUpgrades(data, context);
                HydrateBuffsAndWellRested(data, player, playerCtx);
                HydratePlayerVitals(data, playerCtx);
            }
            else
            {
                HydrateWeaponAndArmorUpgrades(data, context);
            }

            HydrateWardrobeOutfit(data, context);

            IsometricCameraController isoCam = context.ResolveIsoCamera();
            if (isoCam != null)
            {
                isoCam.SnapToTarget();
            }

            DayTransitionUI dayTransition = context.ResolveDayTransitionUI();
            if (dayTransition != null)
            {
                dayTransition.CancelTransition();
            }
        }

        public void ClearCaches()
        {
        }

        private static IPlayerContext ResolvePlayerContext()
        {
            ServiceLocator.TryResolve<IPlayerContext>(out var ctx);
            return ctx;
        }

        private static IBuffStateService ResolveBuffService(IPlayerContext playerCtx)
        {
            if (ServiceLocator.TryResolve<IBuffStateService>(out var buffSvc) && buffSvc != null)
            {
                return buffSvc;
            }

            return playerCtx != null ? playerCtx.GetPlayerComponent<IBuffStateService>() : null;
        }

        private static void CapturePlayerCoreState(GameSaveData data, SaveContributorContext context)
        {
            GameObject player = context.GetPlayerObject();
            if (player == null)
            {
                return;
            }

            data.playerPosX = player.transform.position.x;
            data.playerPosY = player.transform.position.y;
            data.playerPosZ = player.transform.position.z;
            data.playerRotY = player.transform.eulerAngles.y;

            IPlayerContext playerCtx = ResolvePlayerContext();
            if (playerCtx != null)
            {
                data.health = Mathf.Max(1, playerCtx.Health);
                data.stamina = Mathf.Max(10f, playerCtx.Stamina);
                data.hunger = Mathf.Max(10f, playerCtx.Hunger);
                data.thirst = Mathf.Max(10f, playerCtx.Thirst);
            }
            else
            {
                data.health = 100;
                data.stamina = 100f;
                data.hunger = 100f;
                data.thirst = 100f;
            }

            if (player.TryGetComponent<InventoryComponent>(out var inv))
            {
                data.selectedHotbarIndex = inv.selectedHotbarIndex;
                SaveContributorContext.CaptureInventorySlots(inv, data.inventorySlots);
            }

            IBuffStateService buffService = ResolveBuffService(playerCtx);
            if (buffService != null)
            {
                var snapshots = new List<BuffSnapshotData>();
                buffService.ExportBuffSnapshots(snapshots);
                for (int i = 0; i < snapshots.Count; i++)
                {
                    BuffSnapshotData sb = snapshots[i];
                    data.activeBuffs.Add(new SavedActiveBuff
                    {
                        buffName = sb.BuffName,
                        buffType = sb.BuffType,
                        value = sb.Value,
                        duration = sb.Duration,
                        remainingDuration = sb.RemainingDuration,
                        description = sb.Description
                    });
                }

                data.activeGastronomyBuff = buffService.ActiveGastronomyBuffId;
                data.activeGastronomyBuffRemaining = buffService.ActiveGastronomyBuffId != 0
                    ? buffService.ActiveGastronomyBuffRemaining
                    : 0f;
            }

            if (player.TryGetComponent<IPlayerVitalsAction>(out var vitalsCapture))
            {
                data.hasWellRestedBuff = vitalsCapture.IsWellRestedActive;
            }
            else
            {
                data.hasWellRestedBuff = false;
            }
        }

        private static void CaptureWardrobeAndEquipment(GameSaveData data, SaveContributorContext context)
        {
            PlayerOutfit outfit = context.ResolvePlayerOutfit();
            if (outfit != null && outfit.CurrentOutfit != null)
            {
                data.outfitName = outfit.CurrentOutfit.name;
                data.isHatEquipped = outfit.isHatEquipped;
            }

            PlayerWeaponUpgradeState wu = context.ResolveWeaponUpgradeState();
            if (wu != null)
            {
                data.weaponLevel = wu.weaponLevel;
                data.activeSpecialization = (int)wu.activeSpecialization;
                data.specializationNodeLevel = wu.specializationNodeLevel;
                data.totalBossesDefeated = wu.totalBossesDefeated;
                data.sweetPotatoPathUnlocked = wu.sweetPotatoPathUnlocked;
                data.taroPathUnlocked = wu.taroPathUnlocked;
                data.cornPathUnlocked = wu.cornPathUnlocked;
                data.hasEverUnlockedSweetPotato = wu.hasEverUnlockedSweetPotato || wu.sweetPotatoPathUnlocked;
                data.hasEverUnlockedTaro = wu.hasEverUnlockedTaro || wu.taroPathUnlocked;
                data.hasEverUnlockedCorn = wu.hasEverUnlockedCorn || wu.cornPathUnlocked;
            }

            PlayerArmorUpgradeState au = context.ResolveArmorUpgradeState();
            if (au != null)
            {
                data.armorLevel = au.armorLevel;
                if (data.equippedSlots == null)
                {
                    data.equippedSlots = new List<SavedEquippedSlot>();
                }
                data.equippedSlots.Clear();

                Array slotValues = Enum.GetValues(typeof(EquipmentSlotType));
                for (int i = 0; i < slotValues.Length; i++)
                {
                    EquipmentSlotType slot = (EquipmentSlotType)slotValues.GetValue(i);
                    ItemData item = au.GetEquippedItem(slot);
                    if (item != null && !string.IsNullOrEmpty(item.itemId))
                    {
                        data.equippedSlots.Add(new SavedEquippedSlot
                        {
                            slotType = (int)slot,
                            itemId = item.itemId
                        });
                    }
                }
            }
        }

        private static void HydratePlayerTransform(GameSaveData data, GameObject player, IPlayerContext playerCtx)
        {
            Vector3 targetPos = new Vector3(data.playerPosX, data.playerPosY, data.playerPosZ);
            if (targetPos.sqrMagnitude < 0.01f || targetPos.y < -20f)
            {
                targetPos = new Vector3(27.1f, 0.5f, 21.04f);
                BedInteractable bed = UnityEngine.Object.FindFirstObjectByType<BedInteractable>(FindObjectsInactive.Include);
                if (bed != null)
                {
                    targetPos = bed.transform.position + bed.transform.forward * 0.9f + Vector3.up * 0.5f;
                }
            }

            Quaternion targetRot = Quaternion.Euler(0f, data.playerRotY, 0f);
            if (playerCtx != null)
            {
                playerCtx.Teleport(targetPos, targetRot);
                return;
            }

            if (player.TryGetComponent<Rigidbody>(out var rb))
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.position = targetPos;
                rb.rotation = targetRot;
            }

            player.transform.position = targetPos;
            player.transform.rotation = targetRot;
            Physics.SyncTransforms();
        }

        private static void HydratePlayerInventory(
            GameSaveData data,
            SaveContributorContext context,
            GameObject player,
            IPlayerContext playerCtx)
        {
            if (!player.TryGetComponent<InventoryComponent>(out var inv) || inv.slots == null)
            {
                return;
            }

            SaveContributorContext.RestoreInventorySlots(inv, data.inventorySlots, context.ResolveItem);
            inv.selectedHotbarIndex = Mathf.Clamp(data.selectedHotbarIndex, 0, Mathf.Max(0, inv.slots.Count - 1));
            inv.OnHotbarSelected?.Invoke(inv.selectedHotbarIndex);

            if (playerCtx != null)
            {
                playerCtx.UpdateEquipmentVisual(inv.selectedHotbarIndex);
            }
        }

        private static void HydrateWeaponAndArmorUpgrades(GameSaveData data, SaveContributorContext context)
        {
            PlayerWeaponUpgradeState wu = context.ResolveWeaponUpgradeState();
            if (wu != null)
            {
                wu.weaponLevel = Mathf.Clamp(data.weaponLevel, 1, 10);
                wu.activeSpecialization = (FeaturesWorkbench.Core.SpecializationPath)data.activeSpecialization;
                wu.specializationNodeLevel = data.specializationNodeLevel;
                wu.totalBossesDefeated = data.totalBossesDefeated;
                if (data.activeSpecialization == 0)
                {
                    wu.sweetPotatoPathUnlocked = data.sweetPotatoPathUnlocked;
                    wu.taroPathUnlocked = data.taroPathUnlocked;
                    wu.cornPathUnlocked = data.cornPathUnlocked;
                }
                wu.hasEverUnlockedSweetPotato = data.hasEverUnlockedSweetPotato || wu.sweetPotatoPathUnlocked;
                wu.hasEverUnlockedTaro = data.hasEverUnlockedTaro || wu.taroPathUnlocked;
                wu.hasEverUnlockedCorn = data.hasEverUnlockedCorn || wu.cornPathUnlocked;
                wu.RecalculateStats();
            }

            PlayerArmorUpgradeState au = context.ResolveArmorUpgradeState();
            if (au != null)
            {
                au.armorLevel = Mathf.Clamp(data.armorLevel, 1, 10);
                au.ClearAllEquippedItems();

                ItemDatabase db = context.ResolveItemDatabase();
                if (data.equippedSlots != null && db != null)
                {
                    for (int i = 0; i < data.equippedSlots.Count; i++)
                    {
                        SavedEquippedSlot eq = data.equippedSlots[i];
                        if (eq == null) continue;
                        ItemData item = db.GetItem(eq.itemId);
                        if (item != null)
                        {
                            au.EquipItem((EquipmentSlotType)eq.slotType, item, out _);
                        }
                    }
                }
            }
        }

        private static void HydrateBuffsAndWellRested(GameSaveData data, GameObject player, IPlayerContext playerCtx)
        {
            IBuffStateService buffService = ResolveBuffService(playerCtx);
            if (buffService != null)
            {
                if (data.activeBuffs == null || data.activeBuffs.Count == 0)
                {
                    buffService.RestoreFromBuffSnapshots(null);
                }
                else
                {
                    var snapshots = new List<BuffSnapshotData>(data.activeBuffs.Count);
                    for (int i = 0; i < data.activeBuffs.Count; i++)
                    {
                        SavedActiveBuff sb = data.activeBuffs[i];
                        if (sb == null || sb.remainingDuration <= 0f) continue;
                        snapshots.Add(new BuffSnapshotData(sb.buffName, sb.buffType, sb.value, sb.duration, sb.remainingDuration, sb.description));
                    }
                    buffService.RestoreFromBuffSnapshots(snapshots);
                }

                buffService.RestoreGastronomyBuff(data.activeGastronomyBuff, data.activeGastronomyBuffRemaining);
            }

            if (player.TryGetComponent<IPlayerVitalsAction>(out var vitalsAction))
            {
                vitalsAction.SetWellRestedActive(data.hasWellRestedBuff);
            }
        }

        private static void HydratePlayerVitals(GameSaveData data, IPlayerContext playerCtx)
        {
            if (playerCtx == null)
            {
                return;
            }

            int restoredHealth = Mathf.Max(1, data.health > 0 ? data.health : 100);
            float restoredStamina = Mathf.Max(10f, data.stamina > 0f ? data.stamina : 100f);
            float restoredHunger = Mathf.Max(10f, data.hunger > 0f ? data.hunger : 100f);
            float restoredThirst = Mathf.Max(10f, data.thirst > 0f ? data.thirst : 100f);

            playerCtx.RestoreStats(restoredHealth, restoredStamina, restoredHunger, restoredThirst);
            playerCtx.IsInputLocked = false;
            playerCtx.SetControlLock(false);
        }

        private static void HydrateWardrobeOutfit(GameSaveData data, SaveContributorContext context)
        {
            PlayerOutfit outfit = context.ResolvePlayerOutfit();
            if (outfit == null)
            {
                return;
            }

            if (!string.IsNullOrEmpty(data.outfitName))
            {
                OutfitData loaded = Resources.Load<OutfitData>("Player/model/" + data.outfitName);
                if (loaded != null)
                {
                    outfit.EquipOutfit(loaded);
                }
            }
            outfit.SetHatEquipped(data.isHatEquipped);
        }
    }
}
