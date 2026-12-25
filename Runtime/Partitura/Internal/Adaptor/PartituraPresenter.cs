using System;

namespace SymphonyFramework.PartituraModule
{
    /// <summary>
    ///     PartituraServiceの状態変更と、表示に必要な更新値をViewへ渡す。
    /// </summary>
    /// <remarks>
    ///     ViewがApplicationを直接参照しないための境界。監視を始めるまでServiceを購読しない。
    /// </remarks>
    internal sealed class PartituraPresenter
    {
        #region 外部向けAPI

        /// <summary>
        ///     状態変更元と読み取り元を指定して生成する。
        /// </summary>
        /// <param name="service"> 状態変更eventを発行するService。 </param>
        /// <param name="query"> 更新値を生成するQuery。 </param>
        internal PartituraPresenter(
            PartituraService service,
            PartituraQuery query)
        {
            _service = service ?? throw new ArgumentNullException(nameof(service));
            _query = query ?? throw new ArgumentNullException(nameof(query));
        }

        /// <summary>
        ///     状態変更の監視を始める。
        /// </summary>
        /// <param name="handler"> 状態が変わるたびに呼ぶ処理。 </param>
        internal void StartObserving(Action handler) => _service.OnStateChanged += handler;

        /// <summary>
        ///     状態変更の監視を終える。
        /// </summary>
        /// <param name="handler"> 監視の開始時に渡した処理。 </param>
        internal void StopObserving(Action handler) => _service.OnStateChanged -= handler;

        /// <summary>
        ///     現在の登録を1件ずつ渡す。
        /// </summary>
        /// <param name="handler"> 更新値を受け取る処理。 </param>
        internal void PushDtos(PartituraDtoHandler handler) => _query.PushDtos(handler);

        #endregion

        #region 内部処理

        private readonly PartituraService _service;
        private readonly PartituraQuery _query;

        #endregion
    }
}
