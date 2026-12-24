using System;
using System.Collections.Generic;
using System.IO;

using SymphonyFramework.Debugger;

using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

using Logger = SymphonyFramework.Debugger.Logger;

namespace SymphonyFramework.Editor
{
    /// <summary>
    ///     Execute段階の手順が共有する、出力先パスと確定済みの計画。
    /// </summary>
    /// <remarks>
    ///     生成できるのは<see cref="AssetStoreToolsPackagePipelineRunner" />だけで、
    ///     1回の出力につき1つだけ作られる。
    /// </remarks>
    // 6.x の名前（SymphonyFrameWork.Editor）を使う利用側スクリプトを、Unity の API Updater が書き換えるための対応。
    [MovedFrom(
        true,
        sourceNamespace: "SymphonyFrameWork.Editor",
        sourceAssembly: "SymphonyFrameWork.Editor")]
    public sealed class AssetStoreToolsPackageExportContext
    {
        #region 外部向けAPI

        /// <summary>
        ///     計画と出力先設定から、1回分の出力コンテキストを生成する。
        /// </summary>
        /// <param name="plan"> 出力内容を確定した計画。 </param>
        /// <param name="basePackageName"> 出力フォルダ名の基本部分。 </param>
        /// <param name="exportRoot"> 出力先フォルダのプロジェクト相対パス。 </param>
        internal AssetStoreToolsPackageExportContext(
            AssetStoreToolsPackagePlan plan,
            string basePackageName,
            string exportRoot)
        {
            Plan = plan;
            DateTime = DateTime.Now;
            PackageName = $"Export_{basePackageName}_{DateTime:yyyyMMdd_HHmmss}";

            // 同じ出力先をファイルシステム用とAssetDatabase用の両方で扱える形へ確定する。
            ExportRoot = Path.Combine(Application.dataPath, "..", exportRoot);
            ExportLocalPath = Path.Combine(exportRoot, PackageName);
            ExportFullPath = Path.Combine(ExportRoot, PackageName);
        }

        /// <summary> 出力内容を確定した計画。 </summary>
        public AssetStoreToolsPackagePlan Plan { get; }

        /// <summary> 日時を含む出力パッケージ名。 </summary>
        public string PackageName { get; }

        /// <summary> パッケージ出力先の絶対ルートパス。 </summary>
        public string ExportRoot { get; }

        /// <summary> AssetDatabaseから扱えるパッケージ出力先パス。 </summary>
        public string ExportLocalPath { get; }

        /// <summary> 今回のパッケージ出力先となる絶対パス。 </summary>
        public string ExportFullPath { get; }

        /// <summary> パッケージ処理を開始した日時。 </summary>
        public DateTime DateTime { get; }

        /// <summary> 今回の出力で起きた失敗。 </summary>
        public IReadOnlyList<string> Failures => _failures.AsReadOnly();

        /// <summary>
        ///     手順の失敗をエラーログへ出し、今回の出力の失敗として記録する。
        /// </summary>
        /// <remarks>
        ///     後続の手順は止めない。コマンドラインからの出力は、記録が1件でもあれば失敗として終わる。
        /// </remarks>
        /// <param name="message"> 失敗の内容。 </param>
        public void ReportFailure(string message)
        {
            _failures.Add(message);
            Logger.LogDirect(message, LogKindEnum.Error);
        }

        #endregion

        #region 内部処理

        private readonly List<string> _failures = new();

        #endregion
    }
}
