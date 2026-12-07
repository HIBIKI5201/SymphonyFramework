using System;
using System.Collections.Generic;
using System.Linq;

using SymphonyFramework.Config;
using SymphonyFramework.Debugger;
using SymphonyFramework.ManuscriptModule;

using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;
using UnityEngine.Scripting.APIUpdating;

using Logger = SymphonyFramework.Debugger.Logger;

namespace SymphonyFramework.Editor
{
    /// <summary>
    ///     ManuscriptのProject Settings画面を提供する。
    /// </summary>
    // 6.x の名前（SymphonyFrameWork.Editor.SettingProvider）を使う利用側スクリプトを、Unity の API Updater が書き換えるための対応。
    [MovedFrom(
        true,
        sourceNamespace: "SymphonyFrameWork.Editor.SettingProvider",
        sourceAssembly: "SymphonyFrameWork.Editor",
        sourceClassName: "SaveDataSettingProvider")]
    public sealed class ManuscriptSettingProvider
    {
        #region 外部向けAPI

        /// <summary> Project Settingsに表示する設定項目名。 </summary>
        public const string LABEL = "Manuscript";

        /// <summary> SettingsProviderの完全な設定パス。 </summary>
        public const string SELF_PATH = SettingProvider.PROVIDER_PATH + LABEL;

        /// <summary>
        ///     セーブローダー設定用のSettingsProviderを生成する。
        /// </summary>
        [SettingsProvider]
        public static SettingsProvider CreateCustomSettingsProvider()
        {
            SettingsProvider provider = new(SELF_PATH, SettingsScope.Project)
            {
                label = LABEL,
                activateHandler = (_, root) => BuildPage(root),
                keywords = new HashSet<string>(new[]
                {
                    "save", "savedata", "registry", "loader", "managed", "type"
                }),
            };

            return provider;
        }

        #endregion

        #region 内部処理

        /// <summary> 現在のローダー型を表示する要素名。テストから参照する。 </summary>
        internal const string CURRENT_LOADER_NAME = "manuscript-current-loader";

        /// <summary> 管理対象の型ツリーを置く要素名。テストから参照する。 </summary>
        internal const string TYPE_TREE_NAME = "manuscript-type-tree";

        /// <summary> 設定アセット未生成時の生成ボタン名。テストから参照する。 </summary>
        internal const string GENERATE_CONFIG_BUTTON_NAME = "manuscript-generate-config";

        private static IReadOnlyList<Type> _saveDataTypes = Array.Empty<Type>();

        private static SaveDataTypeTreeNode _typeTree;

        /// <summary> 型の完全名と、テストAssembly由来かどうかの対応。 </summary>
        /// <remarks>
        ///     テストAssembly判定はAssemblyの参照メタデータを読むため、ツリーを作り直すたびに
        ///     全型分を評価しない。探索し直したときにだけ作り直す。
        /// </remarks>
        private static KeyValuePair<string, bool>[] _catalogEntries =
            Array.Empty<KeyValuePair<string, bool>>();

        /// <summary>
        ///     ページを構築する。画面を開くたびに対応型を探索し直す。
        /// </summary>
        /// <param name="root"> SettingsProviderから渡されるルート要素。 </param>
        internal static void BuildPage(VisualElement root)
        {
            ReloadManagedTypes();
            VisualElement page = SettingsPageUtility.CreatePage(root, LABEL, DocumentPageEnum.Manuscript);

            // 画面を開いただけでRuntime Configの生成を始めず、取得できたものだけを表示する。
            SaveDataConfig config = ConfigProvider.GetConfig<SaveDataConfig>();
            page.Add(config == null ? CreateMissingConfigSection() : CreateLoaderSection(config));

            // Runtime Configの有無に関係なく、Editor専用の型管理設定を続けて表示する。
            page.Add(CreateManagedTypesSection());
        }

