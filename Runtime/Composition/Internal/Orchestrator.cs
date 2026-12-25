using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using SymphonyFramework.SonorityModule;
using SymphonyFramework.Config;
using SymphonyFramework.Core;
using SymphonyFramework.Debugger;
using SymphonyFramework.FermataModule;
using SymphonyFramework.ManuscriptModule;
using SymphonyFramework.AttaccaModule;
using SymphonyFramework.PartituraModule;

using UnityEngine;
using UnityEngine.InputSystem;

using Logger = SymphonyFramework.Debugger.Logger;

namespace SymphonyFramework.Composition
{
    /// <summary>
    ///     SymphonyFrameworkの永続オブジェクトを管理するComposition Root。
    /// </summary>
    internal static class Orchestrator
    {
        #region 外部向けAPI

        /// <summary>
        ///     永続オブジェクトを生成し、各サブシステムを初期化する。
        /// </summary>
        /// <remarks>
        ///     Runtime初期化属性をこのComposition Rootだけに限定し、全サブシステムの順序と終了登録を一元管理する。
        /// </remarks>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void GameBeforeSceneLoaded()
        {
            // Domain Reload無効では前回のstatic状態が残るため、既存状態と永続オブジェクトを破棄してから再構築する。
            Shutdown();
            DestroySystemObject();
            _isShuttingDown = false;

            // Coreは下位アセンブリにありRuntimeのロガーを参照できない。中継口へ出力先を注入し、
            // Core層のログもフレームワーク共通の集約先（Editorのファイル出力）へ載せる。
            // **Shutdownでは解除しない。** Editor側も同じ中継口へ注入しており、Play Mode終了で
            // 解除すると、Edit Modeで動くEditorウィンドウのCoreログが集約先から外れる。
            // Editorでの解除はassembly reloadに合わせてPackageInitializerが行う。
            LogRelay.ExceptionHandler = exception => Logger.LogException(exception);

            try
            {
                ISystemObjectFactory systemObjectFactory = CreateSystemObject();

                // OnEnableとStartの間で実行するフレームワークの同期フェーズをPlayerLoopへ挿入する。
                // ここへ登録した処理は、その回のUpdate.ScriptRunBehaviourUpdate（Start呼び出しを含む）より必ず先に走る。
                LifecycleLoop.Install(RunFrameworkLifecycleTick);

                InitializeSubsystems(systemObjectFactory);

                // package-wideな終了通知をOrchestratorだけが購読し、全サブシステムを一括して逆順に終了する。
                _destroyRegistration =
                    _systemObject.destroyCancellationToken.Register(Shutdown);

                // 起動時の一時オブジェクトを初期シーン処理の前に回収する。
                GC.Collect();
            }
            catch
            {
                // 初期化途中の失敗でも、成功済みサブシステムと永続オブジェクトを残さない。
                Shutdown();
                DestroySystemObject();
                throw;
            }
        }

        /// <summary>
        ///     初期シーンのロード後にシーン管理を開始する。
        /// </summary>
        /// <remarks>
        ///     Runtime初期化属性をこのComposition Rootだけに限定し、シーン管理の開始順を一元管理する。
        /// </remarks>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void GameAfterSceneLoaded()
        {
            // セットアップでAttaccaを無効にした場合は、初期シーン処理を行わない。
            if (!Attacca.IsInitialized) { return; }

            // InspectorとProject Settingsで構成された内部設定を、初期シーンの準備完了後に適用する。
            SceneLoadConfig config =
                ConfigProvider.GetConfig<SceneLoadConfig>();

            // Runtime初期化コールバックは同期入口のため待てない。失敗の記録と中断は渡した先で完結する。
            _ = RunInitialSceneLoadAsync(config, _systemObject.destroyCancellationToken);
        }

        #endregion

        #region 内部処理

        private static readonly List<Action> _resetActions = new();
        private static readonly List<Action> _frameworkTickActions = new();

        private static CancellationTokenRegistration _destroyRegistration;
        private static bool _isShuttingDown;
        private static LifetimeComponent _systemObject;

        /// <summary>
        ///     全サブシステムの寿命を担う永続オブジェクトを生成する。
        /// </summary>
        /// <returns> 永続オブジェクトの子としてシステムオブジェクトを生成するFactory。 </returns>
        private static ISystemObjectFactory CreateSystemObject()
        {
            // 全サブシステムの終了を1つのUnityライフタイムへ集約する。
            GameObject systemGameObject = new(nameof(Orchestrator));
            _systemObject = systemGameObject.AddComponent<LifetimeComponent>();
            UnityEngine.Object.DontDestroyOnLoad(systemGameObject);
            return new SystemObjectFactory(systemGameObject.transform);
        }

