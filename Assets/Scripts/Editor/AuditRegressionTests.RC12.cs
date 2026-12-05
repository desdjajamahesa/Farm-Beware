using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace FarmBeware.EditorTests
{
    [TestFixture]
    public class AuditRegressionTests_RC12
    {
        private struct PreprocessorBranch
        {
            public bool InElseBranch;
            public string ActiveCondition;
        }

        [Test]
        public void RC12_PlayerStats_GodModeHotkey_IsGuardedForEditorOrDevelopmentBuild()
        {
            const string path = "Assets/Scripts/Player/PlayerStats.cs";
            AssertSnippetGuardedByEditorOrDevBuild(path, "gKey.wasPressedThisFrame", "PlayerStats G-key GodMode shortcut");
            AssertSnippetGuardedByEditorOrDevBuild(path, "ToggleGodMode();", "PlayerStats ToggleGodMode() hotkey call");
        }

        [Test]
        public void RC12_CombatDebugTelemetryOverlay_HotkeyAndGui_AreGuardedForEditorOrDevelopmentBuild()
        {
            const string path = "Assets/Scripts/Player/CombatDebugTelemetryOverlay.cs";
            AssertSnippetGuardedByEditorOrDevBuild(path, "f8Key.wasPressedThisFrame", "CombatDebugTelemetryOverlay F8 hotkey");
            AssertSnippetGuardedByEditorOrDevBuild(path, "GUILayout.BeginArea", "CombatDebugTelemetryOverlay OnGUI telemetry box");
        }

        [Test]
        public void RC12_StorylineSandboxDebugger_HotkeysAndGui_AreGuardedForEditorOrDevelopmentBuild()
        {
            const string path = "Assets/Scripts/Features/Storyline/Sandbox/StorylineSandboxDebugger.cs";
            AssertSnippetGuardedByEditorOrDevBuild(path, "keyboard.f1Key.wasPressedThisFrame", "StorylineSandboxDebugger F1 hotkey");
            AssertSnippetGuardedByEditorOrDevBuild(path, "keyboard.f8Key.wasPressedThisFrame", "StorylineSandboxDebugger F8 hotkey");
            AssertSnippetGuardedByEditorOrDevBuild(path, "GUI.Window(99201", "StorylineSandboxDebugger IMGUI dashboard");
        }

        private static void AssertSnippetGuardedByEditorOrDevBuild(string relativeAssetPath, string targetSubstring, string contextLabel)
        {
            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            string fullPath = Path.Combine(projectRoot ?? string.Empty, relativeAssetPath);
            Assert.IsTrue(File.Exists(fullPath), $"Source file not found: {relativeAssetPath}");

            string[] lines = File.ReadAllLines(fullPath);
            var stack = new Stack<PreprocessorBranch>();
            int matchCount = 0;

            for (int i = 0; i < lines.Length; i++)
            {
                string trimmed = lines[i].Trim();

                if (trimmed.StartsWith("#if", StringComparison.Ordinal))
                {
                    string condition = trimmed.Substring(3).Trim();
                    stack.Push(new PreprocessorBranch
                    {
                        InElseBranch = false,
                        ActiveCondition = condition
                    });
                    continue;
                }

                if (trimmed.StartsWith("#elif", StringComparison.Ordinal))
                {
                    if (stack.Count > 0)
                    {
                        PreprocessorBranch current = stack.Pop();
                        current.InElseBranch = false;
                        current.ActiveCondition = trimmed.Substring(5).Trim();
                        stack.Push(current);
                    }
                    continue;
                }

                if (trimmed.StartsWith("#else", StringComparison.Ordinal))
                {
                    if (stack.Count > 0)
                    {
                        PreprocessorBranch current = stack.Pop();
                        current.InElseBranch = true;
                        stack.Push(current);
                    }
                    continue;
                }

                if (trimmed.StartsWith("#endif", StringComparison.Ordinal))
                {
                    if (stack.Count > 0)
                    {
                        stack.Pop();
                    }
                    continue;
                }

                if (!lines[i].Contains(targetSubstring, StringComparison.Ordinal))
                {
                    continue;
                }

                matchCount++;
                bool hasEditorOrDevGuard = IsGuardedByEditorOrDevelopmentBuild(stack);
                Assert.IsTrue(
                    hasEditorOrDevGuard,
                    $"{contextLabel} ({relativeAssetPath}:{i + 1}) containing '{targetSubstring}' must be wrapped in '#if UNITY_EDITOR || DEVELOPMENT_BUILD'.");
            }

            Assert.Greater(matchCount, 0, $"Expected to find at least one occurrence of '{targetSubstring}' in {relativeAssetPath}.");
        }

        private static bool IsGuardedByEditorOrDevelopmentBuild(Stack<PreprocessorBranch> stack)
        {
            foreach (PreprocessorBranch branch in stack)
            {
                if (branch.InElseBranch || string.IsNullOrEmpty(branch.ActiveCondition))
                {
                    continue;
                }

                bool hasEditor = Regex.IsMatch(branch.ActiveCondition, @"\bUNITY_EDITOR\b");
                bool hasDevBuild = Regex.IsMatch(branch.ActiveCondition, @"\bDEVELOPMENT_BUILD\b");
                if (hasEditor && hasDevBuild && !branch.ActiveCondition.Contains("!", StringComparison.Ordinal))
                {
                    return true;
                }
            }
            return false;
        }
    }
}
