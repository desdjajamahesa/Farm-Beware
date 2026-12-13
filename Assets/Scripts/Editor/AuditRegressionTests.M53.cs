using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace FarmBeware.EditorTests
{
    [TestFixture]
    public class AuditRegressionTests_M53
    {
        private static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        private static string ReadNormalized(string relativePath)
        {
            string fullPath = Path.Combine(ProjectRoot, relativePath);
            Assert.IsTrue(File.Exists(fullPath), $"Missing expected file: {relativePath}");
            return File.ReadAllText(fullPath).Replace("\r\n", "\n");
        }

        [Test]
        public void M53_DeadCodeTrim_UnusedAsmdefPruning_And_SandboxGuard()
        {
            // 1. Verified dead legacy scripts remain removed.
            Assert.IsFalse(File.Exists(Path.Combine(ProjectRoot, "Assets/Scripts/Features/Camera/IsometricCamera.cs")),
                "Dead script IsometricCamera.cs must remain deleted.");
            Assert.IsFalse(File.Exists(Path.Combine(ProjectRoot, "Assets/Scripts/Features/Wardrobe/OutfitMeshSwapper.cs")),
                "Dead script OutfitMeshSwapper.cs must remain deleted.");

            // 2. CombatDebugTelemetryOverlay.cs is kept because AuditRegressionTests.RC12 tests it.
            Assert.IsTrue(File.Exists(Path.Combine(ProjectRoot, "Assets/Scripts/Player/CombatDebugTelemetryOverlay.cs")));

            // 3. StorylineSandboxDebugger.cs keeps class + [SerializeField] outside #if, while runtime body is guarded.
            string sandboxSrc = ReadNormalized("Assets/Scripts/Features/Storyline/Sandbox/StorylineSandboxDebugger.cs");
            StringAssert.Contains("public sealed class StorylineSandboxDebugger : MonoBehaviour", sandboxSrc);
            int classIdx = sandboxSrc.IndexOf("public sealed class StorylineSandboxDebugger : MonoBehaviour");
            int lastSerializedIdx = sandboxSrc.IndexOf("[SerializeField] private int seedStackAmount");
            int guardIdx = sandboxSrc.IndexOf("#if UNITY_EDITOR || DEVELOPMENT_BUILD", lastSerializedIdx);
            Assert.Greater(lastSerializedIdx, classIdx);
            Assert.Greater(guardIdx, lastSerializedIdx,
                "StorylineSandboxDebugger serialized fields must stay outside #if UNITY_EDITOR || DEVELOPMENT_BUILD.");

            string beforeGuard = sandboxSrc.Substring(classIdx, guardIdx - classIdx);
            StringAssert.Contains("[SerializeField] private bool showDashboard", beforeGuard);
            Assert.AreEqual(0, Regex.Matches(sandboxSrc, @"\?\?").Count,
                "StorylineSandboxDebugger.cs must not use ?? on UnityEngine.Object.");

            // 4. Pruned unused asmdef references remain absent.
            string achAsm = ReadNormalized("Assets/Scripts/Features/Achievements/FarmBeware.Features.Achievements.asmdef");
            string camAsm = ReadNormalized("Assets/Scripts/Features/Camera/FarmBeware.Features.Camera.asmdef");
            string envAsm = ReadNormalized("Assets/Scripts/Features/Environment/FarmBeware.Features.Environment.asmdef");
            StringAssert.DoesNotContain("\"FarmBeware.Data.Runtime\"", achAsm);
            StringAssert.DoesNotContain("\"FarmBeware.Rendering.Runtime\"", camAsm);
            StringAssert.DoesNotContain("\"FarmBeware.Features.Interaction\"", envAsm);
        }
    }
}
