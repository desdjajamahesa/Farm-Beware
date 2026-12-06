using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace FarmBeware.EditorTests
{
    [TestFixture]
    public class AuditRegressionTests_RC06
    {
        private static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        [Test]
        public void RC06_StorylineManagerAndPlayerStanceManager_UseNamedHandlersAndUnsubscribeOnDestroy()
        {
            string storylinePath = Path.Combine(ProjectRoot, "Assets/Scripts/Features/Storyline/StorylineManager.cs");
            string stancePath = Path.Combine(ProjectRoot, "Assets/Scripts/Player/PlayerStanceManager.cs");

            string storylineSrc = File.ReadAllText(storylinePath);
            string wireEngineBody = ExtractMethodBody(storylineSrc, "private void WireEngineEvents()");
            Assert.IsFalse(
                wireEngineBody.Contains("=>"),
                "StorylineManager.WireEngineEvents() must use named handler methods instead of anonymous lambdas.");
            Assert.IsTrue(
                storylineSrc.Contains("_wiredEngine"),
                "StorylineManager must track _wiredEngine to detach old engine subscriptions before re-wiring.");
            Assert.IsTrue(
                storylineSrc.Contains("UnwireEngineEvents()"),
                "StorylineManager must define UnwireEngineEvents().");

            string storylineOnDestroy = ExtractMethodBody(storylineSrc, "private void OnDestroy()");
            Assert.IsTrue(
                storylineOnDestroy.Contains("UnwireEngineEvents()"),
                "StorylineManager.OnDestroy() must call UnwireEngineEvents().");

            string stanceSrc = File.ReadAllText(stancePath);
            string stanceAwake = ExtractMethodBody(stanceSrc, "private void Awake()");
            Assert.IsFalse(
                stanceAwake.Contains("=>"),
                "PlayerStanceManager.Awake() must use a named handler instead of an anonymous lambda on _context.OnStanceChanged.");
            Assert.IsTrue(
                stanceSrc.Contains("private void OnDestroy()"),
                "PlayerStanceManager must implement OnDestroy() to unsubscribe from _context.OnStanceChanged.");

            string stanceOnDestroy = ExtractMethodBody(stanceSrc, "private void OnDestroy()");
            Assert.IsTrue(
                stanceOnDestroy.Contains("OnStanceChanged -=") || stanceOnDestroy.Contains("UnwireContextEvents()"),
                "PlayerStanceManager.OnDestroy() must symmetrically unsubscribe from _context.OnStanceChanged.");
        }

        [Test]
        public void RC06_CombatPhaseTrackerUI_TracksActivityManagerByReferenceNotBool()
        {
            string trackerPath = Path.Combine(ProjectRoot, "Assets/Scripts/Features/Time/UI/CombatPhaseTrackerUI.cs");
            string src = File.ReadAllText(trackerPath);

            Assert.IsFalse(
                src.Contains("isActivitySubscribed"),
                "CombatPhaseTrackerUI must replace fragile bool isActivitySubscribed with instance reference tracking.");
            Assert.IsTrue(
                src.Contains("DayActivityTimelineManager _subscribedActivityManager"),
                "CombatPhaseTrackerUI must track _subscribedActivityManager by object reference.");
            Assert.IsTrue(
                src.Contains("private void OnDestroy()"),
                "CombatPhaseTrackerUI must implement OnDestroy() to unsubscribe cleanly.");

            string onDisable = ExtractMethodBody(src, "private void OnDisable()");
            string onDestroy = ExtractMethodBody(src, "private void OnDestroy()");
            Assert.IsTrue(
                onDisable.Contains("UnsubscribeActivityTimeline()"),
                "CombatPhaseTrackerUI.OnDisable() must call UnsubscribeActivityTimeline() to clear _subscribedActivityManager.");
            Assert.IsTrue(
                onDestroy.Contains("UnsubscribeActivityTimeline()"),
                "CombatPhaseTrackerUI.OnDestroy() must call UnsubscribeActivityTimeline() to clear _subscribedActivityManager.");
        }

        [Test]
        public void RC06_SixUIControllers_ImplementSymmetricUnityEventCleanupOnDestroy()
        {
            string settingsPath = Path.Combine(ProjectRoot, "Assets/Scripts/Features/MainMenu/SettingsUIController.cs");
            string merchantPath = Path.Combine(ProjectRoot, "Assets/Scripts/Features/Economy/MerchantShopUI.cs");
            string merchantLayoutPath = Path.Combine(ProjectRoot, "Assets/Scripts/Features/Economy/MerchantShopUI.Layout.cs");
            string dailyReportPath = Path.Combine(ProjectRoot, "Assets/Scripts/Features/Economy/DailyReportModalUI.cs");
            string bedConfirmPath = Path.Combine(ProjectRoot, "Assets/Scripts/Features/Interaction/BedSleepConfirmationUI.cs");
            string workbenchPath = Path.Combine(ProjectRoot, "Assets/Scripts/Features/Workbench/UI/WorkbenchUI.cs");
            string workbenchLayoutPath = Path.Combine(ProjectRoot, "Assets/Scripts/Features/Workbench/UI/WorkbenchUI.Layout.cs");
            string worldMapPath = Path.Combine(ProjectRoot, "Assets/Scripts/Player/UI/WorldMapUI.cs");

            string settingsSrc = File.ReadAllText(settingsPath);
            string merchantSrc = File.ReadAllText(merchantPath);
            string merchantLayoutSrc = File.ReadAllText(merchantLayoutPath);
            string dailyReportSrc = File.ReadAllText(dailyReportPath);
            string bedConfirmSrc = File.ReadAllText(bedConfirmPath);
            string workbenchSrc = File.ReadAllText(workbenchPath);
            string workbenchLayoutSrc = File.ReadAllText(workbenchLayoutPath);
            string worldMapSrc = File.ReadAllText(worldMapPath);

            Assert.IsTrue(settingsSrc.Contains("private void OnDestroy()"), "SettingsUIController must define OnDestroy().");
            Assert.IsTrue(settingsSrc.Contains("RemoveListener("), "SettingsUIController must explicitly call RemoveListener().");

            Assert.IsTrue(merchantSrc.Contains("private void OnDestroy()"), "MerchantShopUI must define OnDestroy().");
            Assert.IsTrue(merchantSrc.Contains("RemoveListener("), "MerchantShopUI must explicitly call RemoveListener() on teardown/refresh.");
            Assert.IsTrue(merchantLayoutSrc.Contains("RemoveListener("), "MerchantShopUI.Layout must explicitly call RemoveListener() instead of RemoveAllListeners().");
            Assert.IsFalse(merchantLayoutSrc.Contains("RemoveAllListeners()"), "MerchantShopUI.Layout must not wipe external listeners with RemoveAllListeners().");

            Assert.IsTrue(dailyReportSrc.Contains("private void OnDestroy()"), "DailyReportModalUI must define OnDestroy().");
            Assert.IsTrue(dailyReportSrc.Contains("RemoveListener("), "DailyReportModalUI must call RemoveListener() in OnDestroy().");

            Assert.IsTrue(bedConfirmSrc.Contains("private void OnDestroy()"), "BedSleepConfirmationUI must define OnDestroy().");
            Assert.IsTrue(bedConfirmSrc.Contains("RemoveListener("), "BedSleepConfirmationUI must call RemoveListener() in OnDestroy().");

            Assert.IsTrue(workbenchSrc.Contains("private void OnDestroy()"), "WorkbenchUI must define OnDestroy().");
            Assert.IsTrue(
                workbenchSrc.Contains("RemoveListener(") || workbenchLayoutSrc.Contains("RemoveListener("),
                "WorkbenchUI must explicitly call RemoveListener() on teardown.");

            Assert.IsTrue(worldMapSrc.Contains("private void OnDestroy()"), "WorldMapUI must define OnDestroy().");
            Assert.IsTrue(worldMapSrc.Contains("RemoveListener("), "WorldMapUI must explicitly call RemoveListener() on teardown/rebuild.");
        }

        private static string ExtractMethodBody(string source, string methodSignaturePrefix)
        {
            int idx = source.IndexOf(methodSignaturePrefix, StringComparison.Ordinal);
            Assert.GreaterOrEqual(idx, 0, $"Could not find method signature '{methodSignaturePrefix}'.");
            int openBrace = source.IndexOf('{', idx);
            Assert.Greater(openBrace, idx, $"Could not find opening brace for '{methodSignaturePrefix}'.");
            return ExtractBraceBlock(source, openBrace);
        }

        private static string ExtractBraceBlock(string source, int openBraceIndex)
        {
            int depth = 0;
            bool inString = false;
            bool inChar = false;
            bool inLineComment = false;
            bool inBlockComment = false;

            for (int i = openBraceIndex; i < source.Length; i++)
            {
                char c = source[i];
                char next = i + 1 < source.Length ? source[i + 1] : '\0';

                if (inLineComment)
                {
                    if (c == '\n') inLineComment = false;
                    continue;
                }
                if (inBlockComment)
                {
                    if (c == '*' && next == '/')
                    {
                        inBlockComment = false;
                        i++;
                    }
                    continue;
                }
                if (inString)
                {
                    if (c == '\\') { i++; continue; }
                    if (c == '"') inString = false;
                    continue;
                }
                if (inChar)
                {
                    if (c == '\\') { i++; continue; }
                    if (c == '\'') inChar = false;
                    continue;
                }

                if (c == '/' && next == '/') { inLineComment = true; i++; continue; }
                if (c == '/' && next == '*') { inBlockComment = true; i++; continue; }
                if (c == '"') { inString = true; continue; }
                if (c == '\'') { inChar = true; continue; }

                if (c == '{') depth++;
                else if (c == '}')
                {
                    depth--;
                    if (depth == 0)
                    {
                        return source.Substring(openBraceIndex, i - openBraceIndex + 1);
                    }
                }
            }

            Assert.Fail("Unbalanced braces while parsing method block.");
            return string.Empty;
        }
    }
}
