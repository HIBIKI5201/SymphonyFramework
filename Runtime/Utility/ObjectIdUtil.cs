using UnityEngine;

namespace SymphonyFramework.Utility
{
    /// <summary>
    ///     Unity オブジェクトの識別子に関するユーティリティクラス。
    /// </summary>
    /// <remarks>
    ///     Unity 6.4 以降は <c>Object.GetInstanceID()</c> が廃止され、識別子が 64bit の EntityId へ変わった。
    ///     バージョンごとの違いをここに閉じ込め、利用側は Unity に依存しない <see cref="ulong" /> で比較する。
    /// </remarks>
    public static class ObjectIdUtil
    {
        #region 外部向けAPI

        /// <summary>
        ///     オブジェクトの識別子を返す。
        /// </summary>
        /// <param name="obj"> 識別子を取得するオブジェクト。 </param>
        /// <returns> 同じセッション中に同じオブジェクトを指す限り等しい値。null なら 0。 </returns>
        /// <remarks>
        ///     保存して次回起動時に使う値ではない。比較や辞書のキーに使う。
        /// </remarks>
        public static ulong GetObjectId(this Object obj)
        {
            // 破棄済みも含めて、参照がないものは識別子を持たない扱いにする。
            if (ReferenceEquals(obj, null)) { return 0UL; }

#if UNITY_6000_4_OR_NEWER
            return EntityId.ToULong(obj.GetEntityId());
#else
            // 負の InstanceID も別の値になるよう、符号拡張したまま 64bit へ広げる。
            return unchecked((ulong)obj.GetInstanceID());
#endif
        }

        #endregion
    }
}
