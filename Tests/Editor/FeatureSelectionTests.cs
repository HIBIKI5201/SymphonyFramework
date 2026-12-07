using NUnit.Framework;

using SymphonyFramework.Config;

using UnityEngine;

namespace SymphonyFramework.Tests
{
    /// <summary> FeatureSelectionの依存解決と設定アセットからの生成を検証する。 </summary>
    public sealed class FeatureSelectionTests
    {
        /// <summary> CreateAllは全モジュールを有効にする。 </summary>
        [Test]
        public void CreateAll_EnablesEveryKind()
        {
            FeatureSelection selection = FeatureSelection.CreateAll();

            foreach (FeatureKindEnum kind in FeatureSelection.AllKinds)
            {
                Assert.That(selection.IsEnabled(kind), Is.True, kind.ToString());
            }
        }

        /// <summary> CreateNoneは全モジュールを無効にする。 </summary>
        [Test]
        public void CreateNone_DisablesEveryKind()
        {
            FeatureSelection selection = FeatureSelection.CreateNone();

            foreach (FeatureKindEnum kind in FeatureSelection.AllKinds)
            {
                Assert.That(selection.IsEnabled(kind), Is.False, kind.ToString());
            }
        }

        /// <summary> Suiteを有効にするとAttaccaも有効になる。 </summary>
        [Test]
        public void SetEnabled_Suite_AlsoEnablesAttacca()
        {
            FeatureSelection selection = FeatureSelection.CreateNone();

            selection.SetEnabled(FeatureKindEnum.Suite, true);

            Assert.That(selection.IsEnabled(FeatureKindEnum.Suite), Is.True);
            Assert.That(selection.IsEnabled(FeatureKindEnum.Attacca), Is.True);
        }

        /// <summary> Attaccaを無効にするとSuiteも無効になる。 </summary>
        [Test]
        public void SetEnabled_DisableAttacca_AlsoDisablesSuite()
        {
            FeatureSelection selection = FeatureSelection.CreateAll();

            selection.SetEnabled(FeatureKindEnum.Attacca, false);

            Assert.That(selection.IsEnabled(FeatureKindEnum.Attacca), Is.False);
            Assert.That(selection.IsEnabled(FeatureKindEnum.Suite), Is.False);
            Assert.That(selection.IsEnabled(FeatureKindEnum.Partitura), Is.True);
        }

        /// <summary> 依存の無いモジュールの切り替えは他へ影響しない。 </summary>
        [Test]
        public void SetEnabled_IndependentKind_DoesNotAffectOthers()
        {
            FeatureSelection selection = FeatureSelection.CreateNone();

            selection.SetEnabled(FeatureKindEnum.Sonority, true);

            foreach (FeatureKindEnum kind in FeatureSelection.AllKinds)
            {
                Assert.That(selection.IsEnabled(kind), Is.EqualTo(kind == FeatureKindEnum.Sonority), kind.ToString());
            }
        }

        /// <summary> Suiteを無効にしてもAttaccaは有効のまま残る。 </summary>
        [Test]
        public void SetEnabled_DisableSuite_KeepsAttacca()
        {
            FeatureSelection selection = FeatureSelection.CreateAll();

            selection.SetEnabled(FeatureKindEnum.Suite, false);

            Assert.That(selection.IsEnabled(FeatureKindEnum.Suite), Is.False);
            Assert.That(selection.IsEnabled(FeatureKindEnum.Attacca), Is.True);
        }

        /// <summary> GetRequirementsはSuiteにだけAttaccaを返す。 </summary>
        [Test]
        public void GetRequirements_OnlySuiteRequiresAttacca()
        {
            foreach (FeatureKindEnum kind in FeatureSelection.AllKinds)
            {
                if (kind == FeatureKindEnum.Suite)
                {
                    Assert.That(FeatureSelection.GetRequirements(kind), Is.EqualTo(new[] { FeatureKindEnum.Attacca }));
                    continue;
                }

                Assert.That(FeatureSelection.GetRequirements(kind), Is.Empty, kind.ToString());
            }
        }

        /// <summary> 設定アセットが無い場合は全モジュール有効として扱う。 </summary>
        [Test]
        public void FromConfig_NullConfig_EnablesEveryKind()
        {
            FeatureSelection selection = FeatureSelection.FromConfig(null);

            foreach (FeatureKindEnum kind in FeatureSelection.AllKinds)
            {
                Assert.That(selection.IsEnabled(kind), Is.True, kind.ToString());
            }
        }

        /// <summary> 新規の設定アセットからは全モジュール無効の組になる。 </summary>
        [Test]
        public void FromConfig_NewConfig_DisablesEveryKind()
        {
            FeatureConfig config = ScriptableObject.CreateInstance<FeatureConfig>();

            try
            {
                FeatureSelection selection = FeatureSelection.FromConfig(config);

                foreach (FeatureKindEnum kind in FeatureSelection.AllKinds)
                {
                    Assert.That(selection.IsEnabled(kind), Is.False, kind.ToString());
                }
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }

        /// <summary> Attaccaが無効でSuiteだけが有効なアセットは、Suiteも無効へ正規化する。 </summary>
        [Test]
        public void FromConfig_SuiteWithoutAttacca_DisablesSuite()
        {
            FeatureConfig config = ScriptableObject.CreateInstance<FeatureConfig>();

            try
            {
                SetField(config, FeatureKindEnum.Suite, true);

                FeatureSelection selection = FeatureSelection.FromConfig(config);

                Assert.That(selection.IsEnabled(FeatureKindEnum.Suite), Is.False);
                Assert.That(selection.IsEnabled(FeatureKindEnum.Attacca), Is.False);
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }

        /// <summary> テスト用に設定アセットのシリアライズフィールドを書き換える。 </summary>
        private static void SetField(FeatureConfig config, FeatureKindEnum kind, bool value)
        {
            using UnityEditor.SerializedObject serializedConfig = new(config);
            serializedConfig.FindProperty(FeatureConfig.GetFieldName(kind)).boolValue = value;
            serializedConfig.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
