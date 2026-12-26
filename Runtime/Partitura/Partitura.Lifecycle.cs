using System;

using SymphonyFramework.Exceptions;

using UnityEngine.SceneManagement;

namespace SymphonyFramework.PartituraModule
{
    // Compositionからの初期化と解放、同期フェーズでの登録の反映を行う部分。
    public static partial class Partitura
    {
        #region 内部処理

        /// <summary> Partituraが初期化済みかどうか。 </summary>
        internal static bool IsInitialized =>
            _service != null
            && _registry != null
            && _query != null
            && _viewModel != null
            && _host != null;

        /// <summary> Compositionが生成した表示用ViewModel。 </summary>
        internal static PartituraViewModel CurrentViewModel => _viewModel;

        private static HostComponent _host;
        private static PartituraRegistry _registry;
        private static PartituraService _service;
        private static PartituraQuery _query;
        private static PartituraViewModel _viewModel;

        /// <summary>
        ///     フレームワークの同期フェーズでの登録を保留する。
        /// </summary>
        /// <param name="type"> 登録キーとして使用する実行時型。 </param>
        /// <param name="instance"> 登録するpayload。 </param>
        /// <param name="lifetime"> 登録方式。 </param>
        /// <remarks>
        ///     <see cref="Component"/>の自動登録専用の入口。実際の登録は
        ///     <see cref="FlushPendingRegistrations"/>がOnEnableとStartの間の同期フェーズで行う。
        /// </remarks>
        /// <exception cref="NotInitializedException"> Compositionが未構築の場合。 </exception>
        internal static void EnqueueAutoRegistration(Type type, object instance, LifetimeEnum lifetime)
        {
            // 登録系の未初期化は例外のまま扱う既存方針（Register等）に合わせる。
            EnsureInitialized();
            _service.EnqueuePendingRegistration(type, instance, lifetime);
        }

        /// <summary>
        ///     未反映の保留登録を取り消す。
        /// </summary>
        /// <param name="type"> 取り消す登録キー。 </param>
        /// <param name="instance"> 取り消す候補と同一か確認するインスタンス。 </param>
        /// <remarks> 未初期化の場合は何も保留されていないものとしてfalseを返す。 </remarks>
        /// <returns> 取り消せた場合はtrue。 </returns>
        internal static bool CancelPendingRegistration(Type type, object instance)
        {
            if (!IsInitialized) { return false; }

            return _service.CancelPendingRegistration(type, instance);
        }

        /// <summary>
        ///     保留中の登録をすべて反映する。
        /// </summary>
        /// <remarks>
        ///     未初期化の場合は何もしない。Orchestratorが同期フェーズから毎フレーム複数回呼ぶため、
        ///     未初期化を例外にすると終了処理後の呼び出しで毎回例外を出すことになる。
        /// </remarks>
        internal static void FlushPendingRegistrations()
        {
            if (!IsInitialized) { return; }

            _service.FlushPendingRegistrations();
        }

        /// <summary>
        ///     Compositionが生成した所有先を使用してPartituraの状態を初期化する。
        /// </summary>
        /// <param name="host"> Persistent登録のComponentの所有と解放を行うHost。 </param>
        internal static void Initialize(HostComponent host)
        {
            // 不完全なCompositionを作らないよう、所有先の欠落を初期化前に拒否する。
            if (host == null) { throw new ArgumentNullException(nameof(host)); }

            // Domain Reloadなしでも前回状態を残さないよう、既存状態を破棄してから再構築する。
            ResetRuntimeState();
            _host = host;
            _registry = new PartituraRegistry();
            _service = new PartituraService(_registry, host);
            _query = new PartituraQuery(_registry);
            _viewModel = new PartituraViewModel(new PartituraPresenter(_service, _query));

            // シーンと一緒に破棄された登録を残さないよう、アンロードのたびに掃除する。
            SceneManager.sceneUnloaded += SceneUnloadedHandler;
        }

        /// <summary>
        ///     登録状態を消去してPartituraを未初期化状態へ戻す。
        /// </summary>
        internal static void ResetRuntimeState()
        {
            SceneManager.sceneUnloaded -= SceneUnloadedHandler;

            // 通知経路、登録状態、Unity上の所有先の順で外部との接続を閉じる。
            _viewModel?.Dispose();
            _registry?.Clear();
            _host?.DisposeHost();

            // Domain Reloadなしの次回初期化が古い参照を再利用しないよう、Composition参照をすべて切る。
            _viewModel = null;
            _query = null;
            _service = null;
            _registry = null;
            _host = null;
        }

        /// <summary>
        ///     アンロードされたシーンと一緒に破棄された登録を取り除く。
        /// </summary>
        /// <param name="scene"> アンロードされたシーン。 </param>
        private static void SceneUnloadedHandler(Scene scene) => _service?.RemoveDeadRegistrations();

        /// <summary>
        ///     Partituraが利用可能な状態か検証する。
        /// </summary>
        private static void EnsureInitialized()
        {
            // Compositionの一部でも欠けている場合は、部分初期化状態で処理を続けない。
            if (!IsInitialized) { throw new NotInitializedException(typeof(Partitura)); }
        }

        #endregion
    }
}
