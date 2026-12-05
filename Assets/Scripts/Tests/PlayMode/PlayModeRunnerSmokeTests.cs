using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace FarmBeware.PlayModeTests
{
    [TestFixture]
    public class PlayModeRunnerSmokeTests
    {
        [UnityTest]
        public IEnumerator PlayModeRunner_BootstrapsAndYieldsOneFrame()
        {
            yield return null;
            Assert.IsTrue(Application.isPlaying, "Expected Unity Test Runner to execute PlayMode test with Application.isPlaying == true.");
        }
    }
}
