using System;
using System.Collections.Generic;
using System.Linq;

using SymphonyFramework.Debugger;

using UnityEditor;

using UnityEngine;


using Logger = SymphonyFramework.Debugger.Logger;

namespace SymphonyFramework.Editor
{
    /// <summary>
    ///     コマンドラインから始めたパッケージのインポートを最後まで見届け、Editorを終了する。
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         <c>AssetDatabase.ImportPackage</c> は呼び出しから戻った後に取り込みを行うため、
    ///         開始しただけでEditorを終了すると何も取り込まれない。
    ///     </para>
    ///     <para>
    ///         スクリプトを含むパッケージでは取り込みの途中でassembly reloadが起き、完了イベントの購読も失われる。
    ///         そのため待機の内容を <see cref="SessionState" /> へ残し、
    ///         **完了は取り込み後のリビジョンがマニフェストと一致したかで判定する。**
    ///     </para>
    /// </remarks>
    internal static class CommandLineImportSession
    {
        #region 外部向けAPI

        /// <summary> インポートの待機状態。 </summary>
        internal enum StateEnum
        {
            /// <summary> 取り込みかコンパイルが続いている。 </summary>
            Waiting,

            /// <summary> すべて取り込んだ。 </summary>
            Completed,

            /// <summary> 期限までに終わらなかった。 </summary>
            TimedOut,
        }

        /// <summary> 取り込みを待つパッケージ1件。 </summary>
        [Serializable]
        internal struct PendingPackage
        {
            /// <summary> パッケージ対象ディレクトリの名前。 </summary>
            public string Name;

            /// <summary> 取り込み後に一致するはずのリビジョン。 </summary>
            public int Version;
        }

        /// <summary>
        ///     待機を始める。インポートを開始する直前に呼ぶ。
        /// </summary>
        /// <param name="packages"> 取り込みを待つパッケージ。 </param>
        /// <param name="timeoutSeconds"> 待機の上限秒数。 </param>
        internal static void Begin(IEnumerable<PendingPackage> packages, int timeoutSeconds)
        {
            Data data = new()
            {
                Packages = packages.ToArray(),
                DeadlineTicks = DateTime.UtcNow.AddSeconds(timeoutSeconds).Ticks.ToString(),
            };
            SessionState.SetString(SESSION_KEY, JsonUtility.ToJson(data));
            Initialize();
        }

        /// <summary>
        ///     待機中のインポートがあれば監視を再開する。
        /// </summary>
        internal static void Initialize()
        {
            string json = SessionState.GetString(SESSION_KEY, string.Empty);
            if (string.IsNullOrEmpty(json)) { return; }

            Shutdown();
            _data = JsonUtility.FromJson<Data>(json);
            EditorApplication.update += UpdateHandler;
            AssetDatabase.importPackageFailed += ImportFailedHandler;
        }

        /// <summary>
        ///     監視を止める。待機の内容は残し、assembly reload後の <see cref="Initialize" /> で再開できるようにする。
        /// </summary>
        internal static void Shutdown()
        {
            EditorApplication.update -= UpdateHandler;
            AssetDatabase.importPackageFailed -= ImportFailedHandler;
            _data = null;
        }

        /// <summary>
        ///     待機を打ち切る。インポートを開始できなかったときに呼ぶ。
        /// </summary>
        internal static void Cancel()
        {
            SessionState.EraseString(SESSION_KEY);
            Shutdown();
        }

        /// <summary>
        ///     現在の導入状況から待機状態を判定する。
        /// </summary>
        /// <param name="packages"> 取り込みを待つパッケージ。 </param>
        /// <param name="localVersions"> 導入済みのリビジョン。 </param>
        /// <param name="isBusy"> Editorがインポートかコンパイルを行っているか。 </param>
        /// <param name="now"> 現在時刻。 </param>
        /// <param name="deadline"> 待機の期限。 </param>
        /// <returns> 待機状態。 </returns>
        internal static StateEnum Evaluate(
            IReadOnlyList<PendingPackage> packages,
            IReadOnlyDictionary<string, int> localVersions,
            bool isBusy,
            DateTime now,
            DateTime deadline)
        {
            bool isImported = GetRemainingNames(packages, localVersions).Count == 0;

            // リビジョンが揃っていても、コンパイル中に終了すると結果が中途半端に残る。
            if (isImported && !isBusy) { return StateEnum.Completed; }

            return now >= deadline ? StateEnum.TimedOut : StateEnum.Waiting;
        }

        /// <summary>
        ///     まだ取り込まれていないパッケージの名前を取得する。
        /// </summary>
        /// <param name="packages"> 取り込みを待つパッケージ。 </param>
        /// <param name="localVersions"> 導入済みのリビジョン。 </param>
        /// <returns> リビジョンが一致しないパッケージの名前。 </returns>
        internal static IReadOnlyList<string> GetRemainingNames(
            IReadOnlyList<PendingPackage> packages,
            IReadOnlyDictionary<string, int> localVersions)
        {
            return packages
                .Where(package => !localVersions.TryGetValue(package.Name, out int version)
                    || version != package.Version)
                .Select(package => package.Name)
                .ToArray();
        }

        #endregion

        #region 内部処理

        private const string SESSION_KEY = "SymphonyFramework.CommandLineImportSession";
        private const string LOG_PREFIX = "[" + nameof(CommandLine) + "." + nameof(CommandLine.ImportPackages) + "]";

        private static Data _data;

        /// <summary>
        ///     assembly reloadをまたいで残す待機の内容。
        /// </summary>
        [Serializable]
        private sealed class Data
        {
            public PendingPackage[] Packages;

            /// <summary> 期限（UTC）のTicks。JsonUtilityでの精度を気にしなくてよいよう文字列で持つ。 </summary>
            public string DeadlineTicks;
        }

        /// <summary>
        ///     導入状況を確かめ、終わっていれば結果を付けて終了する。
        /// </summary>
        private static void UpdateHandler()
        {
            bool isBusy = EditorApplication.isCompiling || EditorApplication.isUpdating;
            IReadOnlyDictionary<string, int> localVersions = AssetStoreToolsPackageImporter.LoadLocalVersions();
            DateTime deadline = new(long.Parse(_data.DeadlineTicks), DateTimeKind.Utc);

            switch (Evaluate(_data.Packages, localVersions, isBusy, DateTime.UtcNow, deadline))
            {
                case StateEnum.Completed:
                    Finish(true, $"{_data.Packages.Length}件のパッケージのインポートを終えました。");
                    break;

                case StateEnum.TimedOut:
                    string remaining = string.Join(", ", GetRemainingNames(_data.Packages, localVersions));
                    Finish(false, $"期限までにインポートが終わりませんでした。残り: {remaining}");
                    break;
            }
        }

        /// <summary>
        ///     Unityが取り込みの失敗を知らせたら、期限を待たずに終了する。
        /// </summary>
        private static void ImportFailedHandler(string packageName, string errorMessage)
        {
            Finish(false, $"'{packageName}' のインポートに失敗しました: {errorMessage}");
        }

        /// <summary>
        ///     待機を終え、バッチモードなら終了コードを付けてEditorを閉じる。
        /// </summary>
        private static void Finish(bool isSucceeded, string message)
        {
            Cancel();
            Logger.LogDirect(
                $"{LOG_PREFIX}\n{message}",
                isSucceeded ? LogKindEnum.Normal : LogKindEnum.Error);

            // GUIのEditorから呼ばれた場合は、作業中のEditorを閉じない。
            if (Application.isBatchMode) { EditorApplication.Exit(isSucceeded ? 0 : 1); }
        }

        #endregion
    }
}
