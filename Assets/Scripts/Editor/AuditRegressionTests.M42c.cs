using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace FarmBeware.EditorTests
{
    [TestFixture]
    public class AuditRegressionTests_M42cUiLayoutHygiene
    {
        private static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        [Test]
        public void M42c_AchievementsAndStorylineLayout_StaticHygieneAndContractsGuard()
        {
            string achPath = Path.Combine(ProjectRoot, "Assets/Scripts/Features/Achievements/UI/AchievementsUI.cs");
            string storyLayoutPath = Path.Combine(ProjectRoot, "Assets/Scripts/Features/Storyline/UI/StorylineUI.Layout.cs");

            Assert.IsTrue(File.Exists(achPath), "AchievementsUI.cs not found.");
            Assert.IsTrue(File.Exists(storyLayoutPath), "StorylineUI.Layout.cs not found.");

            string[] paths = { achPath, storyLayoutPath };
            foreach (string path in paths)
            {
                string src = File.ReadAllText(path);
                Assert.IsFalse(Regex.IsMatch(src, @"\busing\s+System\.Linq\s*;"), $"{path} must not import System.Linq.");
                Assert.IsFalse(Regex.IsMatch(src, @"\bCamera\.main\b"), $"{path} must not reference Camera.main.");
                Assert.IsFalse(Regex.IsMatch(src, @"\?\?"), $"{path} must not use '??' (UNT0007 safety).");
                Assert.IsFalse(Regex.IsMatch(src, @"\?\.\s*(?:GetComponent|Find|transform|gameObject)"),
                    $"{path} must not use '?.' on UnityEngine.Object.");
            }

            string achSrc = File.ReadAllText(achPath);
            string storyLayoutSrc = File.ReadAllText(storyLayoutPath);
            Assert.LessOrEqual(Regex.Matches(achSrc, @"\.Instance\b").Count, 2,
                "AchievementsUI.cs .Instance count must stay <= 2.");
            Assert.AreEqual(0, Regex.Matches(storyLayoutSrc, @"\.Instance\b").Count,
                "StorylineUI.Layout.cs .Instance count must remain 0.");
        }
    }
}
