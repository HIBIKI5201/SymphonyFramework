using System;
using System.IO;
using System.IO.Compression;
using SymphonyFramework.Debugger;

using UnityEngine;
using CompressionLevel = System.IO.Compression.CompressionLevel;
using UnityEngine.Scripting.APIUpdating;


using Logger = SymphonyFramework.Debugger.Logger;

namespace SymphonyFramework.Editor
{
    /// <summary>
    ///     出力フォルダをZIP化する手順。
    /// </summary>
    /// <remarks>
    ///     Execute段階の手順。
    ///     <b>出力を行う手順より後ろへ置くこと。</b>先頭へ置くと空のフォルダを圧縮する。
    ///     順序はフレームワークが並べ替えず、パイプラインの並びをそのまま実行する。
    /// </remarks>
    [Serializable]
    // 型の名前空間とアセンブリ名はAssetStoreToolsPackagePipelineの[SerializeReference]へ焼かれている。
    // これが無いと、6.x以前に保存したパイプラインアセットで手順が解決できなくなる。
    [MovedFrom(
        true,
        sourceNamespace: "SymphonyFrameWork.Editor",
        sourceAssembly: "SymphonyFrameWork.Editor")]
    public sealed class AssetStoreToolsCreateZipStrategy : AssetStoreToolsStandardStrategy
    {
        #region 外部向けAPI

        /// <inheritdoc />
        public override string DisplayName => "Create ZIP";

        #endregion

        #region 内部処理

        /// <inheritdoc />
        protected internal override void Execute(AssetStoreToolsPackageExportContext context)
        {
            try
            {
                string zipFullPath = Path.Combine(context.ExportRoot, $"{context.PackageName}.zip");

                // 前段の出力手順がフォルダを用意できなかった場合は、空のZIPを作らない。
                if (!Directory.Exists(context.ExportFullPath))
                {
                    Logger.LogDirect($"ZIP対象フォルダが存在しません: {context.ExportFullPath}", LogKindEnum.Error);
                    return;
                }

                // 同名ZIPがある場合だけ置き換え、CreateFromDirectoryの既存ファイル例外を避ける。
                if (File.Exists(zipFullPath)) { File.Delete(zipFullPath); }

                // 個別パッケージとマニフェストを含む完成済みフォルダを最後に圧縮する。
                ZipFile.CreateFromDirectory(
                    context.ExportFullPath,
                    zipFullPath,
                    CompressionLevel.Optimal,
                    true
                );

                Logger.LogDirect($"ZIP作成完了: {zipFullPath}");
            }
            catch (Exception e)
            {
                // ZIP化だけの失敗として記録し、先に作成したパッケージは残す。
                Logger.LogDirect($"ZIP作成失敗\n{e}", LogKindEnum.Error);
            }
        }

        #endregion
    }
}
