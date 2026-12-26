using System;
using System.Collections.Generic;

namespace SymphonyFramework.PartituraModule
{
    /// <summary>
    ///     1つのサービス型の登録を待つcallbackを、型引数を隠して扱う境界。
    /// </summary>
    internal interface IWaitingBucket
    {
        #region 外部向けAPI

        /// <summary> 待機中のcallbackが無い場合はtrue。 </summary>
        bool IsEmpty { get; }

        /// <summary>
        ///     待機中のcallbackをすべて実行する。
        /// </summary>
        /// <param name="instance"> 登録されたpayload。 </param>
        /// <param name="exceptions"> callbackが投げた例外の追加先。例外が出るまではnullのまま渡せる。 </param>
        void Invoke(object instance, ref List<Exception> exceptions);

        #endregion
    }
}
