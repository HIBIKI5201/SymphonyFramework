using System;

using NUnit.Framework;

using SymphonyFramework.Editor;

using UnityEngine;
using UnityEngine.UIElements;

using Object = UnityEngine.Object;

namespace SymphonyFramework.Tests
{
    /// <summary>
    ///     UI Toolkitで構築するPackagerウィンドウと出力確認ウィンドウを検証する。
    /// </summary>
    public sealed class PackagerWindowTests
    {
        /// <summary> Packagerウィンドウはテーマを適用し、ExportとImportのタブを持つ。 </summary>
        [Test]
        public void PackageWindow_BuildGUI_HasThemeAndTabs()
        {
            AssetStoreToolsPackageWindow window = ScriptableObject.CreateInstance<AssetStoreToolsPackageWindow>();
            try
            {
                window.BuildGUI();
                VisualElement root = window.rootVisualElement;

                Assert.That(root.ClassListContains(SymphonyTheme.ROOT_CLASS), Is.True);
                Assert.That(root.Q<Button>(AssetStoreToolsPackageWindow.TAB_BUTTON_PREFIX + "Export"), Is.Not.Null);
                Assert.That(root.Q<Button>(AssetStoreToolsPackageWindow.TAB_BUTTON_PREFIX + "Import"), Is.Not.Null);
                Assert.That(root.Q(AssetStoreToolsPackageWindow.DIRECTORY_LIST_NAME), Is.Not.Null);
            }
            finally
            {
                Object.DestroyImmediate(window);
            }
        }

        /// <summary> 出力先を開くボタンは、出力した後にだけ現れる。 </summary>
        [Test]
        public void PackageWindow_SetLastExportPath_ShowsRevealButtonOnlyForExistingFolder()
        {
            AssetStoreToolsPackagePipeline pipeline = ScriptableObject.CreateInstance<AssetStoreToolsPackagePipeline>();
            AssetStoreToolsPackageWindow window = ScriptableObject.CreateInstance<AssetStoreToolsPackageWindow>();
            try
            {
                window.SetPipelines(new[] { pipeline });
                window.BuildGUI();
                VisualElement root = window.rootVisualElement;
                Assert.That(root.Q<Button>(AssetStoreToolsPackageWindow.REVEAL_BUTTON_NAME), Is.Null);

                window.SetLastExportPath(Application.dataPath);
                Assert.That(root.Q<Button>(AssetStoreToolsPackageWindow.REVEAL_BUTTON_NAME), Is.Not.Null);

                window.SetLastExportPath(Application.dataPath + "/__missing__");
                Assert.That(root.Q<Button>(AssetStoreToolsPackageWindow.REVEAL_BUTTON_NAME), Is.Null);
            }
            finally
            {
                Object.DestroyImmediate(window);
                Object.DestroyImmediate(pipeline);
            }
        }

        /// <summary> 確認ウィンドウは計画の内容をツリーで表示し、出力ボタンを持つ。 </summary>
        [Test]
        public void ConfirmWindow_BuildGUI_ShowsTreeAndExportButton()
        {
            AssetStoreToolsPackagePlan plan = new(
                "Test Pipeline",
                Array.Empty<AssetStoreToolsPackageStepStrategy>(),
                new[]
                {
                    new AssetStoreToolsPackagePlanEntry(
                        "Assets/AssetStoreTools/Alpha",
                        "Alpha",
                        1,
                        new[] { "Assets/AssetStoreTools/Alpha/A.cs", "Assets/AssetStoreTools/Alpha/Sub/B.cs" }),
                },
                Array.Empty<string>());

            AssetStoreToolsPackageConfirmWindow window =
                ScriptableObject.CreateInstance<AssetStoreToolsPackageConfirmWindow>();
            try
            {
                window.Initialize(plan, null);
                window.BuildGUI();
                VisualElement root = window.rootVisualElement;

                Assert.That(root.ClassListContains(SymphonyTheme.ROOT_CLASS), Is.True);
                Assert.That(root.Q<Button>(AssetStoreToolsPackageConfirmWindow.EXPORT_BUTTON_NAME), Is.Not.Null);
                ScrollView tree = root.Q<ScrollView>(AssetStoreToolsPackageConfirmWindow.TREE_NAME);
                Assert.That(tree, Is.Not.Null);
                Assert.That(tree.Q<Foldout>(), Is.Not.Null);
            }
            finally
            {
                Object.DestroyImmediate(window);
            }
        }

        /// <summary> 計画無しでは確認ウィンドウを初期化できない。 </summary>
        [Test]
        public void ConfirmWindow_Initialize_NullPlan_Throws()
        {
            AssetStoreToolsPackageConfirmWindow window =
                ScriptableObject.CreateInstance<AssetStoreToolsPackageConfirmWindow>();
            try
            {
                Assert.That(() => window.Initialize(null, null), Throws.ArgumentNullException);
            }
            finally
            {
                Object.DestroyImmediate(window);
            }
        }
    }
}
