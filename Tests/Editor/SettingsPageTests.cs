using System.Collections.Generic;
using NUnit.Framework;

using SymphonyFramework.Editor;

using UnityEngine.UIElements;

namespace SymphonyFramework.Tests
{
    /// <summary>
    ///     UI Toolkitで構築するProject Settingsの各ページを検証する。
    /// </summary>
    public sealed class SettingsPageTests
    {
        /// <summary> ルートページが保持するDebug HUD設定の編集状態を、テストごとに解放する。 </summary>
        [TearDown]
        public void TearDown()
        {
            SettingProvider.ReleaseDebugHUDSerializedObject();
        }

        /// <summary> どのページもテーマを適用し、ドキュメントボタンを持つ。 </summary>
        [Test]
        public void BuildPage_EveryProvider_AppliesThemeAndDocumentButton()
        {
            foreach (KeyValuePair<string, System.Action<VisualElement>> page in Pages)
            {
                VisualElement root = new();

                Assert.That(() => page.Value(root), Throws.Nothing, page.Key);
                Assert.That(root.ClassListContains(SymphonyTheme.ROOT_CLASS), Is.True, page.Key);
                Assert.That(
                    root.Q<Button>(DocumentationGUI.DOCUMENT_BUTTON_NAME),
                    Is.Not.Null,
                    page.Key);
            }
        }

        /// <summary> 同じルートで作り直しても、前回の内容が残らない。 </summary>
        [Test]
        public void BuildPage_CalledTwice_DoesNotDuplicateContent()
        {
            foreach (KeyValuePair<string, System.Action<VisualElement>> page in Pages)
            {
                VisualElement root = new();
                page.Value(root);
                int firstCount = root.Query<VisualElement>().ToList().Count;

                page.Value(root);

                Assert.That(root.Query<VisualElement>().ToList().Count, Is.EqualTo(firstCount), page.Key);
            }
        }

        /// <summary> ルートページは機能の有効状態の要約を表示する。 </summary>
        [Test]
        public void SettingProvider_BuildPage_ShowsFeatureSummary()
        {
            VisualElement root = new();

            SettingProvider.BuildPage(root);

            Assert.That(root.Q(SettingProvider.FEATURE_SUMMARY_NAME), Is.Not.Null);
        }

        /// <summary> Fermataページはポーズカテゴリーの一覧と追加ボタンを持つ。 </summary>
        [Test]
        public void FermataSettingProvider_BuildPage_HasPauseCategoryList()
        {
            VisualElement root = new();

            FermataSettingProvider.BuildPage(root);

            Assert.That(root.Q<StringListElement>(), Is.Not.Null);
            Assert.That(root.Q<Button>(StringListElement.ADD_BUTTON_NAME), Is.Not.Null);
        }

        /// <summary> Fermataページの設定パスはルートの子になる。 </summary>
        [Test]
        public void FermataSettingProvider_SelfPath_IsUnderRoot()
        {
            Assert.That(
                FermataSettingProvider.SELF_PATH,
                Is.EqualTo(SettingProvider.PROVIDER_PATH + "Fermata"));
        }

        /// <summary> Build Validationページは検証設定をすべて編集欄として持つ。 </summary>
        [Test]
        public void BuildValidationSettingProvider_BuildPage_HasEveryProperty()
        {
            VisualElement root = new();

            BuildValidationSettingProvider.BuildPage(root);

            string[] propertyNames =
            {
                "_uxmlValidateOnBuild", "_forceReimport", "_roots", "_fontValidateOnBuild",
                "_textMeshPro", "_uiToolkit", "_uiToolkitTextSettings", "_requiredCharacters",
                "_requireMultiAtlas",
            };

            foreach (string propertyName in propertyNames)
            {
                Assert.That(root.Q(propertyName), Is.Not.Null, propertyName);
            }
        }

        /// <summary> Manuscriptページはローダーの欄、または設定アセットの生成ボタンを持つ。 </summary>
        [Test]
        public void ManuscriptSettingProvider_BuildPage_HasLoaderOrGenerateButton()
        {
            VisualElement root = new();

            ManuscriptSettingProvider.BuildPage(root);

            bool hasLoader = root.Q(ManuscriptSettingProvider.CURRENT_LOADER_NAME) != null;
            bool hasGenerateButton = root.Q<Button>(ManuscriptSettingProvider.GENERATE_CONFIG_BUTTON_NAME) != null;
            Assert.That(hasLoader || hasGenerateButton, Is.True);
        }

        /// <summary> Packagerページはパイプライン一覧と設定ファイルの欄を持つ。 </summary>
        [Test]
        public void AssetStoreToolsPackagerProvider_BuildPage_HasPipelinesAndConfig()
        {
            VisualElement root = new();

            AssetStoreToolsPackagerProvider.BuildPage(root);

            Assert.That(root.Q(AssetStoreToolsPackagerProvider.PIPELINE_LIST_NAME), Is.Not.Null);
            Assert.That(root.Q(AssetStoreToolsPackagerProvider.CONFIG_SECTION_NAME), Is.Not.Null);
        }

        /// <summary> 未保存の変更が無い間は、Packager設定の保存ボタンを押せない。 </summary>
        [Test]
        public void AssetStoreToolsPackagerProvider_BuildPage_SaveDisabledUntilEdited()
        {
            VisualElement root = new();

            AssetStoreToolsPackagerProvider.BuildPage(root);

            Button saveButton = root.Q<Button>(AssetStoreToolsPackagerProvider.SAVE_BUTTON_NAME);
            // 設定ファイルを読めない環境では保存ボタン自体を出さない。
            if (saveButton == null) { Assert.Pass("設定ファイルを読み込めない環境のため保存ボタンはありません。"); }

            Assert.That(saveButton.enabledSelf, Is.False);
        }

        /// <summary> 文字列一覧は追加と削除で編集対象を書き換え、変更を通知する。 </summary>
        [Test]
        public void StringListElement_AddAndRemove_UpdatesValuesAndNotifies()
        {
            List<string> values = new() { "A" };
            StringListElement element = new(values);
            int changedCount = 0;
            element.OnChanged += () => changedCount++;

            element.AddRow();

            Assert.That(values, Is.EqualTo(new[] { "A", string.Empty }));
            Assert.That(changedCount, Is.EqualTo(1));

            element.RemoveRow(0);
            element.RemoveRow(5);

            Assert.That(values, Is.EqualTo(new[] { string.Empty }));
            Assert.That(changedCount, Is.EqualTo(2));
        }

        /// <summary> 検証対象のページと構築処理。 </summary>
        private static readonly Dictionary<string, System.Action<VisualElement>> Pages = new()
        {
            { SettingProvider.LABEL, SettingProvider.BuildPage },
            { FermataSettingProvider.LABEL, FermataSettingProvider.BuildPage },
            { ManuscriptSettingProvider.LABEL, ManuscriptSettingProvider.BuildPage },
            { BuildValidationSettingProvider.LABEL, BuildValidationSettingProvider.BuildPage },
            { AddressableRegistrationSettingProvider.LABEL, AddressableRegistrationSettingProvider.BuildPage },
            { AssetStoreToolsPackagerProvider.LABEL, AssetStoreToolsPackagerProvider.BuildPage },
        };
    }
}
