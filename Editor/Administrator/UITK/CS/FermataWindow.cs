using System;
using System.Collections.Generic;
using System.Threading.Tasks;

using SymphonyFramework.FermataModule;

using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.Scripting.APIUpdating;

namespace SymphonyFramework.Editor
{
    /// <summary>
    ///     Fermataの状態表示と操作を提供する。
    /// </summary>
    [UxmlElement]
    // 6.x の名前（SymphonyFrameWork.Editor）を使う利用側スクリプトを、Unity の API Updater が書き換えるための対応。
    [MovedFrom(
        true,
        sourceNamespace: "SymphonyFrameWork.Editor",
        sourceAssembly: "SymphonyFrameWork.Editor",
        sourceClassName: "PauseWindow")]
    public sealed partial class FermataWindow : SymphonyFramework.Utility.VisualElement, IDisposable
    {
        #region 外部向けAPI

        /// <summary>
        ///     管理パネル用UXMLの非同期初期化を開始する。
        /// </summary>
        /// <remarks>
        ///     UXMLの基準パスはパッケージ導入とAssets直置きの双方を解決する。
        /// </remarks>
        public FermataWindow() : base(
            Administrator.UITK_UXML_PATH + "FermataWindow.uxml",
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

        private FermataViewModel _viewModel;
        private Label _pauseText;
        private Label _subscriberText;
        private VisualElement _pauseVisual;
        private Button _pauseButton;
        private Button _resumeButton;
        private ListView _categoryList;
        private bool _isDisposed;

        /// <summary> ListViewへ渡す表示用の一覧。 </summary>
        /// <remarks>
        ///     **同じListを使い回して中身を入れ替える。** 毎回新しいListを差すと、
        ///     ListViewがスクロール位置と選択状態を作り直す。
        /// </remarks>
        private readonly List<CategoryDto> _categoryItems = new();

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
                    ApplyState(default, false);
                    break;
            }
        }

        /// <summary>
        ///     Fermataへの操作ボタンと状態表示要素を構成する。
        /// </summary>
        /// <param name="container"> UXMLから生成されたルート要素。 </param>
        /// <returns> 同期的に完了する初期化処理。 </returns>
        protected override Awaitable Initialize_S(VisualElement container)
        {
            // 非同期UXML初期化より先にWindowが閉じられた場合は、購読を開始しない。
            if (_isDisposed) { return SymphonyFramework.Utility.Awaitable.Completed(); }

            // 状態表示と操作に使うVisualElementを、生成済みのUXMLから取得する。
            DocumentationGUI.BindOpenButton(container, DocumentPageEnum.Fermata);

            _pauseVisual = container.Q<VisualElement>("pause");
            _pauseText = container.Q<Label>("pause-text");
            _subscriberText = container.Q<Label>("pausable-subscribers");

            _pauseButton = container.Q<Button>("button-pause");
            _resumeButton = container.Q<Button>("button-resume");
            _pauseButton.clicked += () => SetPause(true);
            _resumeButton.clicked += () => SetPause(false);

            _categoryList = container.Q<ListView>("category-list");
            BindCategoryList();

            // VisualElementの匿名ラムダは要素と同時に破棄されるが、static eventは明示解除できる形で購読する。
            EditorApplication.playModeStateChanged += PlayModeStateChangedHandler;
            BindViewModel();

            return SymphonyFramework.Utility.Awaitable.Completed();
        }

        /// <summary>
        ///     Fermata初期化後のEditor callbackでViewModelへ接続する。
        /// </summary>
        private void DelayedBindViewModel()
        {
            // 一度だけ遅延実行し、Compositionによる初期化が完了した時点のViewModelを取得する。
            EditorApplication.delayCall -= DelayedBindViewModel;
            BindViewModel();
        }

        /// <summary>
        ///     現在のPause ViewModelへ接続する。
        /// </summary>
        private void BindViewModel()
        {
            // ViewModelはCompositionが所有するため、Windowは自身の購読だけを置き換える。
            UnbindViewModel();

            // Window破棄後またはEdit ModeではViewModelへ接続せず、未接続表示を維持する。
            if (_isDisposed
                || !EditorApplication.isPlaying
                || !Fermata.IsInitialized)
            {
                ApplyState(default, false);
                return;
            }

            FermataViewModel viewModel = Fermata.CurrentViewModel;
            // CompositionがまだViewModelを公開していない場合は、操作不能な未接続表示にする。
            if (viewModel == null)
            {
                ApplyState(default, false);
                return;
            }

            // 購読した時点では通知されないため、現在値は自分で反映する。
            _viewModel = viewModel;
            _viewModel.OnStateChanged += StateChangedHandler;
            StateChangedHandler(_viewModel.State);
        }

