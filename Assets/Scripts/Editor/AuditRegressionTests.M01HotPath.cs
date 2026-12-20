using FarmBeware.Core.Runtime;
using NUnit.Framework;
using UnityEngine;

namespace FarmBeware.EditorTests
{
    [TestFixture]
    public class AuditRegressionTests_M01HotPath
    {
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
    }
}
