using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using FarmBeware.Features.Quest.UI;
using FarmBeware.Logic.Quests;
using FeaturesStoryline.UI;
using FeaturesTime.UI;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FarmBeware.EditorTests
{
    [TestFixture]
    public class HudAndDialogueRedesignTests
    {
        private static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        private static Rect GetCanvasLocalRect(RectTransform target, RectTransform canvasRoot)
        {
            Vector3[] corners = new Vector3[4];
            target.GetWorldCorners(corners);
            float minX = float.MaxValue;
            float maxX = float.MinValue;
            float minY = float.MaxValue;
            float maxY = float.MinValue;
            for (int i = 0; i < 4; i++)
            {
                Vector3 local = canvasRoot.InverseTransformPoint(corners[i]);
                if (local.x < minX) minX = local.x;
                if (local.x > maxX) maxX = local.x;
                if (local.y < minY) minY = local.y;
                if (local.y > maxY) maxY = local.y;
            }
            return Rect.MinMaxRect(minX, minY, maxX, maxY);
        }

        [Test]
        public void DialogueBox_ClearanceAboveHotbar_ButtonFitsText_AndChildContractsIntact()
        {
            var canvasGO = new GameObject("Test_UI_Canvas_Dlg", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            try
            {
                var canvasRt = canvasGO.GetComponent<RectTransform>();
                canvasRt.sizeDelta = new Vector2(1920f, 1080f);
                var scaler = canvasGO.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);

                // Reference hotbar footprint matching MainScene.unity (posY = 35, height = 105 -> top = 140)
                var hotbarGO = new GameObject("HUD_HotbarPanel", typeof(RectTransform));
                hotbarGO.transform.SetParent(canvasGO.transform, false);
                var hotbarRt = hotbarGO.GetComponent<RectTransform>();
                hotbarRt.anchorMin = new Vector2(0.5f, 0f);
                hotbarRt.anchorMax = new Vector2(0.5f, 0f);
                hotbarRt.pivot = new Vector2(0.5f, 0f);
                hotbarRt.anchoredPosition = new Vector2(0f, 35f);
                hotbarRt.sizeDelta = new Vector2(480f, 105f);

                var storylineGO = new GameObject("StorylineUI_Host", typeof(RectTransform));
                storylineGO.transform.SetParent(canvasGO.transform, false);
                var ui = storylineGO.AddComponent<StorylineUI>();
                typeof(StorylineUI).GetField("targetCanvas", BindingFlags.NonPublic | BindingFlags.Instance)
                    ?.SetValue(ui, canvasGO.GetComponent<Canvas>());

                ui.EnsureUIHierarchy();
                ui.ShowDialogue("Ucup", "We can clear the eastern fence before sundown.");
                Canvas.ForceUpdateCanvases();

                Transform dlgTr = canvasGO.transform.Find("StoryDialoguePanel");
                Assert.IsNotNull(dlgTr, "StoryDialoguePanel must exist.");
                Assert.IsNotNull(dlgTr.Find("DialogueSpeakerTab"), "DialogueSpeakerTab must exist.");
                Assert.IsNotNull(dlgTr.Find("DialogueSpeaker"), "DialogueSpeaker contract must remain intact.");
                Assert.IsNotNull(dlgTr.Find("DialogueBody"), "DialogueBody contract must remain intact.");
                Assert.IsNotNull(dlgTr.Find("DialogueButton"), "DialogueButton contract must remain intact.");
                Assert.IsNotNull(dlgTr.Find("DialogueButton/Text"), "DialogueButton/Text contract must remain intact.");
                Assert.IsNotNull(dlgTr.Find("DialoguePortraitContainer"), "DialoguePortraitContainer contract must remain intact.");
                Assert.IsNotNull(dlgTr.Find("DialoguePortraitContainer/DialoguePortrait"), "DialoguePortrait contract must remain intact.");

                Rect hotbarRect = GetCanvasLocalRect(hotbarRt, canvasRt);
                Rect dlgRect = GetCanvasLocalRect(dlgTr.GetComponent<RectTransform>(), canvasRt);
                Assert.GreaterOrEqual(dlgRect.yMin - hotbarRect.yMax, 16f,
                    $"StoryDialoguePanel bottom ({dlgRect.yMin}) must clear HUD_HotbarPanel top ({hotbarRect.yMax}) by >= 16px.");

                var btnRt = dlgTr.Find("DialogueButton").GetComponent<RectTransform>();
                var btnTmp = dlgTr.Find("DialogueButton/Text").GetComponent<TextMeshProUGUI>();
                Assert.AreEqual("Continue [SPACE] >", btnTmp.text);
                Assert.GreaterOrEqual(btnRt.rect.width, 190f,
                    $"Continue button width ({btnRt.rect.width}) must fit 'Continue [SPACE] >' cleanly without clipping.");

                var speakerTabRt = dlgTr.Find("DialogueSpeakerTab").GetComponent<RectTransform>();
                var speakerTmp = dlgTr.Find("DialogueSpeaker").GetComponent<TextMeshProUGUI>();
                Assert.GreaterOrEqual(speakerTabRt.sizeDelta.x, speakerTmp.rectTransform.sizeDelta.x + 24f,
                    "DialogueSpeakerTab must keep horizontal breathing room around speaker text.");
            }
            finally
            {
                Object.DestroyImmediate(canvasGO);
            }
        }

        [Test]
        public void TopRightHud_HorizontalFirstLayout_ZeroOverlapAt1920x1080()
        {
            var canvasGO = new GameObject("Test_UI_Canvas_HUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            try
            {
                var canvasRt = canvasGO.GetComponent<RectTransform>();
                canvasRt.sizeDelta = new Vector2(1920f, 1080f);
                var scaler = canvasGO.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);

                var trackerGO = new GameObject("HUD_CombatPhaseTracker", typeof(RectTransform));
                trackerGO.transform.SetParent(canvasGO.transform, false);
                var tracker = trackerGO.AddComponent<CombatPhaseTrackerUI>();
                typeof(CombatPhaseTrackerUI).GetMethod("BuildProceduralActivityUI", BindingFlags.NonPublic | BindingFlags.Instance)
                    ?.Invoke(tracker, null);

                var questHud = trackerGO.AddComponent<QuestHUDUI>();
                questHud.BuildProceduralQuestUI();
                var model = new QuestProgressModel();
                questHud.UpdateDisplayFromModel(model);

                Canvas.ForceUpdateCanvases();

                RectTransform dayClockRt = trackerGO.GetComponent<RectTransform>();
                RectTransform activityRt = trackerGO.transform.Find("ActivityCard")?.GetComponent<RectTransform>();
                RectTransform questRt = trackerGO.transform.Find("QuestCard")?.GetComponent<RectTransform>();
                Assert.IsNotNull(activityRt, "ActivityCard RectTransform must exist.");
                Assert.IsNotNull(questRt, "QuestCard RectTransform must exist.");

                Rect dayClockRect = GetCanvasLocalRect(dayClockRt, canvasRt);
                Rect activityRect = GetCanvasLocalRect(activityRt, canvasRt);
                Rect questRect = GetCanvasLocalRect(questRt, canvasRt);

                // Row 1: Activity sits left of Day & Clock with aligned top-Y and matching height
                Assert.LessOrEqual(activityRect.xMax, dayClockRect.xMin - 8f,
                    $"ActivityCard xMax ({activityRect.xMax}) must sit >= 8px left of Day & Clock xMin ({dayClockRect.xMin}).");
                Assert.LessOrEqual(Mathf.Abs(activityRect.yMax - dayClockRect.yMax), 1f,
                    "ActivityCard and Day & Clock must align on Row 1 top edge.");
                Assert.LessOrEqual(Mathf.Abs(activityRect.height - dayClockRect.height), 1f,
                    "ActivityCard and Day & Clock must share Row 1 height.");

                // Row 2: Quest sits directly below Day & Clock with vertical clearance and no overlap with ActivityCard
                Assert.LessOrEqual(questRect.yMax, dayClockRect.yMin - 8f,
                    $"QuestCard yMax ({questRect.yMax}) must sit >= 8px below Day & Clock yMin ({dayClockRect.yMin}).");
                Assert.LessOrEqual(Mathf.Abs(questRect.xMax - dayClockRect.xMax), 1f,
                    "QuestCard must align flush-right beneath Day & Clock.");
                Assert.IsFalse(questRect.Overlaps(dayClockRect), "QuestCard must not overlap Day & Clock.");
                Assert.IsFalse(questRect.Overlaps(activityRect), "QuestCard must not overlap ActivityCard.");

                // 2-column checklist verification
                var detailTmp = questRt.Find("QuestDetail")?.GetComponent<TextMeshProUGUI>();
                Assert.IsNotNull(detailTmp);
                StringAssert.Contains("|", detailTmp.text, "First Steps gathering checklist must use compact 2-column format.");
            }
            finally
            {
                Object.DestroyImmediate(canvasGO);
            }
        }

        [Test]
        public void HudAndDialogueRedesign_StaticHygiene_ZeroLinqCameraMainUnt0007OrRemoveAllListeners()
        {
            string[] relativePaths =
            {
                "Assets/Scripts/Features/Common/UI/ProceduralUIFactory.cs",
                "Assets/Scripts/Features/Storyline/UI/StorylineUI.Layout.cs",
                "Assets/Scripts/Features/Time/UI/CombatPhaseTrackerUI.cs",
                "Assets/Scripts/Features/Quest/UI/QuestHUDUI.cs",
                "Assets/Scripts/Features/Quest/Core/QuestProgressModel.cs"
            };

            foreach (string rel in relativePaths)
            {
                string fullPath = Path.Combine(ProjectRoot, rel);
                Assert.IsTrue(File.Exists(fullPath), $"Missing source file: {rel}");
                string src = File.ReadAllText(fullPath);

                Assert.IsFalse(Regex.IsMatch(src, @"\busing\s+System\.Linq\s*;"), $"{rel} must not use System.Linq.");
                Assert.IsFalse(Regex.IsMatch(src, @"\bCamera\.main\b"), $"{rel} must not reference Camera.main.");
                Assert.IsFalse(Regex.IsMatch(src, @"\?\?"), $"{rel} must not use '??' (UNT0007).");
                Assert.IsFalse(Regex.IsMatch(src, @"\?\.\s*(?:GetComponent|Find|transform|gameObject|ToggleQuestLog)"),
                    $"{rel} must not use '?.' on UnityEngine.Object.");
                Assert.IsFalse(Regex.IsMatch(src, @"\.RemoveAllListeners\s*\("),
                    $"{rel} must not call RemoveAllListeners() (RC06).");
            }
        }
    }
}
