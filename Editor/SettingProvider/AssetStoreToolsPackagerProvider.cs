using SymphonyFramework.Core;
using SymphonyFramework.Debugger;
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.Scripting.APIUpdating;
using UnityEngine.UIElements;

using Logger = SymphonyFramework.Debugger.Logger;

namespace SymphonyFramework.Editor
{
    /// <summary>
    ///     Asset Store Tools PackagerのProject Settings画面を提供する。
    /// </summary>
    // 6.x の名前（SymphonyFrameWork.Editor.SettingProvider）を使う利用側スクリプトを、Unity の API Updater が書き換えるための対応。
    [MovedFrom(
        true,
        sourceNamespace: "SymphonyFrameWork.Editor.SettingProvider",
        sourceAssembly: "SymphonyFrameWork.Editor")]
    public sealed class AssetStoreToolsPackagerProvider
    {
        #region 外部向けAPI

        /// <summary> Project Settingsに表示する設定項目名。 </summary>
        public const string LABEL = "Asset Store Tools Packager";

        /// <summary> SettingsProviderの完全な設定パス。 </summary>
        public const string SELF_PATH = SettingProvider.PROVIDER_PATH + LABEL;

        /// <summary>
        ///     Packager設定用のSettingsProviderを生成する。
        /// </summary>
        [SettingsProvider]
        public static SettingsProvider CreateCustomSettingsProvider()
        {
            // Project単位の入口へ、ページの構築処理と検索語を登録する。
            SettingsProvider provider = new(SELF_PATH, SettingsScope.Project)
            {
                label = LABEL,

                // 画面を開くたびにディスク上の設定を読み、別の操作で行われた変更を反映する。
                activateHandler = (_, root) => BuildPage(root),
                keywords = new HashSet<string>(new[]
                {
                    "asset", "store", "tools", "packager", "ignore", "extension", "pipeline"
                }),
            };

            return provider;
        }

        #endregion

        #region 内部処理

        /// <summary> パイプライン一覧を置く要素名。テストから参照する。 </summary>
        internal const string PIPELINE_LIST_NAME = "packager-pipelines";

        /// <summary> パッケージ化設定を置く要素名。テストから参照する。 </summary>
        internal const string CONFIG_SECTION_NAME = "packager-config";

        /// <summary> 保存ボタンの要素名。テストから参照する。 </summary>
        internal const string SAVE_BUTTON_NAME = "packager-config-save";

        /// <summary>
        ///     ページを構築する。画面を開くたびに設定ファイルを読み直す。
        /// </summary>
        /// <param name="root"> SettingsProviderから渡されるルート要素。 </param>
        internal static void BuildPage(VisualElement root)
        {
            VisualElement page = SettingsPageUtility.CreatePage(
                root, LABEL, DocumentPageEnum.AssetStoreToolsPackager);

            ConfigSection configSection = new();

            // 入力途中のパスごとに設定ファイルを生成しないよう、パスだけを保存してReloadは明示操作に任せる。
            VisualElement paths = SettingsPageUtility.AddSection(page, "Paths");
            TextField assetStoreToolsField = new("Asset Store Tools Path")
            {
                value = AssetStoreToolsPackagerData.AssetStoreToolsPath,
            };
            assetStoreToolsField.AddToClassList("symphony-field");
            assetStoreToolsField.RegisterValueChangedCallback(evt =>
            {
                AssetStoreToolsPackagerData.SetAssetStoreToolsPath(evt.newValue);
                // 設定ファイルの場所が変わるため、誤保存を防ぐ表示を更新する。
                configSection.RefreshStatus();
            });
            paths.Add(assetStoreToolsField);

            TextField exportedPackagesField = new("Exported Packages Path")
            {
                value = AssetStoreToolsPackagerData.ExportedPackagesPath,
            };
            exportedPackagesField.AddToClassList("symphony-field");
            exportedPackagesField.RegisterValueChangedCallback(evt =>
                AssetStoreToolsPackagerData.SetExportedPackagesPath(evt.newValue));
            paths.Add(exportedPackagesField);

            // 実行順に合わせ、出力パイプラインの次に対象ファイルの設定を並べる。
            page.Add(CreatePipelineSection());
            page.Add(configSection.Root);
        }

        /// <summary>
        ///     Packagerウィンドウで選べる出力パイプラインの一覧を作る。
        /// </summary>
        /// <remarks>
        ///     ProjectSettingsへ保存する設定のため、パスの項目と同じく変更した時点で保存する。
        ///     PackagerConfig.jsonのようなSave／Reloadは設けない。
        /// </remarks>
        private static VisualElement CreatePipelineSection()
        {
            VisualElement card = SymphonyTheme.CreateCard("Export Pipelines");
            VisualElement list = new() { name = PIPELINE_LIST_NAME };
            card.Add(list);
            RebuildPipelines(list);
            return card;
        }

