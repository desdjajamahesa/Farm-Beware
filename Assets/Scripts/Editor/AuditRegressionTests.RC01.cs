using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace FarmBeware.EditorTests
{
    [TestFixture]
    public class AuditRegressionTests_RC01
    {
        private const string DefaultVolumeProfilePath = "Assets/Settings/DefaultVolumeProfile.asset";
        private const string ExpectedDefaultVolumeProfileGuid = "ab09877e2e707104187f6f83e2f62510";
        private const string UrpGlobalSettingsPath = "Assets/Settings/UniversalRenderPipelineGlobalSettings.asset";
        private const string PCRendererPath = "Assets/Settings/PC_Renderer.asset";
        private const string MainScenePath = "Assets/Scenes/MainScene.unity";

        [Test]
        public void RC01_DefaultVolumeProfile_HasNoNullSubAssetsAndPreservesGuid()
        {
            string actualGuid = AssetDatabase.AssetPathToGUID(DefaultVolumeProfilePath);
            Assert.AreEqual(ExpectedDefaultVolumeProfileGuid, actualGuid,
                $"DefaultVolumeProfile.asset GUID drifted! Expected '{ExpectedDefaultVolumeProfileGuid}', got '{actualGuid}'.");

            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(DefaultVolumeProfilePath);
            Assert.IsNotNull(profile, $"Failed to load VolumeProfile at '{DefaultVolumeProfilePath}'.");
            Assert.GreaterOrEqual(profile.components.Count, 19,
                $"Expected at least 19 VolumeComponent entries in '{DefaultVolumeProfilePath}', found {profile.components.Count}.");

            for (int i = 0; i < profile.components.Count; i++)
            {
                Assert.IsNotNull(profile.components[i], $"VolumeProfile.components[{i}] is null.");
            }

            Object[] allAssets = AssetDatabase.LoadAllAssetsAtPath(DefaultVolumeProfilePath);
            int nullCount = 0;
            for (int i = 0; i < allAssets.Length; i++)
            {
                if (allAssets[i] == null)
                {
                    nullCount++;
                }
            }
            Assert.AreEqual(0, nullCount,
                $"Found {nullCount} null/missing-script sub-asset(s) inside '{DefaultVolumeProfilePath}'.");

            Object urpGlobal = AssetDatabase.LoadAssetAtPath<Object>(UrpGlobalSettingsPath);
            Assert.IsNotNull(urpGlobal, $"Failed to load '{UrpGlobalSettingsPath}'.");

            SerializedObject urpSo = new SerializedObject(urpGlobal);
            SerializedProperty prop = urpSo.GetIterator();
            bool foundVolumeProfileRef = false;
            while (prop.NextVisible(true))
            {
                if (prop.propertyType == SerializedPropertyType.ObjectReference && prop.name == "m_VolumeProfile")
                {
                    foundVolumeProfileRef = true;
                    Assert.AreSame(profile, prop.objectReferenceValue,
                        $"'{UrpGlobalSettingsPath}' property '{prop.propertyPath}' does not resolve to '{DefaultVolumeProfilePath}'.");
                }
            }
            Assert.IsTrue(foundVolumeProfileRef,
                $"Could not find 'm_VolumeProfile' SerializedProperty on '{UrpGlobalSettingsPath}'.");
        }

        [Test]
        public void RC01_PCRendererAsset_HasNoBrokenObjectReferences()
        {
            Object rendererAsset = AssetDatabase.LoadAssetAtPath<Object>(PCRendererPath);
            Assert.IsNotNull(rendererAsset, $"Failed to load '{PCRendererPath}'.");

            List<string> broken = new List<string>();
            SerializedObject so = new SerializedObject(rendererAsset);
            SerializedProperty prop = so.GetIterator();
            while (prop.NextVisible(true))
            {
                if (prop.propertyType == SerializedPropertyType.ObjectReference &&
                    prop.objectReferenceValue == null &&
                    prop.objectReferenceInstanceIDValue != 0)
                {
                    broken.Add($"{prop.propertyPath} (instanceID={prop.objectReferenceInstanceIDValue})");
                }
            }

            Assert.AreEqual(0, broken.Count,
                $"Found {broken.Count} broken ObjectReference(s) in '{PCRendererPath}':\n  - " + string.Join("\n  - ", broken));
        }

        [Test]
        public void RC01_MainScene_HasNoMissingScriptsOrBrokenObjectReferences()
        {
            Scene targetScene = SceneManager.GetSceneByPath(MainScenePath);
            bool openedAdditively = false;
            if (!targetScene.isLoaded)
            {
                targetScene = EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Additive);
                openedAdditively = true;
            }

            try
            {
                Assert.IsTrue(targetScene.isLoaded, $"Failed to load '{MainScenePath}'.");

                int missingScripts = 0;
                List<string> missingLocations = new List<string>();
                List<string> brokenRefs = new List<string>();

                GameObject[] roots = targetScene.GetRootGameObjects();
                for (int r = 0; r < roots.Length; r++)
                {
                    Transform[] transforms = roots[r].GetComponentsInChildren<Transform>(true);
                    for (int t = 0; t < transforms.Length; t++)
                    {
                        Transform tr = transforms[t];
                        int ms = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(tr.gameObject);
                        if (ms > 0)
                        {
                            missingScripts += ms;
                            missingLocations.Add($"{GetHierarchyPath(tr)} (count={ms})");
                        }

                        Component[] comps = tr.GetComponents<Component>();
                        for (int c = 0; c < comps.Length; c++)
                        {
                            Component comp = comps[c];
                            if (comp == null) continue;

                            SerializedObject so = new SerializedObject(comp);
                            SerializedProperty prop = so.GetIterator();
                            while (prop.NextVisible(true))
                            {
                                if (prop.propertyType == SerializedPropertyType.ObjectReference &&
                                    prop.objectReferenceValue == null &&
                                    prop.objectReferenceInstanceIDValue != 0)
                                {
                                    brokenRefs.Add($"{GetHierarchyPath(tr)}.{comp.GetType().Name}.{prop.propertyPath} (instanceID={prop.objectReferenceInstanceIDValue})");
                                }
                            }
                        }
                    }
                }

                Assert.AreEqual(0, missingScripts,
                    $"Found {missingScripts} missing script(s) in '{MainScenePath}':\n  - " + string.Join("\n  - ", missingLocations));
                Assert.AreEqual(0, brokenRefs.Count,
                    $"Found {brokenRefs.Count} broken ObjectReference(s) in '{MainScenePath}':\n  - " + string.Join("\n  - ", brokenRefs));
            }
            finally
            {
                if (openedAdditively && targetScene.isLoaded)
                {
                    EditorSceneManager.CloseScene(targetScene, true);
                }
            }
        }

        private static string GetHierarchyPath(Transform tr)
        {
            string path = tr.name;
            Transform current = tr.parent;
            while (current != null)
            {
                path = current.name + "/" + path;
                current = current.parent;
            }
            return path;
        }
    }
}
