using System.Collections.Generic;

using SymphonyFramework.Config;
using SymphonyFramework.Core;
using SymphonyFramework.Debugger;

using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

using Logger = SymphonyFramework.Debugger.Logger;

namespace SymphonyFramework.Editor
{
    /// <summary>
    ///     有効にするRuntimeモジュールとEditor機能を選ぶセットアップウィンドウ。
    /// </summary>
    /// <remarks>
    ///     新規導入時はEditorの初期化後に自動で開く。選択は「適用して閉じる」を押すまで保存しない。
    /// </remarks>
    internal sealed class SetupWindow : EditorWindow
    {
        #region 外部向けAPI

        /// <summary>
        ///     セットアップウィンドウを表示する。
        /// </summary>
        [MenuItem(Constant.WINDOW_MENU_PATH + WINDOW_NAME, priority = 1)]
        internal static void ShowWindow()
        {
            SetupWindow window = GetWindow<SetupWindow>(false, WINDOW_TITLE, true);
            window.minSize = new Vector2(MIN_WIDTH, MIN_HEIGHT);
        }

        #endregion

        #region 内部処理

        private const string WINDOW_NAME = "Setup";
        private const string WINDOW_TITLE = "Symphony Framework Setup";
        private const float MIN_WIDTH = 520f;
        private const float MIN_HEIGHT = 560f;

        /// <summary> モジュールのトグルへ付ける要素名の接頭辞。 </summary>
        internal const string FEATURE_TOGGLE_PREFIX = "feature-toggle-";

        /// <summary> Editor機能のトグルへ付ける要素名の接頭辞。 </summary>
        internal const string EDITOR_FEATURE_TOGGLE_PREFIX = "editor-feature-toggle-";

        private readonly Dictionary<FeatureKindEnum, Toggle> _featureToggles = new();
        private readonly Dictionary<EditorFeatureKindEnum, Toggle> _editorFeatureToggles = new();
        private readonly Dictionary<EditorFeatureKindEnum, bool> _editorFeatureStates = new();

        private FeatureSelection _selection = FeatureSelection.CreateNone();
        private bool _hasPendingChanges;

        /// <summary>
        ///     ウィンドウのUIを構築する。
        /// </summary>
        private void CreateGUI()
        {
            BuildGUI();
        }

        /// <summary>
        ///     現在の設定を読み込み、rootVisualElementへUIを構築する。
        /// </summary>
        /// <remarks> 表示前のインスタンスでも構築できるよう、CreateGUIから分けてテストから呼べるようにしている。 </remarks>
        internal void BuildGUI()
        {
            LoadCurrentState();

            VisualElement root = rootVisualElement;
            root.Clear();
            _featureToggles.Clear();
            _editorFeatureToggles.Clear();
            SymphonyTheme.Apply(root);

            ScrollView scrollView = new();
            scrollView.style.flexGrow = 1;
            root.Add(scrollView);

            scrollView.Add(SymphonyTheme.CreateHeader("Symphony Framework Setup"));
            Label subtitle = new(
                "使う機能を選んでください。選ばなかった機能は初期化されず、永続オブジェクトや生成物も作られません。"
                + " 後から Window > SymphonyFramework > Setup でいつでも変更できます。");
            subtitle.AddToClassList("symphony-subtitle");
            scrollView.Add(subtitle);

            VisualElement runtimeCard = SymphonyTheme.CreateCard("Runtime モジュール");
            for (int i = 0; i < FeatureSelection.AllKinds.Count; i++)
            {
                runtimeCard.Add(CreateFeatureRow(FeatureSelection.AllKinds[i]));
            }

            scrollView.Add(runtimeCard);

            VisualElement editorCard = SymphonyTheme.CreateCard("Editor 機能");
            foreach (EditorFeatureKindEnum kind in EditorFeatureUtility.AllKinds)
            {
                editorCard.Add(CreateEditorFeatureRow(kind));
            }

            editorCard.Add(SymphonyTheme.CreateHelp(
                "細かな設定は Project Settings > SymphonyFramework の各画面で行えます。"));
            scrollView.Add(editorCard);

            root.Add(CreateFooter());
            RefreshToggles();
        }

        /// <summary>
        ///     フォーカスが戻ったとき、未適用の変更が無ければ他の画面での変更を取り込む。
        /// </summary>
        private void OnFocus()
        {
            if (_hasPendingChanges || _featureToggles.Count == 0) { return; }

            LoadCurrentState();
            RefreshToggles();
        }

        /// <summary>
        ///     設定アセットから現在の選択を読み込む。
        /// </summary>
        private void LoadCurrentState()
        {
            FeatureConfig config = FeatureSetupInitializer.LoadConfig();
            _selection = FeatureSelection.FromConfig(config);
            foreach (EditorFeatureKindEnum kind in EditorFeatureUtility.AllKinds)
            {
                _editorFeatureStates[kind] = EditorFeatureUtility.IsEnabled(kind);
            }

            _hasPendingChanges = false;
        }

