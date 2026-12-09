using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using FarmBeware.Core.Runtime;
using NUnit.Framework;
using UnityEngine;

namespace FarmBeware.EditorTests
{
    [TestFixture]
    public class AuditRegressionTests_M01HotPath
    {
        private static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        private static readonly string[] M01RefactoredFiles =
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
            "Assets/Scripts/Features/Inventory/UI/InventoryManagerUI.cs",
        };

        private static readonly Regex HotPathMethodHeaderRegex = new Regex(
            @"\bvoid\s+(Update|FixedUpdate|LateUpdate)\s*\(\s*\)",
            RegexOptions.Compiled);

        private static readonly (string Label, Regex Pattern)[] ForbiddenHotPathPatterns =
        {
            ("Camera.main", new Regex(@"\bCamera\.main\b", RegexOptions.Compiled)),
            ("GetComponent", new Regex(@"\bGetComponent(?:InChildren|InParent|s)?\s*[<\(]", RegexOptions.Compiled)),
            ("new List<", new Regex(@"\bnew\s+List\s*<", RegexOptions.Compiled)),
        };

        [Test]
        public void M01_CameraCacheUtility_ResetsAndInvalidatesCleanly()
        {
            CameraCacheUtility.Invalidate();
            Camera first = CameraCacheUtility.Main;
            if (first != null)
            {
                Assert.IsTrue(first.isActiveAndEnabled, "Cached main camera must be active and enabled.");
                Assert.AreSame(first, CameraCacheUtility.Main, "Subsequent CameraCacheUtility.Main calls should return the cached instance.");
            }

            CameraCacheUtility.Invalidate();
            Camera afterInvalidate = CameraCacheUtility.Main;
            if (first != null)
            {
                Assert.IsNotNull(afterInvalidate, "CameraCacheUtility.Main should re-query after Invalidate().");
            }
        }

        [Test]
        public void M01_RuntimeScripts_ZeroSystemLinqImports()
        {
            string scriptsRoot = Path.Combine(ProjectRoot, "Assets/Scripts");
            string[] csFiles = Directory.GetFiles(scriptsRoot, "*.cs", SearchOption.AllDirectories);
            List<string> offenders = new List<string>();

            for (int i = 0; i < csFiles.Length; i++)
            {
                string normalized = csFiles[i].Replace('\\', '/');
                if (normalized.Contains("/Editor/") || normalized.Contains("/Tests/"))
                {
                    continue;
                }

                string text = File.ReadAllText(csFiles[i]);
                if (Regex.IsMatch(text, @"^\s*using\s+System\.Linq\s*;", RegexOptions.Multiline))
                {
                    offenders.Add(normalized);
                }
            }

            Assert.IsEmpty(
                offenders,
                "Runtime scripts must not import System.Linq:\n" + string.Join("\n", offenders));
        }

        [Test]
        public void M01_RefactoredHotPaths_ZeroForbiddenPerFrameLookupsAndAllocations()
        {
            List<string> violations = new List<string>();

            for (int f = 0; f < M01RefactoredFiles.Length; f++)
            {
                string relPath = M01RefactoredFiles[f];
                string fullPath = Path.Combine(ProjectRoot, relPath);
                Assert.IsTrue(File.Exists(fullPath), $"Expected refactored file to exist: {relPath}");

                string content = File.ReadAllText(fullPath);
                MatchCollection matches = HotPathMethodHeaderRegex.Matches(content);

                for (int m = 0; m < matches.Count; m++)
                {
                    string methodName = matches[m].Groups[1].Value;
                    string body = ExtractMethodBody(content, matches[m].Index);
                    string codeOnly = Regex.Replace(body, @"//.*?$", string.Empty, RegexOptions.Multiline);

                    for (int p = 0; p < ForbiddenHotPathPatterns.Length; p++)
                    {
                        if (ForbiddenHotPathPatterns[p].Pattern.IsMatch(codeOnly))
                        {
                            violations.Add($"{relPath} ({methodName}): forbidden '{ForbiddenHotPathPatterns[p].Label}'");
                        }
                    }
                }
            }

            Assert.IsEmpty(
                violations,
                "M0.1 hot-path methods must not contain Camera.main, GetComponent*, or new List< allocations:\n"
                + string.Join("\n", violations));
        }

        private static string ExtractMethodBody(string source, int headerIndex)
        {
            int braceStart = source.IndexOf('{', headerIndex);
            if (braceStart < 0)
            {
                return string.Empty;
            }

            int depth = 0;
            for (int i = braceStart; i < source.Length; i++)
            {
                char c = source[i];
                if (c == '{') depth++;
                else if (c == '}') depth--;

                if (depth == 0)
                {
                    return source.Substring(braceStart, i - braceStart + 1);
                }
            }

            return source.Substring(braceStart);
        }
    }
}
