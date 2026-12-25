using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;

namespace SymphonyFramework.PartituraModule
{
    /// <summary>
    ///     型をキーにService Registration Entityと登録待機callbackを所有する。
    /// </summary>
    /// <remarks>
    ///     待機のキャンセルはメインスレッド以外からも届くため、一覧の読み書きを1つのlockで保護する。
    ///     callbackは再入とデッドロックを避けるため、必ずlockの外で呼ぶ。
    /// </remarks>
    internal sealed class PartituraRegistry
    {
        #region 外部向けAPI

        /// <summary>
        ///     登録Entityの一覧を複製して返す。
        /// </summary>
        /// <returns> 呼び出し時点の登録Entity。以後の登録と解除の影響を受けない。 </returns>
        internal RegistrationEntity[] GetEntities()
        {
            lock (_lock)
            {
                RegistrationEntity[] entities = new RegistrationEntity[_entities.Count];
                _entities.Values.CopyTo(entities, 0);
                return entities;
            }
        }

        /// <summary>
        ///     型とpayloadを重複なしで登録する。
        /// </summary>
        /// <param name="serviceType"> 登録キーとして使用する型。 </param>
        /// <param name="instance"> 登録するpayload。 </param>
        /// <param name="lifetime"> 登録方式。 </param>
        /// <param name="entity"> 登録できたEntity。 </param>
        /// <returns> 登録できた場合はtrue。 </returns>
        internal bool TryRegister(
            Type serviceType,
            object instance,
            LifetimeEnum lifetime,
            out RegistrationEntity entity)
        {
            lock (_lock)
            {
                // 同じ型の既存登録を上書きすると所有権が曖昧になるため、新しい候補を拒否する。
                if (_entities.ContainsKey(serviceType))
                {
                    entity = null;
                    return false;
                }

                // Entityの生成後に一覧へ追加し、成功時だけ呼び出し側へ同じEntityを返す。
                entity = new RegistrationEntity(
                    serviceType,
                    instance,
                    lifetime);
                _entities.Add(serviceType, entity);
                return true;
            }
        }

        /// <summary>
        ///     指定型のEntityを取得する。
        /// </summary>
        /// <param name="serviceType"> 検索する登録キー。 </param>
        /// <param name="entity"> 取得できたEntity。 </param>
        /// <returns> 登録中のEntityを取得できた場合はtrue。 </returns>
        internal bool TryGet(
            Type serviceType,
            out RegistrationEntity entity)
        {
            lock (_lock) { return _entities.TryGetValue(serviceType, out entity); }
        }

        /// <summary>
        ///     指定型が登録済みか判定する。
        /// </summary>
        /// <param name="serviceType"> 検索する登録キー。 </param>
        /// <returns> 登録済みの場合はtrue。 </returns>
        internal bool Contains(Type serviceType) =>
            TryGet(serviceType, out _);

        /// <summary>
        ///     指定型のEntityを登録解除してRegistryから除去する。
        /// </summary>
        /// <param name="serviceType"> 除去する登録キー。 </param>
        /// <param name="entity"> 除去できたEntity。 </param>
        /// <returns> 除去できた場合はtrue。 </returns>
        internal bool TryRemove(
            Type serviceType,
            out RegistrationEntity entity)
        {
            lock (_lock)
            {
                // 登録が無い型ではEntityの状態を変更せず、除去失敗を返す。
                if (!_entities.Remove(serviceType, out entity)) { return false; }

                // 一覧から除外した後にEntityも解除済みへ遷移させる。
                entity.Unregister();
                return true;
            }
        }

        /// <summary>
        ///     指定したEntityが現在の登録と同じ場合だけ、登録解除してRegistryから除去する。
        /// </summary>
        /// <param name="entity"> 除去するEntity。 </param>
        /// <returns> 除去できた場合はtrue。別のEntityへ入れ替わっている場合はfalse。 </returns>
        internal bool TryRemove(RegistrationEntity entity)
        {
            lock (_lock)
            {
                // 確認から除去までの間に登録し直された別のEntityを、誤って除去しない。
                if (!_entities.TryGetValue(entity.ServiceType, out RegistrationEntity current)
                    || !ReferenceEquals(current, entity))
                {
                    return false;
                }

                _entities.Remove(entity.ServiceType);
                entity.Unregister();
                return true;
            }
        }

        /// <summary>
        ///     指定型の登録後に実行するcallbackを追加する。
        /// </summary>
        /// <typeparam name="T"> 登録を待つサービス型。 </typeparam>
        /// <param name="action"> 登録成功時に実行するcallback。 </param>
        internal void RegisterWaitingAction<T>(Action action)
        {
            lock (_lock) { GetOrAddBucket<T>().Add(action); }
        }

        /// <summary>
        ///     指定した引数なし登録待機callbackを解除する。
        /// </summary>
        /// <typeparam name="T"> 登録を待っていたサービス型。 </typeparam>
        /// <param name="action"> 解除するcallback。 </param>
        internal void UnregisterWaitingAction<T>(Action action)
        {
            lock (_lock)
            {
                // 対象型に待機が無い場合は、解除済みとして何もしない。
                if (!TryGetBucket(out WaitingBucket<T> bucket)) { return; }

                bucket.Remove(action);
                RemoveBucketIfEmpty<T>(bucket);
            }
        }

