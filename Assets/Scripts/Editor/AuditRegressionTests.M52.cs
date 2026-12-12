using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using FeaturesCombat;
using NUnit.Framework;
using PlayerUI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FarmBeware.EditorTests
{
    [TestFixture]
    public class AuditRegressionTests_M52
    {
        private readonly List<Object> _createdObjects = new List<Object>();

        private static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        private static string ReadNormalized(string relativePath)
        {
            string fullPath = Path.Combine(ProjectRoot, relativePath);
            Assert.IsTrue(File.Exists(fullPath), $"Missing expected file: {relativePath}");
            return File.ReadAllText(fullPath).Replace("\r\n", "\n");
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = _createdObjects.Count - 1; i >= 0; i--)
            {
                if (_createdObjects[i] != null)
                {
                    Object.DestroyImmediate(_createdObjects[i]);
                }
            }
            _createdObjects.Clear();
        }

        private T Track<T>(T obj) where T : Object
        {
            if (obj != null)
            {
                _createdObjects.Add(obj);
            }
            return obj;
        }

        [Test]
        public void M52_HotPathStaticHygiene_AnimatorHashesMaterialLeaksCameraMainAndUnt0007()
        {
            string[] allTargets =
            {
                "Assets/Scripts/Player/PlayerControl.cs",
                "Assets/Scripts/Features/Inventory/UI/InventorySlotUI.cs",
                "Assets/Scripts/Player/UI/BuffTooltipUI.cs",
                "Assets/Scripts/Features/Combat/WorldItemPickup.cs",
                "Assets/Scripts/Features/Combat/Enemy/EnemyBase.CombatAndSkills.cs",
                "Assets/Scripts/Features/Kitchen/UI/KitchenStationProgressOverlay.cs",
                "Assets/Scripts/Features/Combat/WeaponHitbox.cs",
                "Assets/Scripts/Features/Combat/Projectiles/CombatProjectile.cs",
                "Assets/Scripts/Features/Vehicles/ArcadeVehicleController.cs",
                "Assets/Scripts/Core/UI/WoodenBoardStyle.cs"
            };

            foreach (string relPath in allTargets)
            {
                string src = ReadNormalized(relPath);
                Assert.AreEqual(0, Regex.Matches(src, @"using\s+System\.Linq\s*;").Count, $"{relPath} must have 0 System.Linq.");
                Assert.AreEqual(0, Regex.Matches(src, @"\bCamera\.main\b").Count, $"{relPath} must have 0 Camera.main.");
                Assert.AreEqual(0, Regex.Matches(src, @"\?\?").Count, $"{relPath} must have 0 ?? operators (UNT0007).");
            }

            string playerControlSrc = ReadNormalized("Assets/Scripts/Player/PlayerControl.cs");
            Assert.AreEqual(
                0,
                Regex.Matches(playerControlSrc, @"animator\.(SetBool|SetFloat|SetTrigger|GetBool)\s*\(\s*""").Count,
                "PlayerControl.cs must use cached Animator.StringToHash IDs instead of string literals.");

            string[] materialSafeTargets =
            {
                "Assets/Scripts/Features/Combat/WorldItemPickup.cs",
                "Assets/Scripts/Features/Combat/Enemy/EnemyBase.CombatAndSkills.cs",
                "Assets/Scripts/Features/Kitchen/UI/KitchenStationProgressOverlay.cs"
            };

            foreach (string relPath in materialSafeTargets)
            {
                string src = ReadNormalized(relPath);
                Assert.AreEqual(
                    0,
                    Regex.Matches(src, @"\.material\s*(\.|=)").Count,
                    $"{relPath} must not mutate or clone Renderer.material directly.");
            }

            string vehicleSrc = ReadNormalized("Assets/Scripts/Features/Vehicles/ArcadeVehicleController.cs");
            Match updateMatch = Regex.Match(vehicleSrc, @"private\s+void\s+Update\s*\(\s*\)\s*\{(?<body>.*?)\n        \}", RegexOptions.Singleline);
            Assert.IsTrue(updateMatch.Success, "Could not locate ArcadeVehicleController.Update().");
            string updateBody = updateMatch.Groups["body"].Value;
            Assert.IsFalse(updateBody.Contains("GameObject.Find"), "ArcadeVehicleController.Update must not call GameObject.Find*.");
        }

        [Test]
        public void M52_InventorySlotAndBuffTooltip_DirtyCheckAndNoStaleText()
        {
            // 1. InventorySlotUI PercentStrings lookup & dirty check
            FieldInfo percentTableField = typeof(InventorySlotUI).GetField("PercentStrings", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(percentTableField, "PercentStrings lookup table must exist on InventorySlotUI.");
            string[] percentTable = percentTableField.GetValue(null) as string[];
            Assert.IsNotNull(percentTable);
            Assert.AreEqual(101, percentTable.Length);
            Assert.AreEqual("0%", percentTable[0]);
            Assert.AreEqual("42%", percentTable[42]);
            Assert.AreEqual("100%", percentTable[100]);

            GameObject slotGo = Track(new GameObject("M52_SlotTest"));
            InventorySlotUI slotUi = slotGo.AddComponent<InventorySlotUI>();
            GameObject textGo = Track(new GameObject("M52_SlotText", typeof(RectTransform), typeof(Text)));
            Text progressText = textGo.GetComponent<Text>();
            typeof(InventorySlotUI).GetField("progressText", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(slotUi, progressText);

            MethodInfo setPercent = typeof(InventorySlotUI).GetMethod("SetProgressPercent", BindingFlags.Instance | BindingFlags.NonPublic);
            MethodInfo resetPercent = typeof(InventorySlotUI).GetMethod("ResetProgressTextCache", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(setPercent);
            Assert.IsNotNull(resetPercent);

            setPercent.Invoke(slotUi, new object[] { 42 });
            Assert.AreEqual("42%", progressText.text);

            progressText.text = "STALE";
            setPercent.Invoke(slotUi, new object[] { 42 });
            Assert.AreEqual("STALE", progressText.text, "Same percentage must short-circuit without touching UI text.");

            resetPercent.Invoke(slotUi, null);
            setPercent.Invoke(slotUi, new object[] { 42 });
            Assert.AreEqual("42%", progressText.text, "ResetProgressTextCache must allow clean rewrite after hide/clear.");

            // 2. BuffTooltipUI duration dirty check & reset
            GameObject tooltipGo = Track(new GameObject("M52_BuffTooltip", typeof(RectTransform)));
            BuffTooltipUI tooltip = tooltipGo.AddComponent<BuffTooltipUI>();
            GameObject durGo = Track(new GameObject("M52_DurText", typeof(RectTransform), typeof(TextMeshProUGUI)));
            TextMeshProUGUI durText = durGo.GetComponent<TextMeshProUGUI>();
            typeof(BuffTooltipUI).GetField("durationText", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(tooltip, durText);

            BuffEffectData buffData = new BuffEffectData { buffName = "Test", duration = 30f };
            PlayerBuffManager.ActiveBuff activeBuff = new PlayerBuffManager.ActiveBuff(buffData)
            {
                remainingDuration = 12.4f
            };
            typeof(BuffTooltipUI).GetField("currentBuff", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(tooltip, activeBuff);

            MethodInfo updateDuration = typeof(BuffTooltipUI).GetMethod("UpdateDurationText", BindingFlags.Instance | BindingFlags.NonPublic);
            MethodInfo resetDuration = typeof(BuffTooltipUI).GetMethod("ResetDurationCache", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(updateDuration);
            Assert.IsNotNull(resetDuration);

            updateDuration.Invoke(tooltip, new object[] { false });
            StringAssert.Contains("13s", durText.text);

            durText.text = "STALE";
            activeBuff.remainingDuration = 12.1f; // Still rounds to 13s
            updateDuration.Invoke(tooltip, new object[] { false });
            Assert.AreEqual("STALE", durText.text, "Unchanged displayed seconds must skip TMP text rebuild.");

            activeBuff.remainingDuration = 11.9f; // Transitions to 12s
            updateDuration.Invoke(tooltip, new object[] { false });
            StringAssert.Contains("12s", durText.text);

            durText.text = "STALE_AFTER_RESET";
            resetDuration.Invoke(tooltip, null);
            updateDuration.Invoke(tooltip, new object[] { false });
            StringAssert.Contains("12s", durText.text);
        }

        [Test]
        public void M52_WorldItemPickupSpawn_UsesPropertyBlockWithoutCloningMaterial()
        {
            ItemData item = Track(ScriptableObject.CreateInstance<ItemData>());
            item.itemName = "M52_TestDrop";

            WorldItemPickup pickup = WorldItemPickup.Spawn(Vector3.zero, item, 1);
            Assert.IsNotNull(pickup);
            Track(pickup.gameObject);

            Renderer rend = pickup.GetComponent<Renderer>();
            Assert.IsNotNull(rend);
            if (rend.sharedMaterial != null)
            {
                Assert.IsFalse(rend.sharedMaterial.name.EndsWith("(Instance)"),
                    "WorldItemPickup.Spawn must not instantiate a unique cloned Material.");
            }

            Assert.IsTrue(rend.HasPropertyBlock(), "WorldItemPickup.Spawn must color via MaterialPropertyBlock.");
            MaterialPropertyBlock mpb = new MaterialPropertyBlock();
            rend.GetPropertyBlock(mpb);
            Color baseCol = mpb.GetColor("_BaseColor");
            Color legacyCol = mpb.GetColor("_Color");
            Assert.AreEqual(0.95f, baseCol.r, 0.01f);
            Assert.AreEqual(0.75f, baseCol.g, 0.01f);
            Assert.AreEqual(0.2f, baseCol.b, 0.01f);
            Assert.AreEqual(baseCol, legacyCol);
        }
    }
}