        /// <summary>
        ///     現在のViewModel購読を解除する。
        /// </summary>
        private void UnbindViewModel()
        {
            // OnEnable相当の初期化とDisposeを対にし、古いCompositionへの参照を残さない。
            if (_viewModel == null) { return; }

            _viewModel.OnStateChanged -= StateChangedHandler;
            _viewModel = null;
        }

        /// <summary>
        ///     ViewModelが通知した値を表示へ反映する。
        /// </summary>
        /// <param name="pauseDto"> 新しい表示値。 </param>
        private void StateChangedHandler(FermataDto pauseDto) => ApplyState(pauseDto, true);

        /// <summary>
        ///     最新の表示値を管理パネルへ反映する。
        /// </summary>
        /// <param name="pauseDto"> ViewModelが公開した表示値。 </param>
        /// <param name="isConnected"> Fermataへ接続できているかどうか。 </param>
        private void ApplyState(FermataDto pauseDto, bool isConnected)
        {
            // Window破棄後またはUXML構築前に遅延通知が届いた場合は表示へ触れない。
            if (_isDisposed || _pauseVisual == null) { return; }

            // 接続中はRuntime状態を表示し、未接続時は値を誤認させない中立表示へ戻す。
            _pauseVisual.style.backgroundColor = isConnected
                ? new StyleColor(pauseDto.IsPaused ? Color.green : Color.red)
                : new StyleColor(new Color32(56, 56, 56, 255));

            _pauseText.text = isConnected ? pauseDto.IsPaused.ToString() : "-";
            _subscriberText.text = isConnected
                ? $"IPausable: {pauseDto.PausableSubscriberCount}"
                : "IPausable: -";

            ApplyCategories(pauseDto, isConnected);

            // Play Mode外ではFermataが未初期化であり、操作すると例外になる。
            _pauseButton.SetEnabled(isConnected);
            _resumeButton.SetEnabled(isConnected);
        }

        /// <summary>
        ///     カテゴリー一覧のListViewを構成する。
        /// </summary>
        private void BindCategoryList()
        {
            if (_categoryList == null) { return; }

            _categoryList.itemsSource = _categoryItems;
            _categoryList.makeItem = static () => new Label();
            _categoryList.bindItem = BindCategoryItem;

            // 表示専用の一覧であり、選択しても行える操作が無い。
            _categoryList.selectionType = SelectionType.None;
        }

        /// <summary>
        ///     カテゴリー1件を行の表示へ反映する。
        /// </summary>
        /// <param name="element"> 行のVisualElement。 </param>
        /// <param name="index"> 行の位置。 </param>
        private void BindCategoryItem(VisualElement element, int index)
        {
            if (element is not Label label) { return; }
            if (index < 0 || index >= _categoryItems.Count) { return; }

            CategoryDto category = _categoryItems[index];
            label.text =
                $"{category.CategoryName}: {category.IsPaused} / IPausable: {category.PausableCount}";
        }

        /// <summary>
        ///     カテゴリー一覧の表示を最新の値へ入れ替える。
        /// </summary>
        /// <param name="pauseDto"> ViewModelが公開した表示値。 </param>
        /// <param name="isConnected"> Fermataへ接続できているかどうか。 </param>
        /// <remarks>
        ///     未接続では空にする。Edit Modeで前回のPlay Modeの内容を残すと、
        ///     今の状態だと誤解される。
        /// </remarks>
        private void ApplyCategories(FermataDto pauseDto, bool isConnected)
        {
            if (_categoryList == null) { return; }

            _categoryItems.Clear();
            if (isConnected) { _categoryItems.AddRange(pauseDto.Categories); }

            _categoryList.RefreshItems();
        }

        /// <summary>
        ///     ポーズ状態を切り替える。
        /// </summary>
        /// <remarks> 未初期化の場合は操作しない。 </remarks>
        /// <param name="isPaused"> 設定するポーズ状態。 </param>
        private static void SetPause(bool isPaused)
        {
            // Edit ModeまたはComposition初期化前は、Fermataへ触れると例外になるため操作しない。
            if (!EditorApplication.isPlaying || !Fermata.IsInitialized) { return; }

            Fermata.SetPauseAll(isPaused);
        }

        #endregion
    }
}
