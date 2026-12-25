using System;

namespace SymphonyFramework.AttaccaModule
{
    /// <summary>
    ///     進捗を、受け取ったその場で処理へ渡す。
    /// </summary>
    /// <remarks> Progress{T}と違い、通知を後のフレームへ遅らせない。 </remarks>
    internal sealed class CallbackProgress : IProgress<float>
    {
        #region 外部向けAPI

        /// <summary>
        ///     進捗を受け取る処理を指定して生成する。
        /// </summary>
        /// <param name="report"> 進捗を受け取る処理。 </param>
        /// <exception cref="ArgumentNullException"> reportがnullの場合。 </exception>
        internal CallbackProgress(Action<float> report)
        {
            _report = report ?? throw new ArgumentNullException(nameof(report));
        }

        /// <summary>
        ///     進捗を中継する。
        /// </summary>
        /// <param name="value"> 0から1の範囲に正規化された進捗。 </param>
        public void Report(float value) => _report.Invoke(value);

        #endregion

        #region 内部処理

        private readonly Action<float> _report;

        #endregion
    }
}