        /// <summary>
        ///     ローダー選択と現在のローダー情報を作る。
        /// </summary>
        /// <param name="config"> 編集するSave Data設定。 </param>
        private static VisualElement CreateLoaderSection(SaveDataConfig config)
        {
            VisualElement card = SymphonyTheme.CreateCard("Project Save Loader");
            card.Add(SymphonyTheme.CreateHelp(
                "Manuscript が使用するローダーを設定します。独自ローダーは LoaderStrategy を継承してください。"
                + "共通の検証やデータ復旧処理は基底クラスが担当します。"));

            // SerializeReferenceの具象型情報を維持するため、標準PropertyFieldで多態的な値を編集する。
            SerializedObject serializedObject = new(config);
            PropertyField loaderField = new(serializedObject.FindProperty("_loader"), "Loader");
            loaderField.AddToClassList("symphony-field");
            loaderField.Bind(serializedObject);
            card.Add(loaderField);

            VisualElement loaderInfo = new() { name = CURRENT_LOADER_NAME };
            card.Add(loaderInfo);
            RefreshLoaderInfo(loaderInfo, config);

            // 型選択のDrawerはSerializedObjectを経由せずに適用することがあるため、内容の変化で保存する。
            Action resetSnapshot = null;
            resetSnapshot = SettingsPageUtility.WatchSerializedChanges(card, config, () =>
            {
                EditorUtility.SetDirty(config);
                AssetDatabase.SaveAssets();
                Manuscript.RefreshLoader();
                serializedObject.UpdateIfRequiredOrScript();
                RefreshLoaderInfo(loaderInfo, config);
                resetSnapshot?.Invoke();
            });

            return card;
        }

        /// <summary>
        ///     現在のローダー型、または未設定時のフォールバックを表示する。
        /// </summary>
        /// <param name="container"> 表示先。 </param>
        /// <param name="config"> 参照するSave Data設定。 </param>
        private static void RefreshLoaderInfo(VisualElement container, SaveDataConfig config)
        {
            container.Clear();

            // 未設定時は実行時のフォールバックを案内し、設定済みなら実際の具象型を表示する。
            if (config.Loader == null)
            {
                container.Add(SymphonyTheme.CreateHelp(
                    "ローダーが未設定です。Manuscript は既定の JsonUtility ローダーへフォールバックします。",
                    true));
                return;
            }

            TextField typeField = new("Current Loader Type") { value = config.Loader.GetType().FullName };
            typeField.isReadOnly = true;
            typeField.AddToClassList("symphony-field");
            container.Add(typeField);
        }

        /// <summary>
        ///     管理対象にするセーブデータ型を選ぶカードを作る。
        /// </summary>
        private static VisualElement CreateManagedTypesSection()
        {
            VisualElement card = SymphonyTheme.CreateCard("Managed Save Data Types");
            card.Add(SymphonyTheme.CreateHelp(
                "Save Data パネルへ表示する型を選択します。名前空間のチェックは配下を一括で切り替えます。"));

            // 対応型が無ければ、チェック項目を作らず理由だけを表示する。
            if (_saveDataTypes.Count <= 0)
            {
                card.Add(SymphonyTheme.CreateHelp("プロジェクト内に Content を継承したセーブデータ型が見つかりません。"));
                return card;
            }

            VisualElement tree = new() { name = TYPE_TREE_NAME };
            card.Add(tree);
            RebuildTypeTree(tree);
            return card;
        }

        /// <summary>
        ///     保存済みの状態から型ツリーを作り直す。
        /// </summary>
        /// <remarks>
        ///     1か所の変更で祖先の混在表示も変わるため、変更のたびにツリー全体を作り直す。
        ///     展開状態は <see cref="SaveDataTypeTreeNode" /> が保持するので失われない。
        /// </remarks>
        /// <param name="tree"> ツリーの表示先。 </param>
        private static void RebuildTypeTree(VisualElement tree)
        {
            tree.Clear();

            // 保存済みの明示値とAssemblyごとの既定値から、現在のチェック状態を解決する。
            SaveDataVisibilityConfig config = SaveDataVisibilityConfig.instance;
            SaveDataVisibilityMap visibilityMap = new(_catalogEntries, config.GetOverrides());

            // ルートは表示用の容器なので、直下の名前空間または型から並べる。
            foreach (SaveDataTypeTreeNode child in _typeTree.Children)
            {
                tree.Add(CreateTypeNode(child, visibilityMap, config, () => RequestRebuild(tree)));
            }
        }