        /// <summary>
        ///     保存済みのパイプライン一覧から行を作り直す。
        /// </summary>
        /// <param name="list"> 行の表示先。 </param>
        private static void RebuildPipelines(VisualElement list)
        {
            list.Clear();
            List<AssetStoreToolsPackagePipeline> pipelines = new(AssetStoreToolsPackagerData.Pipelines);

            // 変更された一覧だけをProjectSettingsへ保存し、次のフレームで表示を作り直す。
            void Save()
            {
                AssetStoreToolsPackagerData.SetPipelines(pipelines);
                list.schedule.Execute(() => RebuildPipelines(list));
            }

            for (int i = 0; i < pipelines.Count; i++)
            {
                int index = i;
                VisualElement row = new();
                row.AddToClassList("symphony-string-list__row");

                ObjectField field = new()
                {
                    objectType = typeof(AssetStoreToolsPackagePipeline),
                    allowSceneObjects = false,
                    value = pipelines[index],
                };
                field.AddToClassList("symphony-string-list__field");
                field.RegisterValueChangedCallback(evt =>
                {
                    pipelines[index] = evt.newValue as AssetStoreToolsPackagePipeline;
                    Save();
                });
                row.Add(field);

                Button removeButton = SymphonyTheme.CreateButton("－", () =>
                {
                    pipelines.RemoveAt(index);
                    Save();
                });
                removeButton.AddToClassList("symphony-string-list__remove");
                row.Add(removeButton);
                list.Add(row);
            }

            // 実行可能なパイプラインが無い場合は、既定テンプレートの生成方法を案内する。
            if (pipelines.Count == 0)
            {
                list.Add(SymphonyTheme.CreateHelp(
                    "出力パイプラインがアサインされていません。"
                    + "Create Default Pipeline を押すと、Singles → Used Dependencies → Create ZIP の"
                    + "テンプレートを生成してアサインします。"));
            }

            // 未設定のスロットを追加し、ObjectFieldで選べるようにする。
            Button addButton = SymphonyTheme.CreateButton("＋ 追加", () =>
            {
                pipelines.Add(null);
                Save();
            });

            // 明示操作された場合だけテンプレートアセットを生成し、利用側へ意図しないアセットを増やさない。
            Button createButton = SymphonyTheme.CreateButton("Create Default Pipeline", () =>
            {
                AssetStoreToolsPackagePipeline created = CreateDefaultPipelineAsset();
                // 生成に成功した場合だけ一覧へ追加し、失敗時のnull参照を保存しない。
                if (created == null) { return; }

                pipelines.Add(created);
                Save();
            });
            list.Add(SettingsPageUtility.CreateButtonRow(addButton, createButton));
        }

        /// <summary>
        ///     既定テンプレートのパイプラインアセットを生成する。
        /// </summary>
        /// <remarks>
        ///     Frameworkの起動時に自動生成しない。利用側のリポジトリへ意図しないアセットを増やさないため、
        ///     このボタンの明示的な操作でだけ生成する。
        /// </remarks>
        /// <returns> 生成したアセット。生成に失敗した場合はnull。 </returns>
        private static AssetStoreToolsPackagePipeline CreateDefaultPipelineAsset()
        {
            // 利用側が明示的に生成を選んだ時点で、Editor用Resourcesの保存先を用意する。
            string directory = EditorConstant.RESOURCES_EDITOR_PATH;

            try
            {
                Directory.CreateDirectory(directory);
            }
            // UIイベント中に例外を投げるとProject Settings画面が壊れるため、
            // CreateDirectoryが投げうるものをまとめて捕まえる。
            catch (Exception exception) when (
                exception is IOException
                    or UnauthorizedAccessException
                    or ArgumentException
                    or NotSupportedException)
            {
                Logger.LogDirect(
                    $"[{nameof(AssetStoreToolsPackagerProvider)}]\n"
                    + $"パイプラインの配置先を生成できませんでした: {directory}\n{exception.Message}", LogKindEnum.Error);
                return null;
            }

            // ファイルシステムで作成したフォルダをAssetDatabaseへ認識させてからアセットを作る。
            AssetDatabase.Refresh();

            // 同名のアセットがある場合は上書きせず別名で作る。
            // 利用側が手を入れたパイプラインを、ボタンの誤操作で失わせないため。
            string path = AssetDatabase.GenerateUniqueAssetPath(
                directory + "/" + nameof(AssetStoreToolsPackagePipeline) + ".asset");

            // 一意な保存先へテンプレートを永続化し、生成結果をProjectへ即時反映する。
            AssetStoreToolsPackagePipeline pipeline = AssetStoreToolsPackagePipeline.CreateTemplate();
            AssetDatabase.CreateAsset(pipeline, path);
            AssetDatabase.SaveAssets();

            Logger.LogDirect(
                $"[{nameof(AssetStoreToolsPackagerProvider)}]\n"
                + $"既定のパイプラインを生成しました: {path}");

            return pipeline;
        }

