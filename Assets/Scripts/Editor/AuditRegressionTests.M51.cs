using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using FeaturesCommon;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace FarmBeware.EditorTests
{
    [TestFixture]
    public class AuditRegressionTests_M51
    {
        private GameObject _fadeGo;

        private static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        private static string ReadNormalized(string relativePath)
        {
            string fullPath = Path.Combine(ProjectRoot, relativePath);
            Assert.IsTrue(File.Exists(fullPath), $"Missing expected file: {relativePath}");
            return File.ReadAllText(fullPath).Replace("\r\n", "\n");
        }

        [TearDown]
        public void TearDown()
        {
            if (_fadeGo != null)
            {
                Object.DestroyImmediate(_fadeGo);
                _fadeGo = null;
            }
        }

        [Test]
        public void M51_FadeManager_SetFadeInstant_SyncsRaycastTarget()
        {
            _fadeGo = new GameObject("M51_FadeTest", typeof(RectTransform), typeof(Image));
            Image fadeImg = _fadeGo.GetComponent<Image>();
            fadeImg.raycastTarget = false;
            fadeImg.color = Color.clear;

            FadeManager fadeMgr = _fadeGo.AddComponent<FadeManager>();
            FieldInfo field = typeof(FadeManager).GetField("fadeImage", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, "FadeManager.fadeImage field must exist.");
            field.SetValue(fadeMgr, fadeImg);

            fadeMgr.SetFadeInstant(1f);
            Assert.AreEqual(1f, fadeImg.color.a, 0.001f);
            Assert.IsTrue(fadeImg.raycastTarget, "SetFadeInstant(1f) must enable raycastTarget.");

            fadeMgr.SetFadeInstant(0f);
            Assert.AreEqual(0f, fadeImg.color.a, 0.001f);
            Assert.IsFalse(fadeImg.raycastTarget, "SetFadeInstant(0f) must disable raycastTarget so clicks are never blocked.");
        }

        [Test]
        public void M51_DoorAndFade_StaticHygiene_ZeroLinqCameraMainUnt0007()
        {
            string doorText = ReadNormalized("Assets/Scripts/Features/Kitchen/DoorInteractable.cs");
            string fadeText = ReadNormalized("Assets/Scripts/Features/Common/FadeManager.cs");

            string[] targets = { doorText, fadeText };
            foreach (string text in targets)
            {
                Assert.AreEqual(0, Regex.Matches(text, @"using\s+System\.Linq\s*;").Count, "Runtime file must have 0 System.Linq.");
                Assert.AreEqual(0, Regex.Matches(text, @"\bCamera\.main\b").Count, "Runtime file must have 0 Camera.main.");
                Assert.AreEqual(0, Regex.Matches(text, @"\?\?").Count, "Runtime file must have 0 ?? operators (UNT0007).");
            }

            StringAssert.Contains("WaitForSecondsRealtime", doorText);
            StringAssert.Contains("finally", doorText);
            StringAssert.Contains("OnDisable", doorText);
            StringAssert.Contains("OnDestroy", doorText);
            StringAssert.Contains("fadeImage.raycastTarget = alpha > 0.05f;", fadeText);
        }
    }
}