        /// <summary>
        ///     値変更イベントの処理中に自分自身を消さないよう、作り直しを次のフレームへ送る。
        /// </summary>
        /// <param name="tree"> ツリーの表示先。 </param>
        private static void RequestRebuild(VisualElement tree)
        {
            tree.schedule.Execute(() => RebuildTypeTree(tree));
        }

        /// <summary>
        ///     セーブデータ型ツリーの1ノードを作る。
        /// </summary>
        /// <param name="node"> 表示するノード。 </param>
        /// <param name="visibilityMap"> 現在の管理対象状態。 </param>
        /// <param name="config"> 上書き値の保存先。 </param>
        /// <param name="changed"> 値を保存した後の処理。 </param>
        private static VisualElement CreateTypeNode(
            SaveDataTypeTreeNode node,
            SaveDataVisibilityMap visibilityMap,
            SaveDataVisibilityConfig config,
            Action changed)
        {
            // 葉は型ごとのチェックとして作り、操作された値だけを明示的に保存する。
            if (node.IsLeaf)
            {
                // 名前空間の行と同じく、チェックを左、名前を右に並べる。
                VisualElement leafRow = new();
                leafRow.AddToClassList("symphony-tree__row");

                Toggle leaf = new() { value = visibilityMap.IsManaged(node.TypeFullName) };
                leaf.RegisterValueChangedCallback(evt =>
                {
                    TrySetManaged(config, node.TypeFullName, evt.newValue);
                    changed();
                });
                leafRow.Add(leaf);

                Label leafLabel = new(node.Name);
                leafLabel.AddToClassList("symphony-tree__label");
                leafRow.Add(leafLabel);
                return leafRow;
            }

            List<string> descendantTypeNames = node.EnumerateTypeFullNames().ToList();
            bool allManaged = descendantTypeNames.All(visibilityMap.IsManaged);
            bool noneManaged = descendantTypeNames.All(typeFullName => !visibilityMap.IsManaged(typeFullName));
            bool isMixed = !allManaged && !noneManaged;

            VisualElement container = new();
            VisualElement row = new();
            row.AddToClassList("symphony-tree__row");
            container.Add(row);

            // 型の葉と同じ位置へチェックを並べるため、Foldoutより先に置く。
            Toggle namespaceToggle = new() { value = allManaged, showMixedValue = isMixed };
            namespaceToggle.RegisterValueChangedCallback(evt =>
            {
                // 混在状態からの最初の操作では全選択へ切り替える。
                bool managedValue = isMixed || evt.newValue;
                TrySetManaged(config, descendantTypeNames, managedValue);
                changed();
            });
            row.Add(namespaceToggle);

            Foldout foldout = new() { text = node.Name, value = node.IsExpanded };
            row.Add(foldout);

            VisualElement children = new();
            children.AddToClassList("symphony-tree__children");
            children.style.display = node.IsExpanded ? DisplayStyle.Flex : DisplayStyle.None;
            container.Add(children);

            // 名前空間の展開状態はツリーが保持し、探索結果が変わるまで維持する。
            foldout.RegisterValueChangedCallback(evt =>
            {
                if (evt.target != foldout) { return; }

                node.IsExpanded = evt.newValue;
                children.style.display = evt.newValue ? DisplayStyle.Flex : DisplayStyle.None;
            });

            foreach (SaveDataTypeTreeNode child in node.Children)
            {
                children.Add(CreateTypeNode(child, visibilityMap, config, changed));
            }

            return container;
        }

