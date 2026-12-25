using System;
using System.Collections.Generic;

using SymphonyFramework.AttaccaModule;
using SymphonyFramework.SuiteModule;

using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.Scripting.APIUpdating;

namespace SymphonyFramework.Editor
{
    /// <summary>
    ///     Attaccaパネルの中で、追跡中のSuiteの状態を一覧表示する欄。
    /// </summary>
    /// <remarks> 単独のパネルにはせず、<see cref="AttaccaWindow" /> のUXMLへ置く。破棄も同じWindowが行う。 </remarks>
    [UxmlElement]
    // 6.x の名前（SymphonyFrameWork.Editor.SceneBlockWindow）を使う利用側スクリプトを、Unity の API Updater が書き換えるための対応。
    [MovedFrom(
        true,
        sourceNamespace: "SymphonyFrameWork.Editor",
        sourceAssembly: "SymphonyFrameWork.Editor",
        sourceClassName: "SceneBlockWindow")]
    public sealed partial class SuiteWindow : SymphonyFramework.Utility.VisualElement, IDisposable
    {
        #region 外部向けAPI

        /// <summary>
        ///     管理パネル用UXMLの非同期初期化を開始する。
        /// </summary>
        /// <remarks>
        ///     UXMLの基準パスはパッケージ導入とAssets直置きの双方を解決する。
        /// </remarks>
        public SuiteWindow() : base(
            Administrator.UITK_UXML_PATH + "SuiteWindow.uxml",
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
        }

        #endregion

        #region 内部処理

        private SuiteViewModel _boundViewModel;
        private List<SuiteDto> _blockItems = new();
        private ListView _blockList;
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
                    ApplyBlocks(Array.Empty<SuiteDto>());
                    break;
            }
        }

        /// <summary>
        ///     Suite ViewModelを購読するブロック一覧を構成する。
        /// </summary>
        /// <param name="container"> UXMLから生成されたルート要素。 </param>
        /// <returns> 同期的に完了する初期化処理。 </returns>
        protected override Awaitable Initialize_S(VisualElement container)
        {
            // 非同期UXML初期化より先にWindowが閉じられた場合は、購読を開始しない。
            if (_isDisposed) { return SymphonyFramework.Utility.Awaitable.Completed(); }

            // RuntimeのDtoを表示するListViewを生成済みUXMLへ接続する。
            DocumentationGUI.BindOpenButton(container, DocumentPageEnum.Suite);

            _blockList = container.Q<ListView>("block-list");
            _blockList.makeItem = () => new Label();
            _blockList.bindItem = (element, index) =>
            {
                SuiteDto block = _blockItems[index];
                (element as Label).text =
                    $"Name : {block.SuiteName}\n"
                    + $"State : {block.State}, Progress : {block.Progress:P0}, Layers : {block.LayerCount}\n"
                    + $"Held : {string.Join(", ", block.HeldSceneNames)}";
            };
            _blockList.itemsSource = _blockItems;
            _blockList.selectionType = SelectionType.None;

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
        ///     現在のSuite ViewModelへ接続する。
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
                ApplyBlocks(Array.Empty<SuiteDto>());
                return;
            }

            SuiteViewModel viewModel = Attacca.CurrentSuiteViewModel;

            // CompositionがまだViewModelを公開していない場合は、未接続の空一覧にする。
            if (viewModel == null)
            {
                ApplyBlocks(Array.Empty<SuiteDto>());
                return;
            }

            // 購読した時点では通知されないため、購読後に現在値を反映する。
            _boundViewModel = viewModel;
            _boundViewModel.OnBlocksChanged += ApplyBlocks;
            ApplyBlocks(_boundViewModel.Blocks);
        }

        /// <summary>
        ///     現在のViewModel購読を解除する。
        /// </summary>
        private void UnbindViewModel()
        {
            // 初期化時の購読とDisposeを対にし、古いCompositionへの参照を残さない。
            if (_boundViewModel == null) { return; }

            _boundViewModel.OnBlocksChanged -= ApplyBlocks;
            _boundViewModel = null;
        }

        /// <summary>
        ///     最新Dto一覧をListViewへ反映する。
        /// </summary>
        /// <param name="blockDtos"> ViewModelが公開した変更不能なDto一覧。 </param>
        private void ApplyBlocks(IReadOnlyList<SuiteDto> blockDtos)
        {
            // 通知後に元の一覧が変化しても表示内容が揺れないよう、Window専用のスナップショットを作る。
            _blockItems = blockDtos == null
                ? new List<SuiteDto>()
                : new List<SuiteDto>(blockDtos);

            // UXML構築前に初期値が通知された場合は、保持だけ行い表示更新を待つ。
            if (_blockList == null) { return; }

            // ListViewの参照先を最新スナップショットへ差し替えて再構築する。
            _blockList.itemsSource = _blockItems;
            _blockList.Rebuild();
        }

        #endregion
    }
}
