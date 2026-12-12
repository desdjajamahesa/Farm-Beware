using System.IO;
using System.Text.RegularExpressions;
using FarmBeware.Core.Runtime;
using FeaturesCommon.UI;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FarmBeware.EditorTests
{
    [TestFixture]
    public class AuditRegressionTests_M42aProceduralUIFactory
    {
        private static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        [Test]
        public void M42a_ProceduralUIFactory_RectTransformAndPanelPrimitives_ExactValues()
        {
            GameObject root = new GameObject("TestUIRoot", typeof(RectTransform));
            try
            {
                RectTransform rootRt = root.GetComponent<RectTransform>();
                ProceduralUIFactory.StretchFull(rootRt);
                Assert.AreEqual(Vector2.zero, rootRt.anchorMin);
                Assert.AreEqual(Vector2.one, rootRt.anchorMax);
                Assert.AreEqual(Vector2.zero, rootRt.offsetMin);
                Assert.AreEqual(Vector2.zero, rootRt.offsetMax);

                GameObject container = ProceduralUIFactory.CreateContainer("Box", root.transform, new Vector2(0.1f, 0.2f), new Vector2(0.8f, 0.9f));
                Assert.AreSame(root.transform, container.transform.parent);
                RectTransform cRt = container.GetComponent<RectTransform>();
                Assert.AreEqual(new Vector2(0.1f, 0.2f), cRt.anchorMin);
                Assert.AreEqual(new Vector2(0.8f, 0.9f), cRt.anchorMax);

                Color panelColor = new Color(0.2f, 0.3f, 0.4f, 0.9f);
                GameObject panel = ProceduralUIFactory.CreatePanel("Panel", container.transform, Vector2.zero, Vector2.one, panelColor, raycastTarget: true);
                Image pImg = panel.GetComponent<Image>();
                Assert.IsNotNull(pImg);
                Assert.AreEqual(panelColor, pImg.color);
                Assert.IsTrue(pImg.raycastTarget);

                Color borderColor = new Color(0.7f, 0.5f, 0.2f, 1f);
                GameObject card = ProceduralUIFactory.CreateBorderedCard("InfoCard", root.transform, new Vector2(0.2f, 0.2f), new Vector2(0.6f, 0.6f), borderColor, panelColor, 2f);
                Assert.AreEqual("InfoCard", card.name);
                Assert.AreEqual("InfoCard_Border", card.transform.parent.name);
                Assert.AreEqual(borderColor, card.transform.parent.GetComponent<Image>().color);
                RectTransform cardRt = card.GetComponent<RectTransform>();
                Assert.AreEqual(new Vector2(2f, 2f), cardRt.offsetMin);
                Assert.AreEqual(new Vector2(-2f, -2f), cardRt.offsetMax);
                Assert.IsFalse(card.GetComponent<Image>().raycastTarget);

                Image img = ProceduralUIFactory.CreateImage("Icon", card.transform, new Vector2(0.1f, 0.1f), new Vector2(0.9f, 0.9f));
                Assert.IsTrue(img.preserveAspect);
                Assert.IsFalse(img.raycastTarget);

                ProceduralUIFactory.ApplyRoundedBar(img, borderColor);
                Assert.AreEqual(ProceduralUIAssetCache.GetRoundedBarSprite(), img.sprite);
                Assert.AreEqual(Image.Type.Sliced, img.type);
                Assert.AreEqual(borderColor, img.color);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void M42a_ProceduralUIFactory_LabelButtonLayoutAndScrollView_ExactValues()
        {
            GameObject root = new GameObject("TestUIControls", typeof(RectTransform));
            try
            {
                TextMeshProUGUI plaque = ProceduralUIFactory.EnsureWoodenPlaqueTitle(root.transform, "TEST TITLE", 21f);
                Assert.IsNotNull(plaque);
                Assert.AreEqual("PlaqueTitleText", plaque.gameObject.name);
                Assert.AreEqual("TEST TITLE", plaque.text);
                Assert.AreEqual(21f, plaque.fontSize);
                Assert.AreEqual(TextAlignmentOptions.Center, plaque.alignment);

                TextMeshProUGUI label = ProceduralUIFactory.CreateLabel(
                    "TitleLabel", root.transform, new Vector2(0.05f, 0.5f), new Vector2(0.95f, 0.9f),
                    "Hello", 14f, WoodenBoardStyle.TextGoldAccent, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
                Assert.AreEqual("TitleLabel", label.gameObject.name);
                Assert.AreEqual("Hello", label.text);
                Assert.AreEqual(14f, label.fontSize);
                Assert.AreEqual(WoodenBoardStyle.TextGoldAccent, label.color);
                Assert.AreEqual(TextAlignmentOptions.MidlineLeft, label.alignment);
                Assert.AreEqual(FontStyles.Bold, label.fontStyle);
                Assert.IsFalse(label.raycastTarget);

                GameObject btnGo = ProceduralUIFactory.CreateButton(
                    "Btn_Action", root.transform, new Vector2(0.1f, 0.1f), new Vector2(0.5f, 0.3f),
                    "CONFIRM", WoodenBoardStyle.BtnPrimary, 13f, new Vector2(8f, 2f), new Vector2(-8f, -2f),
                    out Button btn, out TextMeshProUGUI btnText);
                Assert.AreEqual("Btn_Action", btnGo.name);
                Assert.AreSame(btnGo.GetComponent<Image>(), btn.targetGraphic);
                Assert.IsTrue(btnGo.GetComponent<Image>().raycastTarget);
                Assert.AreEqual("Text", btnText.gameObject.name);
                Assert.AreEqual("CONFIRM", btnText.text);
                Assert.IsFalse(btnText.raycastTarget);
                RectTransform btnTextRt = btnText.GetComponent<RectTransform>();
                Assert.AreEqual(new Vector2(8f, 2f), btnTextRt.offsetMin);
                Assert.AreEqual(new Vector2(-8f, -2f), btnTextRt.offsetMax);

                ScrollRect scroll = ProceduralUIFactory.CreateVerticalScrollView(
                    "TestScroll", root.transform, new Vector2(0.02f, 0.03f), new Vector2(0.98f, 0.97f),
                    out RectTransform contentRt, 12f, 8, 4, 24f);
                Assert.AreEqual("TestScroll", scroll.gameObject.name);
                Assert.AreEqual("Content", contentRt.gameObject.name);
                Assert.AreSame(contentRt, scroll.content);
                Assert.IsFalse(scroll.horizontal);
                Assert.IsTrue(scroll.vertical);
                Assert.IsFalse(scroll.GetComponent<Mask>().showMaskGraphic);

                VerticalLayoutGroup vlg = contentRt.GetComponent<VerticalLayoutGroup>();
                Assert.AreEqual(12f, vlg.spacing);
                Assert.AreEqual(8, vlg.padding.left);
                Assert.AreEqual(4, vlg.padding.top);

                GameObject row = ProceduralUIFactory.CreatePanel("Row_0", contentRt, Vector2.zero, Vector2.one, Color.black, true);
                LayoutElement le = ProceduralUIFactory.EnsureLayoutHeight(row.transform, minHeight: 80f, preferredHeight: 96f);
                Assert.AreEqual(80f, le.minHeight);
                Assert.AreEqual(96f, le.preferredHeight);
                ProceduralUIFactory.EnsureLayoutHeight(row.transform, flexibleHeight: 1f);
                Assert.AreEqual(1f, le.flexibleHeight);
                Assert.AreEqual(1, row.GetComponents<LayoutElement>().Length);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void M42a_StaticHygiene_ZeroLinqZeroCameraMainZeroUnt0007()
        {
            string[] paths =
            {
                "Assets/Scripts/Features/Common/UI/ProceduralUIFactory.cs",
                "Assets/Scripts/Features/Kitchen/UI/SinkManager.Layout.cs",
                "Assets/Scripts/Features/Workbench/UI/WorkbenchUI.Layout.cs"
            };

            foreach (string relPath in paths)
            {
                string fullPath = Path.Combine(ProjectRoot, relPath);
                Assert.IsTrue(File.Exists(fullPath), $"Missing expected file: {relPath}");
                string src = File.ReadAllText(fullPath);

                Assert.IsFalse(Regex.IsMatch(src, @"\busing\s+System\.Linq\s*;"), $"{relPath} must not import System.Linq.");
                Assert.IsFalse(Regex.IsMatch(src, @"\bCamera\.main\b"), $"{relPath} must not reference Camera.main.");
                Assert.IsFalse(Regex.IsMatch(src, @"\?\?"), $"{relPath} must not use '??' (UNT0007 safety).");
                Assert.IsFalse(Regex.IsMatch(src, @"\?\.\s*(?:GetComponent|Find|transform|gameObject)"),
                    $"{relPath} must not use '?.' on UnityEngine.Object.");
            }
        }
    }
}
