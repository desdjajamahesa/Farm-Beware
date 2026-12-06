using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FarmBeware.EditorTests
{
    [TestFixture]
    public class AuditRegressionTests_RC08
    {
        private static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        private static readonly Regex DependencyEntryRegex = new Regex(
            @"""([^""]+)""\s*:\s*""([^""]+)""",
            RegexOptions.Compiled);

        private static readonly Regex FloatingBranchRefRegex = new Regex(
            @"#(main|master|develop|dev|HEAD)$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex ImmutableCommitShaRefRegex = new Regex(
            @"#([0-9a-fA-F]{40})$",
            RegexOptions.Compiled);

        [Test]
        public void RC08_ManifestJson_PinsAllGitDependenciesToImmutableCommitSha()
        {
            string manifestPath = Path.Combine(ProjectRoot, "Packages/manifest.json");
            string lockPath = Path.Combine(ProjectRoot, "Packages/packages-lock.json");

            Assert.IsTrue(File.Exists(manifestPath), "Packages/manifest.json must exist.");
            Assert.IsTrue(File.Exists(lockPath), "Packages/packages-lock.json must exist.");

            string manifestText = File.ReadAllText(manifestPath);
            string lockText = File.ReadAllText(lockPath);

            int depsIdx = manifestText.IndexOf("\"dependencies\"", StringComparison.Ordinal);
            Assert.GreaterOrEqual(depsIdx, 0, "Packages/manifest.json must declare a dependencies block.");

            string depsSection = manifestText.Substring(depsIdx);
            MatchCollection matches = DependencyEntryRegex.Matches(depsSection);
            Assert.Greater(matches.Count, 0, "Expected at least one dependency in Packages/manifest.json.");

            int gitDependencyCount = 0;
            List<string> unpinnedOffenders = new List<string>();
            string unityMcpPinnedSha = null;

            for (int i = 0; i < matches.Count; i++)
            {
                string packageId = matches[i].Groups[1].Value;
                string versionOrUrl = matches[i].Groups[2].Value;

                bool isGitUrl = versionOrUrl.IndexOf(".git", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                versionOrUrl.StartsWith("git+", StringComparison.OrdinalIgnoreCase) ||
                                versionOrUrl.IndexOf("github.com", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                versionOrUrl.IndexOf("gitlab.com", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                versionOrUrl.IndexOf("bitbucket.org", StringComparison.OrdinalIgnoreCase) >= 0;

                if (!isGitUrl)
                {
                    continue;
                }

                gitDependencyCount++;

                if (FloatingBranchRefRegex.IsMatch(versionOrUrl))
                {
                    unpinnedOffenders.Add($"{packageId} uses floating branch ref: '{versionOrUrl}'");
                    continue;
                }

                Match shaMatch = ImmutableCommitShaRefRegex.Match(versionOrUrl);
                if (!shaMatch.Success)
                {
                    unpinnedOffenders.Add($"{packageId} does not pin a 40-char commit SHA: '{versionOrUrl}'");
                    continue;
                }

                if (string.Equals(packageId, "com.coplaydev.unity-mcp", StringComparison.Ordinal))
                {
                    unityMcpPinnedSha = shaMatch.Groups[1].Value;
                }
            }

            Assert.Greater(gitDependencyCount, 0, "Expected com.coplaydev.unity-mcp git dependency in Packages/manifest.json.");
            Assert.IsEmpty(
                unpinnedOffenders,
                $"Packages/manifest.json contains floating or unpinned git dependencies:\n{string.Join("\n", unpinnedOffenders)}");

            Assert.IsFalse(
                string.IsNullOrEmpty(unityMcpPinnedSha),
                "com.coplaydev.unity-mcp must declare an explicit 40-char commit SHA in Packages/manifest.json.");

            Match lockHashMatch = Regex.Match(
                lockText,
                @"""com\.coplaydev\.unity-mcp""\s*:\s*\{[\s\S]*?""hash""\s*:\s*""([0-9a-fA-F]{40})""");
            Assert.IsTrue(lockHashMatch.Success, "Packages/packages-lock.json must record resolved commit hash for com.coplaydev.unity-mcp.");
            Assert.AreEqual(
                lockHashMatch.Groups[1].Value.ToLowerInvariant(),
                unityMcpPinnedSha.ToLowerInvariant(),
                "manifest.json commit SHA for com.coplaydev.unity-mcp must match Packages/packages-lock.json hash.");
        }

        [Test]
        public void RC08_EditorBuildSettings_ContainsEnabledMainMenuAndMainScene()
        {
            EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
            Assert.IsNotNull(scenes, "EditorBuildSettings.scenes must not be null.");

            string[] requiredScenes =
            {
                "Assets/Scenes/MainMenuScene.unity",
                "Assets/Scenes/MainScene.unity"
            };

            for (int r = 0; r < requiredScenes.Length; r++)
            {
                string expectedPath = requiredScenes[r];
                EditorBuildSettingsScene found = null;
                for (int i = 0; i < scenes.Length; i++)
                {
                    if (string.Equals(scenes[i].path, expectedPath, StringComparison.Ordinal))
                    {
                        found = scenes[i];
                        break;
                    }
                }

                Assert.IsNotNull(found, $"Required build scene missing from EditorBuildSettings: {expectedPath}");
                Assert.IsTrue(found.enabled, $"Build scene must be enabled in EditorBuildSettings: {expectedPath}");
                Assert.IsTrue(File.Exists(Path.Combine(ProjectRoot, expectedPath)), $"Build scene file must exist on disk: {expectedPath}");
                Assert.AreEqual(
                    expectedPath,
                    AssetDatabase.GUIDToAssetPath(found.guid.ToString()),
                    $"EditorBuildSettings GUID mismatch for build scene: {expectedPath}");
            }
        }

        [Test]
        public void RC08_TestAssemblies_AreIsolatedFromReleasePlayerBuilds()
        {
            string playModeAsmdefPath = Path.Combine(ProjectRoot, "Assets/Scripts/Tests/PlayMode/FarmBeware.PlayMode.Tests.asmdef");
            string editorAsmdefPath = Path.Combine(ProjectRoot, "Assets/Scripts/Editor/FarmBeware.Editor.Tests.asmdef");

            Assert.IsTrue(File.Exists(playModeAsmdefPath), "FarmBeware.PlayMode.Tests.asmdef must exist.");
            Assert.IsTrue(File.Exists(editorAsmdefPath), "FarmBeware.Editor.Tests.asmdef must exist.");

            string playModeJson = File.ReadAllText(playModeAsmdefPath);
            string editorJson = File.ReadAllText(editorAsmdefPath);

            StringAssert.Contains("\"UNITY_INCLUDE_TESTS\"", playModeJson, "PlayMode test asmdef must be gated by UNITY_INCLUDE_TESTS.");
            Assert.IsTrue(
                Regex.IsMatch(playModeJson, @"""defineConstraints""\s*:\s*\[\s*""UNITY_INCLUDE_TESTS""\s*\]"),
                "PlayMode test asmdef defineConstraints must restrict compilation to UNITY_INCLUDE_TESTS.");
            Assert.IsTrue(
                Regex.IsMatch(playModeJson, @"""autoReferenced""\s*:\s*false"),
                "PlayMode test asmdef must set autoReferenced: false.");

            Assert.IsTrue(
                Regex.IsMatch(editorJson, @"""includePlatforms""\s*:\s*\[\s*""Editor""\s*\]"),
                "Editor test asmdef must target Editor platform only.");
            Assert.IsTrue(
                Regex.IsMatch(editorJson, @"""autoReferenced""\s*:\s*false"),
                "Editor test asmdef must set autoReferenced: false.");
        }
    }
}
