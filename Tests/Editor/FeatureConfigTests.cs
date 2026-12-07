using NUnit.Framework;

using SymphonyFramework.Config;
using SymphonyFramework.Editor;

using UnityEditor;
using UnityEngine;

namespace SymphonyFramework.Tests
{
    /// <summary> FeatureConfigの既定値と、Editorからの書き込みを検証する。 </summary>
    public sealed class FeatureConfigTests
    {
        /// <summary> 新規の設定アセットは全モジュール無効、セットアップ未完了で始まる。 </summary>
        [Test]
        public void Defaults_NewConfig_AllDisabledAndSetupNotCompleted()
        {
            FeatureConfig config = ScriptableObject.CreateInstance<FeatureConfig>();

            try
            {
                Assert.That(config.IsSetupCompleted, Is.False);
                foreach (FeatureKindEnum kind in FeatureSelection.AllKinds)
                {
                    Assert.That(config.IsEnabled(kind), Is.False, kind.ToString());
                }
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }

        /// <summary> 全モジュールにシリアライズフィールドが対応している。 </summary>
        [Test]
        public void GetFieldName_EveryKind_ResolvesSerializedProperty()
        {
            FeatureConfig config = ScriptableObject.CreateInstance<FeatureConfig>();

            try
            {
                using SerializedObject serializedConfig = new(config);
                foreach (FeatureKindEnum kind in FeatureSelection.AllKinds)
                {
                    Assert.That(
                        serializedConfig.FindProperty(FeatureConfig.GetFieldName(kind)),
                        Is.Not.Null,
                        kind.ToString());
                }

                Assert.That(serializedConfig.FindProperty(FeatureConfig.SETUP_COMPLETED_FIELD), Is.Not.Null);
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }

        /// <summary> WriteSelectionは選択と完了の印を設定アセットへ書き込む。 </summary>
        [Test]
        public void WriteSelection_SelectionAndCompleted_AreReflected()
        {
            FeatureConfig config = ScriptableObject.CreateInstance<FeatureConfig>();

            try
            {
                FeatureSelection selection = FeatureSelection.CreateNone();
                selection.SetEnabled(FeatureKindEnum.Suite, true);

                FeatureSetupInitializer.WriteSelection(config, selection, true);

                Assert.That(config.IsSetupCompleted, Is.True);
                foreach (FeatureKindEnum kind in FeatureSelection.AllKinds)
                {
                    bool expected = kind == FeatureKindEnum.Suite || kind == FeatureKindEnum.Attacca;
                    Assert.That(config.IsEnabled(kind), Is.EqualTo(expected), kind.ToString());
                }
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }

        /// <summary> 完了の印を付けない書き込みでは、未完了のまま残る。 </summary>
        [Test]
        public void WriteSelection_WithoutMark_KeepsSetupNotCompleted()
        {
            FeatureConfig config = ScriptableObject.CreateInstance<FeatureConfig>();

            try
            {
                FeatureSetupInitializer.WriteSelection(config, FeatureSelection.CreateAll(), false);

                Assert.That(config.IsSetupCompleted, Is.False);
                Assert.That(config.IsEnabled(FeatureKindEnum.Partitura), Is.True);
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }
    }
}