        /// <summary>
        ///     指定型のpayloadを受け取る登録待機callbackを追加する。
        /// </summary>
        /// <typeparam name="T"> 登録を待つサービス型。 </typeparam>
        /// <param name="action"> 登録payloadを受け取るcallback。 </param>
        internal void RegisterWaitingAction<T>(Action<T> action)
        {
            lock (_lock) { GetOrAddBucket<T>().Add(action); }
        }

        /// <summary>
        ///     指定したpayload付き登録待機callbackを解除する。
        /// </summary>
        /// <typeparam name="T"> 登録を待っていたサービス型。 </typeparam>
        /// <param name="action"> 解除するcallback。 </param>
        internal void UnregisterWaitingAction<T>(Action<T> action)
        {
            lock (_lock)
            {
                // 対象型に待機が無い場合は、解除済みとして何もしない。
                if (!TryGetBucket(out WaitingBucket<T> bucket)) { return; }

                bucket.Remove(action);
                RemoveBucketIfEmpty<T>(bucket);
            }
        }

        /// <summary>
        ///     指定型の登録待機callbackを1回だけ実行する。
        /// </summary>
        /// <param name="serviceType"> 登録されたサービス型。 </param>
        /// <param name="instance"> 登録されたpayload。 </param>
        /// <remarks>
        ///     1件が例外を投げても残りを実行し、全件の実行後に伝播する。
        ///     例外が1件ならそのまま、複数なら <see cref="AggregateException" /> にまとめる。
        /// </remarks>
        internal void InvokeWaitingActions(Type serviceType, object instance)
        {
            IWaitingBucket bucket;

            // 再入や次回登録で同じcallbackを再実行しないよう、呼び出す前に一覧から除去する。
            // 除去した後は他から参照されないため、lockの外で列挙できる。
            lock (_lock)
            {
                if (!_waitingBuckets.Remove(serviceType, out bucket)) { return; }
            }

            List<Exception> exceptions = null;
            bucket.Invoke(instance, ref exceptions);
            if (exceptions == null) { return; }

            // 元の例外の型とスタックトレースを保って呼び出し側へ返す。
            if (exceptions.Count == 1) { ExceptionDispatchInfo.Capture(exceptions[0]).Throw(); }

            throw new AggregateException(exceptions);
        }

        /// <summary>
        ///     登録Entityと未実行の待機callbackをすべて消去する。
        /// </summary>
        internal void Clear()
        {
            lock (_lock)
            {
                // 外部に残ったEntity参照からも解除済みと分かるよう、一覧を空にする前に状態を遷移させる。
                foreach (RegistrationEntity entity in _entities.Values) { entity.Unregister(); }

                // ランタイム状態を次回初期化へ持ち越さないよう、登録と待機をまとめて消去する。
                _entities.Clear();
                _waitingBuckets.Clear();
            }
        }

        #endregion

        #region 内部処理

        private readonly object _lock = new();
        private readonly Dictionary<Type, RegistrationEntity> _entities = new();
        private readonly Dictionary<Type, IWaitingBucket> _waitingBuckets = new();

        /// <summary>
        ///     指定型の待機一覧を取得し、無ければ作る。
        /// </summary>
        /// <typeparam name="T"> 登録を待つサービス型。 </typeparam>
        /// <returns> 指定型の待機一覧。 </returns>
        /// <remarks> lockを取得した状態で呼ぶ。 </remarks>
        private WaitingBucket<T> GetOrAddBucket<T>()
        {
            if (TryGetBucket(out WaitingBucket<T> bucket)) { return bucket; }

            bucket = new WaitingBucket<T>();
            _waitingBuckets.Add(typeof(T), bucket);
            return bucket;
        }

        /// <summary>
        ///     指定型の待機一覧を取得する。
        /// </summary>
        /// <typeparam name="T"> 登録を待つサービス型。 </typeparam>
        /// <param name="bucket"> 取得できた待機一覧。 </param>
        /// <returns> 待機一覧がある場合はtrue。 </returns>
        /// <remarks> lockを取得した状態で呼ぶ。 </remarks>
        private bool TryGetBucket<T>(out WaitingBucket<T> bucket)
        {
            // キーと型引数は追加時に必ず一致させているため、変換は失敗しない。
            bucket = _waitingBuckets.TryGetValue(typeof(T), out IWaitingBucket found)
                ? (WaitingBucket<T>)found
                : null;
            return bucket != null;
        }

        /// <summary>
        ///     空になった待機一覧をRegistryから除去する。
        /// </summary>
        /// <typeparam name="T"> 登録を待っていたサービス型。 </typeparam>
        /// <param name="bucket"> 確認する待機一覧。 </param>
        /// <remarks> lockを取得した状態で呼ぶ。 </remarks>
        private void RemoveBucketIfEmpty<T>(WaitingBucket<T> bucket)
        {
            if (bucket.IsEmpty) { _waitingBuckets.Remove(typeof(T)); }
        }

        #endregion
    }
}
