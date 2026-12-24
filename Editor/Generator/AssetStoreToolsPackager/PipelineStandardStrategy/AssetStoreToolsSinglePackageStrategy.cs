using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SymphonyFramework.Debugger;

using UnityEditor;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;


using Logger = SymphonyFramework.Debugger.Logger;

namespace SymphonyFramework.Editor
{
    /// <summary>
    ///     ディレクトリごとに<c>.unitypackage</c>を出力し、差分インポート用のマニフェストを書く手順。
    /// </summary>
    /// <remarks>
    ///     Execute段階の手順。個別出力したパッケージだけが差分インポートの単位になる。
    /// </remarks>
    [Serializable]
    // 型の名前空間とアセンブリ名はAssetStoreToolsPackagePipelineの[SerializeReference]へ焼かれている。
    // これが無いと、6.x以前に保存したパイプラインアセットで手順が解決できなくなる。
    [MovedFrom(
        true,
        sourceNamespace: "SymphonyFrameWork.Editor",
        sourceAssembly: "SymphonyFrameWork.Editor")]
    public sealed class AssetStoreToolsSinglePackageStrategy : AssetStoreToolsStandardStrategy
    {
        #region 外部向けAPI

        /// <inheritdoc />
        public override string DisplayName => "Singles";

        #endregion

        #region 内部処理

        /// <inheritdoc />
        protected internal override void Execute(AssetStoreToolsPackageExportContext context)
        {
            // マニフェストへ成功分だけを記録できるよう、個別出力の成否を先に収集する。
            List<AssetStoreToolsPackagePlanEntry> exported = new();
            foreach (AssetStoreToolsPackagePlanEntry entry in context.Plan.Entries)
            {
                if (ExportEntry(context, entry)) { exported.Add(entry); }
            }

            // ZIP化より前に一覧を書き、後続手順が出力一式へ含められるようにする。
            WriteManifest(context, exported);
        }

        /// <summary>
        ///     出力単位1件分をパッケージ化する。
        /// </summary>
        /// <param name="context"> 出力先を保持するコンテキスト。 </param>
        /// <param name="entry"> 出力する単位。 </param>
        /// <returns> パッケージを出力できた場合はtrue。 </returns>
        private static bool ExportEntry(
            AssetStoreToolsPackageExportContext context,
            AssetStoreToolsPackagePlanEntry entry)
        {
            try
            {
                string[] exportFiles;
                ExportPackageOptions options;

                // 絞り込み済みなら確定済みのアセットだけを使い、未絞り込みならディレクトリ全体を出力する。
                if (entry.IsFiltered)
                {
                    // 出力時バージョンを加える前の計画が空なら、実体のないパッケージを作らない。
                    if (entry.AssetPaths.Count == 0)
                    {
                        Logger.LogDirect($"使用中アセットなし: {entry.DirectoryPath}", LogKindEnum.Warning);
                        return false;
                    }

                    // 出力時バージョンは計画に含めず、ここで加える。
                    exportFiles = AssetStoreToolsPackagePipelineRunner.BuildExportFiles(entry);
                    options = ExportPackageOptions.Default;
                }
                else
                {
                    // 丸ごと出力する経路。計画のAssetPathsは提示用で、出力はディレクトリ単位で行う。
                    exportFiles = new[] { entry.DirectoryPath };
                    options = ExportPackageOptions.Recurse;
                }

                // 出力先と内容を確定した後に、同名の個別パッケージへ書き出す。
                AssetDatabase.ExportPackage(
                    exportFiles,
                    Path.Combine(context.ExportLocalPath, $"{entry.Name}.unitypackage"),
                    options
                );

                return true;
            }
            catch (Exception e)
            {
                // 失敗した単位をマニフェストから除けるよう、例外を成否へ変換する。
                context.ReportFailure($"パッケージの出力に失敗しました: {entry.DirectoryPath}\n{e}");
                return false;
            }
        }

        /// <summary>
        ///     出力先フォルダへ、個別出力したパッケージ一覧のマニフェストを書き出す。
        /// </summary>
        /// <remarks>
        ///     <para>
        ///         ZIPへ含めるため、ZIP化より前に書く必要がある。
        ///         パイプラインの並び順で<see cref="AssetStoreToolsCreateZipStrategy" />より後ろに置くと、
        ///         マニフェストがZIPへ含まれない。
        ///     </para>
        ///     <para>
        ///         <b>出力できたものだけを書く。</b>失敗した単位を載せると、インポート側が
        ///         存在しないファイルを開こうとする。マニフェストは「出力したパッケージの一覧」であり、
        ///         「出力しようとした一覧」ではない。
        ///     </para>
        /// </remarks>
        /// <param name="context"> 出力先を保持するコンテキスト。 </param>
        /// <param name="exported"> パッケージを出力できた単位。 </param>
        private static void WriteManifest(
            AssetStoreToolsPackageExportContext context,
            IReadOnlyList<AssetStoreToolsPackagePlanEntry> exported)
        {
            // 出力できたパッケージだけを記録し、存在しないファイルをインポート側へ提示しない。
            AssetStoreToolsPackageManifest manifest = new()
            {
                ExportedAt = AssetStoreToolsVersionLog.CreateTimestamp(),
                Packages = exported
                    .Select(entry => new AssetStoreToolsPackageManifestEntry
                    {
                        Name = entry.Name,
                        Version = entry.Version,
                        FileName = $"{entry.Name}.unitypackage",
                    })
                    .ToList(),
            };

            // マニフェストが無い出力は差分インポートできないため、出力の失敗として残す。
            if (!AssetStoreToolsVersionLogStore.TryWriteManifest(context.ExportFullPath, manifest))
            {
                context.ReportFailure($"マニフェストを書き出せませんでした: {context.ExportFullPath}");
            }
        }

        #endregion
    }
}
