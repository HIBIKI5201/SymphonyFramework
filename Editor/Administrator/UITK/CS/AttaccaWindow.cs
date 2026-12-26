using System;
using System.Collections.Generic;
using System.Threading.Tasks;

using SymphonyFramework.AttaccaModule;

using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.Scripting.APIUpdating;

namespace SymphonyFramework.Editor
{
    /// <summary>
    ///     Attaccaが追跡するシーンとSuiteの状態を一覧表示する。
    /// </summary>
    [UxmlElement]
    // 6.x の名前（SymphonyFrameWork.Editor.SceneLoadWindow）を使う利用側スクリプトを、Unity の API Updater が書き換えるための対応。
    [MovedFrom(
        true,
        sourceNamespace: "SymphonyFrameWork.Editor",
        sourceAssembly: "SymphonyFrameWork.Editor",
        sourceClassName: "SceneLoadWindow")]
    public sealed partial class AttaccaWindow : SymphonyFramework.Utility.VisualElement, IDisposable
    {
        #region 外部向けAPI

        /// <summary>
        ///     管理パネル用UXMLの非同期初期化を開始する。
        /// </summary>
        /// <remarks>
        ///     UXMLの基準パスはパッケージ導入とAssets直置きの双方を解決する。
        /// </remarks>
        public AttaccaWindow() : base(
            Administrator.UITK_UXML_PATH + "AttaccaWindow.uxml",
            InitializeTypeEnum.None,
            LoadTypeEnum.AssetDataBase)
        { }

        /// <summary>
        ///     ViewModelとEditor callbackの購読を解除する。
        /// </summary>
        public void Dispose()
        {
            // 破棄済みの場合は、同じ購読を重複して解除しない。
            if (_isDisposed) { return; }

            // Windowより長生きするEditor callbackとViewModelの購読をすべて解除する。
            _isDisposed = true;
            EditorApplication.playModeStateChanged -= PlayModeStateChangedHandler;
            EditorApplication.delayCall -= DelayedBindViewModel;
            UnbindViewModel();
            _suiteWindow?.Dispose();
            _suiteWindow = null;
        }

        #endregion

        #region 内部処理

        private LoadViewModel _boundViewModel;
        private StrettoViewModel _boundStrettoViewModel;
        private StrettoInfo? _strettoInfo;
        private Label _strettoLabel;
        private List<LoadDto> _sceneItems = new();
        private ListView _sceneList;
        private SuiteWindow _suiteWindow;
        private bool _isDisposed;

        /// <summary>
        ///     Play Mode遷移に合わせて現在のViewModelへ接続し直す。
        /// </summary>
        /// <param name="state"> 遷移後のPlay Mode状態。 </param>
        private void PlayModeStateChangedHandler(PlayModeStateChange state)
        {
            // Edit ModeにはViewModelが存在しないため未接続表示とし、Play Mode開始後に取得し直す。
            switch (state)
            {
                case PlayModeStateChange.EnteredPlayMode:
                    EditorApplication.delayCall -= DelayedBindViewModel;
                    EditorApplication.delayCall += DelayedBindViewModel;
                    break;

                case PlayModeStateChange.ExitingPlayMode:
                case PlayModeStateChange.EnteredEditMode:
                    EditorApplication.delayCall -= DelayedBindViewModel;
                    UnbindViewModel();
                    ApplyScenes(Array.Empty<LoadDto>());
                    ApplyStretto(null);
                    break;
            }
        }

        /// <summary>
        ///     Scene Load ViewModelを購読するシーン一覧を構成する。
        /// </summary>
        /// <param name="container"> UXMLから生成されたルート要素。 </param>
        /// <returns> 同期的に完了する初期化処理。 </returns>
        protected override Awaitable Initialize_S(VisualElement container)
        {
            // Suiteの欄はこのパネルのUXMLに含まれるため、購読の解除もこのパネルが受け持つ。
            _suiteWindow = container.Q<SuiteWindow>();

            // 非同期UXML初期化より先にWindowが閉じられた場合は、購読を開始しない。
            if (_isDisposed)
            {
                _suiteWindow?.Dispose();
                _suiteWindow = null;
                return SymphonyFramework.Utility.Awaitable.Completed();
            }

            // RuntimeのDtoを表示するListViewを生成済みUXMLへ接続する。
            DocumentationGUI.BindOpenButton(container, DocumentPageEnum.Attacca);

            _strettoLabel = container.Q<Label>("stretto-label");
            ApplyStretto(_strettoInfo);

            _sceneList = container.Q<ListView>("scene-list");
            _sceneList.makeItem = () => new Label();
            _sceneList.bindItem = (element, index) =>
            {
                LoadDto scene = _sceneItems[index];
                (element as Label).text =
                    $"Name : {scene.SceneName}\n"
                    + $"State : {scene.State}, Priority : {scene.Priority}\n"
                    + $"Progress : {scene.Progress:P0}, Active : {scene.IsActive}";
            };
            _sceneList.itemsSource = _sceneItems;
            _sceneList.selectionType = SelectionType.None;

            // ListViewの匿名ラムダは要素と同時に破棄されるが、static eventは明示解除できる形で購読する。
            EditorApplication.playModeStateChanged += PlayModeStateChangedHandler;
            BindViewModel();
            return SymphonyFramework.Utility.Awaitable.Completed();
        }

