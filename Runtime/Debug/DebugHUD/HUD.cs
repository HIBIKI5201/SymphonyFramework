using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;

using SymphonyFramework.Core;
using SymphonyFramework.Exceptions;
using SymphonyFramework.FermataModule;

using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Scripting.APIUpdating;

namespace SymphonyFramework.Debugger
{
    /// <summary>
    ///     画面上にデバッグ用のHUDを表示する。
    /// </summary>
    /// <remarks>
    ///     Editor、Development Build、<c>SymphonyDebug</c> シンボルを定義したビルドでだけ動く。
    ///     それ以外のビルドには実装を含めず、戻り値の無いメソッドの呼び出しは引数の評価ごと取り除かれる。
    /// </remarks>
    // 6.x の名前（SymphonyFrameWork.Debugger.HUD）を使う利用側スクリプトを、Unity の API Updater が書き換えるための対応。
    [MovedFrom(
        true,
        sourceNamespace: "SymphonyFrameWork.Debugger.HUD",
        sourceAssembly: "SymphonyFrameWork",
        sourceClassName: "SymphonyDebugHUD")]
    public static class HUD
    {
        #region 外部向けAPI

        /// <summary>
        ///     HUDを表示する。
        /// </summary>
        [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD"), Conditional(Constant.DEBUG_SYMBOL)]
        public static void Show()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || SymphonyDebug
            EnsureInitialized();
            if (!_isAvailable) { return; }

            // 明示操作またはShortcutが届いた時点でだけ、遅延Drawerを生成する。
            _ = _debugHUD.Value;
            PublishState();
#endif
        }

        /// <summary>
        ///     HUDを非表示にする。
        /// </summary>
        [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD"), Conditional(Constant.DEBUG_SYMBOL)]
        public static void Hide()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || SymphonyDebug
            EnsureInitialized();
            if (!_isAvailable) { return; }

            // 登録内容はFacadeへ残し、描画用GameObjectだけを破棄する。
            _debugHUD.Destroy();
            PublishState();
#endif
        }

        /// <summary>
        ///     HUDへ追加のテキストを登録する。
        /// </summary>
        /// <param name="textFunc"> 表示の更新ごとに評価する、表示文字列を返す処理。 </param>
        [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD"), Conditional(Constant.DEBUG_SYMBOL)]
        public static void AddText(Func<string> textFunc)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || SymphonyDebug
            EnsureInitialized();
            if (!_isAvailable) { return; }

            if (textFunc == null) { throw new ArgumentNullException(nameof(textFunc)); }

            RegisterText(textFunc);
#endif
        }

        /// <summary>
        ///     HUDから追加のテキストを解除する。
        /// </summary>
        /// <param name="textFunc"> 解除する文字列生成処理。 </param>
        /// <remarks> 未初期化の場合は何も登録されていないものとして扱い、何もしない。 </remarks>
        [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD"), Conditional(Constant.DEBUG_SYMBOL)]
        public static void RemoveText(Func<string> textFunc)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || SymphonyDebug
            // Play Modeの終了では、シーンの破棄より先にFrameworkが終わる。その後の解除は失敗ではない。
            if (!_isInitialized || !_isAvailable) { return; }

            if (textFunc == null) { throw new ArgumentNullException(nameof(textFunc)); }

            UnregisterText(textFunc);
#endif
        }

        /// <summary>
        ///     HUDへ追加のテキストを一時表示する。
        /// </summary>
        /// <param name="text"> 一時表示する文字列。 </param>
        /// <param name="duration"> 表示を継続する秒数。 </param>
        /// <param name="color"> 文字へ適用する色。既定値の場合は色指定なし。 </param>
        /// <param name="token"> 表示待機を中断するためのトークン。 </param>
        public static Awaitable AddText(
            string text,
            float duration = 3,
            Color color = default,
            CancellationToken token = default)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || SymphonyDebug
            return ShowTemporaryTextAsync(text, duration, color, token);
#else
            return SymphonyFramework.Utility.Awaitable.Completed();
#endif
        }

