using System;
using System.Collections.Generic;
using System.Linq;

namespace SymphonyFramework.Editor
{
    /// <summary>
    ///     Unityの起動引数から、このFrameworkのツールへ渡された値を読む。
    /// </summary>
    /// <remarks>
    ///     対象は <c>-symphony</c> で始まる引数だけで、Unity自身の引数と他のツールの引数には触れない。
    /// </remarks>
    internal sealed class CommandLineArguments
    {
        #region 外部向けAPI

        /// <summary> このFrameworkの引数に付ける接頭辞。 </summary>
        internal const string PREFIX = "-symphony";

        /// <summary>
        ///     起動引数を受け取り、使えない引数が混ざっていないか確かめる。
        /// </summary>
        /// <param name="arguments"> プロセスの起動引数。 </param>
        /// <param name="allowedNames"> 呼び出すツールが受け付ける引数名。 </param>
        /// <exception cref="ArgumentNullException"> <paramref name="arguments" /> がnullの場合。 </exception>
        /// <exception cref="ArgumentException"> 受け付けない <c>-symphony</c> 引数がある場合。 </exception>
        internal CommandLineArguments(IReadOnlyList<string> arguments, params string[] allowedNames)
        {
            _arguments = arguments ?? throw new ArgumentNullException(nameof(arguments));

            // 綴りの誤りを無視すると、意図と違う既定値のまま成功するため、知らない引数は拒否する。
            foreach (string argument in arguments)
            {
                if (argument == null || !argument.StartsWith(PREFIX, StringComparison.OrdinalIgnoreCase)) { continue; }

                if (!allowedNames.Contains(argument, StringComparer.OrdinalIgnoreCase))
                {
                    string expected = allowedNames.Length == 0 ? "なし" : string.Join(", ", allowedNames);
                    throw new ArgumentException($"引数 '{argument}' は使えません。使える引数: {expected}");
                }
            }
        }

        /// <summary>
        ///     引数の指定があるか判定する。
        /// </summary>
        /// <param name="name"> 引数名。 </param>
        /// <returns> 指定されている場合はtrue。 </returns>
        internal bool HasFlag(string name) => IndexOf(name) >= 0;

        /// <summary>
        ///     引数の直後に書かれた値を取得する。
        /// </summary>
        /// <param name="name"> 引数名。 </param>
        /// <returns> 指定された値。引数が無い場合はnull。 </returns>
        /// <exception cref="ArgumentException"> 引数はあるが値が無い場合。 </exception>
        internal string GetValue(string name)
        {
            int index = IndexOf(name);
            if (index < 0) { return null; }

            string value = index + 1 < _arguments.Count ? _arguments[index + 1] : null;
            if (string.IsNullOrWhiteSpace(value) || value.StartsWith("-", StringComparison.Ordinal))
            {
                throw new ArgumentException($"引数 '{name}' に値がありません。");
            }

            return value;
        }

        /// <summary>
        ///     カンマ区切りの値を一覧で取得する。
        /// </summary>
        /// <param name="name"> 引数名。 </param>
        /// <returns> 前後の空白を除いた値の一覧。引数が無い場合はnull。 </returns>
        /// <exception cref="ArgumentException"> 引数はあるが有効な値が無い場合。 </exception>
        internal IReadOnlyList<string> GetList(string name)
        {
            string value = GetValue(name);
            if (value == null) { return null; }

            string[] items = value
                .Split(',')
                .Select(item => item.Trim())
                .Where(item => item.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            if (items.Length == 0) { throw new ArgumentException($"引数 '{name}' に値がありません。"); }

            return items;
        }

        /// <summary>
        ///     決まった候補から選ぶカンマ区切りの値を取得する。
        /// </summary>
        /// <param name="name"> 引数名。 </param>
        /// <param name="choices"> 選べる値。 </param>
        /// <returns> 選ばれた値。引数が無い場合はすべての候補。 </returns>
        /// <exception cref="ArgumentException"> 候補に無い値がある場合。 </exception>
        internal IReadOnlyList<string> GetChoices(string name, params string[] choices)
        {
            IReadOnlyList<string> values = GetList(name);
            if (values == null) { return choices; }

            string unknown = values.FirstOrDefault(
                value => !choices.Contains(value, StringComparer.OrdinalIgnoreCase));
            if (unknown != null)
            {
                throw new ArgumentException(
                    $"引数 '{name}' の値 '{unknown}' は使えません。使える値: {string.Join(", ", choices)}");
            }

            // 呼び出し側が大文字小文字を気にせず比較できるよう、候補側の表記で返す。
            return choices.Where(choice => values.Contains(choice, StringComparer.OrdinalIgnoreCase)).ToArray();
        }

        /// <summary>
        ///     正の整数の値を取得する。
        /// </summary>
        /// <param name="name"> 引数名。 </param>
        /// <param name="defaultValue"> 引数が無い場合の値。 </param>
        /// <returns> 指定された値。 </returns>
        /// <exception cref="ArgumentException"> 正の整数として読めない場合。 </exception>
        internal int GetPositiveInt(string name, int defaultValue)
        {
            string value = GetValue(name);
            if (value == null) { return defaultValue; }

            if (!int.TryParse(value, out int number) || number <= 0)
            {
                throw new ArgumentException($"引数 '{name}' には正の整数を指定してください。値: '{value}'");
            }

            return number;
        }

        #endregion

        #region 内部処理

        private readonly IReadOnlyList<string> _arguments;

        /// <summary>
        ///     大文字小文字を区別せずに引数の位置を探す。
        /// </summary>
        private int IndexOf(string name)
        {
            for (int i = 0; i < _arguments.Count; i++)
            {
                if (string.Equals(_arguments[i], name, StringComparison.OrdinalIgnoreCase)) { return i; }
            }

            return -1;
        }

        #endregion
    }
}
