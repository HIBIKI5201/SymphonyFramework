using NUnit.Framework;

using SymphonyFramework.Config;

using UnityEngine;

namespace SymphonyFramework.Tests
{
    /// <summary> FeatureSelectionの切り替えと設定アセットからの生成を検証する。 </summary>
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

        /// <summary> モジュールの切り替えは他へ影響しない。 </summary>
        [Test]
        public void SetEnabled_OneKind_DoesNotAffectOthers()
        {
            FeatureSelection selection = FeatureSelection.CreateNone();

            selection.SetEnabled(FeatureKindEnum.Sonority, true);

            foreach (FeatureKindEnum kind in FeatureSelection.AllKinds)
            {
                Assert.That(selection.IsEnabled(kind), Is.EqualTo(kind == FeatureKindEnum.Sonority), kind.ToString());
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

        /// <summary> 設定アセットで有効にしたモジュールだけが有効になる。 </summary>
        [Test]
        public void FromConfig_OnlyAttacca_EnablesOnlyAttacca()
        {
            FeatureConfig config = ScriptableObject.CreateInstance<FeatureConfig>();

            try
            {
                SetField(config, FeatureKindEnum.Attacca, true);

                FeatureSelection selection = FeatureSelection.FromConfig(config);

                foreach (FeatureKindEnum kind in FeatureSelection.AllKinds)
                {
                    Assert.That(selection.IsEnabled(kind), Is.EqualTo(kind == FeatureKindEnum.Attacca), kind.ToString());
                }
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
