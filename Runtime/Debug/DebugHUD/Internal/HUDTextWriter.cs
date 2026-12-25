#if UNITY_EDITOR || DEVELOPMENT_BUILD || SymphonyDebug
using System;
using System.Globalization;
using System.Text;

namespace SymphonyFramework.Debugger
{
    /// <summary> フレーム統計を、文字列を割り当てずにStringBuilderへ書き込む。 </summary>
    internal static class HUDTextWriter
    {
        #region 外部向けAPI

        /// <summary> FPSと1フレームの時間を1行で書き込む。 </summary>
        /// <param name="text"> 書き込み先。 </param>
        /// <param name="deltaTime"> 1フレームの秒数。0以下は未計測としてNaNを書く。 </param>
        internal static void AppendFrameRate(StringBuilder text, float deltaTime)
        {
            bool isMeasured = 0f < deltaTime;

            text.Append("FPS: ");
            AppendNumber(text, isMeasured ? 1.0 / deltaTime : double.NaN, "0");
            text.Append(" (");
            AppendNumber(text, isMeasured ? deltaTime * 1000.0 : double.NaN, "0.0");
            text.AppendLine(" ms)");
        }

        /// <summary> メモリ量を、読みやすい単位を付けて1行で書き込む。 </summary>
        /// <param name="text"> 書き込み先。 </param>
        /// <param name="label"> 行の見出し。 </param>
        /// <param name="bytes"> メモリのバイト数。 </param>
        internal static void AppendMemory(StringBuilder text, string label, long bytes)
        {
            text.Append(label).Append(": ");

            // 値の桁に応じた最大単位へ変換し、小さい値だけは整数のバイト数を保つ。
            if (bytes < KILOBYTE)
            {
                AppendNumber(text, bytes, "0");
                text.AppendLine(" B");
            }
            else if (bytes < MEGABYTE)
            {
                AppendNumber(text, bytes / (double)KILOBYTE, "0.00");
                text.AppendLine(" KB");
            }
            else if (bytes < GIGABYTE)
            {
                AppendNumber(text, bytes / (double)MEGABYTE, "0.00");
                text.AppendLine(" MB");
            }
            else
            {
                AppendNumber(text, bytes / (double)GIGABYTE, "0.00");
                text.AppendLine(" GB");
            }
        }

        #endregion

        #region 内部処理

        private const long KILOBYTE = 1024;
        private const long MEGABYTE = KILOBYTE * 1024;
        private const long GIGABYTE = MEGABYTE * 1024;

        private const int NUMBER_BUFFER_LENGTH = 64;

        /// <summary> 数値を、一時文字列を作らずに書き込む。 </summary>
        /// <param name="text"> 書き込み先。 </param>
        /// <param name="value"> 書き込む数値。 </param>
        /// <param name="format"> 数値の書式。 </param>
        private static void AppendNumber(StringBuilder text, double value, string format)
        {
            Span<char> buffer = stackalloc char[NUMBER_BUFFER_LENGTH];
            if (value.TryFormat(buffer, out int length, format, CultureInfo.InvariantCulture))
            {
                text.Append(buffer[..length]);
                return;
            }

            text.Append(value.ToString(format, CultureInfo.InvariantCulture));
        }

        #endregion
    }
}
#endif
