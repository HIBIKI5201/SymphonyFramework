using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;

namespace SymphonyFramework.PartituraModule
{
    /// <summary>
    ///     Partituraの登録、解除、破棄の処理順を管理する。
    /// </summary>
    internal sealed class PartituraService
    {
        #region 外部向けAPI

        /// <summary>
        ///     RegistryとUnity所有境界を注入してServiceを生成する。
        /// </summary>
        /// <param name="registry"> 登録状態と待機callbackの所有者。 </param>
        /// <param name="host"> Unity上の所有処理を行う境界。 </param>
        internal PartituraService(
            PartituraRegistry registry,
            IHost host)
        {
            // 登録状態とUnity所有処理を同じServiceの生存期間へ固定する。
            _registry = registry
                ?? throw new ArgumentNullException(nameof(registry));
            _host = host
                ?? throw new ArgumentNullException(nameof(host));
        }

        /// <summary> 登録状態が確定したときに通知する。 </summary>
        internal event Action OnStateChanged;

        /// <summary>
        ///     指定payloadを登録する。
        /// </summary>
        /// <param name="serviceType"> 登録キーとして使用する型。 </param>
        /// <param name="instance"> 登録するpayload。 </param>
        /// <param name="lifetime"> 登録方式。 </param>
        /// <param name="disposeOnFailure"> 登録失敗時に候補を解放する場合はtrue。 </param>
        /// <returns> 登録できた場合はtrue。 </returns>
        internal bool Register(
            Type serviceType,
            object instance,
            LifetimeEnum lifetime,
            bool disposeOnFailure)
        {
            // nullと破棄済みの候補は所有も解放もできないため、登録処理へ渡さない。
            if (!_host.IsAlive(instance)) { return false; }

            // 破棄済みの登録が残っていると同じ型を二度と登録できないため、先に取り除く。
            bool removedDead = _registry.TryGet(serviceType, out RegistrationEntity existing)
                && !_host.IsAlive(existing.Instance)
                && _registry.TryRemove(existing);

            // 型が既に登録済みなら、指定された所有権方針に従って候補を解放する。
            if (!_registry.TryRegister(
                serviceType,
                instance,
                lifetime,
                out RegistrationEntity entity))
            {
                if (disposeOnFailure) { _host.DisposeInstance(instance); }

                return false;
            }

            // PersistentだけをHostの所有階層へ接続し、Sceneは元の階層を維持する。
            try
            {
                if (lifetime == LifetimeEnum.Persistent) { _host.Attach(instance); }
            }
            catch
            {
                // 接続に失敗した登録を残さず、候補の所有権も指定された方針で処理する。
                _registry.TryRemove(entity);
                if (removedDead) { NotifyStateChanged(); }
                if (disposeOnFailure) { _host.DisposeInstance(instance); }

                throw;
            }

            // 登録状態を表示側へ通知してから、今回の登録を待つcallbackを解放する。
            NotifyStateChanged();
            _registry.InvokeWaitingActions(serviceType, instance);
            return true;
        }

        /// <summary>
        ///     指定型の登録を解除する。
        /// </summary>
        /// <param name="serviceType"> 登録解除する型。 </param>
        /// <returns> 登録解除できた場合はtrue。 </returns>
        internal bool Unregister(Type serviceType)
        {
            // 所有階層の変更から再入されても二重に処理しないよう、登録を先に除去する。
            if (!_registry.TryRemove(serviceType, out RegistrationEntity entity)) { return false; }

            // payloadは破棄せず、所有階層から外すだけにする。
            try
            {
                _host.Detach(entity.Instance);
            }
            finally
            {
                NotifyStateChanged();
            }

            return true;
        }

        /// <summary>
        ///     指定型のpayloadを解放して登録を除去する。
        /// </summary>
        /// <param name="serviceType"> 破棄する登録型。 </param>
        /// <returns> 登録を除去できた場合はtrue。 </returns>
        internal bool Destroy(Type serviceType)
        {
            // 解放処理から再入されても二重に解放しないよう、登録を先に除去する。
            if (!_registry.TryRemove(serviceType, out RegistrationEntity entity)) { return false; }

            // 切り離しと解放のどちらが失敗しても、残りの後始末と通知は必ず行う。
            try
            {
                _host.Detach(entity.Instance);
            }
            finally
            {
                try
                {
                    _host.DisposeInstance(entity.Instance);
                }
                finally
                {
                    NotifyStateChanged();
                }
            }

            return true;
        }

        /// <summary>
        ///     破棄済みのUnity Objectが残っている登録をすべて除去する。
        /// </summary>
        /// <returns> 除去した件数。 </returns>
        internal int RemoveDeadRegistrations()
        {
            int removedCount = 0;
            foreach (RegistrationEntity entity in _registry.GetEntities())
            {
                if (_host.IsAlive(entity.Instance)) { continue; }

                if (_registry.TryRemove(entity)) { removedCount++; }
            }

            // まとめて1回の状態変更として通知する。
            if (removedCount > 0) { NotifyStateChanged(); }

            return removedCount;
        }

        /// <summary>
        ///     引数なしの登録待機callbackを追加する。
        /// </summary>
        /// <typeparam name="T"> 登録を待つサービス型。 </typeparam>
        /// <param name="action"> 登録後に実行するcallback。 </param>
        internal void RegisterWaitingAction<T>(Action action) =>
            _registry.RegisterWaitingAction<T>(action);

