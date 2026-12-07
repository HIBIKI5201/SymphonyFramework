using System;

using NUnit.Framework;

using SymphonyFramework.Config;
using SymphonyFramework.Editor;

using UnityEngine;
using UnityEngine.UIElements;

namespace SymphonyFramework.Tests
{
    /// <summary> SetupWindowとSymphonyThemeの構築を検証する。 </summary>
    public sealed class SetupWindowTests
    {
        /// <summary> テーマUSSを読み込める。 </summary>
        [Test]
        public void LoadStyleSheet_ThemeExists_ReturnsStyleSheet()
        {
            Assert.That(SymphonyTheme.LoadStyleSheet(), Is.Not.Null, SymphonyTheme.StyleSheetPath);
        }

        /// <summary> テーマを適用した要素はルートのclassとUSSを持つ。 </summary>
        [Test]
        public void Apply_Element_AddsRootClassAndStyleSheet()
        {
            VisualElement root = new();

            bool isApplied = SymphonyTheme.Apply(root);

            Assert.That(isApplied, Is.True);
            Assert.That(root.ClassListContains(SymphonyTheme.ROOT_CLASS), Is.True);
            Assert.That(root.styleSheets.count, Is.EqualTo(1));
        }

        /// <summary> ウィンドウは全モジュールと全Editor機能のトグルを1つずつ持つ。 </summary>
        [Test]
        public void CreateGUI_BuildsToggleForEveryFeature()
        {
            SetupWindow window = ScriptableObject.CreateInstance<SetupWindow>();

            try
            {
                window.BuildGUI();

                foreach (FeatureKindEnum kind in FeatureSelection.AllKinds)
                {
                    Assert.That(
                        window.rootVisualElement.Q<Toggle>(SetupWindow.FEATURE_TOGGLE_PREFIX + kind),
                        Is.Not.Null,
                        kind.ToString());
                }

                foreach (EditorFeatureKindEnum kind in Enum.GetValues(typeof(EditorFeatureKindEnum)))
                {
                    Assert.That(
                        window.rootVisualElement.Q<Toggle>(SetupWindow.EDITOR_FEATURE_TOGGLE_PREFIX + kind),
                        Is.Not.Null,
                        kind.ToString());
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(window);
            }
        }
    }
}
