using System.Text;
using System.Text.RegularExpressions;

using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace SymphonyFramework.Utility
{
    /// <summary>
    ///     文字列のユーティリティクラス。
    /// </summary>
    // 6.x の名前（SymphonyFrameWork）を使う利用側スクリプトを、Unity の API Updater が書き換えるための対応。
    [MovedFrom(
        true,
        sourceNamespace: "SymphonyFrameWork",
        sourceAssembly: "SymphonyFrameWork",
        sourceClassName: "SymphonyStringUtil")]
    public static class StringUtil
    {
        #region 外部向けAPI

        /// <summary>
        ///     リッチテキストにカラータグを挿入する。
        /// </summary>
        /// <param name="text"> 装飾する文字列。 </param>
        /// <param name="color"> 適用する文字色。 </param>
        /// <returns> colorタグで囲んだ文字列。 </returns>
        public static string AddRichTextColor(this string text, Color color)
        {
            // alphaを含めない既存契約に合わせ、RGBだけをRich Textの色指定へ埋め込む。
            string htmlColor = ColorUtility.ToHtmlStringRGB(color);
            return $"<color=#{htmlColor}>{text}</color>";
        }

        /// <summary>
        ///     最外層の&lt;color&gt;タグを削除する。
        /// </summary>
        public static string RemoveRichTextColor(this string text)
        {
            // 文字列全体を囲むタグだけを対象とし、内側の入れ子は保持する。
            Match match = _outerColorRegex.Match(text);

            // 最外層が一致した場合だけ、キャプチャした内側の文字列へ置き換える。
            if (match.Success) { return match.Groups[1].Value; }

            // 文字列全体がcolorタグで囲まれていない場合は入力を維持する。
            return text;
        }

        /// <summary>
        ///     リッチテキストに太文字タグを挿入する。
        /// </summary>
        /// <param name="text"> 装飾する文字列。 </param>
        /// <returns> bタグで囲んだ文字列。 </returns>
        public static string AddRichTextBold(this string text) => $"<b>{text}</b>";

        /// <summary>
        ///     最外層の&lt;b&gt;タグを削除する。
        /// </summary>
        /// <param name="text"> 最外層のbタグを除去する文字列。 </param>
        /// <returns> 最外層のbタグを除去した文字列。 </returns>
        public static string RemoveRichTextBold(this string text)
        {
            // 文字列全体を囲むタグだけを対象とし、内側の入れ子は保持する。
            Match match = _outerBoldRegex.Match(text);

            // 最外層が一致した場合だけ、キャプチャした内側の文字列へ置き換える。
            if (match.Success) { return match.Groups[1].Value; }

            // 文字列全体がbタグで囲まれていない場合は入力を維持する。
            return text;
        }

        /// <summary>
        ///     リッチテキストに下線タグを挿入する。
        /// </summary>
        /// <param name="text"> 装飾する文字列。 </param>
        /// <returns> uタグで囲んだ文字列。 </returns>
        public static string AddRichTextUnderline(this string text) => $"<u>{text}</u>";

        /// <summary>
        ///     最外層の&lt;u&gt;タグを削除する。
        /// </summary>
        /// <param name="text"> 最外層のuタグを除去する文字列。 </param>
        /// <returns> 最外層のuタグを除去した文字列。 </returns>
        public static string RemoveRichTextUnderline(this string text)
        {
            // 文字列全体を囲むタグだけを対象とし、内側の入れ子は保持する。
            Match match = _outerUnderlineRegex.Match(text);

            // 最外層が一致した場合だけ、キャプチャした内側の文字列へ置き換える。
            if (match.Success) { return match.Groups[1].Value; }

            // 文字列全体がuタグで囲まれていない場合は入力を維持する。
            return text;
        }

        /// <summary>
        ///     colorタグで囲んだ文字列を末尾へ追加する。
        /// </summary>
        /// <remarks> 途中の文字列を作らないため、毎フレーム組み立てる表示に使う。 </remarks>
        /// <param name="builder"> 追加先。 </param>
        /// <param name="text"> 装飾する文字列。 </param>
        /// <param name="color"> 適用する文字色。alphaは含めない。 </param>
        /// <returns> 続けて追加できるよう、渡された追加先。 </returns>
        public static StringBuilder AppendRichTextColor(this StringBuilder builder, string text, Color color)
        {
            // ColorUtilityは文字列を作るため、同じRGB6桁を1文字ずつ直接追加する。
            builder.Append("<color=#");
            AppendHexByte(builder, color.r);
            AppendHexByte(builder, color.g);
            AppendHexByte(builder, color.b);
            return builder.Append('>').Append(text).Append("</color>");
        }

        /// <summary>
        ///     bタグで囲んだ文字列を末尾へ追加する。
        /// </summary>
        /// <param name="builder"> 追加先。 </param>
        /// <param name="text"> 装飾する文字列。 </param>
        /// <returns> 続けて追加できるよう、渡された追加先。 </returns>
        public static StringBuilder AppendRichTextBold(this StringBuilder builder, string text) =>
            builder.Append("<b>").Append(text).Append("</b>");

        /// <summary>
        ///     uタグで囲んだ文字列を末尾へ追加する。
        /// </summary>
        /// <param name="builder"> 追加先。 </param>
        /// <param name="text"> 装飾する文字列。 </param>
        /// <returns> 続けて追加できるよう、渡された追加先。 </returns>
        public static StringBuilder AppendRichTextUnderline(this StringBuilder builder, string text) =>
            builder.Append("<u>").Append(text).Append("</u>");

        #endregion

        #region 内部処理

        private const string HEX_DIGITS = "0123456789ABCDEF";
        private const RegexOptions OUTER_TAG_OPTIONS = RegexOptions.Singleline | RegexOptions.Compiled;

        private static readonly Regex _outerColorRegex = new(@"^<color=[^>]+>(.*)</color>$", OUTER_TAG_OPTIONS);
        private static readonly Regex _outerBoldRegex = new(@"^<b>(.*)</b>$", OUTER_TAG_OPTIONS);
        private static readonly Regex _outerUnderlineRegex = new(@"^<u>(.*)</u>$", OUTER_TAG_OPTIONS);

        /// <summary>
        ///     色の1成分を16進数2桁で追加する。
        /// </summary>
        /// <param name="builder"> 追加先。 </param>
        /// <param name="component"> 0から1までの色の成分。 </param>
        private static void AppendHexByte(StringBuilder builder, float component)
        {
            // ColorUtility.ToHtmlStringRGBと同じ丸め方で、範囲外の値を0から255へ収める。
            int value = Mathf.Clamp(Mathf.RoundToInt(component * 255f), 0, 255);
            builder.Append(HEX_DIGITS[value >> 4]).Append(HEX_DIGITS[value & 0xF]);
        }

        #endregion
    }
}