        #endregion

        #region 内部処理

#if UNITY_EDITOR || DEVELOPMENT_BUILD || SymphonyDebug
        private static readonly List<Func<string>> _extraTexts = new();

        private static LazyObject<HUDDrawer> _debugHUD;
        private static bool _isAvailable;
        private static bool _isInitialized;
        private static HUDShortcutListener _shortcutListener;
        private static ISystemObjectFactory _systemObjectFactory;
        private static HUDViewModel _viewModel;

        /// <summary> 現在のDebug HUD表示用ViewModel。未初期化の場合はnull。 </summary>
        internal static HUDViewModel CurrentViewModel => _viewModel;

        /// <summary> 現在HUDが表示されている場合はtrue。 </summary>
        internal static bool IsVisible => _debugHUD != null && _debugHUD.IsAlive;

        /// <summary> 現在保持している追加テキストの数。 </summary>
        internal static int RegisteredTextCount => _extraTexts.Count;

        /// <summary> Shortcut Listenerが生成済みの場合はtrue。 </summary>
        internal static bool HasShortcutListener => _shortcutListener;

        /// <summary>
        ///     SymphonyのシステムオブジェクトとしてHUD描画コンポーネントを生成する。
        /// </summary>
        /// <returns> 生成したHUD描画コンポーネント。 </returns>
        private static HUDDrawer CreateDebugHUD()
        {
            if (_systemObjectFactory == null) { throw new NotInitializedException(typeof(HUD)); }

            HUDDrawer drawer =
                _systemObjectFactory.CreateComponent<HUDDrawer>(nameof(HUDDrawer));

            // 非表示中に登録された内容も、再表示時のDrawerへ同じ順序で復元する。
            foreach (Func<string> textFunc in _extraTexts) { drawer.Add(textFunc); }

            return drawer;
        }

        /// <summary>
        ///     Debug HUDが初期化済みか検証する。
        /// </summary>
        private static void EnsureInitialized()
        {
            if (!_isInitialized) { throw new NotInitializedException(typeof(HUD)); }
        }

        /// <summary>
        ///     既存HUDを破棄し、入力監視と遅延生成状態を初期化する。
        /// </summary>
        /// <param name="systemObjectFactory"> HUD用GameObjectの生成契約。 </param>
        /// <param name="toggleAction"> HUD表示を切り替えるInput Action。 </param>
        /// <param name="isDebugBuild"> 開発環境の場合はtrue。 </param>
        internal static void Initialize(
            ISystemObjectFactory systemObjectFactory,
            InputAction toggleAction,
            bool isDebugBuild)
        {
            Initialize(systemObjectFactory, toggleAction, isDebugBuild, new HUDViewModel());
        }

