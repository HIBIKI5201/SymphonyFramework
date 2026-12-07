using NUnit.Framework;

using SymphonyFramework.Editor;

namespace SymphonyFramework.Tests
{
    /// <summary> FeatureSetupPolicyの新規導入・更新の判定を検証する。 </summary>
    public sealed class FeatureSetupPolicyTests
    {
        /// <summary> どの設定アセットも無ければ新規導入と判定する。 </summary>
        [Test]
        public void Decide_NoConfigs_ReturnsFreshInstall()
        {
            Assert.That(
                FeatureSetupPolicy.Decide(false, false),
                Is.EqualTo(FeatureSetupDecisionEnum.FreshInstall));
        }

        /// <summary> 旧来の設定アセットだけがあれば既存プロジェクトの更新と判定する。 </summary>
        [Test]
        public void Decide_OnlyLegacyConfig_ReturnsUpgrade()
        {
            Assert.That(
                FeatureSetupPolicy.Decide(false, true),
                Is.EqualTo(FeatureSetupDecisionEnum.Upgrade));
        }

        /// <summary> 機能設定アセットがあれば判定し直さない。 </summary>
        [TestCase(false)]
        [TestCase(true)]
        public void Decide_FeatureConfigExists_ReturnsAlreadyDecided(bool hasAnyLegacyConfig)
        {
            Assert.That(
                FeatureSetupPolicy.Decide(true, hasAnyLegacyConfig),
                Is.EqualTo(FeatureSetupDecisionEnum.AlreadyDecided));
        }
    }
}
