using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FarmBeware.EditorTests
{
    [TestFixture]
    public class AuditRegressionTests_RC07
    {
        private static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        private static readonly Regex RichTextTagRegex = new Regex("<[^>]+>", RegexOptions.Compiled);

        private static bool HasTmpGlyph(TMP_FontAsset font, uint codePoint)
        {
            if (font == null) return false;
            if (codePoint <= 0xFFFF)
            {
                return font.HasCharacter((char)codePoint, true, false);
            }

            return TMP_FontAssetUtilities.GetCharacterFromFontAsset(
                codePoint,
                font,
                true,
                FontStyles.Normal,
                FontWeight.Regular,
                out _) != null;
        }

        private static void CollectMissingGlyphs(TMP_FontAsset font, string text, List<string> tagsOut)
        {
            tagsOut.Clear();
            if (font == null || string.IsNullOrEmpty(text)) return;

            string clean = RichTextTagRegex.Replace(text, string.Empty);
            for (int i = 0; i < clean.Length; i++)
            {
                uint cp;
                if (char.IsHighSurrogate(clean[i]) && i + 1 < clean.Length && char.IsLowSurrogate(clean[i + 1]))
                {
                    cp = (uint)char.ConvertToUtf32(clean[i], clean[i + 1]);
                    i++;
                }
                else
                {
                    cp = clean[i];
                }

                if (cp <= 0x20 || cp == '\r' || cp == '\n' || cp == '\t') continue;
                if (!HasTmpGlyph(font, cp))
                {
                    string tag = cp > 0xFFFF ? $"\\U{cp:X8}" : $"\\u{cp:X4}";
                    if (!tagsOut.Contains(tag)) tagsOut.Add(tag);
                }
            }
        }

        [Test]
        public void RC07_AllSerializedTMPTextInScenesAndPrefabs_UseOnlySupportedLiberationSansGlyphs()
        {
            TMP_FontAsset defaultFont = TMP_Settings.defaultFontAsset;
            Assert.IsNotNull(defaultFont, "TMP_Settings.defaultFontAsset must be loaded.");

            List<string> offenders = new List<string>();
            List<string> missingBuffer = new List<string>();

            // 1. Both MainScene.unity and MainMenuScene.unity
            ScanSceneForMissingGlyphs("Assets/Scenes/MainScene.unity", defaultFont, offenders, missingBuffer);
            ScanSceneForMissingGlyphs("Assets/Scenes/MainMenuScene.unity", defaultFont, offenders, missingBuffer);

            // 2. All Prefabs under Assets/
            string[] prefabGuids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" });
            for (int g = 0; g < prefabGuids.Length; g++)
            {
                string path = AssetDatabase.GUIDToAssetPath(prefabGuids[g]);
                GameObject prefabGo = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefabGo == null) continue;

                TMP_Text[] prefabTmps = prefabGo.GetComponentsInChildren<TMP_Text>(true);
                for (int i = 0; i < prefabTmps.Length; i++)
                {
                    TMP_Text tmp = prefabTmps[i];
                    TMP_FontAsset font = tmp.font != null ? tmp.font : defaultFont;
                    CollectMissingGlyphs(font, tmp.text, missingBuffer);
                    if (missingBuffer.Count > 0)
                    {
                        offenders.Add($"{path}::{tmp.gameObject.name} missing [{string.Join(", ", missingBuffer)}] text='{tmp.text}'");
                    }
                }
            }

            Assert.IsEmpty(
                offenders,
                $"Serialized TMP_Text assets still contain unsupported glyphs:\n{string.Join("\n", offenders)}");
        }

        private static void ScanSceneForMissingGlyphs(
            string scenePath,
            TMP_FontAsset defaultFont,
            List<string> offenders,
            List<string> missingBuffer)
        {
            if (!File.Exists(Path.Combine(ProjectRoot, scenePath))) return;

            Scene existing = SceneManager.GetSceneByPath(scenePath);
            bool alreadyLoaded = existing.IsValid() && existing.isLoaded;
            Scene scene = alreadyLoaded ? existing : EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
            try
            {
                GameObject[] roots = scene.GetRootGameObjects();
                for (int r = 0; r < roots.Length; r++)
                {
                    TMP_Text[] tmps = roots[r].GetComponentsInChildren<TMP_Text>(true);
                    for (int i = 0; i < tmps.Length; i++)
                    {
                        TMP_Text tmp = tmps[i];
                        TMP_FontAsset font = tmp.font != null ? tmp.font : defaultFont;
                        CollectMissingGlyphs(font, tmp.text, missingBuffer);
                        if (missingBuffer.Count > 0)
                        {
                            offenders.Add($"{scenePath}::{tmp.gameObject.name} missing [{string.Join(", ", missingBuffer)}] text='{tmp.text}'");
                        }
                    }
                }
            }
            finally
            {
                if (!alreadyLoaded && scene.IsValid())
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        [Test]
        public void RC07_AllRuntimeUISourceStrings_UseOnlySupportedLiberationSansGlyphs()
        {
            TMP_FontAsset defaultFont = TMP_Settings.defaultFontAsset;
            Assert.IsNotNull(defaultFont, "TMP_Settings.defaultFontAsset must be loaded.");

            string scriptsRoot = Path.Combine(ProjectRoot, "Assets/Scripts");
            string[] scriptFiles = Directory.GetFiles(scriptsRoot, "*.cs", SearchOption.AllDirectories);
            List<string> offenders = new List<string>();

            for (int f = 0; f < scriptFiles.Length; f++)
            {
                string fullPath = scriptFiles[f];
                string rel = fullPath.Substring(ProjectRoot.Length + 1).Replace('\\', '/');
                if (rel.StartsWith("Assets/Scripts/Editor/", StringComparison.OrdinalIgnoreCase) ||
                    rel.StartsWith("Assets/Scripts/Tests/", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string[] lines = File.ReadAllLines(fullPath);
                for (int li = 0; li < lines.Length; li++)
                {
                    string line = lines[li];
                    string trim = line.TrimStart();
                    if (trim.StartsWith("//", StringComparison.Ordinal) ||
                        trim.StartsWith("*", StringComparison.Ordinal) ||
                        trim.StartsWith("///", StringComparison.Ordinal) ||
                        trim.StartsWith("Debug.Log", StringComparison.Ordinal) ||
                        trim.StartsWith("[Tooltip", StringComparison.Ordinal) ||
                        trim.StartsWith("[Header", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    // Scan lines containing string literals while stripping trailing non-quoted comments.
                    int quoteIdx = line.IndexOf('"');
                    if (quoteIdx < 0) continue;

                    string codePart = line;
                    int lastQuote = line.LastIndexOf('"');
                    int commentIdx = line.IndexOf("//", StringComparison.Ordinal);
                    if (commentIdx > lastQuote)
                    {
                        codePart = line.Substring(0, commentIdx);
                    }

                    var missingTags = new List<string>();
                    for (int i = quoteIdx; i < codePart.Length; i++)
                    {
                        char c = codePart[i];
                        uint cp;
                        if (char.IsHighSurrogate(c) && i + 1 < codePart.Length && char.IsLowSurrogate(codePart[i + 1]))
                        {
                            cp = (uint)char.ConvertToUtf32(c, codePart[i + 1]);
                            i++;
                        }
                        else
                        {
                            cp = c;
                        }

                        if (cp < 0x80) continue;
                        if (!HasTmpGlyph(defaultFont, cp))
                        {
                            string tag = cp > 0xFFFF ? $"\\U{cp:X8}" : $"\\u{cp:X4}";
                            if (!missingTags.Contains(tag)) missingTags.Add(tag);
                        }
                    }

                    if (missingTags.Count > 0)
                    {
                        offenders.Add($"{rel}:{li + 1} [{string.Join(",", missingTags)}] => {trim}");
                    }
                }
            }

            Assert.IsEmpty(
                offenders,
                $"Runtime C# UI source lines still contain glyphs missing from LiberationSans SDF:\n{string.Join("\n", offenders)}");
        }

        [Test]
        public void RC07_NoUNT0007OrUNT0008_InPrimaryFilesOrRepoWideHighRiskUnityObjectPatterns()
        {
            string scriptsRoot = Path.Combine(ProjectRoot, "Assets/Scripts");
            string[] scriptFiles = Directory.GetFiles(scriptsRoot, "*.cs", SearchOption.AllDirectories);

            Regex selfTransformNullPropRegex = new Regex(@"\b(gameObject|transform)\?\.|\.Transform\?\.", RegexOptions.Compiled);
            Regex singletonNullPropRegex = new Regex(@"\.Instance\s*\?\.", RegexOptions.Compiled);
            Regex singletonNullCoalesceRegex = new Regex(@"\.Instance\s*\?\?", RegexOptions.Compiled);
            Regex nullCoalescingAssignRegex = new Regex(@"\?\?=", RegexOptions.Compiled);

            List<string> repoViolations = new List<string>();

            for (int f = 0; f < scriptFiles.Length; f++)
            {
                string fullPath = scriptFiles[f];
                string rel = fullPath.Substring(ProjectRoot.Length + 1).Replace('\\', '/');
                if (rel.StartsWith("Assets/Scripts/Editor/", StringComparison.OrdinalIgnoreCase) ||
                    rel.StartsWith("Assets/Scripts/Tests/", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                bool checkNullCoalesceAssign =
                    rel.EndsWith("AchievementsUI.cs", StringComparison.OrdinalIgnoreCase) ||
                    rel.EndsWith("AchievementToastUI.cs", StringComparison.OrdinalIgnoreCase) ||
                    rel.EndsWith("OrderBoardUI.cs", StringComparison.OrdinalIgnoreCase) ||
                    rel.EndsWith("QuestLogUI.cs", StringComparison.OrdinalIgnoreCase);

                string[] lines = File.ReadAllLines(fullPath);
                for (int li = 0; li < lines.Length; li++)
                {
                    string trim = lines[li].TrimStart();
                    if (trim.StartsWith("//", StringComparison.Ordinal) ||
                        trim.StartsWith("*", StringComparison.Ordinal) ||
                        trim.StartsWith("///", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    if (selfTransformNullPropRegex.IsMatch(lines[li]))
                        repoViolations.Add($"{rel}:{li + 1} [UNT0008 gameObject/transform?.] {trim}");
                    if (singletonNullPropRegex.IsMatch(lines[li]))
                        repoViolations.Add($"{rel}:{li + 1} [UNT0008 .Instance?.] {trim}");
                    if (singletonNullCoalesceRegex.IsMatch(lines[li]))
                        repoViolations.Add($"{rel}:{li + 1} [UNT0007 .Instance ??] {trim}");
                    if (checkNullCoalesceAssign && nullCoalescingAssignRegex.IsMatch(lines[li]))
                        repoViolations.Add($"{rel}:{li + 1} [UNT0007 ??= on Unity UI field] {trim}");
                }
            }

            string[] primaryFiles =
            {
                "Assets/Scripts/Features/Wardrobe/UI/WardrobeUI.cs",
                "Assets/Scripts/Player/PlayerStanceManager.cs",
                "Assets/Scripts/Features/SaveSystem/SaveSystemManager.StateCapture.cs",
                "Assets/Scripts/Player/PlayerStats.cs",
                "Assets/Scripts/Player/PlayerEquipment.cs"
            };

            Regex getCompCoalesceRegex = new Regex(@"GetComponent\w*<[^>]+>\([^)]*\)\s*\?\?", RegexOptions.Compiled);
            Regex findCoalesceRegex = new Regex(@"(FindFirstObjectByType|FindObjectOfType|GameObject\.Find\w*)\s*(<[^>]+>)?\([^)]*\)\s*\?\?", RegexOptions.Compiled);
            Regex transformFindNullPropRegex = new Regex(@"\.Find\([^)]*\)\s*\?\.", RegexOptions.Compiled);
            Regex namedUnityNullPropRegex = new Regex(@"(_playerEquipment|activeRecipe|db|b)\?\.", RegexOptions.Compiled);

            for (int p = 0; p < primaryFiles.Length; p++)
            {
                string rel = primaryFiles[p];
                string[] lines = File.ReadAllLines(Path.Combine(ProjectRoot, rel));
                for (int li = 0; li < lines.Length; li++)
                {
                    string trim = lines[li].TrimStart();
                    if (trim.StartsWith("//", StringComparison.Ordinal) ||
                        trim.StartsWith("*", StringComparison.Ordinal) ||
                        trim.StartsWith("///", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    if (getCompCoalesceRegex.IsMatch(lines[li]))
                        repoViolations.Add($"{rel}:{li + 1} [UNT0007 GetComponent??] {trim}");
                    if (findCoalesceRegex.IsMatch(lines[li]))
                        repoViolations.Add($"{rel}:{li + 1} [UNT0007 Find??] {trim}");
                    if (transformFindNullPropRegex.IsMatch(lines[li]))
                        repoViolations.Add($"{rel}:{li + 1} [UNT0008 .Find()?.] {trim}");
                    if (namedUnityNullPropRegex.IsMatch(lines[li]))
                        repoViolations.Add($"{rel}:{li + 1} [UNT0008 UnityObject?.] {trim}");
                }
            }

            Assert.IsEmpty(
                repoViolations,
                $"UNT0007/UNT0008 violations found on UnityEngine.Object patterns:\n{string.Join("\n", repoViolations)}");
        }
    }
}
