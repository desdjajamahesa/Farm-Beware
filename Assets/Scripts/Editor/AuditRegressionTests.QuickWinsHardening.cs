using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using FarmBeware.Core.Runtime;
using FeaturesCombat;
using FeaturesFarming;
using FeaturesSaveSystem;
using FeaturesStoryline.Data;
using NUnit.Framework;
using UnityEngine;

namespace FarmBeware.EditorTests
{
    [TestFixture]
    public class AuditRegressionTests_QuickWinsHardening
    {
        private readonly List<string> _tempFiles = new List<string>();

        [TearDown]
        public void TearDown()
        {
            for (int i = _tempFiles.Count - 1; i >= 0; i--)
            {
                if (File.Exists(_tempFiles[i]))
                {
                    File.Delete(_tempFiles[i]);
                }
            }
            _tempFiles.Clear();
        }

        [Test]
        public void SaveSystem_PathTraversalInputs_AreRejected_AndExternalFileUntouched()
        {
            var tryResolve = typeof(SaveSystemManager).GetMethod(
                "TryResolveSafeSavePath",
                BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(tryResolve, "TryResolveSafeSavePath helper must exist on SaveSystemManager.");

            string savesDir = SaveSystemManager.SavesDirectory;
            Directory.CreateDirectory(savesDir);
            string externalDummyPath = Path.GetFullPath(Path.Combine(savesDir, "..", "quickwins_external_dummy.json"));
            File.WriteAllText(externalDummyPath, "{\"currentDay\":99}");
            _tempFiles.Add(externalDummyPath);

            string[] maliciousInputs =
            {
                "",
                "   ",
                "../quickwins_external_dummy.json",
                "..\\quickwins_external_dummy.json",
                "sub/slot.json",
                "sub\\slot.json",
                externalDummyPath
            };

            foreach (string input in maliciousInputs)
            {
                object[] args = { input, null };
                bool allowed = (bool)tryResolve.Invoke(null, args);
                Assert.IsFalse(allowed, $"Malicious save path '{input}' MUST be rejected.");
                Assert.IsNull(args[1], $"Rejected save path '{input}' must not return a resolved fullPath.");
            }

            // Positive control: valid plain filename resolves strictly inside SavesDirectory
            object[] validArgs = { "quickwins_valid_slot.json", null };
            bool validAllowed = (bool)tryResolve.Invoke(null, validArgs);
            Assert.IsTrue(validAllowed, "Valid save filename must be accepted.");
            string resolved = validArgs[1] as string;
            Assert.IsNotNull(resolved);
            string rootPrefix = Path.GetFullPath(savesDir).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            Assert.IsTrue(resolved.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase),
                "Resolved save path must remain strictly inside SavesDirectory.");

            // Verify SaveSystemManager public APIs never delete or read external dummy
            var go = new GameObject("Test_SaveSystem_PathGuard");
            try
            {
                var mgr = go.AddComponent<SaveSystemManager>();
                Assert.IsNull(mgr.GetMetadataById("../quickwins_external_dummy.json"));
                Assert.IsFalse(mgr.DeleteSave("../quickwins_external_dummy.json", out _));
                Assert.IsTrue(File.Exists(externalDummyPath), "External file must never be deleted by traversal input.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void SaveSystem_AtomicOverwrite_CreatesBak_AndRecoversCorruptedPrimary()
        {
            var writeAtomic = typeof(SaveSystemManager).GetMethod(
                "WriteAtomicFile",
                BindingFlags.NonPublic | BindingFlags.Static);
            var loadFallback = typeof(SaveSystemManager).GetMethod(
                "LoadWithFallbackRecovery",
                BindingFlags.NonPublic | BindingFlags.Static);
            var deleteSidecars = typeof(SaveSystemManager).GetMethod(
                "DeleteSidecarFiles",
                BindingFlags.NonPublic | BindingFlags.Static);

            Assert.IsNotNull(writeAtomic, "WriteAtomicFile must exist.");
            Assert.IsNotNull(loadFallback, "LoadWithFallbackRecovery must exist.");
            Assert.IsNotNull(deleteSidecars, "DeleteSidecarFiles must exist.");

            string savesDir = SaveSystemManager.SavesDirectory;
            Directory.CreateDirectory(savesDir);
            string primaryPath = Path.Combine(savesDir, "quickwins_atomic_test.json");
            string bakPath = primaryPath + ".bak";
            string tmpPath = primaryPath + ".tmp";
            _tempFiles.Add(primaryPath);
            _tempFiles.Add(bakPath);
            _tempFiles.Add(tmpPath);

            // Initial write (no .bak yet)
            string v1Json = JsonUtility.ToJson(new GameSaveData { currentDay = 3, gold = 1234 });
            writeAtomic.Invoke(null, new object[] { primaryPath, v1Json });
            Assert.IsTrue(File.Exists(primaryPath), "Primary save file must exist after first write.");

            // Overwrite creates .bak containing v1
            string v2Json = JsonUtility.ToJson(new GameSaveData { currentDay = 4, gold = 5678 });
            writeAtomic.Invoke(null, new object[] { primaryPath, v2Json });
            Assert.IsTrue(File.Exists(bakPath), "Atomic overwrite must create .bak file.");
            var bakData = JsonUtility.FromJson<GameSaveData>(File.ReadAllText(bakPath));
            Assert.AreEqual(3, bakData.currentDay, ".bak must preserve previous save (Day 3).");
            Assert.AreEqual(1234, bakData.gold, ".bak must preserve previous gold (1234).");

            // Corrupt primary file -> LoadWithFallbackRecovery must recover valid save from .bak
            File.WriteAllText(primaryPath, "{CORRUPTED_NOT_VALID_JSON");
            object[] args = { primaryPath, null };
            var recovered = loadFallback.Invoke(null, args) as GameSaveData;
            Assert.IsNotNull(recovered, "LoadWithFallbackRecovery must recover valid save from .bak.");
            Assert.AreEqual(3, recovered.currentDay, "Recovered save must match .bak Day 3.");
            Assert.AreEqual(1234, recovered.gold, "Recovered save must match .bak gold 1234.");
            Assert.AreEqual(bakPath, args[1] as string, "Recovery source must be the .bak file.");

            // Verify sidecar cleanup
            File.WriteAllText(tmpPath, "{}");
            deleteSidecars.Invoke(null, new object[] { primaryPath });
            Assert.IsFalse(File.Exists(tmpPath), ".tmp sidecar must be removed.");
            Assert.IsFalse(File.Exists(bakPath), ".bak sidecar must be removed.");
        }

        [Test]
        public void SubsystemRegistration_StaticResets_RestoreCleanDefaults()
        {
            // StoryDatabase
            var storyReset = typeof(StoryDatabase).GetMethod("ResetStaticState", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(storyReset, "StoryDatabase.ResetStaticState must exist.");
            Assert.IsNotNull(storyReset.GetCustomAttribute<RuntimeInitializeOnLoadMethodAttribute>());
            var beats = StoryDatabase.CreateDefaultStoryBeats();
            StoryDatabase.BakeTriggerBuckets(beats);
            storyReset.Invoke(null, null);
            Assert.IsNull(typeof(StoryDatabase).GetField("_triggerBuckets", BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null));
            Assert.IsNull(typeof(StoryDatabase).GetField("_cachedBeats", BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null));
            Assert.IsNull(typeof(StoryDatabase).GetField("_cachedJournals", BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null));

            // CoreBootstrapper
            var bootReset = typeof(CoreBootstrapper).GetMethod("ResetStaticState", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(bootReset, "CoreBootstrapper.ResetStaticState must exist.");
            Assert.IsNotNull(bootReset.GetCustomAttribute<RuntimeInitializeOnLoadMethodAttribute>());
            CoreBootstrapper.InitializeCoreSubsystems();
            Assert.IsTrue(CoreBootstrapper.IsInitialized);
            bootReset.Invoke(null, null);
            Assert.IsFalse(CoreBootstrapper.IsInitialized, "CoreBootstrapper.IsInitialized must reset to false.");

            // GameSessionState
            var sessionReset = typeof(GameSessionState).GetMethod("ResetStaticState", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(sessionReset, "GameSessionState.ResetStaticState must exist.");
            Assert.IsNotNull(sessionReset.GetCustomAttribute<RuntimeInitializeOnLoadMethodAttribute>());
            GameSessionState.IsPendingNewGameIntroCutscene = true;
            sessionReset.Invoke(null, null);
            Assert.IsFalse(GameSessionState.IsPendingNewGameIntroCutscene, "GameSessionState flag must reset to false.");

            // ProceduralUIAssetCache, EnemyBase, FarmlandTile, KitchenStove
            Type[] additionalTypes =
            {
                typeof(ProceduralUIAssetCache),
                typeof(ShaderFallbackResolver),
                typeof(EnemyBase),
                typeof(FarmlandTile),
                typeof(KitchenStove)
            };

            foreach (Type t in additionalTypes)
            {
                var resetMethod = t.GetMethod("ResetStaticState", BindingFlags.NonPublic | BindingFlags.Static);
                Assert.IsNotNull(resetMethod, $"{t.Name}.ResetStaticState must exist.");
                var attr = resetMethod.GetCustomAttribute<RuntimeInitializeOnLoadMethodAttribute>();
                Assert.IsNotNull(attr, $"{t.Name}.ResetStaticState must have [RuntimeInitializeOnLoadMethod].");
                Assert.AreEqual(RuntimeInitializeLoadType.SubsystemRegistration, attr.loadType);
                Assert.DoesNotThrow(() => resetMethod.Invoke(null, null));
            }
        }
    }
}
