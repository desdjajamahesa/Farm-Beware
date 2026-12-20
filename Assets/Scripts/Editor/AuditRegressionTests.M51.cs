using System.Reflection;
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
    }
}