        /// <summary>
        ///     1つの型の上書き値を、UIへ例外を漏らさず保存する。
        /// </summary>
        /// <param name="config"> 上書き値の保存先。 </param>
        /// <param name="typeFullName"> 対象型の完全名。 </param>
        /// <param name="isManaged"> 管理対象にする場合はtrue。 </param>
        private static void TrySetManaged(
            SaveDataVisibilityConfig config,
            string typeFullName,
            bool isManaged)
        {
            try
            {
                // 明示操作された1件だけをProjectSettingsへ保存する。
                config.SetManaged(typeFullName, isManaged);
            }
            catch (Exception exception)
            {
                // UIイベント中に例外を再送出せず、Consoleへ診断を残す。
                Logger.LogException(exception);
            }
        }

        /// <summary>
        ///     複数型の上書き値を、UIへ例外を漏らさず一括保存する。
        /// </summary>
        /// <param name="config"> 上書き値の保存先。 </param>
        /// <param name="typeFullNames"> 対象型の完全名。 </param>
        /// <param name="isManaged"> 管理対象にする場合はtrue。 </param>
        private static void TrySetManaged(
            SaveDataVisibilityConfig config,
            IEnumerable<string> typeFullNames,
            bool isManaged)
        {
            try
            {
                // 配下の上書きをまとめて反映し、保存と通知を1回に抑える。
                config.SetManaged(typeFullNames, isManaged);
            }
            catch (Exception exception)
            {
                // UIイベント中に例外を再送出せず、Consoleへ診断を残す。
                Logger.LogException(exception);
            }
        }

        /// <summary>
        ///     現在の対応型を探索し、変化した場合だけ表示ツリーを作り直す。
        /// </summary>
        private static void ReloadManagedTypes()
        {
            IReadOnlyList<Type> latestTypes = SaveDataTypeCatalog.CollectSupportedTypes();
            bool isChanged = latestTypes.Count != _saveDataTypes.Count
                || !latestTypes.SequenceEqual(_saveDataTypes);

            // 探索結果が同じ間は、各ノードが保持する展開状態を維持する。
            if (!isChanged && _typeTree != null) { return; }

            _saveDataTypes = latestTypes;
            _catalogEntries = latestTypes
                .Select(type => new KeyValuePair<string, bool>(
                    type.FullName,
                    SaveDataTypeCatalog.IsTestAssembly(type.Assembly)))
                .ToArray();
            _typeTree = SaveDataTypeTreeNode.Build(latestTypes.Select(type => type.FullName));
        }

        /// <summary>
        ///     SaveDataConfigが未生成であることと、生成の導線を作る。
        /// </summary>
        /// <remarks>
        ///     生成そのものはOrchestratorへ委譲する。設定画面のcallbackからpackage-wideな初期化を
        ///     始めると、Editor起動時のAsset変更を1回のRefreshへ集約する設計の外側で生成が走る。
        /// </remarks>
        private static VisualElement CreateMissingConfigSection()
        {
            VisualElement card = SymphonyTheme.CreateCard("Project Save Loader");
            card.Add(SymphonyTheme.CreateHelp(
                "SaveDataConfig がまだ生成されていません。"
                + " 通常はEditor起動時に生成されます。生成されていない場合は下のボタンで生成してください。",
                true));

            // 押されたときだけ生成を要求し、画面を開いた時点ではAssetを変更しない。
            Button generateButton = SymphonyTheme.CreateButton("設定アセットを生成", RequestConfigGeneration);
            generateButton.name = GENERATE_CONFIG_BUTTON_NAME;
            card.Add(SettingsPageUtility.CreateButtonRow(generateButton));
            return card;
        }

        /// <summary>
        ///     設定アセットの生成をOrchestratorへ要求する。
        /// </summary>
        private static void RequestConfigGeneration()
        {
            // 初期化が完了していない間は、その初期化自身が同じ生成を行う。ここでは案内だけを残す。
            if (!EditorOrchestrator.RequestPackageSetup())
            {
                Logger.LogDirect(
                    "Symphony Frameworkの初期化中のため、設定アセットの生成を要求できませんでした。"
                    + " 初期化の完了後に再度お試しください。",
                    LogKindEnum.Warning);
            }
        }

        #endregion
    }
}