        /// <summary>
        ///     セットアップで選択したモジュールを、起動契約の順に初期化する。
        /// </summary>
        /// <param name="systemObjectFactory"> システムオブジェクトの生成契約。 </param>
        private static void InitializeSubsystems(ISystemObjectFactory systemObjectFactory)
        {
            // 設定が無い場合は全モジュールを有効として扱う。
            FeatureSelection features =
                FeatureSelection.FromConfig(ConfigProvider.GetConfig<FeatureConfig>());

            // Save → Pause → Service → Scene → Audio → HUDの起動契約を保ち、途中失敗時も成功済み処理を逆順で戻せるようにする。
            if (features.IsEnabled(FeatureKindEnum.Manuscript))
            {
                ManuscriptInitializer.Initialize(ResolveSaveDataLoader);
                RecordInitializedSubsystem(Manuscript.ResetRuntimeState);
            }

            if (features.IsEnabled(FeatureKindEnum.Fermata))
            {
                Fermata.Initialize();
                RecordInitializedSubsystem(Fermata.ResetRuntimeState);
            }

            if (features.IsEnabled(FeatureKindEnum.Partitura)) { InitializePartitura(systemObjectFactory); }

            if (features.IsEnabled(FeatureKindEnum.Attacca))
            {
                Attacca.Initialize();
                RecordInitializedSubsystem(Attacca.ResetRuntimeState);
            }

            if (features.IsEnabled(FeatureKindEnum.Sonority))
            {
                Sonority.Initialize(
                    ConfigProvider.GetConfig<AudioConfig>(),
                    systemObjectFactory);
                RecordInitializedSubsystem(Sonority.ResetRuntimeState);
            }

#if UNITY_EDITOR || DEVELOPMENT_BUILD || SymphonyDebug
            if (features.IsEnabled(FeatureKindEnum.DebugHUD)) { InitializeDebugHUD(systemObjectFactory); }
#endif
        }

