using System;

namespace SymphonyFramework.ManuscriptModule
{
    /// <summary>
    ///     セーブデータ登録の表示用更新値を表す。
    /// </summary>
    internal readonly struct ManuscriptDto : IEquatable<ManuscriptDto>
    {
        #region 外部向けAPI

        /// <summary>
        ///     表示に必要な値を指定して生成する。
        /// </summary>
        /// <param name="dataType"> 対象のセーブデータ型。 </param>
        /// <param name="dataTypeName"> 表示用の型名。 </param>
        /// <param name="saveDate"> 最終保存日時。未保存の場合はnull。 </param>
        /// <param name="isLoaded"> 永続化データを読み込み済みかどうか。 </param>
        internal ManuscriptDto(
            Type dataType,
            string dataTypeName,
            string saveDate,
            bool isLoaded)
        {
            // 表示と比較に使う値を同じ不変スナップショットへ固定する。
            DataType = dataType;
            DataTypeName = dataTypeName;
            SaveDate = saveDate;
            IsLoaded = isLoaded;
        }

        /// <summary> 対象のセーブデータ型。 </summary>
        /// <remarks> Editorが選択行を操作するため、型そのものを保持する。 </remarks>
        internal Type DataType { get; }

        /// <summary> 表示用の型名。 </summary>
        internal string DataTypeName { get; }

        /// <summary> 最終保存日時。 </summary>
        internal string SaveDate { get; }

        /// <summary> 永続化データを読み込み済みかどうか。 </summary>
        internal bool IsLoaded { get; }

        /// <summary>
        ///     表示値が等しいか判定する。
        /// </summary>
        /// <param name="other"> 比較対象。 </param>
        /// <returns> 全ての表示値が等しい場合はtrue。 </returns>
        public bool Equals(ManuscriptDto other)
        {
            // 表示更新の要否を判定できるよう、表示に影響する全値を比較する。
            return DataType == other.DataType
                && string.Equals(DataTypeName, other.DataTypeName, StringComparison.Ordinal)
                && string.Equals(SaveDate, other.SaveDate, StringComparison.Ordinal)
                && IsLoaded == other.IsLoaded;
        }

        /// <summary>
        ///     表示値が等しいか判定する。
        /// </summary>
        /// <param name="obj"> 比較対象。 </param>
        /// <returns> 同じ型で全ての表示値が等しい場合はtrue。 </returns>
        public override bool Equals(object obj) => obj is ManuscriptDto other && Equals(other);

        /// <summary>
        ///     表示値に基づくハッシュコードを返す。
        /// </summary>
        /// <returns> ハッシュコード。 </returns>
        public override int GetHashCode()
        {
            unchecked
            {
                // Equalsで比較する全値を同じ順序で組み合わせ、オーバーフローをハッシュ値として許容する。
                int hashCode = DataType?.GetHashCode() ?? 0;
                hashCode = (hashCode * 397) ^ (DataTypeName?.GetHashCode() ?? 0);
                hashCode = (hashCode * 397) ^ (SaveDate?.GetHashCode() ?? 0);
                hashCode = (hashCode * 397) ^ IsLoaded.GetHashCode();
                return hashCode;
            }
        }

        /// <summary>
        ///     2つの表示値が等しいか判定する。
        /// </summary>
        /// <param name="left"> 左辺。 </param>
        /// <param name="right"> 右辺。 </param>
        /// <returns> 等しい場合はtrue。 </returns>
        public static bool operator ==(ManuscriptDto left, ManuscriptDto right) => left.Equals(right);

        /// <summary>
        ///     2つの表示値が異なるか判定する。
        /// </summary>
        /// <param name="left"> 左辺。 </param>
        /// <param name="right"> 右辺。 </param>
        /// <returns> 異なる場合はtrue。 </returns>
        public static bool operator !=(ManuscriptDto left, ManuscriptDto right) => !left.Equals(right);

        #endregion
    }
}