        /// <summary>
        ///     Runtimeモジュール1つ分の行を生成する。
        /// </summary>
        private VisualElement CreateFeatureRow(FeatureKindEnum kind)
        {
            Toggle toggle = CreateToggle(FEATURE_TOGGLE_PREFIX + kind);
            toggle.RegisterValueChangedCallback(evt =>
            {
                // 依存関係に従って他のモジュールも連動させ、全トグルへ反映する。
                _selection.SetEnabled(kind, evt.newValue);
                _hasPendingChanges = true;
                RefreshToggles();
            });
            _featureToggles[kind] = toggle;

            IReadOnlyList<FeatureKindEnum> requirements = FeatureSelection.GetRequirements(kind);
            string note = 0 < requirements.Count ? "必要: " + string.Join(", ", requirements) : null;
            return CreateRow(GetDisplayName(kind), GetDescription(kind), note, toggle, GetDocumentPage(kind));
        }

        /// <summary>
        ///     Editor機能1つ分の行を生成する。
        /// </summary>
        private VisualElement CreateEditorFeatureRow(EditorFeatureKindEnum kind)
        {
            Toggle toggle = CreateToggle(EDITOR_FEATURE_TOGGLE_PREFIX + kind);
            toggle.RegisterValueChangedCallback(evt =>
            {
                _editorFeatureStates[kind] = evt.newValue;
                _hasPendingChanges = true;
            });
            _editorFeatureToggles[kind] = toggle;

            return CreateRow(GetDisplayName(kind), GetDescription(kind), null, toggle, GetDocumentPage(kind));
        }

        /// <summary>
        ///     テーマのトグルを生成する。
        /// </summary>
        private static Toggle CreateToggle(string name)
        {
            Toggle toggle = new() { name = name };
            toggle.AddToClassList("symphony-toggle");
            return toggle;
        }

        /// <summary>
        ///     ラベル、説明、トグル、ドキュメントボタンを並べた行を生成する。
        /// </summary>
        private static VisualElement CreateRow(
            string label,
            string description,
            string note,
            Toggle toggle,
            DocumentPageEnum page)
        {
            VisualElement row = new();
            row.AddToClassList("symphony-row");
            row.Add(toggle);

            VisualElement body = new();
            body.AddToClassList("symphony-row__body");

            Label labelElement = new(label);
            labelElement.AddToClassList("symphony-row__label");
            body.Add(labelElement);

            Label descriptionElement = new(description);
            descriptionElement.AddToClassList("symphony-row__description");
            body.Add(descriptionElement);

            if (!string.IsNullOrEmpty(note))
            {
                Label noteElement = new(note);
                noteElement.AddToClassList("symphony-row__note");
                body.Add(noteElement);
            }

            row.Add(body);

            Button documentButton = new(() => Documentation.Open(page)) { text = "ドキュメント" };
            documentButton.AddToClassList("document-button");
            documentButton.style.alignSelf = Align.Center;
            row.Add(documentButton);

            // 行のどこを押してもトグルを切り替えられるようにする。行はウィンドウと寿命を共にする。
            body.RegisterCallback<ClickEvent>(_ => toggle.value = !toggle.value);
            return row;
        }

        /// <summary>
        ///     一括切り替えと適用のボタンを並べた操作列を生成する。
        /// </summary>
        private VisualElement CreateFooter()
        {
            VisualElement footer = new();
            footer.AddToClassList("symphony-footer");
            footer.Add(SymphonyTheme.CreateButton("すべてON", () => SetAll(true)));
            footer.Add(SymphonyTheme.CreateButton("すべてOFF", () => SetAll(false)));

            VisualElement spacer = new();
            spacer.AddToClassList("symphony-footer__spacer");
            footer.Add(spacer);

            footer.Add(SymphonyTheme.CreateButton("適用して閉じる", ApplyAndClose, true));
            return footer;
        }

        /// <summary>
        ///     全機能の有効状態をまとめて切り替える。
        /// </summary>
        private void SetAll(bool isEnabled)
        {
            _selection = isEnabled ? FeatureSelection.CreateAll() : FeatureSelection.CreateNone();
            foreach (EditorFeatureKindEnum kind in EditorFeatureUtility.AllKinds)
            {
                _editorFeatureStates[kind] = isEnabled;
            }

            _hasPendingChanges = true;
            RefreshToggles();
        }

        /// <summary>
        ///     現在の選択をトグルへ反映する。変更通知は発行しない。
        /// </summary>
        private void RefreshToggles()
        {
            foreach (KeyValuePair<FeatureKindEnum, Toggle> pair in _featureToggles)
            {
                pair.Value.SetValueWithoutNotify(_selection.IsEnabled(pair.Key));
            }

            foreach (KeyValuePair<EditorFeatureKindEnum, Toggle> pair in _editorFeatureToggles)
            {
                pair.Value.SetValueWithoutNotify(_editorFeatureStates[pair.Key]);
            }
        }

