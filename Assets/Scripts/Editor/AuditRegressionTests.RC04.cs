using System;
using System.Collections.Generic;
using System.IO;
using FarmBeware.Core.Runtime;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FarmBeware.EditorTests
{
    [TestFixture]
    public class AuditRegressionTests_RC04
    {
        private static readonly string[] RequiredEnemyPrefabs =
        {
            "Assets/Resources/Enemies/Boss_CyclopsTuberMaw.prefab",
            "Assets/Resources/Enemies/Boss_TaroColossus.prefab",
            "Assets/Resources/Enemies/Boss_TheRanger.prefab",
            "Assets/Resources/Enemies/Enemy_CornMusketeer.prefab",
            "Assets/Resources/Enemies/Enemy_TaroBrute.prefab",
            "Assets/Resources/Enemies/Enemy_TuberMaw.prefab"
        };

        private static readonly string[] RequiredPlayerPrefabs =
        {
            "Assets/Prefabs/Player/character_player_modular.prefab",
            "Assets/Prefabs/Player/character_player_v2.prefab"
        };

        private static readonly string[] GhostLayerNames =
        {
            "Obstacle",
            "Structures",
            "Environment"
        };

        [Test]
        public void RC04_TagManager_DefinesEnemyAndPlayerLayers_WithoutGhostLayers()
        {
            int enemyLayer = LayerMask.NameToLayer("Enemy");
            int playerLayer = LayerMask.NameToLayer("Player");

            Assert.GreaterOrEqual(enemyLayer, 8, "Official 'Enemy' user layer must be defined in TagManager.asset.");
            Assert.GreaterOrEqual(playerLayer, 8, "Official 'Player' user layer must be defined in TagManager.asset.");
            Assert.AreNotEqual(enemyLayer, playerLayer, "'Enemy' and 'Player' must occupy distinct layer indices.");

            foreach (string ghostLayer in GhostLayerNames)
            {
                Assert.AreEqual(
                    -1,
                    LayerMask.NameToLayer(ghostLayer),
                    $"Ghost layer '{ghostLayer}' must not be added to TagManager.asset because no scene objects occupy it.");
            }

            UnityEngine.Object[] tagManagerAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            Assert.IsNotNull(tagManagerAssets);
            Assert.Greater(tagManagerAssets.Length, 0, "TagManager.asset could not be loaded.");

            SerializedObject tagManager = new SerializedObject(tagManagerAssets[0]);
            SerializedProperty layersProp = tagManager.FindProperty("layers");
            Assert.IsNotNull(layersProp, "TagManager layers property missing.");

            Assert.AreEqual("Enemy", layersProp.GetArrayElementAtIndex(enemyLayer).stringValue);
            Assert.AreEqual("Player", layersProp.GetArrayElementAtIndex(playerLayer).stringValue);
        }

        [Test]
        public void RC04_PhysicsAndCombatScripts_HaveNoUndefinedLayerLookupsOrWildcardEnemyFallbacks()
        {
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

            AssertFileDoesNotContain(
                Path.Combine(projectRoot, "Assets/Scripts/Core/Physics/NonAllocPhysics.cs"),
                new[] { "\"Obstacle\"", "\"Structures\"", "\"Environment\"" },
                "NonAllocPhysics.cs must not query undefined ghost layers.");

            AssertFileDoesNotContain(
                Path.Combine(projectRoot, "Assets/Scripts/Features/Combat/Core/Physics/AirborneHazardEntity.cs"),
                new[] { "\"Obstacle\"", "\"Environment\"", "EnemyLayerMask = ~0" },
                "AirborneHazardEntity.cs must use official layers and must not fall back EnemyLayerMask to ~0.");

            AssertFileDoesNotContain(
                Path.Combine(projectRoot, "Assets/Scripts/Player/PlayerEquipment.cs"),
                new[] { "~LayerMask.GetMask(\"Ignore Raycast\")", "_hitBuffer, ~0, QueryTriggerInteraction.Collide" },
                "PlayerEquipment.cs must not use wildcard ~0 or ~Ignore Raycast for enemy detection.");

            AssertFileDoesNotContain(
                Path.Combine(projectRoot, "Assets/Scripts/Features/Combat/WeaponHitbox.cs"),
                new[] { "_sharedSweepBuffer, ~0, QueryTriggerInteraction.Collide" },
                "WeaponHitbox.cs must filter enemy sweeps by official Enemy layer instead of ~0.");

            AssertFileDoesNotContain(
                Path.Combine(projectRoot, "Assets/Scripts/Player/PlayerStats.cs"),
                new[] { "_parryShockwaveBuffer, ~0, QueryTriggerInteraction.Collide" },
                "PlayerStats.cs parry shockwave must filter by official Enemy layer instead of ~0.");

            string[] raycastFiles =
            {
                "Assets/Scripts/Features/Combat/Projectiles/CombatProjectile.cs",
                "Assets/Scripts/Player/PlayerControl.cs",
                "Assets/Scripts/Player/PlayerControl.ActionsAndLocks.cs",
                "Assets/Scripts/Features/Combat/Enemy/EnemyBase.cs"
            };

            foreach (string relativePath in raycastFiles)
            {
                string fullPath = Path.Combine(projectRoot, relativePath);
                string source = File.ReadAllText(fullPath);
                Assert.IsFalse(
                    source.Contains("~LayerMask.GetMask(\"Ignore Raycast\")"),
                    $"{relativePath} must exclude PreviewLayer and SnapPoint alongside Ignore Raycast.");
            }

            int wallLayer = LayerMask.NameToLayer("Wall");
            Assert.GreaterOrEqual(wallLayer, 0, "Wall layer must exist.");
            Assert.AreEqual(
                1 << wallLayer,
                NonAllocPhysics.GetDefaultObstacleLayerMask(),
                "NonAllocPhysics.GetDefaultObstacleLayerMask() should match the official Wall layer mask.");
        }

        [Test]
        public void RC04_EnemyPrefabsAndMainScenePlayer_AssignedToOfficialLayers()
        {
            int enemyLayer = LayerMask.NameToLayer("Enemy");
            int playerLayer = LayerMask.NameToLayer("Player");
            Assert.GreaterOrEqual(enemyLayer, 8, "'Enemy' layer must be defined.");
            Assert.GreaterOrEqual(playerLayer, 8, "'Player' layer must be defined.");

            foreach (string prefabPath in RequiredEnemyPrefabs)
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                Assert.IsNotNull(prefab, $"Missing enemy prefab at {prefabPath}");
                Assert.AreEqual(enemyLayer, prefab.layer, $"Root layer mismatch on {prefabPath}");

                foreach (Collider col in prefab.GetComponentsInChildren<Collider>(true))
                {
                    if (ShouldPreserveSpecialLayer(col.gameObject.layer))
                    {
                        continue;
                    }
                    Assert.AreEqual(
                        enemyLayer,
                        col.gameObject.layer,
                        $"Collider '{col.name}' on {prefabPath} must be on Enemy layer.");
                }
            }

            foreach (string prefabPath in RequiredPlayerPrefabs)
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                Assert.IsNotNull(prefab, $"Missing player prefab at {prefabPath}");
                Assert.AreEqual(playerLayer, prefab.layer, $"Root layer mismatch on {prefabPath}");

                foreach (Collider col in prefab.GetComponentsInChildren<Collider>(true))
                {
                    if (ShouldPreserveSpecialLayer(col.gameObject.layer))
                    {
                        continue;
                    }
                    Assert.AreEqual(
                        playerLayer,
                        col.gameObject.layer,
                        $"Collider '{col.name}' on {prefabPath} must be on Player layer.");
                }
            }

            const string mainScenePath = "Assets/Scenes/MainScene.unity";
            Scene existingMainScene = SceneManager.GetSceneByPath(mainScenePath);
            bool openedTemp = false;
            Scene targetScene = existingMainScene;

            if (!existingMainScene.IsValid() || !existingMainScene.isLoaded)
            {
                targetScene = EditorSceneManager.OpenScene(mainScenePath, OpenSceneMode.Additive);
                openedTemp = true;
            }

            try
            {
                PlayerControl player = null;
                foreach (GameObject root in targetScene.GetRootGameObjects())
                {
                    player = root.GetComponentInChildren<PlayerControl>(true);
                    if (player != null)
                    {
                        break;
                    }
                }

                Assert.IsNotNull(player, "PlayerControl was not found in MainScene.unity.");
                Assert.AreEqual(playerLayer, player.gameObject.layer, "MainScene Player root must be on Player layer.");

                foreach (Collider col in player.GetComponentsInChildren<Collider>(true))
                {
                    if (ShouldPreserveSpecialLayer(col.gameObject.layer))
                    {
                        continue;
                    }
                    Assert.AreEqual(
                        playerLayer,
                        col.gameObject.layer,
                        $"MainScene Player collider '{col.name}' must be on Player layer.");
                }
            }
            finally
            {
                if (openedTemp && targetScene.IsValid() && targetScene.isLoaded)
                {
                    EditorSceneManager.CloseScene(targetScene, true);
                }
            }
        }

        [Test]
        public void RC04_LayerCollisionMatrix_IsolatesPreviewAndSnapPoint_PreservesCoreGameplay()
        {
            int previewLayer = LayerMask.NameToLayer("PreviewLayer");
            int snapPointLayer = LayerMask.NameToLayer("SnapPoint");
            int enemyLayer = LayerMask.NameToLayer("Enemy");
            int playerLayer = LayerMask.NameToLayer("Player");
            int wallLayer = LayerMask.NameToLayer("Wall");
            int interactableLayer = LayerMask.NameToLayer("Interactable");
            int trophyLayer = LayerMask.NameToLayer("Trophy");

            Assert.GreaterOrEqual(previewLayer, 0, "'PreviewLayer' must exist.");
            Assert.GreaterOrEqual(snapPointLayer, 0, "'SnapPoint' must exist.");
            Assert.GreaterOrEqual(enemyLayer, 8, "'Enemy' must exist.");
            Assert.GreaterOrEqual(playerLayer, 8, "'Player' must exist.");
            Assert.GreaterOrEqual(wallLayer, 0, "'Wall' must exist.");

            for (int layer = 0; layer < 32; layer++)
            {
                Assert.IsTrue(
                    Physics.GetIgnoreLayerCollision(previewLayer, layer),
                    $"PreviewLayer ({previewLayer}) must ignore physics collisions with layer {layer} ({LayerMask.LayerToName(layer)}).");
                Assert.IsTrue(
                    Physics.GetIgnoreLayerCollision(snapPointLayer, layer),
                    $"SnapPoint ({snapPointLayer}) must ignore physics collisions with layer {layer} ({LayerMask.LayerToName(layer)}).");
            }

            AssertCollisionEnabled(playerLayer, 0, "Player", "Default");
            AssertCollisionEnabled(playerLayer, wallLayer, "Player", "Wall");
            AssertCollisionEnabled(playerLayer, enemyLayer, "Player", "Enemy");
            AssertCollisionEnabled(playerLayer, interactableLayer, "Player", "Interactable");
            AssertCollisionEnabled(playerLayer, trophyLayer, "Player", "Trophy");

            AssertCollisionEnabled(enemyLayer, 0, "Enemy", "Default");
            AssertCollisionEnabled(enemyLayer, wallLayer, "Enemy", "Wall");
            AssertCollisionEnabled(enemyLayer, enemyLayer, "Enemy", "Enemy");
            AssertCollisionEnabled(enemyLayer, interactableLayer, "Enemy", "Interactable");

            AssertCollisionEnabled(0, 0, "Default", "Default");
            AssertCollisionEnabled(0, wallLayer, "Default", "Wall");
        }

        private static bool ShouldPreserveSpecialLayer(int layer)
        {
            string name = LayerMask.LayerToName(layer);
            return name == "UI" || name == "Interactable" || name == "PreviewLayer" || name == "SnapPoint";
        }

        private static void AssertCollisionEnabled(int layerA, int layerB, string nameA, string nameB)
        {
            Assert.IsFalse(
                Physics.GetIgnoreLayerCollision(layerA, layerB),
                $"Core gameplay physics collision between '{nameA}' and '{nameB}' must remain enabled.");
        }

        private static void AssertFileDoesNotContain(string filePath, IEnumerable<string> forbiddenTokens, string failureReason)
        {
            Assert.IsTrue(File.Exists(filePath), $"Expected source file not found: {filePath}");
            string content = File.ReadAllText(filePath);
            foreach (string token in forbiddenTokens)
            {
                Assert.IsFalse(
                    content.Contains(token),
                    $"{failureReason} Found forbidden token '{token}' in {Path.GetFileName(filePath)}.");
            }
        }
    }
}
