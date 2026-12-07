using System;
using UnityEngine.Scripting.APIUpdating;

namespace SymphonyFramework.Exceptions
{
    /// <summary>
    ///     Symphony Frameworkの初期化前に機能へアクセスした場合に発生する例外。
    /// </summary>
    // 6.x の名前（SymphonyFrameWork.Exceptions）を使う利用側スクリプトを、Unity の API Updater が書き換えるための対応。
    [MovedFrom(
        true,
        sourceNamespace: "SymphonyFrameWork.Exceptions",
        sourceAssembly: "SymphonyFrameWork",
        sourceClassName: "SymphonyNotInitializedException")]
    public sealed class NotInitializedException : Exception
    {
        #region 外部向けAPI

        /// <summary>
        ///     既定のメッセージで例外を生成する。
        /// </summary>
        public NotInitializedException() : base("SymphonyFrameworkが未初期化です。")
        {
        }

        /// <summary>
        ///     未初期化だった機能の型を含むメッセージで例外を生成する。
        /// </summary>
        /// <param name="type"> 未初期化だった機能の型。 </param>
        public NotInitializedException(Type type) : base($"[{type.Name}] SymphonyFrameworkが未初期化です。"
            + " Window > SymphonyFramework > Setup でこの機能が無効になっていないか確認してください。")
        {
        }

        /// <summary>
        ///     指定したメッセージで例外を生成する。
        /// </summary>
        /// <param name="message"> エラーの詳細。 </param>
        public NotInitializedException(string message) : base(message)
        {
        }

        /// <summary>
        ///     指定したメッセージと原因例外で例外を生成する。
        /// </summary>
        /// <param name="message"> エラーの詳細。 </param>
        /// <param name="innerException"> 原因となった例外。 </param>
        public NotInitializedException(string message, Exception innerException) : base(message, innerException)
        {
        }

        #endregion
    }
}
