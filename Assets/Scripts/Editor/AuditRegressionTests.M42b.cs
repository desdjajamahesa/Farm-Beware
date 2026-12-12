using System.IO;
using System.Text.RegularExpressions;
using FeaturesCommon.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace FarmBeware.EditorTests
{
    [TestFixture]
    public class AuditRegressionTests_M42bMerchantShopLayout
    {
        private static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        [Test]
        public void M42b_ProceduralUIFactory_HorizontalLayoutScrollContentAndLayoutSize_ExactValues()
        {
            GameObject root = new GameObject("TestM42bRoot", typeof(RectTransform));
            try
            {
                GameObject row = new GameObject("Row", typeof(RectTransform), typeof(HorizontalLayoutGroup));
                row.transform.SetParent(root.transform, false);
                HorizontalLayoutGroup hlg = row.GetComponent<HorizontalLayoutGroup>();
                ProceduralUIFactory.ConfigureHorizontalLayout(
                    hlg, 10, 8, 12f, TextAnchor.MiddleLeft, true, true, false, false);

                Assert.AreEqual(10, hlg.padding.left);
                Assert.AreEqual(10, hlg.padding.right);
                Assert.AreEqual(8, hlg.padding.top);
                Assert.AreEqual(8, hlg.padding.bottom);
                Assert.AreEqual(12f, hlg.spacing);
                Assert.AreEqual(TextAnchor.MiddleLeft, hlg.childAlignment);
                Assert.IsTrue(hlg.childControlWidth);
                Assert.IsTrue(hlg.childControlHeight);
                Assert.IsFalse(hlg.childForceExpandWidth);
                Assert.IsFalse(hlg.childForceExpandHeight);

                LayoutElement le = ProceduralUIFactory.EnsureLayoutSize(
                    row.transform, minWidth: 140f, preferredWidth: 200f, flexibleWidth: 1f, minHeight: 44f, preferredHeight: 48f);
                Assert.AreEqual(140f, le.minWidth);
                Assert.AreEqual(200f, le.preferredWidth);
                Assert.AreEqual(1f, le.flexibleWidth);
                Assert.AreEqual(44f, le.minHeight);
                Assert.AreEqual(48f, le.preferredHeight);

                ProceduralUIFactory.EnsureLayoutSize(row.transform, flexibleHeight: 0.5f);
                Assert.AreEqual(0.5f, le.flexibleHeight);
                Assert.AreEqual(200f, le.preferredWidth);
                Assert.AreEqual(1, row.GetComponents<LayoutElement>().Length);

                RectTransform contentRt = ProceduralUIFactory.CreateScrollContent("BuyContent", root.transform, 8, 8, 8f);
                Assert.AreEqual("BuyContent", contentRt.gameObject.name);
                Assert.AreSame(root.transform, contentRt.parent);
                Assert.AreEqual(new Vector2(0f, 1f), contentRt.anchorMin);
                Assert.AreEqual(new Vector2(1f, 1f), contentRt.anchorMax);
                Assert.AreEqual(new Vector2(0.5f, 1f), contentRt.pivot);

                VerticalLayoutGroup vlg = contentRt.GetComponent<VerticalLayoutGroup>();
                Assert.AreEqual(8, vlg.padding.left);
                Assert.AreEqual(8, vlg.padding.top);
                Assert.AreEqual(8f, vlg.spacing);
                Assert.IsTrue(vlg.childControlWidth);
                Assert.IsFalse(vlg.childControlHeight);

                ContentSizeFitter csf = contentRt.GetComponent<ContentSizeFitter>();
                Assert.AreEqual(ContentSizeFitter.FitMode.PreferredSize, csf.verticalFit);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void M42b_MerchantShopUI_LayoutStaticHygieneGuard()
        {
            string[] paths =
            {
                "Assets/Scripts/Features/Economy/MerchantShopUI.Layout.cs",
                "Assets/Scripts/Features/Common/UI/ProceduralUIFactory.cs"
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