        /// <summary> ViewModelを注入してDebug HUDを初期化する。 </summary>
        internal static void Initialize(
            ISystemObjectFactory systemObjectFactory,
            InputAction toggleAction,
            bool isDebugBuild,
            HUDViewModel viewModel)
        {
            ResetRuntimeState();

            _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));

            if (isDebugBuild && systemObjectFactory == null)
            {
                ResetRuntimeState();
                throw new ArgumentNullException(nameof(systemObjectFactory));
            }

            _isInitialized = true;
            _isAvailable = isDebugBuild;
            PublishState();
            if (!_isAvailable) { return; }

            try
            {
                _systemObjectFactory = systemObjectFactory;
                _debugHUD = new LazyObject<HUDDrawer>(
                    CreateDebugHUD,
                    drawer => DestroyGameObject(drawer.gameObject));

                // Shortcutの監視だけは常駐させ、Drawerは表示要求まで生成しない。
                _shortcutListener = _systemObjectFactory.CreateComponent<HUDShortcutListener>(
                    nameof(HUDShortcutListener));
                _shortcutListener.Configure(toggleAction, Toggle);
                PublishState();
            }
            catch
            {
                ResetRuntimeState();
                throw;
            }
        }

        /// <summary> 現在の表示状態を反転する。 </summary>
        internal static void Toggle()
        {
            EnsureInitialized();
            if (!_isAvailable) { return; }

            if (IsVisible) { Hide(); }
            else { Show(); }
        }

        /// <summary>
        ///     生成済みHUD、入力監視、登録内容を解放する。
        /// </summary>
        internal static void ResetRuntimeState()
        {
            HUDViewModel viewModel = _viewModel;

            // Input Actionを先に停止し、遅延破棄の完了前に古いShortcutが発火することを防ぐ。
            if (_shortcutListener)
            {
                _shortcutListener.Shutdown();
                DestroyGameObject(_shortcutListener.gameObject);
            }

            _debugHUD?.Destroy();
            _extraTexts.Clear();

            _debugHUD = null;
            _isAvailable = false;
            _isInitialized = false;
            _shortcutListener = null;
            _systemObjectFactory = null;
            _viewModel = null;

            if (viewModel != null)
            {
                viewModel.SetState(default);
                viewModel.Dispose();
            }
        }

        /// <summary> 追加のテキストを登録し、指定時間の経過か中断で解除する。 </summary>
        /// <param name="text"> 一時表示する文字列。 </param>
        /// <param name="duration"> 表示を継続する秒数。 </param>
        /// <param name="color"> 文字へ適用する色。既定値の場合は色指定なし。 </param>
        /// <param name="token"> 表示待機を中断するためのトークン。 </param>
        private static async Awaitable ShowTemporaryTextAsync(
            string text,
            float duration,
            Color color,
            CancellationToken token)
        {
            EnsureInitialized();
            if (!_isAvailable) { return; }

            if (text == null) { throw new ArgumentNullException(nameof(text)); }

            if (duration < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(duration),
                    duration,
                    "表示時間は0秒以上で指定してください。");
            }

            if (color != default)
            {
                string colorHex = ColorUtility.ToHtmlStringRGB(color);
                text = $"<color=#{colorHex}>{text}</color>";
            }

            Func<string> textFunc = () => text;

            // 待機中だけ表示対象に含める。登録だけではHUDを自動表示しない。
            RegisterText(textFunc);

            try
            {
                await Awaitable.WaitForSecondsAsync(duration, token);
            }
            finally
            {
                // Shutdownと競合しても、解除処理から遅延Drawerを再生成しない。
                UnregisterText(textFunc);
            }
        }

        /// <summary> 追加テキストをFacadeと生成済みDrawerへ登録する。 </summary>
        /// <param name="textFunc"> 表示の更新ごとに評価する、表示文字列を返す処理。 </param>
        private static void RegisterText(Func<string> textFunc)
        {
            _extraTexts.Add(textFunc);
            if (_debugHUD.TryGetValue(out HUDDrawer drawer)) { drawer.Add(textFunc); }
            PublishState();
        }

        /// <summary> 追加テキストをFacadeと生成済みDrawerから解除する。 </summary>
        /// <param name="textFunc"> 解除する文字列生成処理。 </param>
        private static void UnregisterText(Func<string> textFunc)
        {
            _extraTexts.Remove(textFunc);
            if (_debugHUD != null && _debugHUD.TryGetValue(out HUDDrawer drawer))
            {
                drawer.Remove(textFunc);
            }

            PublishState();
        }

        /// <summary> 現在のFacade状態を表示用ViewModelへ反映する。 </summary>
        private static void PublishState()
        {
            _viewModel?.SetState(new HUDDto(
                _isInitialized,
                _isAvailable,
                IsVisible,
                _extraTexts.Count));
        }

        /// <summary> 実行環境に適した方法でGameObjectを破棄する。 </summary>
        /// <param name="target"> 破棄するGameObject。 </param>
        private static void DestroyGameObject(GameObject target)
        {
            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(target);
                return;
            }

            UnityEngine.Object.DestroyImmediate(target);
        }
#endif

        #endregion
    }
}