        /// <summary>
        ///     引数なしの登録待機callbackを解除する。
        /// </summary>
        /// <typeparam name="T"> 登録を待っていたサービス型。 </typeparam>
        /// <param name="action"> 解除するcallback。 </param>
        internal void UnregisterWaitingAction<T>(Action action) =>
            _registry.UnregisterWaitingAction<T>(action);

        /// <summary>
        ///     payload付き登録待機callbackを追加する。
        /// </summary>
        /// <typeparam name="T"> 登録を待つサービス型。 </typeparam>
        /// <param name="action"> 登録後に実行するcallback。 </param>
        internal void RegisterWaitingAction<T>(Action<T> action) =>
            _registry.RegisterWaitingAction(action);

        /// <summary>
        ///     payload付き登録待機callbackを解除する。
        /// </summary>
        /// <typeparam name="T"> 登録を待っていたサービス型。 </typeparam>
        /// <param name="action"> 解除するcallback。 </param>
        internal void UnregisterWaitingAction<T>(Action<T> action) =>
            _registry.UnregisterWaitingAction(action);

        /// <summary>
        ///     フレームワークの同期フェーズでの登録を保留する。
        /// </summary>
        /// <param name="serviceType"> 登録キーとして使用する型。 </param>
        /// <param name="instance"> 登録するpayload。 </param>
        /// <param name="lifetime"> 登録方式。 </param>
        /// <remarks> 実際の登録は<see cref="FlushPendingRegistrations"/>が行う。 </remarks>
        /// <exception cref="ArgumentNullException"> serviceTypeがnullの場合。 </exception>
        internal void EnqueuePendingRegistration(
            Type serviceType,
            object instance,
            LifetimeEnum lifetime)
        {
            // 反映時まで失敗を遅らせず、登録を依頼した側へ欠落を通知する。
            if (serviceType == null) { throw new ArgumentNullException(nameof(serviceType)); }

            _pendingRegistrations.Add((serviceType, instance, lifetime));
        }

        /// <summary>
        ///     未反映の保留登録を取り消す。
        /// </summary>
        /// <param name="serviceType"> 取り消す登録キー。 </param>
        /// <param name="instance"> 取り消す候補と同一か確認するインスタンス。 </param>
        /// <returns> 取り消せた場合はtrue。既に反映済みまたは該当が無い場合はfalse。 </returns>
        internal bool CancelPendingRegistration(Type serviceType, object instance)
        {
            for (int i = _pendingRegistrations.Count - 1; i >= 0; i--)
            {
                (Type type, object candidate, LifetimeEnum _) = _pendingRegistrations[i];
                if (type != serviceType || !ReferenceEquals(candidate, instance)) { continue; }

                _pendingRegistrations.RemoveAt(i);
                return true;
            }

            return false;
        }

        /// <summary>
        ///     保留中の登録をすべて反映する。
        /// </summary>
        /// <remarks>
        ///     <see cref="SymphonyFramework.Orchestrator.Orchestrator"/>がOnEnableとStartの間の同期フェーズから呼ぶ。
        ///     反映中に追加された保留は同じ回では処理せず、次回のFlushへ回す。
        ///     状態の変更は、全件を反映した後に1回だけ通知する。
        ///     1件が例外を投げても残りを反映し、最後に伝播する。
        /// </remarks>
        internal void FlushPendingRegistrations()
        {
            if (_pendingRegistrations.Count == 0) { return; }

            (Type type, object instance, LifetimeEnum lifetime)[] pending = _pendingRegistrations.ToArray();
            _pendingRegistrations.Clear();

            List<Exception> exceptions = null;
            _isBatching = true;
            try
            {
                foreach ((Type type, object instance, LifetimeEnum lifetime) in pending)
                {
                    try
                    {
                        // Flush前に破棄済みになった候補は、Registerが登録せずに読み飛ばす。
                        Register(type, instance, lifetime, disposeOnFailure: false);
                    }
                    catch (Exception exception)
                    {
                        exceptions ??= new List<Exception>();
                        exceptions.Add(exception);
                    }
                }
            }
            finally
            {
                _isBatching = false;
            }

            // 1件でも状態が変わっていれば、まとめて通知する。
            if (_hasBatchedChange)
            {
                _hasBatchedChange = false;
                NotifyStateChanged();
            }

            if (exceptions == null) { return; }

            // 元の例外の型とスタックトレースを保って呼び出し側へ返す。
            if (exceptions.Count == 1) { ExceptionDispatchInfo.Capture(exceptions[0]).Throw(); }

            throw new AggregateException(exceptions);
        }

        #endregion

        #region 内部処理

        private readonly PartituraRegistry _registry;
        private readonly IHost _host;
        private readonly List<(Type type, object instance, LifetimeEnum lifetime)> _pendingRegistrations = new();

        private bool _isBatching;
        private bool _hasBatchedChange;

        /// <summary>
        ///     状態の変更を通知する。まとめて反映している間は、終わるまで保留する。
        /// </summary>
        private void NotifyStateChanged()
        {
            if (_isBatching)
            {
                _hasBatchedChange = true;
                return;
            }

            OnStateChanged?.Invoke();
        }

        #endregion
    }
}