        /// <summary>
        ///     Attacca初期化後のEditor callbackでViewModelへ接続する。
        /// </summary>
        private void DelayedBindViewModel()
        {
            // 一度だけ遅延実行し、Compositionによる初期化が完了した時点のViewModelを取得する。
            EditorApplication.delayCall -= DelayedBindViewModel;
            BindViewModel();
        }

        /// <summary>
        ///     現在のScene Load ViewModelへ接続する。
        /// </summary>
        private void BindViewModel()
        {
            // ViewModelはCompositionが所有するため、Windowは購読だけを付け替える。
            UnbindViewModel();

            // Window破棄後またはEdit ModeではViewModelへ接続せず、空の一覧を維持する。
            if (_isDisposed
                || !EditorApplication.isPlaying
                || !Attacca.IsInitialized)
            {
                ApplyScenes(Array.Empty<LoadDto>());
                ApplyStretto(null);
                return;
            }

            LoadViewModel viewModel = Attacca.CurrentViewModel;
            // CompositionがまだViewModelを公開していない場合は、未接続の空一覧にする。
            if (viewModel == null)
            {
                ApplyScenes(Array.Empty<LoadDto>());
                ApplyStretto(null);
                return;
            }

            // 購読した時点では通知されないため、購読後に現在値を反映する。
            _boundViewModel = viewModel;
            _boundViewModel.OnScenesChanged += ApplyScenes;
            ApplyScenes(_boundViewModel.Scenes);

            _boundStrettoViewModel = Attacca.CurrentStrettoViewModel;
            _boundStrettoViewModel.OnStrettoChanged += ApplyStretto;
            ApplyStretto(_boundStrettoViewModel.Stretto);
        }

        /// <summary>
        ///     現在のViewModel購読を解除する。
        /// </summary>
        private void UnbindViewModel()
        {
            // 初期化時の購読とDisposeを対にし、古いCompositionへの参照を残さない。
            if (_boundViewModel != null)
            {
                _boundViewModel.OnScenesChanged -= ApplyScenes;
                _boundViewModel = null;
            }

            if (_boundStrettoViewModel != null)
            {
                _boundStrettoViewModel.OnStrettoChanged -= ApplyStretto;
                _boundStrettoViewModel = null;
            }
        }

        /// <summary>
        ///     進行中のシーンの切り替えを表示へ反映する。
        /// </summary>
        /// <param name="info"> 進行中の切り替え。無い場合はnull。 </param>
        private void ApplyStretto(StrettoInfo? info)
        {
            // UXML構築前に通知された場合は、保持だけ行い表示更新を待つ。
            _strettoInfo = info;
            if (_strettoLabel == null) { return; }

            _strettoLabel.text = info.HasValue
                ? $"Stretto : {string.Join(", ", info.Value.FromSceneNames)} → {string.Join(", ", info.Value.ToSceneNames)}\n"
                    + $"State : {info.Value.State}, Order : {info.Value.Order}, Progress : {info.Value.Progress:P0}"
                : "Stretto : (none)";
        }

        /// <summary>
        ///     最新Dto一覧をListViewへ反映する。
        /// </summary>
        /// <param name="sceneDtos"> ViewModelが公開した変更不能なDto一覧。 </param>
        private void ApplyScenes(IReadOnlyList<LoadDto> sceneDtos)
        {
            // 通知後に元の一覧が変化しても表示内容が揺れないよう、Window専用のスナップショットを作る。
            _sceneItems = sceneDtos == null
                ? new List<LoadDto>()
                : new List<LoadDto>(sceneDtos);

            // UXML構築前に初期値が通知された場合は、保持だけ行い表示更新を待つ。
            if (_sceneList == null) { return; }

            // ListViewの参照先を最新スナップショットへ差し替えて再構築する。
            _sceneList.itemsSource = _sceneItems;
            _sceneList.Rebuild();
        }

        #endregion
    }
}