        /// <summary>
        ///     パッケージ化設定ファイルの編集欄。読み込んだ内容と保存可否の状態を持つ。
        /// </summary>
        private sealed class ConfigSection
        {
            /// <summary>
            ///     カードを作り、設定ファイルを読み込む。
            /// </summary>
            internal ConfigSection()
            {
                Root = SymphonyTheme.CreateCard("Packager Config");
                Root.name = CONFIG_SECTION_NAME;
                Reload();
            }

            /// <summary> このセクションのカード。 </summary>
            internal VisualElement Root { get; }

            /// <summary>
            ///     対象パスと未保存状態に合わせて、注意表示と保存ボタンを更新する。
            /// </summary>
            internal void RefreshStatus()
            {
                if (_status == null) { return; }

                string configPath = AssetStoreToolsPackagerConfigStore.GetConfigFilePath();
                _pathField.value = configPath;
                _status.Clear();

                // 編集中に対象パスが変わった場合は、別ファイルへの誤保存を防ぐためSaveを無効化する。
                bool isPathChanged = configPath != _loadedConfigPath;
                if (isPathChanged)
                {
                    _status.Add(SymphonyTheme.CreateHelp(
                        "対象フォルダのパスが変更されています。Reloadを押すとこのパスの設定を読み込みます。\n"
                        + $"読み込み中: {_loadedConfigPath}",
                        true));
                }

                if (_isDirty) { _status.Add(SymphonyTheme.CreateHelp("保存していない変更があります。")); }

                // 読み込み元と現在のパスが一致し、未保存変更がある場合だけSaveを許可する。
                _saveButton.SetEnabled(_isDirty && !isPathChanged);
            }

            /// <summary> 編集中の設定。読み込めない場合はnull。 </summary>
            private AssetStoreToolsPackagerConfig _config;

            /// <summary> 設定ファイルへ保存していない変更があるかを示す。 </summary>
            private bool _isDirty;

            /// <summary> 現在の編集内容を読み込んだ設定ファイルのパス。 </summary>
            private string _loadedConfigPath;

            private TextField _pathField;
            private VisualElement _status;
            private Button _saveButton;

            /// <summary>
            ///     設定ファイルを読み直し、未保存の変更を破棄して表示を作り直す。
            /// </summary>
            private void Reload()
            {
                // 読み込んだパスと設定を同時に更新し、以後のSave可否判定を同じスナップショットへ揃える。
                _loadedConfigPath = AssetStoreToolsPackagerConfigStore.GetConfigFilePath();
                _config = AssetStoreToolsPackagerConfigStore.Load();
                _isDirty = false;
                Rebuild();
            }

            /// <summary>
            ///     読み込んだ設定から編集欄を作り直す。
            /// </summary>
            private void Rebuild()
            {
                // カードの見出しは残し、本文だけを作り直す。
                while (Root.childCount > 1) { Root.RemoveAt(Root.childCount - 1); }

                _pathField = new TextField("Config File") { isReadOnly = true };
                _pathField.AddToClassList("symphony-field");
                _pathField.SetEnabled(false);
                Root.Add(_pathField);

                Button reloadButton = SymphonyTheme.CreateButton("Reload", Reload);

                // 読み込みに失敗した場合は編集を止め、再読み込みだけを許可する。
                if (_config == null)
                {
                    _pathField.value = AssetStoreToolsPackagerConfigStore.GetConfigFilePath();
                    _status = null;
                    Root.Add(SymphonyTheme.CreateHelp(
                        "設定ファイルを読み込めませんでした。Consoleのエラーを確認してください。", true));
                    Root.Add(SettingsPageUtility.CreateButtonRow(reloadButton));
                    return;
                }

                AddStringList("Ignored Directories", _config.IgnoredDirectories);
                AddStringList("Force Include Extensions", _config.ForceIncludeExtensions);

                _status = new VisualElement();
                Root.Add(_status);

                _saveButton = SymphonyTheme.CreateButton("Save", () =>
                {
                    AssetStoreToolsPackagerConfigStore.Save(_config);
                    Reload();
                }, true);
                _saveButton.name = SAVE_BUTTON_NAME;
                Root.Add(SettingsPageUtility.CreateButtonRow(_saveButton, reloadButton));
                RefreshStatus();
            }

            /// <summary>
            ///     文字列の一覧を見出し付きで追加する。変更すると未保存状態になる。
            /// </summary>
            /// <param name="label"> 一覧の見出し。 </param>
            /// <param name="values"> 編集の対象となる一覧。 </param>
            private void AddStringList(string label, List<string> values)
            {
                Label title = new(label);
                title.AddToClassList("symphony-card__subtitle");
                Root.Add(title);

                StringListElement list = new(values, "＋ 追加");
                list.OnChanged += () =>
                {
                    _isDirty = true;
                    RefreshStatus();
                };
                Root.Add(list);
            }
        }

        #endregion
    }
}
