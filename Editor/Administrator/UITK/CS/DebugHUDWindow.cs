using System;

using SymphonyFramework.Debugger;

using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.Scripting.APIUpdating;

namespace SymphonyFramework.Editor
{
    /// <summary> Debug HUDの状態表示とShow / Hide操作を提供する。 </summary>
    [UxmlElement]
    // 6.x の名前（SymphonyFrameWork.Editor）を使う利用側スクリプトを、Unity の API Updater が書き換えるための対応。
    [MovedFrom(
        true,
        sourceNamespace: "SymphonyFrameWork.Editor",
        sourceAssembly: "SymphonyFrameWork.Editor")]
    public sealed partial class DebugHUDWindow : SymphonyFramework.Utility.VisualElement, IDisposable
    {
        #region 外部向けAPI

        /// <summary> 管理パネル用UXMLの非同期初期化を開始する。 </summary>
        public DebugHUDWindow() : base(
            Administrator.UITK_UXML_PATH + "DebugHUDWindow.uxml",
            InitializeTypeEnum.None,
            LoadTypeEnum.AssetDataBase)
        { }

        /// <summary> ViewModelとEditor callbackの購読を解除する。 </summary>
        public void Dispose()
        {
            if (_isDisposed) { return; }

            _isDisposed = true;
            EditorApplication.playModeStateChanged -= PlayModeStateChangedHandler;
            EditorApplication.delayCall -= DelayedBindViewModel;
            UnbindViewModel();
        }

        #endregion

        #region 内部処理

        private HUDViewModel _viewModel;
        private Label _statusText;
        private Label _registeredTextCount;
        private Button _showButton;
        private Button _hideButton;
        private bool _isDisposed;

        /// <inheritdoc />
        protected override Awaitable Initialize_S(VisualElement container)
        {
            if (_isDisposed) { return SymphonyFramework.Utility.Awaitable.Completed(); }

            DocumentationGUI.BindOpenButton(container, DocumentPageEnum.Debug);
            _statusText = container.Q<Label>("hud-status");
            _registeredTextCount = container.Q<Label>("hud-registered-texts");
            _showButton = container.Q<Button>("button-show");
            _hideButton = container.Q<Button>("button-hide");
            _showButton.clicked += Show;
            _hideButton.clicked += Hide;

            EditorApplication.playModeStateChanged += PlayModeStateChangedHandler;
            BindViewModel();
            return SymphonyFramework.Utility.Awaitable.Completed();
        }

        /// <summary> Play Mode遷移に合わせてViewModelへ接続し直す。 </summary>
        private void PlayModeStateChangedHandler(PlayModeStateChange state)
        {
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

        /// <summary> Composition初期化後に現在のViewModelへ接続する。 </summary>
        private void DelayedBindViewModel()
        {
            EditorApplication.delayCall -= DelayedBindViewModel;
            BindViewModel();
        }

        /// <summary> 現在のDebug HUD ViewModelへ接続する。 </summary>
        private void BindViewModel()
        {
            UnbindViewModel();

            if (_isDisposed || !EditorApplication.isPlaying)
            {
                ApplyState(default, false);
                return;
            }

            HUDViewModel viewModel = HUD.CurrentViewModel;
            if (viewModel == null)
            {
                ApplyState(default, false);
                return;
            }

            _viewModel = viewModel;
            _viewModel.OnStateChanged += StateChangedHandler;
            ApplyState(_viewModel.State, true);
        }

        /// <summary> 現在のViewModel購読を解除する。 </summary>
        private void UnbindViewModel()
        {
            if (_viewModel == null) { return; }

            _viewModel.OnStateChanged -= StateChangedHandler;
            _viewModel = null;
        }

        /// <summary> 変化した状態をパネルへ反映する。 </summary>
        private void StateChangedHandler(HUDDto state) => ApplyState(state, true);

        /// <summary> 最新状態をパネルへ反映する。 </summary>
        private void ApplyState(HUDDto state, bool isConnected)
        {
            if (_isDisposed || _statusText == null) { return; }

            _statusText.text = isConnected
                ? $"Initialized: {state.IsInitialized} / Available: {state.IsAvailable} / Visible: {state.IsVisible}"
                : "Initialized: - / Available: - / Visible: -";
            _registeredTextCount.text = isConnected
                ? $"Registered Texts: {state.RegisteredTextCount}"
                : "Registered Texts: -";

            bool canOperate = isConnected && state.IsInitialized && state.IsAvailable;
            _showButton.SetEnabled(canOperate && !state.IsVisible);
            _hideButton.SetEnabled(canOperate && state.IsVisible);
        }

        /// <summary> 利用可能な場合だけHUDを表示する。 </summary>
        private static void Show()
        {
            HUDDto state = HUD.CurrentViewModel?.State ?? default;
            if (EditorApplication.isPlaying && state.IsInitialized && state.IsAvailable)
            {
                HUD.Show();
            }
        }

        /// <summary> 利用可能な場合だけHUDを非表示にする。 </summary>
        private static void Hide()
        {
            HUDDto state = HUD.CurrentViewModel?.State ?? default;
            if (EditorApplication.isPlaying && state.IsInitialized && state.IsAvailable)
            {
                HUD.Hide();
            }
        }

        #endregion
    }
}
