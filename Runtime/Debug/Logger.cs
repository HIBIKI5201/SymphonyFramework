using System;
using System.Diagnostics;
using System.Text;

using SymphonyFramework.Core;

using UnityEngine;

using Debug = UnityEngine.Debug;
using UnityEngine.Scripting.APIUpdating;

namespace SymphonyFramework.Debugger
{
    /// <summary>
    ///     用途と重要度に応じたデバッグログを発行する。
    /// </summary>
    // 6.x の名前（SymphonyFrameWork.Debugger.Logger）を使う利用側スクリプトを、Unity の API Updater が書き換えるための対応。
    [MovedFrom(
        true,
        sourceNamespace: "SymphonyFrameWork.Debugger.Logger",
        sourceAssembly: "SymphonyFrameWork",
        sourceClassName: "SymphonyDebugLogger")]
    public static class Logger
    {
        #region 外部向けAPI

        /// <summary>
        ///     直接出力されるデバッグログ。
        /// </summary>
        /// <param name="text"> 出力する文字列。 </param>
        /// <param name="kind"> 出力するログの重要度。 </param>
        /// <param name="context"> Consoleから追跡可能にするUnityオブジェクト。 </param>
        [HideInCallstack]
        public static void LogDirect(string text,
            LogKindEnum kind = LogKindEnum.Normal,
            UnityEngine.Object context = null)
        {
            // エラーだけはバージョンを添える。報告を受ける側が最初に必要とする情報である。
            string output = kind == LogKindEnum.Error ? $"{VersionTag} {text}" : text;

            // 呼び出し側が指定した重要度をUnity Consoleの対応するログ種別へそのまま反映する。
            switch (kind)
            {
                case LogKindEnum.Normal: Debug.Log(output, context); break;
                case LogKindEnum.Warning: Debug.LogWarning(output, context); break;
                case LogKindEnum.Error: Debug.LogError(output, context); break;
            }

            // Runtime層ではファイル出力を担わず、Editor側の購読者へ同じ内容を通知する。
            OnLogDirect?.Invoke(output, kind);
        }

        /// <summary>
        ///     例外をログへ出力する。
        /// </summary>
        /// <remarks>
        ///     Unity Consoleへはスタックトレース付きの例外として出力し、購読者へは
        ///     型と理由を含む1行のテキストとして通知する。Consoleの表示を犠牲にせず、
        ///     ファイル出力にも例外の内容を残すための分担である。
        /// </remarks>
        /// <param name="exception"> 出力する例外。 </param>
        /// <param name="context"> Consoleから追跡可能にするUnityオブジェクト。 </param>
        [HideInCallstack]
        public static void LogException(Exception exception, UnityEngine.Object context = null)
        {
            // 呼び出し側の判定漏れでログ機構自体が落ちないよう、nullを診断として扱う。
            if (exception == null)
            {
                LogDirect("nullの例外がLogExceptionへ渡されました。", LogKindEnum.Error, context);
                return;
            }

            // Consoleでは例外として扱わせ、スタックトレースの表示とジャンプを維持する。
            // ここへバージョンを足すには例外を包む必要があり、Consoleの先頭行が
            // 本来の例外型でなくなる。表示を壊さないため、Consoleは素の例外のままにする。
            Debug.LogException(exception, context);

            // Runtime層ではファイル出力を担わず、Editor側の購読者へ同じ内容を通知する。
            OnLogDirect?.Invoke($"{VersionTag} {DescribeException(exception)}", LogKindEnum.Error);
        }

        /// <summary>
        ///     Editorでのみデバッグログを直接出力する。
        /// </summary>
        /// <param name="text"> Editorでのみ出力する文字列。 </param>
        /// <param name="kind"> 出力するログの重要度。 </param>
        [Conditional("UNITY_EDITOR")]
        [HideInCallstack]
        public static void LogDirectForEditor(string text, LogKindEnum kind = LogKindEnum.Normal)
        {
            // Playerでは呼び出し自体を除去し、開発時だけ共通の重要度別出力を利用する。
            LogDirect(text, kind);
        }

