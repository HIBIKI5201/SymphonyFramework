using System.IO;

using NUnit.Framework;

using SymphonyFramework.Core;

using UnityEditor;

using UnityEngine.UIElements;

namespace SymphonyFramework.Tests
{
    /// <summary> AttaccaパネルにあるSuiteの欄のUXML契約を検証する。 </summary>
    public sealed class SuiteWindowTests
    {
        /// <summary> ブロック一覧とドキュメントボタンを生成する。 </summary>
        [Test]
        public void Instantiate_SuitePanel_ContainsListAndDocumentButton()
        {
            VisualTreeAsset tree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(
                EditorConstant.UITK_PATH + "UXML/SuiteWindow.uxml");

            Assert.That(tree, Is.Not.Null);

            TemplateContainer container = tree.Instantiate();
            Assert.That(container.Q<ListView>("block-list"), Is.Not.Null);
            Assert.That(container.Q<Button>("button-document"), Is.Not.Null);
        }

        /// <summary> Suiteの欄はAttaccaパネルのUXMLにあり、ルートUXMLには単独のパネルとして並ばない。 </summary>
        [Test]
        public void AttaccaWindow_ContainsSuiteSection()
        {
            VisualTreeAsset attaccaTree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(
                EditorConstant.UITK_PATH + "UXML/AttaccaWindow.uxml");

            Assert.That(attaccaTree, Is.Not.Null);

            // 名前空間の宣言が欠けると、欄を書いても型を解決できずAdministratorに現れない。
            TemplateContainer container = attaccaTree.Instantiate();
            SymphonyFramework.Editor.SuiteWindow suiteWindow =
                container.Q<SymphonyFramework.Editor.SuiteWindow>();
            Assert.That(suiteWindow, Is.Not.Null);
            suiteWindow.Dispose();

            string rootText = File.ReadAllText(EditorConstant.UITK_PATH + "SymphonyWindow.uxml");
            Assert.That(rootText, Does.Not.Contain("SuiteWindow"));
        }
    }
}
