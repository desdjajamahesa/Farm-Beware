using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace FarmBeware.EditorTests
{
    /// <summary>
    /// Centralized architecture and AGENTS.md §2.6 static guardrails replacing duplicated per-milestone grep tests.
    /// </summary>
    [TestFixture]
    public class ArchitectureGuardrailTests
    {
        private static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        private static string ReadNormalized(string relativePath)
        {
            string fullPath = Path.Combine(ProjectRoot, relativePath);
            Assert.IsTrue(File.Exists(fullPath), $"Missing expected file: {relativePath}");
            return File.ReadAllText(fullPath).Replace("\r\n", "\n");
        }

        private static string[] GetRuntimeScriptPaths()
        {
            string scriptsRoot = Path.Combine(ProjectRoot, "Assets/Scripts");
            string[] all = Directory.GetFiles(scriptsRoot, "*.cs", SearchOption.AllDirectories);
            List<string> runtime = new List<string>(all.Length);
            for (int i = 0; i < all.Length; i++)
            {
                string norm = all[i].Replace('\\', '/');
                if (norm.Contains("/Editor/") || norm.Contains("/Tests/")) continue;
                runtime.Add(all[i]);
            }
            return runtime.ToArray();
        }

        private static string ExtractMethodBody(string source, int headerIndex)
        {
            int braceStart = source.IndexOf('{', headerIndex);
            if (braceStart < 0) return string.Empty;
            int depth = 0;
            for (int i = braceStart; i < source.Length; i++)
            {
                char c = source[i];
                if (c == '{') depth++;
                else if (c == '}') depth--;
                if (depth == 0) return source.Substring(braceStart, i - braceStart + 1);
            }
            return source.Substring(braceStart);
        }

        [Test]
        public void Guardrail_AllRuntimeScripts_ZeroLinq_CameraMain_InlineDestroy_And_AudioClipCreate()
        {
            string[] runtimeFiles = GetRuntimeScriptPaths();
            List<string> violations = new List<string>();
            Regex linqRegex = new Regex(@"^\s*using\s+System\.Linq\s*;", RegexOptions.Multiline | RegexOptions.Compiled);
            Regex camRegex = new Regex(@"\bCamera\.main\b", RegexOptions.Compiled);
            Regex inlineDestroyRegex = new Regex(@"if\s*\(\s*Application\.isPlaying\s*\)\s*Destroy\s*\(", RegexOptions.Compiled);
            Regex audioCreateRegex = new Regex(@"\bAudioClip\.Create\s*\(", RegexOptions.Compiled);

            for (int i = 0; i < runtimeFiles.Length; i++)
            {
                string norm = runtimeFiles[i].Replace('\\', '/');
                string fileName = Path.GetFileName(norm);
                string src = File.ReadAllText(runtimeFiles[i]);
                string codeOnly = Regex.Replace(src, @"//.*?$", string.Empty, RegexOptions.Multiline);

                if (linqRegex.IsMatch(codeOnly))
                    violations.Add($"[System.Linq] {fileName}");
                if (fileName != "CameraCacheUtility.cs" && camRegex.IsMatch(codeOnly))
                    violations.Add($"[Camera.main] {fileName}");
                if (inlineDestroyRegex.IsMatch(codeOnly))
                    violations.Add($"[InlineSafeDestroy] {fileName}");
                if (fileName != "ProceduralAudioSynth.cs" && audioCreateRegex.IsMatch(codeOnly))
                    violations.Add($"[AudioClip.Create] {fileName}");
            }

            Assert.IsEmpty(violations, "Global runtime guardrails failed:\n" + string.Join("\n", violations));
        }

        [Test]
        public void Guardrail_HotPaths_AnimatorHashes_MaterialLeaks_And_Unt0007()
        {
            string[] m01Files =
            {
                "Assets/Scripts/Features/Combat/WorldItemPickup.cs",
                "Assets/Scripts/Features/Combat/UI/EnemyOffscreenIndicatorUI.cs",
                "Assets/Scripts/Features/Combat/Core/Physics/AirborneHazardEntity.cs",
                "Assets/Scripts/Features/Combat/Enemy/BossAbilities/ColossusGrappleAbility.cs",
                "Assets/Scripts/Features/Interaction/HoverLabelController.cs",
                "Assets/Scripts/Features/Interaction/PlayerInteractor.cs",
                "Assets/Scripts/Features/Inventory/UI/InventorySlotUI.cs",
                "Assets/Scripts/Features/Inventory/UI/ItemDisplayUI.cs",
                "Assets/Scripts/Features/Kitchen/KitchenStation.cs",
                "Assets/Scripts/Features/Vehicles/ArcadeVehicleController.cs",
                "Assets/Scripts/Features/Inventory/UI/InventoryManagerUI.cs"
            };

            Regex hotPathHeader = new Regex(@"\bvoid\s+(Update|FixedUpdate|LateUpdate)\s*\(\s*\)", RegexOptions.Compiled);
            Regex getCompRegex = new Regex(@"\bGetComponent(?:InChildren|InParent|s)?\s*[<\(]", RegexOptions.Compiled);
            Regex newListRegex = new Regex(@"\bnew\s+List\s*<", RegexOptions.Compiled);
            List<string> violations = new List<string>();

            for (int f = 0; f < m01Files.Length; f++)
            {
                string src = ReadNormalized(m01Files[f]);
                MatchCollection matches = hotPathHeader.Matches(src);
                for (int m = 0; m < matches.Count; m++)
                {
                    string body = Regex.Replace(ExtractMethodBody(src, matches[m].Index), @"//.*?$", string.Empty, RegexOptions.Multiline);
                    if (getCompRegex.IsMatch(body)) violations.Add($"{m01Files[f]} ({matches[m].Groups[1].Value}): GetComponent*");
                    if (newListRegex.IsMatch(body)) violations.Add($"{m01Files[f]} ({matches[m].Groups[1].Value}): new List<");
                    if (body.Contains("GameObject.Find")) violations.Add($"{m01Files[f]} ({matches[m].Groups[1].Value}): GameObject.Find*");
                }
            }

            string playerControlSrc = ReadNormalized("Assets/Scripts/Player/PlayerControl.cs");
            Assert.AreEqual(0, Regex.Matches(playerControlSrc, @"animator\.(SetBool|SetFloat|SetTrigger|GetBool)\s*\(\s*""").Count,
                "PlayerControl.cs must use cached Animator.StringToHash IDs.");

            string[] materialSafeTargets =
            {
                "Assets/Scripts/Features/Combat/WorldItemPickup.cs",
                "Assets/Scripts/Features/Combat/Enemy/EnemyBase.CombatAndSkills.cs",
                "Assets/Scripts/Features/Kitchen/UI/KitchenStationProgressOverlay.cs"
            };
            for (int i = 0; i < materialSafeTargets.Length; i++)
            {
                string src = ReadNormalized(materialSafeTargets[i]);
                Assert.AreEqual(0, Regex.Matches(src, @"\.material\s*(\.|=)").Count,
                    $"{materialSafeTargets[i]} must not mutate or clone Renderer.material directly.");
            }

            string[] unt0007Targets =
            {
                "Assets/Scripts/Features/Achievements/UI/AchievementsUI.cs",
                "Assets/Scripts/Features/Storyline/UI/StorylineUI.Layout.cs",
                "Assets/Scripts/Features/Farming/FarmlandTile.cs",
                "Assets/Scripts/Player/PlayerStats.cs",
                "Assets/Scripts/Player/PlayerEquipment.VisualsAndAudio.cs",
                "Assets/Scripts/Features/Kitchen/DoorInteractable.cs",
                "Assets/Scripts/Features/Common/FadeManager.cs",
                "Assets/Scripts/Features/Storyline/Sandbox/StorylineSandboxDebugger.cs",
                "Assets/Scripts/Features/Inventory/UI/InventorySlotUI.cs",
                "Assets/Scripts/Player/UI/BuffTooltipUI.cs",
                "Assets/Scripts/Features/Combat/WeaponHitbox.cs",
                "Assets/Scripts/Features/Combat/Projectiles/CombatProjectile.cs",
                "Assets/Scripts/Features/Vehicles/ArcadeVehicleController.cs",
                "Assets/Scripts/Core/UI/WoodenBoardStyle.cs"
            };
            for (int i = 0; i < unt0007Targets.Length; i++)
            {
                string src = ReadNormalized(unt0007Targets[i]);
                if (Regex.IsMatch(src, @"\?\?"))
                    violations.Add($"[UNT0007 ??] {unt0007Targets[i]}");
            }

            Assert.IsEmpty(violations, "Hot-path / UNT0007 guardrails failed:\n" + string.Join("\n", violations));
        }

        [Test]
        public void Guardrail_ModuleContracts_Asmdefs_DeadScripts_And_Budgets()
        {
            // Core assembly stays free of TMP
            string coreAsm = ReadNormalized("Assets/Scripts/Core/FarmBeware.Core.Runtime.asmdef");
            StringAssert.DoesNotContain("Unity.TextMeshPro", coreAsm);

            // Pruned unused asmdef references remain absent
            StringAssert.DoesNotContain("\"FarmBeware.Data.Runtime\"", ReadNormalized("Assets/Scripts/Features/Achievements/FarmBeware.Features.Achievements.asmdef"));
            StringAssert.DoesNotContain("\"FarmBeware.Rendering.Runtime\"", ReadNormalized("Assets/Scripts/Features/Camera/FarmBeware.Features.Camera.asmdef"));
            StringAssert.DoesNotContain("\"FarmBeware.Features.Interaction\"", ReadNormalized("Assets/Scripts/Features/Environment/FarmBeware.Features.Environment.asmdef"));
            StringAssert.DoesNotContain("\"Unity.TextMeshPro\"", ReadNormalized("Assets/Scripts/Features/Farming/FarmBeware.Features.Farming.asmdef"));
            StringAssert.DoesNotContain("\"Unity.InputSystem\"", ReadNormalized("Assets/Scripts/Features/Farming/FarmBeware.Features.Farming.asmdef"));
            StringAssert.DoesNotContain("\"Unity.TextMeshPro\"", ReadNormalized("Assets/Scripts/Features/Trophy/FarmBeware.Features.Trophy.asmdef"));
            StringAssert.DoesNotContain("\"Unity.RenderPipelines.Universal.Runtime\"", ReadNormalized("Assets/Scripts/Player/FarmBeware.Gameplay.Runtime.asmdef"));

            // Dead scripts stay removed
            Assert.IsFalse(File.Exists(Path.Combine(ProjectRoot, "Assets/Scripts/Features/Camera/IsometricCamera.cs")));
            Assert.IsFalse(File.Exists(Path.Combine(ProjectRoot, "Assets/Scripts/Features/Wardrobe/OutfitMeshSwapper.cs")));

            // OpeningCutsceneController LOC budget
            int openingLoc = File.ReadAllLines(Path.Combine(ProjectRoot, "Assets/Scripts/Features/Storyline/Cutscenes/OpeningCutsceneController.cs")).Length;
            Assert.Less(openingLoc, 600, $"OpeningCutsceneController.cs must remain < 600 LOC (got {openingLoc}).");

            // NightBrawlManager executionOrder invariant
            StringAssert.Contains("executionOrder: -100", ReadNormalized("Assets/Scripts/Features/Combat/NightBrawlManager.cs.meta"));

            // SaveSystem OCP invariants
            string stateCapture = ReadNormalized("Assets/Scripts/Features/SaveSystem/SaveSystemManager.StateCapture.cs");
            Assert.Less(stateCapture.Split('\n').Length, 350, "SaveSystemManager.StateCapture.cs must remain < 350 LOC.");
            string saveRoot = Path.Combine(ProjectRoot, "Assets/Scripts/Features/SaveSystem");
            foreach (string sub in new[] { "Core", "Contributors" })
            {
                string subDir = Path.Combine(saveRoot, sub);
                if (!Directory.Exists(subDir)) continue;
                foreach (string f in Directory.GetFiles(subDir, "*.cs", SearchOption.AllDirectories))
                {
                    Assert.AreEqual(0, Regex.Matches(File.ReadAllText(f), @"\.Instance\b").Count,
                        $"{Path.GetFileName(f)} in SaveSystem/{sub} must have 0 .Instance calls.");
                }
            }

            // StorylineSandboxDebugger serialized fields stay outside #if UNITY_EDITOR || DEVELOPMENT_BUILD
            string sandboxSrc = ReadNormalized("Assets/Scripts/Features/Storyline/Sandbox/StorylineSandboxDebugger.cs");
            int classIdx = sandboxSrc.IndexOf("public sealed class StorylineSandboxDebugger : MonoBehaviour", StringComparison.Ordinal);
            int lastSerializedIdx = sandboxSrc.IndexOf("[SerializeField] private int seedStackAmount", StringComparison.Ordinal);
            int guardIdx = sandboxSrc.IndexOf("#if UNITY_EDITOR || DEVELOPMENT_BUILD", lastSerializedIdx, StringComparison.Ordinal);
            Assert.Greater(lastSerializedIdx, classIdx);
            Assert.Greater(guardIdx, lastSerializedIdx, "StorylineSandboxDebugger serialized fields must stay outside #if.");

            // FadeManager raycast safety
            StringAssert.Contains("fadeImage.raycastTarget = alpha > 0.05f;", ReadNormalized("Assets/Scripts/Features/Common/FadeManager.cs"));
        }

        [Test]
        public void Guardrail_WaveA_Ratchet_GlobalHotPaths_Materials_Find_Teardown_And_Unt0007()
        {
            string scriptsRoot = Path.Combine(ProjectRoot, "Assets/Scripts").Replace('\\', '/');
            string[] runtimeFiles = GetRuntimeScriptPaths();

            var hotPathHeader = new Regex(@"\bvoid\s+(Update|FixedUpdate|LateUpdate)\s*\(\s*\)", RegexOptions.Compiled);
            var hotAllocRegex = new Regex(@"\bGetComponent(?:InChildren|InParent|s)?\s*[<\(]|\bnew\s+List\s*<|\bnew\s+Dictionary\s*<|\bResources\.Load\w*\s*[<\(]", RegexOptions.Compiled);
            var hotFindRegex = new Regex(@"\bFind(?:First|Any)?Object(?:s)?ByType\s*[<\(]|\bGameObject\.Find\w*\s*\(", RegexOptions.Compiled);
            var matPropRegex = new Regex(@"\.material\s*\.\s*(color|mainTexture|Set\w*)", RegexOptions.Compiled);
            var shaderFindRegex = new Regex(@"\bShader\.Find\s*\(", RegexOptions.Compiled);
            var unt0007PatternRegex = new Regex(@"(?:\bGetComponent\w*\s*[<\(][^;\r\n]*|\bFind(?:First|Any)?Object(?:s)?ByType\s*[<\(][^;\r\n]*|\bGameObject\.Find\w*\s*\([^;\r\n]*|\bResources\.Load\w*\s*[<\(][^;\r\n]*)\?\?", RegexOptions.Compiled);
            var teardownHeader = new Regex(@"\bvoid\s+(OnDisable|OnDestroy)\s*\(\s*\)", RegexOptions.Compiled);
            var riskyTeardownInstance = new Regex(@"\b(DayNightTimeManager|PlayerWallet|NightBrawlManager|CameraManager|VisionManager)\s*\.\s*Instance\b", RegexOptions.Compiled);
            var blockCommentRegex = new Regex(@"/\*[\s\S]*?\*/", RegexOptions.Compiled);
            var lineCommentRegex = new Regex(@"//.*?$", RegexOptions.Multiline | RegexOptions.Compiled);

            var hotFindBaseline = new HashSet<string>
            {
                "Rendering/Vision/VisionManager.cs"
            };
            var matPropBaseline = new HashSet<string>
            {
                "Features/Storyline/Cutscenes/Night1CutsceneController.cs"
            };
            var shaderFindBaseline = new HashSet<string>
            {
                "Core/UI/ProceduralUIAssetCache.cs",
                "Features/Combat/Enemy/BossAbilities/ColossusAirborneAbility.cs",
                "Features/Combat/Enemy/CombatTelegraphDecal.cs",
                "Features/Interaction/Highlightable.cs",
                "Features/Kitchen/UI/StoveUIManager.cs",
                "Features/Storyline/Cutscenes/Night1CutsceneController.cs",
                "Features/Time/Atmosphere/AmbientAtmosphereVfxController.cs",
                "Rendering/Testing/GPUResidentDrawerStressTest.cs",
                "Rendering/Vision/WorldSpaceVisionFeature.cs"
            };
            var unt0007Baseline = new HashSet<string>
            {
                "Features/Camera/IsometricCameraController.cs",
                "Features/Camera/WallOccluder.cs",
                "Features/Combat/Adapters/CombatHitVfxEngine.cs",
                "Features/Combat/Adapters/HitstopCoordinator.cs",
                "Features/Combat/Core/Physics/AirborneHazardEntity.cs",
                "Features/Combat/Projectiles/CombatProjectilePool.cs",
                "Features/Combat/UI/BossHealthBarManager.cs",
                "Features/Combat/UI/BossHealthBarSlotUI.cs",
                "Features/Combat/UI/EnemyIndicatorArrow.cs",
                "Features/Combat/UI/EnemyOffscreenIndicatorUI.cs",
                "Features/Combat/UI/EnemyOverheadBarUI.cs",
                "Features/Combat/UI/NightBrawlWaveUI.cs",
                "Features/Economy/OrderBoardUI.cs",
                "Features/Economy/PlayerWallet.cs",
                "Features/Farming/CropVisualController.cs",
                "Features/Farming/FarmlandExpansionManager.cs",
                "Features/Farming/WaterWellInteractable.cs",
                "Features/Interaction/Highlightable.cs",
                "Features/Kitchen/KitchenSinkInteractable.cs",
                "Features/MainMenu/FantasyMenuAnimator.cs",
                "Features/MainMenu/MainMenuController.cs",
                "Features/MainMenu/MainMenuController.Layout.cs",
                "Features/MainMenu/SettingsUIController.cs",
                "Features/Storyline/Cutscenes/CutsceneDirectorBase.cs",
                "Features/Storyline/Cutscenes/MilestoneCutsceneDirector.cs",
                "Features/Storyline/UI/BossIntroSequence.cs",
                "Features/Storyline/UI/StorylineUI.cs",
                "Features/Time/Atmosphere/ShelterLanternController.cs",
                "Features/Time/DayNightTimeManager.cs",
                "Features/Workbench/PlayerArmorUpgradeState.cs",
                "Features/Workbench/PlayerWeaponUpgradeState.cs",
                "Player/MVPQATestToolkit.cs",
                "Player/PlayerRespawnController.cs",
                "Player/PlayerStarterKit.cs",
                "Player/UI/ActiveBuffHUDController.cs",
                "Player/UI/DeathScreenUI.cs",
                "Player/UI/EquipmentLoadoutPanelUI.cs",
                "Player/UI/EquipmentSlotUI.cs",
                "Player/UI/FloatingTextItem.cs",
                "Player/UI/PlayerHealthUI.cs",
                "Player/UI/PlayerStaminaUI.cs",
                "Player/UI/PlayerStatsDisplayUI.cs",
                "Player/UI/WorldMapUI.cs"
            };
            var teardownInstanceBaseline = new HashSet<string>
            {
                "Features/Combat/Adapters/TraumaCameraShake.cs",
                "Features/Combat/UI/BossHealthBarManager.cs",
                "Features/Combat/UI/EnemyHealthBarManager.cs",
                "Features/Combat/UI/EnemyOffscreenIndicatorUI.cs",
                "Features/Economy/OrderBoardUI.cs",
                "Features/Environment/CampfireLightFlicker.cs",
                "Features/Time/Atmosphere/DayNightAudioController.cs",
                "Features/Time/Atmosphere/DayNightVolumeController.cs",
                "Features/Time/Atmosphere/ShelterLanternController.cs",
                "Features/Time/DayActivityTimelineManager.cs",
                "Rendering/Vision/VisionSource.cs",
                "Rendering/Vision/VisionTarget.cs"
            };
            var coreStaticEventBaseline = new HashSet<string>
            {
                "Core/Contracts/INarrativeObjectiveService.cs",
                "Core/Contracts/NarrativeTelemetry.cs"
            };

            var violations = new List<string>();
            for (int i = 0; i < runtimeFiles.Length; i++)
            {
                string fullNorm = runtimeFiles[i].Replace('\\', '/');
                string rel = fullNorm.Substring(scriptsRoot.Length + 1);
                string raw = File.ReadAllText(runtimeFiles[i]);
                string code = lineCommentRegex.Replace(blockCommentRegex.Replace(raw, string.Empty), string.Empty);

                MatchCollection hotMatches = hotPathHeader.Matches(code);
                for (int m = 0; m < hotMatches.Count; m++)
                {
                    string body = ExtractMethodBody(code, hotMatches[m].Index);
                    if (hotAllocRegex.IsMatch(body))
                        violations.Add($"[HotPathAlloc] {rel} ({hotMatches[m].Groups[1].Value})");
                    if (hotFindRegex.IsMatch(body) && !hotFindBaseline.Contains(rel))
                        violations.Add($"[HotPathFind] {rel} ({hotMatches[m].Groups[1].Value})");
                }

                if (matPropRegex.IsMatch(code) && !matPropBaseline.Contains(rel))
                    violations.Add($"[MaterialClone] {rel}");

                if (rel != "Core/Rendering/ShaderFallbackResolver.cs" && shaderFindRegex.IsMatch(code) && !shaderFindBaseline.Contains(rel))
                    violations.Add($"[ShaderFind] {rel}");

                if (unt0007PatternRegex.IsMatch(code) && !unt0007Baseline.Contains(rel))
                    violations.Add($"[UNT0007] {rel}");

                MatchCollection teardownMatches = teardownHeader.Matches(code);
                for (int m = 0; m < teardownMatches.Count; m++)
                {
                    string body = ExtractMethodBody(code, teardownMatches[m].Index);
                    if (riskyTeardownInstance.IsMatch(body) &&
                        !body.Contains("HasInstance") &&
                        !body.Contains("ActiveInstance") &&
                        !teardownInstanceBaseline.Contains(rel))
                    {
                        violations.Add($"[TeardownInstance] {rel} ({teardownMatches[m].Groups[1].Value})");
                    }
                }

                if (rel.StartsWith("Core/", StringComparison.Ordinal) &&
                    Regex.IsMatch(code, @"\bstatic\s+event\b") &&
                    !code.Contains("SubsystemRegistration") &&
                    !coreStaticEventBaseline.Contains(rel))
                {
                    violations.Add($"[CoreStaticEventNoReset] {rel}");
                }
            }

            Assert.IsEmpty(violations, "Wave A ratchet guardrails detected NEW regressions:\n" + string.Join("\n", violations));
        }
    }
}