        /// <summary>
        ///     開発環境でのみデバッグログを直接出力する。
        /// </summary>
        /// <remarks>
        ///     Editor、Development Build、<c>SymphonyDebug</c> シンボルを定義したビルドで出力する。
        ///     それ以外では、引数の評価を含めて呼び出しごと取り除かれる。
        /// </remarks>
        /// <param name="text"> 出力する文字列。 </param>
        /// <param name="kind"> 出力するログの重要度。 </param>
        /// <param name="context"> Consoleから追跡可能にするUnityオブジェクト。 </param>
        [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD"), Conditional(Constant.DEBUG_SYMBOL)]
        [HideInCallstack]
        public static void LogDirectForDebug(string text,
            LogKindEnum kind = LogKindEnum.Normal,
            UnityEngine.Object context = null)
        {
            LogDirect(text, kind, context);
        }

        /// <summary>
        ///     追加されたメッセージをログに出力する。
        /// </summary>
        /// <param name="kind"> 出力するログの重要度。 </param>
        /// <param name="text"> 蓄積済み文字列の末尾へ追加する文字列。 </param>
        /// <param name="clearText"> 出力後に蓄積文字列を消去する場合はtrue。 </param>
        /// <param name="context"> Consoleから追跡可能にするUnityオブジェクト。 </param>
        [HideInCallstack]
        public static void LogText(LogKindEnum kind = LogKindEnum.Normal,
            string text = null,
            bool clearText = true,
            UnityEngine.Object context = null)
        {
            // 蓄積が開始されていない場合は、空のログを出力しない。
            if (_logTextBuilder == null) { return; }

            // 呼び出し時の追加文字列がある場合だけ、蓄積済み内容の末尾へ加える。
            if (!string.IsNullOrEmpty(text)) { _logTextBuilder.AppendLine(text); }

            // 末尾の改行を除いた一つのログとして、指定された重要度で出力する。
            LogDirect(_logTextBuilder.ToString().TrimEnd(), kind, context);

            // 継続して追記する契約の場合だけbuilderを保持する。
            if (clearText) { _logTextBuilder = null; }
        }

        /// <summary>
        ///     Editorでのみ蓄積済みメッセージをログへ出力する。
        /// </summary>
        /// <param name="kind"> 出力するログの重要度。 </param>
        /// <param name="text"> 蓄積済み文字列の末尾へ追加する文字列。 </param>
        /// <param name="clearText"> 出力後に蓄積文字列を消去する場合はtrue。 </param>
        /// <param name="context"> Consoleから追跡可能にするUnityオブジェクト。 </param>
        [Conditional("UNITY_EDITOR")]
        [HideInCallstack]
        public static void LogTextForEditor(LogKindEnum kind = LogKindEnum.Normal,
            string text = null,
            bool clearText = true,
            UnityEngine.Object context = null)
        {
            // Playerでは呼び出し自体を除去し、Editorだけで蓄積ログを出力する。
            LogText(kind, text, clearText, context);
        }

        /// <summary>
        ///     開発環境でのみ蓄積済みメッセージをログへ出力する。
        /// </summary>
        /// <remarks> 出力する環境は <see cref="LogDirectForDebug" /> と同じ。 </remarks>
        /// <param name="kind"> 出力するログの重要度。 </param>
        /// <param name="text"> 蓄積済み文字列の末尾へ追加する文字列。 </param>
        /// <param name="clearText"> 出力後に蓄積文字列を消去する場合はtrue。 </param>
        /// <param name="context"> Consoleから追跡可能にするUnityオブジェクト。 </param>
        [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD"), Conditional(Constant.DEBUG_SYMBOL)]
        [HideInCallstack]
        public static void LogTextForDebug(LogKindEnum kind = LogKindEnum.Normal,
            string text = null,
            bool clearText = true,
            UnityEngine.Object context = null)
        {
            LogText(kind, text, clearText, context);
        }

        /// <summary>
        ///     ログのテキストにメッセージを追加する。
        /// </summary>
        /// <param name="text"> 蓄積する文字列。 </param>
        public static void AddText(string text)
        {
            // 表示内容を持たない文字列は、builderの生成や空行の追加を行わない。
            if (string.IsNullOrEmpty(text)) { return; }

            // 最初の文字列でbuilderを作り、以後は登録順に改行付きで蓄積する。
            if (_logTextBuilder == null) { _logTextBuilder = new($"{text}\n"); }
            else { _logTextBuilder.AppendLine(text); }
        }

        /// <summary>
        ///     Editorでのみログのテキストへメッセージを追加する。
        /// </summary>
        /// <param name="text"> Editorでのみ蓄積する文字列。 </param>
        [Conditional("UNITY_EDITOR")]
        public static void AddTextForEditor(string text)
        {
            // Playerでは呼び出し自体を除去し、Editorだけでログ文字列を蓄積する。
            AddText(text);
        }

        /// <summary>
        ///     開発環境でのみログのテキストへメッセージを追加する。
        /// </summary>
        /// <remarks> 出力する環境は <see cref="LogDirectForDebug" /> と同じ。 </remarks>
        /// <param name="text"> 蓄積する文字列。 </param>
        [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD"), Conditional(Constant.DEBUG_SYMBOL)]
        public static void AddTextForDebug(string text)
        {
            AddText(text);
        }

        /// <summary>
        ///     追加されたメッセージを削除し新しくする。
        /// </summary>
        /// <param name="text"> 初期値として新たに蓄積する文字列。 </param>
        public static void NewText(string text = null)
        {
            // 以前の蓄積内容を破棄してから、指定された初期文字列だけを登録する。
            _logTextBuilder = null;
            AddText(text);
        }

        /// <summary>
        ///     Editorでのみ蓄積済みメッセージを置き換える。
        /// </summary>
        [Conditional("UNITY_EDITOR")]
        public static void NewTextForEditor(string text = null)
        {
            // Playerでは呼び出し自体を除去し、Editorだけで蓄積内容を置き換える。
            NewText(text);
        }

        /// <summary>
        ///     開発環境でのみ蓄積済みメッセージを置き換える。
        /// </summary>
        /// <remarks> 出力する環境は <see cref="LogDirectForDebug" /> と同じ。 </remarks>
        /// <param name="text"> 初期値として新たに蓄積する文字列。 </param>
        [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD"), Conditional(Constant.DEBUG_SYMBOL)]
        public static void NewTextForDebug(string text = null)
        {
            NewText(text);
        }

        /// <summary>
        ///     参照がnullかを確認し、nullの場合は警告を出力する。
        /// </summary>
        /// <typeparam name="T"> nullを確認する参照型。 </typeparam>
        /// <param name="object"> nullを確認する対象。 </param>
        /// <returns> nullの場合はtrue。 </returns>
        [HideInCallstack]
        public static bool LogAndCheckComponentNull<T>(this T @object)
        {
            bool isNull = IsNullReference(@object);

            // Playerでも欠落参照を見逃さない診断APIのため、Unity標準の警告として常に出力する。
            if (isNull) { Debug.LogWarning($"<b>{typeof(T).Name}</b> is null"); }

            return isNull;
        }

        #endregion

        #region 内部処理

        /// <summary>
        ///     開発用のログとツールを含む環境かを取得する。
        /// </summary>
        /// <remarks>
        ///     判定をプリプロセッサで書き分けず、条件付きメソッドの呼び出しが残るかどうかで決める。
        ///     ログが出る環境とツールが動く環境は、常に一致する。
        /// </remarks>
        internal static bool IsDebugEnvironment
        {
            get
            {
                bool isEnabled = false;
                MarkDebugEnvironment(ref isEnabled);
                return isEnabled;
            }
        }

        /// <summary>
        ///     開発環境でだけ呼び出しが残り、渡された値をtrueにする。
        /// </summary>
        /// <param name="isEnabled"> 開発環境ならtrueになる値。 </param>
        [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD"), Conditional(Constant.DEBUG_SYMBOL)]
        private static void MarkDebugEnvironment(ref bool isEnabled) => isEnabled = true;

        /// <summary>
        ///     例外を1行のテキストへ要約する。
        /// </summary>
        /// <remarks>
        ///     ファイル出力は1件を1行として書き出す。<c>ArgumentNullException</c> のように
        ///     Message自体が複数行になる例外があるため、改行を空白へ畳んでから返す。
        ///     スタックトレースは含めない。Consoleへは例外として別途出力している。
        /// </remarks>
        /// <param name="exception"> 要約する例外。 </param>
        /// <returns> 型名と理由を含む1行のテキスト。 </returns>
        internal static string DescribeException(Exception exception)
        {
            string reason = exception.Message
                .Replace("\r\n", " ")
                .Replace('\r', ' ')
                .Replace('\n', ' ');

            return $"{exception.GetType().FullName}: {reason}";
        }

        /// <summary>
        ///     参照が使用できない状態かを判定する。
        /// </summary>
        /// <remarks>
        ///     型引数に制約が無いため、<c>==</c> は <see cref="UnityEngine.Object" /> の
        ///     比較演算子ではなく参照比較になる。破棄済みのUnityオブジェクトを見逃さないよう、
        ///     Unityオブジェクトのときだけ比較演算子へ委ねる。
        /// </remarks>
        /// <typeparam name="T"> 判定する参照の型。 </typeparam>
        /// <param name="object"> 判定する対象。 </param>
        /// <returns> 真のnull、または破棄済みのUnityオブジェクトの場合はtrue。 </returns>
        private static bool IsNullReference<T>(T @object)
        {
            if (@object is UnityEngine.Object unityObject) { return unityObject == null; }

            return @object is null;
        }

        /// <summary>
        ///     エラーログの先頭へ付けるFrameworkのバージョン表記。
        /// </summary>
        /// <remarks>
        ///     不具合の報告を受ける側が最初に必要とするのがバージョンである。
        ///     利用者がpackage.jsonを開かなくても、ログ1行から分かる状態にする。
        /// </remarks>
        internal static string VersionTag { get; } =
            $"[{Constant.SYMPHONY_FRAMEWORK} v{Constant.VERSION}]";

        /// <summary> LogDirectで出力されたログを後続処理へ通知するイベント。 </summary>
        internal static event Action<string, LogKindEnum> OnLogDirect;

        /// <summary> 蓄積中のログ文字列。 </summary>
        private static StringBuilder _logTextBuilder = null;

        #endregion
    }
}
