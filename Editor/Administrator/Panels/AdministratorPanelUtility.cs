using UnityEngine.UIElements;

namespace SymphonyFramework.Editor
{
    /// <summary>
    ///     コードで組み立てるAdministratorパネルの共通部品を提供する。
    /// </summary>
    internal static class AdministratorPanelUtility
    {
        #region 外部向けAPI

        /// <summary> 状態の確認間隔（ミリ秒）。 </summary>
        internal const long REFRESH_INTERVAL_MS = 500;

        /// <summary>
        ///     ラベルと値を横に並べた1行を作る。
        /// </summary>
        /// <param name="label"> 項目名。 </param>
        /// <param name="value"> 表示する値の要素。値はこの要素の text を更新して変える。 </param>
        /// <returns> 作った行。 </returns>
        internal static VisualElement CreateRow(string label, out Label value)
        {
            VisualElement row = new();
            row.AddToClassList("symphony-summary-row");

            Label key = new(label);
            key.AddToClassList("symphony-summary-row__label");
            row.Add(key);

            value = new Label();
            value.AddToClassList("symphony-summary-row__value");
            row.Add(value);
            return row;
        }

        /// <summary>
        ///     有効・無効を示す文字列を返す。
        /// </summary>
        /// <param name="isEnabled"> 有効な場合はtrue。 </param>
        /// <returns> 表示用の文字列。 </returns>
        internal static string ToStateText(bool isEnabled) => isEnabled ? "有効" : "無効";

        #endregion
    }
}
