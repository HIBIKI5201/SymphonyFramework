using System.Collections.Generic;
using System.Diagnostics;

using SymphonyFramework.Core;

using UnityEngine.Scripting.APIUpdating;

namespace SymphonyFramework.Debugger
{
    /// <summary>
    ///     開発環境でID単位の処理時間を計測する。
    /// </summary>
    /// <remarks>
    ///     Editor、Development Build、<c>SymphonyDebug</c> シンボルを定義したビルドで動く。
    ///     それ以外では呼び出しごと取り除かれる。
    /// </remarks>
    // 6.x の名前（SymphonyFrameWork.Debugger）を使う利用側スクリプトを、Unity の API Updater が書き換えるための対応。
    [MovedFrom(
        true,
        sourceNamespace: "SymphonyFrameWork.Debugger",
        sourceAssembly: "SymphonyFrameWork",
        sourceClassName: "SymphonyStopWatch")]
    public static class StopWatch
    {
        #region 外部向けAPI

        /// <summary>
        ///     指定したIDの計測を開始する。
        /// </summary>
        /// <param name="id"> 計測を識別する一意なID。 </param>
        /// <param name="text"> 計測結果の前に表示する文字列。 </param>
        [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD"), Conditional(Constant.DEBUG_SYMBOL)]
        public static void Start(string id, string text = "time is")
        {
            // 同じIDの計測結果が上書きされないよう、重複時は直接警告する。
            if (!dict.TryAdd(id, (Stopwatch.StartNew(), text)))
            {
                Logger.LogDirectForDebug($"ストップウォッチのIDが被っています\n{id} ではない別のIDを指定してください", LogKindEnum.Warning);
            }
        }

        /// <summary>
        ///     指定したIDの計測を停止して結果を出力する。
        /// </summary>
        /// <param name="id"> 停止する計測のID。 </param>
        [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD"), Conditional(Constant.DEBUG_SYMBOL)]
        public static void Stop(string id)
        {
            // 開始済みのIDだけ計測結果を出力して登録を解放し、未登録なら誤用を警告する。
            if (dict.TryGetValue(id, out (Stopwatch watch, string text) value))
            {
                value.watch.Stop();
                Logger.LogDirectForDebug($"{value.text} <color=green><b>{value.watch.ElapsedMilliseconds}</b></color> ms");
                dict.Remove(id);
            }
            else { Logger.LogDirectForDebug($"{id}のストップウォッチは開始されていません", LogKindEnum.Warning); }
        }

        #endregion

        #region 内部処理

        private static readonly Dictionary<string, (Stopwatch watch, string text)> dict = new();

        #endregion
    }
}