        /// <summary>
        ///     選択を保存し、生成物の整備を要求してからウィンドウを閉じる。
        /// </summary>
        private void ApplyAndClose()
        {
            // 機能設定アセットが消されていた場合は、既存プロジェクトとして作り直してから選択で上書きする。
            if (FeatureSetupInitializer.LoadConfig() == null) { FeatureSetupInitializer.EnsureConfig(); }

            FeatureConfig config = FeatureSetupInitializer.LoadConfig();
            if (config == null)
            {
                Logger.LogDirect(
                    "FeatureConfig を作成できなかったため、選択を保存できませんでした。",
                    LogKindEnum.Warning);
                return;
            }

            FeatureSetupInitializer.WriteSelection(config, _selection, true);
            AssetDatabase.SaveAssets();

            foreach (KeyValuePair<EditorFeatureKindEnum, bool> pair in _editorFeatureStates)
            {
                EditorFeatureUtility.SetEnabled(pair.Key, pair.Value);
            }

            // enum自動生成を有効にした場合の初回生成などを、Orchestratorの集約経路で行う。
            EditorOrchestrator.RequestPackageSetup();

            _hasPendingChanges = false;
            Close();
        }

        /// <summary> Runtimeモジュールの表示名を返す。 </summary>
        private static string GetDisplayName(FeatureKindEnum kind) => kind switch
        {
            FeatureKindEnum.Manuscript => "Manuscript",
            FeatureKindEnum.Fermata => "Fermata",
            FeatureKindEnum.Partitura => "Partitura",
            FeatureKindEnum.Attacca => "Attacca",
            FeatureKindEnum.Suite => "Suite",
            FeatureKindEnum.Sonority => "Sonority",
            FeatureKindEnum.DebugHUD => "Debug HUD",
            _ => kind.ToString(),
        };

        /// <summary> Runtimeモジュールの説明を返す。 </summary>
        private static string GetDescription(FeatureKindEnum kind) => kind switch
        {
            FeatureKindEnum.Manuscript => "セーブデータの読み書きと型ごとの管理。",
            FeatureKindEnum.Fermata => "カテゴリー単位のポーズと再開。Tween.PausableTweening もこれを使う。",
            FeatureKindEnum.Partitura => "サービスの登録・取得と依存の注入。",
            FeatureKindEnum.Attacca => "シーンの遷移と、Play開始時の初期シーン処理。",
            FeatureKindEnum.Suite => "複数シーンをまとめたブロックのロードとアンロード。",
            FeatureKindEnum.Sonority => "オーディオグループ単位の再生と音量管理。",
            FeatureKindEnum.DebugHUD => "Editor と Development Build で使う画面上の診断表示。",
            _ => string.Empty,
        };

        /// <summary> Runtimeモジュールのドキュメントページを返す。 </summary>
        private static DocumentPageEnum GetDocumentPage(FeatureKindEnum kind) => kind switch
        {
            FeatureKindEnum.Manuscript => DocumentPageEnum.Manuscript,
            FeatureKindEnum.Fermata => DocumentPageEnum.Fermata,
            FeatureKindEnum.Partitura => DocumentPageEnum.Partitura,
            FeatureKindEnum.Attacca => DocumentPageEnum.Attacca,
            FeatureKindEnum.Suite => DocumentPageEnum.Suite,
            FeatureKindEnum.Sonority => DocumentPageEnum.Sonority,
            FeatureKindEnum.DebugHUD => DocumentPageEnum.Debug,
            _ => DocumentPageEnum.Index,
        };

        /// <summary> Editor機能の表示名を返す。 </summary>
        private static string GetDisplayName(EditorFeatureKindEnum kind) => kind switch
        {
            EditorFeatureKindEnum.AutoEnumGenerator => "Auto Enum Generator",
            EditorFeatureKindEnum.BuildValidation => "Build Validation",
            _ => kind.ToString(),
        };

        /// <summary> Editor機能の説明を返す。 </summary>
        private static string GetDescription(EditorFeatureKindEnum kind) => kind switch
        {
            EditorFeatureKindEnum.AutoEnumGenerator =>
                "シーン一覧・タグ・レイヤーからenumを生成し、Build Settings の変更に合わせて更新する。",
            EditorFeatureKindEnum.BuildValidation =>
                "ビルド前に UXML の依存とフォント設定を検証し、不備があればビルドを止める。",
            _ => string.Empty,
        };

        /// <summary> Editor機能のドキュメントページを返す。 </summary>
        private static DocumentPageEnum GetDocumentPage(EditorFeatureKindEnum kind) => kind switch
        {
            EditorFeatureKindEnum.AutoEnumGenerator => DocumentPageEnum.AutoEnumGenerator,
            EditorFeatureKindEnum.BuildValidation => DocumentPageEnum.BuildValidation,
            _ => DocumentPageEnum.Index,
        };

        #endregion
    }
}