        /// <summary>
        ///     Partituraと、Startの直前に行う登録の反映を初期化する。
        /// </summary>
        /// <param name="systemObjectFactory"> システムオブジェクトの生成契約。 </param>
        private static void InitializePartitura(ISystemObjectFactory systemObjectFactory)
        {
            HostComponent serviceHost =
                systemObjectFactory.CreateComponent<HostComponent>(nameof(HostComponent));
            Partitura.Initialize(serviceHost);
            RecordInitializedSubsystem(Partitura.ResetRuntimeState);
            RecordFrameworkTick(Partitura.FlushPendingRegistrations);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD || SymphonyDebug
        /// <summary>
        ///     Debug HUDを初期化する。
        /// </summary>
        /// <param name="systemObjectFactory"> システムオブジェクトの生成契約。 </param>
        private static void InitializeDebugHUD(ISystemObjectFactory systemObjectFactory)
        {
            // Configから受け取る複製は、HUDが自分用に複製し終えるまでここで所有する。
            DebugHUDConfig config = ConfigProvider.GetConfig<DebugHUDConfig>();
            using InputAction toggleAction = config ? config.CreateToggleAction() : null;

            HUD.Initialize(
                systemObjectFactory,
                toggleAction,
                Debug.isDebugBuild || Logger.IsDebugEnvironment,
                new HUDViewModel());
            RecordInitializedSubsystem(HUD.ResetRuntimeState);
        }
#endif

        /// <summary>
        ///     初期シーンの処理を完了まで見届け、失敗を記録する。
        /// </summary>
        /// <param name="config"> 起動時のシーン整理とロードの設定。 </param>
        /// <param name="token"> Frameworkの終了で中断するトークン。 </param>
        private static async Task RunInitialSceneLoadAsync(
            SceneLoadConfig config,
            CancellationToken token)
        {
            try
            {
                await Attacca.AfterSceneLoad(config, token);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                // Play Modeやアプリの終了による中断は失敗ではない。
            }
            catch (Exception exception)
            {
                Logger.LogException(exception);
            }
        }

        /// <summary>
        ///     現在のConfigからセーブデータローダーを解決する。
        /// </summary>
        /// <returns> Configで選択されたローダー。未設定の場合は既定のローダー。 </returns>
        private static LoaderStrategy ResolveSaveDataLoader()
        {
            // 利用側コードへinternalなConfigを公開せず、InspectorとProject Settingsの選択結果だけを解決する。
            SaveDataConfig config =
                ConfigProvider.GetConfig<SaveDataConfig>();

            // ConfigまたはLoaderが未設定の場合も、既定実装で初期化を継続する。
            return config?.Loader ?? new JsonUtilityLoaderStrategy();
        }

        /// <summary>
        ///     初期化済みサブシステムの終了処理を構築順に記録する。
        /// </summary>
        /// <param name="resetAction"> サブシステムの終了処理。 </param>
        private static void RecordInitializedSubsystem(Action resetAction)
        {
            // 後から逆順に辿ることで、利用側を依存先より先に解放できるよう構築順を保持する。
            _resetActions.Add(resetAction);
        }

        /// <summary>
        ///     OnEnableとStartの間で毎フレーム実行する処理を登録順に記録する。
        /// </summary>
        /// <param name="tickAction"> Start呼び出しの直前に実行する処理。 </param>
        private static void RecordFrameworkTick(Action tickAction)
        {
            _frameworkTickActions.Add(tickAction);
        }

        /// <summary>
        ///     登録済みの同期フェーズ処理を順に実行する。
        /// </summary>
        /// <remarks>
        ///     <see cref="LifecycleLoop"/>からUpdate.ScriptRunBehaviourUpdateの直前に呼ばれる。
        /// </remarks>
        private static void RunFrameworkLifecycleTick()
        {
            // 1件の失敗で残りの同期処理を止めない。Shutdownの逆順解放と同じ例外集約方針にする。
            for (int i = 0; i < _frameworkTickActions.Count; i++)
            {
                try
                {
                    _frameworkTickActions[i]();
                }
                catch (Exception exception)
                {
                    Logger.LogException(exception);
                }
            }
        }

        /// <summary>
        ///     初期化済みサブシステムを構築順の逆順で解放する。
        /// </summary>
        private static void Shutdown()
        {
            // 終了通知の重複や終了処理からの再入では、同じサブシステムを二重に解放しない。
            if (_isShuttingDown) { return; }

            _isShuttingDown = true;

            // 同期フェーズを先に取り除き、解放処理の途中でフレームワークのtickが割り込まないようにする。
            List<Exception> exceptions = RunShutdownActions(LifecycleLoop.Uninstall, _resetActions);
            _frameworkTickActions.Clear();
            _resetActions.Clear();
            ConfigProvider.ClearCache();

            // 終了通知の購読を解除し、Domain Reload無効でも次回Play Modeへ登録を持ち越さない。
            try
            {
                _destroyRegistration.Dispose();
            }
            catch (Exception exception)
            {
                // 購読解除の失敗も他の終了例外と同じ集約へ含める。
                exceptions ??= new List<Exception>();
                exceptions.Add(exception);
            }
            finally
            {
                // Disposeの成否にかかわらず、次回初期化が古い登録を参照しない状態へ戻す。
                _destroyRegistration = default;
            }

            // すべての終了処理を試した後に、発生した例外を1件のログへ集約する。
            if (exceptions != null)
            {
                Logger.LogException(new AggregateException(
                    $"[{nameof(Orchestrator)}] サブシステムの終了処理で例外が発生しました。",
                    exceptions));
            }

        }

        /// <summary>
        ///     同期フェーズの取り外しと、構築順の逆順での解放を、途中の失敗で止めずに実行する。
        /// </summary>
        /// <param name="uninstallLoop"> 最初に実行する、同期フェーズの取り外し。 </param>
        /// <param name="resetActions"> 構築順に並んだ解放処理。 </param>
        /// <returns> 発生した例外。無ければnull。 </returns>
        internal static List<Exception> RunShutdownActions(
            Action uninstallLoop,
            IReadOnlyList<Action> resetActions)
        {
            List<Exception> exceptions = null;
            RunAndCollect(uninstallLoop, ref exceptions);

            // 構築時の依存関係を壊さないよう、初期化に成功した順序の逆から解放する。
            for (int i = resetActions.Count - 1; i >= 0; i--) { RunAndCollect(resetActions[i], ref exceptions); }

            return exceptions;
        }

        /// <summary>
        ///     処理を実行し、送出された例外を一覧へ加える。
        /// </summary>
        /// <param name="action"> 実行する処理。 </param>
        /// <param name="exceptions"> 例外の追加先。最初の例外で生成する。 </param>
        private static void RunAndCollect(Action action, ref List<Exception> exceptions)
        {
            try
            {
                action();
            }
            catch (Exception exception)
            {
                exceptions ??= new List<Exception>();
                exceptions.Add(exception);
            }
        }

        /// <summary>
        ///     既存のOrchestrator用GameObjectを破棄する。
        /// </summary>
        private static void DestroySystemObject()
        {
            // Domain Reload無効で前回の永続オブジェクトが残っている場合だけ破棄する。
            if (_systemObject) { UnityEngine.Object.Destroy(_systemObject.gameObject); }

            // Unityの遅延破棄完了前でも、static参照を次回Play Modeへ持ち越さない。
            _systemObject = null;
        }

        #endregion
    }
}
