using System;
using System.Collections.Generic;

namespace SymphonyFramework.PartituraModule
{
    /// <summary>
    ///     1つのサービス型の登録を待つcallbackを、型を保ったまま保持する。
    /// </summary>
    /// <remarks>
    ///     スレッド間の排他は、所有する <see cref="PartituraRegistry" /> が行う。
    /// </remarks>
    /// <typeparam name="T"> 登録を待つサービス型。 </typeparam>
    internal sealed class WaitingBucket<T> : IWaitingBucket
    {
        #region 外部向けAPI

        /// <inheritdoc />
        public bool IsEmpty => _actions.Count == 0 && _actionsWithInstance.Count == 0;

        /// <summary>
        ///     引数なしのcallbackを追加する。
        /// </summary>
        /// <param name="action"> 追加するcallback。 </param>
        internal void Add(Action action) => _actions.Add(action);

        /// <summary>
        ///     payloadを受け取るcallbackを追加する。
        /// </summary>
        /// <param name="action"> 追加するcallback。 </param>
        internal void Add(Action<T> action) => _actionsWithInstance.Add(action);

        /// <summary>
        ///     引数なしのcallbackを1件取り除く。
        /// </summary>
        /// <param name="action"> 取り除くcallback。 </param>
        internal void Remove(Action action) => RemoveLast(_actions, action);

        /// <summary>
        ///     payloadを受け取るcallbackを1件取り除く。
        /// </summary>
        /// <param name="action"> 取り除くcallback。 </param>
        internal void Remove(Action<T> action) => RemoveLast(_actionsWithInstance, action);

        /// <inheritdoc />
        public void Invoke(object instance, ref List<Exception> exceptions)
        {
            // 1件の失敗で残りの待機を止めると、GetAsyncが期限切れまで戻らなくなる。
            foreach (Action action in _actions)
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

            // 登録時に型を検証済みのため、ここでは1回だけ変換して全件へ渡す。
            T typedInstance = (T)instance;
            foreach (Action<T> action in _actionsWithInstance)
            {
                try
                {
                    action(typedInstance);
                }
                catch (Exception exception)
                {
                    exceptions ??= new List<Exception>();
                    exceptions.Add(exception);
                }
            }
        }

        #endregion

        #region 内部処理

        private readonly List<Action> _actions = new();
        private readonly List<Action<T>> _actionsWithInstance = new();

        /// <summary>
        ///     同じcallbackのうち、最後に追加された1件を取り除く。
        /// </summary>
        /// <typeparam name="TAction"> callbackの型。 </typeparam>
        /// <param name="actions"> 対象の一覧。 </param>
        /// <param name="action"> 取り除くcallback。 </param>
        private static void RemoveLast<TAction>(List<TAction> actions, TAction action)
        {
            int index = actions.LastIndexOf(action);
            if (index >= 0) { actions.RemoveAt(index); }
        }

        #endregion
    }
}
