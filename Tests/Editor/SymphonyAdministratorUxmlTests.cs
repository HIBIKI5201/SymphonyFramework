using NUnit.Framework;

using SymphonyFramework.Core;
using SymphonyFramework.Editor;

using UnityEditor;
using UnityEngine.UIElements;

namespace SymphonyFramework.Tests
{
    /// <summary> Symphony AdministratorのUXMLがカスタムパネル型を解決できることを検証する。 </summary>
    public sealed class SymphonyAdministratorUxmlTests
    {
        /// <summary> 管理ウィンドウを構成する6つのカスタムパネルを登録済み型として生成する。 </summary>
        [Test]
        public void Instantiate_AllAdministratorPanels_UsesRegisteredCustomElements()
        {
            VisualTreeAsset windowTree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(
                EditorConstant.UITK_PATH + "SymphonyWindow.uxml");

            Assert.That(windowTree, Is.Not.Null, "SymphonyWindow.uxmlを読み込めませんでした。");

            TemplateContainer container = windowTree.Instantiate();
            FermataWindow fermataWindow = container.Q<FermataWindow>();
            PartituraWindow serviceLocateWindow = container.Q<PartituraWindow>();
            AttaccaWindow sceneLoadWindow = container.Q<AttaccaWindow>();
            ManuscriptWindow manuscriptWindow = container.Q<ManuscriptWindow>();
            AutoEnumGeneratorWindow autoEnumGeneratorWindow =
                container.Q<AutoEnumGeneratorWindow>();
            DebugHUDWindow debugHUDWindow = container.Q<DebugHUDWindow>();

            try
            {
                Assert.That(fermataWindow, Is.Not.Null);
                Assert.That(serviceLocateWindow, Is.Not.Null);
                Assert.That(sceneLoadWindow, Is.Not.Null);
                Assert.That(manuscriptWindow, Is.Not.Null);
                Assert.That(autoEnumGeneratorWindow, Is.Not.Null);
                Assert.That(debugHUDWindow, Is.Not.Null);
            }
            finally
            {
                fermataWindow?.Dispose();
                serviceLocateWindow?.Dispose();
                sceneLoadWindow?.Dispose();
                manuscriptWindow?.Dispose();
                debugHUDWindow?.Dispose();
            }
        }
    }
}
