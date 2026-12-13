using System.IO;
using System.Reflection;
using FarmBeware.Core.Runtime;
using FeaturesWardrobe;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace FarmBeware.EditorTests
{
    [TestFixture]
    public class WardrobeHatTests
    {
        private const string PlayerModularPrefabPath = "Assets/Prefabs/Player/character_player_modular.prefab";
        private const string HeadHatBonePath = "Null/mixamorig:Hips/mixamorig:Spine/mixamorig:Spine1/mixamorig:Spine2/mixamorig:Neck/mixamorig:Head/hat";

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            FieldInfo fi = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(fi, $"Missing field '{fieldName}' on {target.GetType().Name}");
            fi.SetValue(target, value);
        }

        private static void SetPlayerOutfitInstance(PlayerOutfit instance)
        {
            PropertyInfo pi = typeof(PlayerOutfit).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public);
            Assert.IsNotNull(pi, "Missing PlayerOutfit.Instance property");
            pi.SetValue(null, instance);
        }

        [Test]
        public void CharacterPlayerModularPrefab_HasConfiguredHatUnderHeadBone()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerModularPrefabPath);
            Assert.IsNotNull(prefab, $"Missing prefab at {PlayerModularPrefabPath}");

            Transform hat = prefab.transform.Find(HeadHatBonePath);
            Assert.IsNotNull(hat, $"Expected 'hat' child at '{HeadHatBonePath}' in {PlayerModularPrefabPath}");

            MeshFilter mf = hat.GetComponent<MeshFilter>();
            Assert.IsNotNull(mf, "hat must have a MeshFilter.");
            Assert.IsNotNull(mf.sharedMesh, "hat MeshFilter.sharedMesh must not be null.");
            Assert.Greater(mf.sharedMesh.vertexCount, 0, "hat mesh must have vertices.");

            MeshRenderer mr = hat.GetComponent<MeshRenderer>();
            Assert.IsNotNull(mr, "hat must have a MeshRenderer.");
            Assert.IsNotNull(mr.sharedMaterial, "hat MeshRenderer.sharedMaterial must not be null.");
            Assert.AreEqual("Universal Render Pipeline/Lit", mr.sharedMaterial.shader.name,
                "hat material must use Universal Render Pipeline/Lit.");
            Assert.IsTrue(mr.sharedMaterial.HasProperty("_BaseMap"), "hat material must expose _BaseMap.");
            Assert.IsNotNull(mr.sharedMaterial.GetTexture("_BaseMap"), "hat material _BaseMap must not be null.");

            int expectedLayer = LayerMask.NameToLayer("Player");
            if (expectedLayer < 0) expectedLayer = 14;
            Assert.AreEqual(expectedLayer, hat.gameObject.layer, "hat GameObject layer must match Player layer.");
        }

        [Test]
        public void PlayerOutfit_SetHatEquipped_And_ToggleHat_SyncsVisualStateAndEvent()
        {
            PlayerOutfit prevInstance = PlayerOutfit.Instance;
            IOutfitStateService prevService = ServiceLocator.Resolve<IOutfitStateService>();

            GameObject root = new GameObject("TestPlayerRoot");
            GameObject charGo = new GameObject("character");
            charGo.transform.SetParent(root.transform, false);
            GameObject hatGo = new GameObject("hat");
            hatGo.transform.SetParent(charGo.transform, false);

            try
            {
                PlayerOutfit po = root.AddComponent<PlayerOutfit>();
                SetPrivateField(po, "characterModel", charGo);
                SetPlayerOutfitInstance(po);

                int eventCount = 0;
                bool lastEventState = true;
                po.OnHatChanged += state =>
                {
                    eventCount++;
                    lastEventState = state;
                };

                po.SetHatEquipped(false);
                Assert.IsFalse(po.IsHatEquipped, "IsHatEquipped must be false after SetHatEquipped(false).");
                Assert.IsFalse(hatGo.activeSelf, "hat GameObject must be inactive after SetHatEquipped(false).");
                Assert.AreEqual(1, eventCount);
                Assert.IsFalse(lastEventState);

                po.SetHatEquipped(true);
                Assert.IsTrue(po.IsHatEquipped, "IsHatEquipped must be true after SetHatEquipped(true).");
                Assert.IsTrue(hatGo.activeSelf, "hat GameObject must be active after SetHatEquipped(true).");
                Assert.AreEqual(2, eventCount);
                Assert.IsTrue(lastEventState);

                po.ToggleHat();
                Assert.IsFalse(po.IsHatEquipped, "ToggleHat must flip IsHatEquipped to false.");
                Assert.IsFalse(hatGo.activeSelf, "hat GameObject must be inactive after ToggleHat.");
                Assert.AreEqual(3, eventCount);
                Assert.IsFalse(lastEventState);
            }
            finally
            {
                Object.DestroyImmediate(root);
                SetPlayerOutfitInstance(prevInstance);
                if (prevService != null)
                {
                    ServiceLocator.Register<IOutfitStateService>(prevService);
                }
                else
                {
                    ServiceLocator.Unregister<IOutfitStateService>();
                }
            }
        }

        [Test]
        public void WardrobeUI_HatToggle_PreviewCancelReverts_And_SavePersists()
        {
            PlayerOutfit prevInstance = PlayerOutfit.Instance;
            IOutfitStateService prevService = ServiceLocator.Resolve<IOutfitStateService>();
            FieldInfo wmInstanceField = typeof(WardrobeManager).GetField("_instance", BindingFlags.Static | BindingFlags.NonPublic);
            WardrobeManager prevWm = wmInstanceField != null ? wmInstanceField.GetValue(null) as WardrobeManager : null;

            string savePath = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Saves", "wardrobeSave.json");
            bool hadSaveBefore = File.Exists(savePath);
            string prevSaveContents = hadSaveBefore ? File.ReadAllText(savePath) : null;

            GameObject playerRoot = new GameObject("TestPlayerRoot_WardrobeUI");
            GameObject charGo = new GameObject("character");
            charGo.transform.SetParent(playerRoot.transform, false);
            GameObject hatGo = new GameObject("hat");
            hatGo.transform.SetParent(charGo.transform, false);

            GameObject wmRoot = new GameObject("TestWardrobeManager");
            GameObject uiRoot = new GameObject("TestWardrobeUI_Panel");
            uiRoot.SetActive(false);

            try
            {
                PlayerOutfit po = playerRoot.AddComponent<PlayerOutfit>();
                SetPrivateField(po, "characterModel", charGo);
                po.SetHatEquipped(true);
                SetPlayerOutfitInstance(po);

                WardrobeManager wm = wmRoot.AddComponent<WardrobeManager>();
                SetPrivateField(wm, "playerOutfit", po);
                if (wmInstanceField != null)
                {
                    wmInstanceField.SetValue(null, wm);
                }

                GameObject toggleGo = new GameObject("ToggleHatButton");
                toggleGo.transform.SetParent(uiRoot.transform, false);
                toggleGo.AddComponent<Image>();
                Button toggleBtn = toggleGo.AddComponent<Button>();
                GameObject toggleLblGo = new GameObject("Label");
                toggleLblGo.transform.SetParent(toggleGo.transform, false);
                Text toggleText = toggleLblGo.AddComponent<Text>();

                GameObject saveGo = new GameObject("SaveButton");
                saveGo.transform.SetParent(uiRoot.transform, false);
                saveGo.AddComponent<Image>();
                Button saveBtn = saveGo.AddComponent<Button>();

                GameObject cancelGo = new GameObject("CancelButton");
                cancelGo.transform.SetParent(uiRoot.transform, false);
                cancelGo.AddComponent<Image>();
                Button cancelBtn = cancelGo.AddComponent<Button>();

                WardrobeUI wui = uiRoot.AddComponent<WardrobeUI>();
                SetPrivateField(wui, "toggleHatButton", toggleBtn);
                SetPrivateField(wui, "saveButton", saveBtn);
                SetPrivateField(wui, "cancelButton", cancelBtn);

                uiRoot.SetActive(true);
                MethodInfo onEnableMethod = typeof(WardrobeUI).GetMethod("OnEnable", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(onEnableMethod, "Missing WardrobeUI.OnEnable method");
                onEnableMethod.Invoke(wui, null);

                Assert.IsTrue(wui.PreviewHatEquipped, "Initial preview hat state must match PlayerOutfit.");
                Assert.AreEqual("Straw Hat: Equipped", toggleText.text);

                // Toggle preview OFF -> visual updates, persisted PlayerOutfit.IsHatEquipped unchanged until Save
                toggleBtn.onClick.Invoke();
                Assert.IsFalse(wui.PreviewHatEquipped);
                Assert.IsFalse(hatGo.activeSelf, "Preview toggle must hide hat immediately.");
                Assert.AreEqual("Straw Hat: Unequipped", toggleText.text);
                Assert.IsTrue(po.IsHatEquipped, "PlayerOutfit.IsHatEquipped must not change until Save.");

                // Cancel -> reverts preview and visual back to Equipped
                cancelBtn.onClick.Invoke();
                Assert.IsTrue(wui.PreviewHatEquipped);
                Assert.IsTrue(po.IsHatEquipped);
                Assert.IsTrue(hatGo.activeSelf, "Cancel must restore hat visibility to initial state.");
                Assert.AreEqual("Straw Hat: Equipped", toggleText.text);

                // Toggle OFF again and Save -> persists to PlayerOutfit
                toggleBtn.onClick.Invoke();
                Assert.IsFalse(wui.PreviewHatEquipped);
                saveBtn.onClick.Invoke();
                Assert.IsFalse(po.IsHatEquipped, "Save must commit previewHatEquipped to PlayerOutfit.IsHatEquipped.");
                Assert.IsFalse(hatGo.activeSelf, "Save must keep hat hidden.");
            }
            finally
            {
                Object.DestroyImmediate(uiRoot);
                Object.DestroyImmediate(wmRoot);
                Object.DestroyImmediate(playerRoot);
                if (wmInstanceField != null)
                {
                    wmInstanceField.SetValue(null, prevWm);
                }
                SetPlayerOutfitInstance(prevInstance);
                if (prevService != null)
                {
                    ServiceLocator.Register<IOutfitStateService>(prevService);
                }
                else
                {
                    ServiceLocator.Unregister<IOutfitStateService>();
                }

                if (hadSaveBefore)
                {
                    File.WriteAllText(savePath, prevSaveContents);
                }
                else if (File.Exists(savePath))
                {
                    File.Delete(savePath);
                }
            }
        }
    }
}
