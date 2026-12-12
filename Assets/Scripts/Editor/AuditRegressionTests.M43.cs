using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace FarmBeware.EditorTests
{
    [TestFixture]
    public class AuditRegressionTests_M43
    {
        private static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        private static string ReadNormalized(string relativePath)
        {
            string fullPath = Path.Combine(ProjectRoot, relativePath);
            Assert.IsTrue(File.Exists(fullPath), $"Missing expected file: {relativePath}");
            return File.ReadAllText(fullPath).Replace("\r\n", "\n");
        }

        private static int CountLines(string normalizedText)
        {
            if (string.IsNullOrEmpty(normalizedText))
            {
                return 0;
            }

            string trimmed = normalizedText.EndsWith("\n")
                ? normalizedText.Substring(0, normalizedText.Length - 1)
                : normalizedText;
            return trimmed.Split('\n').Length;
        }

        [Test]
        public void M43_Wave4WrapperTrimAndVisualsCleanup_StaticHygieneAndDipGuard()
        {
            string farmlandText = ReadNormalized("Assets/Scripts/Features/Farming/FarmlandTile.cs");
            string playerStatsText = ReadNormalized("Assets/Scripts/Player/PlayerStats.cs");
            string visualsText = ReadNormalized("Assets/Scripts/Player/PlayerEquipment.VisualsAndAudio.cs");
            string equipCoreText = ReadNormalized("Assets/Scripts/Player/PlayerEquipment.cs");

            string[] targets = { farmlandText, playerStatsText, visualsText };
            foreach (string text in targets)
            {
                Assert.AreEqual(0, Regex.Matches(text, @"using\s+System\.Linq\s*;").Count, "Runtime file must have 0 System.Linq.");
                Assert.AreEqual(0, Regex.Matches(text, @"\bCamera\.main\b").Count, "Runtime file must use CameraCacheUtility.Main.");
                Assert.AreEqual(0, Regex.Matches(text, @"\?\?").Count, "Runtime file must have 0 ?? operators (UNT0007).");
                Assert.AreEqual(0, Regex.Matches(text, @"\bswitch\b").Count, "Cleaned M4.3 targets must have 0 switch statements.");
            }

            Assert.Less(CountLines(farmlandText), 1001, "FarmlandTile.cs must have negative Net LOC vs M4.3 baseline (1001).");
            Assert.Less(CountLines(playerStatsText), 685, "PlayerStats.cs must have negative Net LOC vs M4.3 baseline (685).");
            Assert.Less(CountLines(visualsText), 831, "PlayerEquipment.VisualsAndAudio.cs must have negative Net LOC vs M4.3 baseline (831).");

            Assert.LessOrEqual(Regex.Matches(farmlandText, @"\.Instance\b").Count, 5, "FarmlandTile.cs .Instance count must stay <= 5.");
            Assert.LessOrEqual(Regex.Matches(playerStatsText, @"\.Instance\b").Count, 6, "PlayerStats.cs .Instance count must stay <= 6.");
            Assert.LessOrEqual(Regex.Matches(visualsText, @"\.Instance\b").Count, 2, "PlayerEquipment.VisualsAndAudio.cs .Instance count must drop <= 2.");

            StringAssert.Contains("_itemCatalogRef.ResolveOrFallback(static () => ItemDatabase.Instance)", visualsText);
            StringAssert.Contains("_itemCatalogRef.Clear()", equipCoreText);
            StringAssert.Contains("DestroyWeaponObject(", visualsText);
            StringAssert.Contains("CleanupSubscriptionsAndCaches()", farmlandText);
            StringAssert.Contains("NotifyAllVitalsChanged()", playerStatsText);
        }
    }
}
