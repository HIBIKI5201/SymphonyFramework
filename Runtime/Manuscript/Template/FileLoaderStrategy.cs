using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using UnityEngine;

namespace SymphonyFramework.ManuscriptModule
{
    /// <summary>
    ///     利用側がJSON変換を実装するファイル向け抽象Strategyを提供する。
    /// </summary>
    /// <remarks>
    ///     型ごとに1つのファイルへ保存する。保存は一時ファイルへ書き終えてから本体と置き換え、
    ///     置き換え前の本体を控え（<c>.bak</c>）として残すため、途中で終了しても直前の保存値が残る。
    /// </remarks>
    [Serializable]
    public abstract class FileLoaderStrategy : LoaderStrategy
    {
        #region 内部処理

        private const string FILE_EXTENSION = ".json";
        private const string TEMPORARY_SUFFIX = ".tmp";
        private const string BACKUP_SUFFIX = ".bak";
        private const string CORRUPTED_SUFFIX = ".corrupted";

        /// <summary> ファイル名に使う型名の最大文字数。 </summary>
        /// <remarks> 日本語の型名でも、拡張子を含めて多くのOSの上限である255バイトに収まる長さにする。 </remarks>
        private const int MAX_FILE_NAME_LENGTH = 64;

        /// <summary> JSONの書き込みに使う、BOMを付けないUTF-8。 </summary>
        private static readonly UTF8Encoding _encoding = new(encoderShouldEmitUTF8Identifier: false);

        [NonSerialized]
        private string _directoryPath;

        /// <summary>
        ///     保存先フォルダの絶対パスを決める。
        /// </summary>
        /// <remarks> 最初の操作でメインスレッドから1回だけ呼ばれ、以後は同じ値を使う。 </remarks>
        /// <returns> 保存先フォルダの絶対パス。 </returns>
        protected virtual string ResolveDirectoryPath() =>
            Path.Combine(Application.persistentDataPath, nameof(Manuscript));

        /// <summary>
        ///     本体か控えのファイルが存在するか確認する。
        /// </summary>
        /// <param name="dataType"> 確認するセーブデータ型。 </param>
        /// <returns> どちらかが存在する場合はtrue。 </returns>
        protected override bool ExistsCore(Type dataType)
        {
            // 本体を置き換える途中で終了した場合も、控えから読めるため存在すると扱う。
            string path = GetFilePath(dataType);
            return File.Exists(path) || File.Exists(path + BACKUP_SUFFIX);
        }

        /// <summary>
        ///     本体のファイルからJSONを読み込む。
        /// </summary>
        /// <param name="dataType"> 対象のセーブデータ型。 </param>
        /// <param name="token"> 処理を中断するためのトークン。 </param>
        /// <returns> 読み込んだJSON。ファイルが無い場合は空文字列。 </returns>
        protected override Awaitable<string> LoadJsonAsync(Type dataType, CancellationToken token)
        {
            // persistentDataPathはメインスレッドでしか読めないため、パスを確定してからI/Oへ移る。
            string path = GetFilePath(dataType);
            return SymphonyFramework.Utility.Awaitable.FromTask(RunIoAsync(() => ReadFile(path), token));
        }

        /// <summary>
        ///     控えのファイルからJSONを読み込む。
        /// </summary>
        /// <param name="dataType"> 対象のセーブデータ型。 </param>
        /// <param name="token"> 処理を中断するためのトークン。 </param>
        /// <returns> 読み込んだJSON。ファイルが無い場合は空文字列。 </returns>
        protected override Awaitable<string> LoadBackupJsonAsync(Type dataType, CancellationToken token)
        {
            // 本体と同じ方法で、最後に置き換えられる前の保存値を読む。
            string path = GetFilePath(dataType) + BACKUP_SUFFIX;
            return SymphonyFramework.Utility.Awaitable.FromTask(RunIoAsync(() => ReadFile(path), token));
        }

        /// <summary>
        ///     JSONを書き終えたファイルで、本体を置き換える。
        /// </summary>
        /// <param name="dataType"> 対象のセーブデータ型。 </param>
        /// <param name="json"> 保存するJSON。 </param>
        /// <param name="token"> 処理を中断するためのトークン。置き換えを始めた後は中断しない。 </param>
        protected override Awaitable SaveJsonAsync(Type dataType, string json, CancellationToken token)
        {
            // persistentDataPathはメインスレッドでしか読めないため、パスを確定してからI/Oへ移る。
            string path = GetFilePath(dataType);
            Task saveTask = RunIoAsync(
                () =>
                {
                    WriteFile(path, json, token);
                    return true;
                },
                token);
            return SymphonyFramework.Utility.Awaitable.FromTask(saveTask);
        }

        /// <summary>
        ///     本体と、同じ型のために作った全てのファイルを削除する。
        /// </summary>
        /// <param name="dataType"> 対象のセーブデータ型。 </param>
        /// <param name="token"> 処理を中断するためのトークン。 </param>
        protected override Awaitable DeleteCoreAsync(Type dataType, CancellationToken token)
        {
            string path = GetFilePath(dataType);
            Task deleteTask = RunIoAsync(
                () =>
                {
                    // 途中で失敗しても控えから古い値が復活しないよう、本体を最後に消す。
                    DeleteFile(path + TEMPORARY_SUFFIX);
                    DeleteFile(path + CORRUPTED_SUFFIX);
                    DeleteFile(path + BACKUP_SUFFIX);
                    DeleteFile(path);
                    return true;
                },
                token);
            return SymphonyFramework.Utility.Awaitable.FromTask(deleteTask);
        }

        /// <summary>
        ///     復元できなかった本体を、<c>.corrupted</c>へ移す。
        /// </summary>
        /// <param name="dataType"> 対象のセーブデータ型。 </param>
        /// <param name="json"> 復元できなかったJSON。 </param>
        /// <param name="token"> 処理を中断するためのトークン。 </param>
        protected override Awaitable SetAsideCorruptedAsync(
            Type dataType,
            string json,
            CancellationToken token)
        {
            string path = GetFilePath(dataType);
            Task moveTask = RunIoAsync(
                () =>
                {
                    // 本体を残すと、次の保存で壊れた内容が正常な控えを上書きするため、複製せずに移す。
                    DeleteFile(path + CORRUPTED_SUFFIX);
                    if (File.Exists(path)) { File.Move(path, path + CORRUPTED_SUFFIX); }

                    return true;
                },
                token);
            return SymphonyFramework.Utility.Awaitable.FromTask(moveTask);
        }

        /// <summary>
        ///     ファイルの内容を読む。
        /// </summary>
        /// <param name="path"> 読むファイルの絶対パス。 </param>
        /// <returns> ファイルの内容。ファイルが無い場合は空文字列。 </returns>
        private static string ReadFile(string path) =>
            File.Exists(path) ? File.ReadAllText(path, _encoding) : string.Empty;

        /// <summary>
        ///     一時ファイルへ書き終えてから、本体を置き換える。
        /// </summary>
        /// <param name="path"> 本体のファイルの絶対パス。 </param>
        /// <param name="json"> 書き込むJSON。 </param>
        /// <param name="token"> 処理を中断するためのトークン。 </param>
        private static void WriteFile(string path, string json, CancellationToken token)
        {
            string temporaryPath = path + TEMPORARY_SUFFIX;
            Directory.CreateDirectory(Path.GetDirectoryName(path));

            try
            {
                // 置き換えの後で中身だけが失われないよう、OSのキャッシュも含めて書き終える。
                byte[] bytes = _encoding.GetBytes(json);
                using (FileStream stream = new(temporaryPath, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(flushToDisk: true);
                }

                // 本体を触る前だけ中断を受け付け、置き換えの途中では止めない。
                token.ThrowIfCancellationRequested();
                ReplaceFile(temporaryPath, path);
            }
            catch
            {
                // 書きかけの一時ファイルを残さず、本体は元のまま失敗を伝える。
                TryDeleteFile(temporaryPath);
                throw;
            }
        }

        /// <summary>
        ///     書き終えたファイルで本体を置き換え、前の本体を控えとして残す。
        /// </summary>
        /// <param name="temporaryPath"> 書き終えたファイルの絶対パス。 </param>
        /// <param name="path"> 本体のファイルの絶対パス。 </param>
        private static void ReplaceFile(string temporaryPath, string path)
        {
            // 本体が無ければ控えも作れないため、一時ファイルをそのまま本体にする。
            if (!File.Exists(path))
            {
                File.Move(temporaryPath, path);
                return;
            }

            string backupPath = path + BACKUP_SUFFIX;
            try
            {
                File.Replace(temporaryPath, path, backupPath);
            }
            catch (PlatformNotSupportedException)
            {
                // 置き換えに対応しない環境では、どの時点で終了しても本体か控えの一方が残る順で移す。
                DeleteFile(backupPath);
                File.Move(path, backupPath);
                File.Move(temporaryPath, path);
            }
        }

        /// <summary>
        ///     ファイルがあれば削除する。
        /// </summary>
        /// <param name="path"> 削除するファイルの絶対パス。 </param>
        private static void DeleteFile(string path)
        {
            // フォルダ自体が無い場合にFile.Deleteが例外を出すため、存在を先に確認する。
            if (File.Exists(path)) { File.Delete(path); }
        }

        /// <summary>
        ///     失敗の後始末としてファイルを削除する。
        /// </summary>
        /// <param name="path"> 削除するファイルの絶対パス。 </param>
        private static void TryDeleteFile(string path)
        {
            try
            {
                DeleteFile(path);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // 一時ファイルは次の保存で上書きされるため、元の失敗を隠さないことを優先する。
            }
        }

        /// <summary>
        ///     ファイルの処理を、メインスレッドを止めずに実行する。
        /// </summary>
        /// <typeparam name="TResult"> 処理の結果の型。 </typeparam>
        /// <param name="operation"> 実行する処理。 </param>
        /// <param name="token"> 開始前の処理を中断するためのトークン。 </param>
        /// <returns> 処理の結果。 </returns>
        private static Task<TResult> RunIoAsync<TResult>(Func<TResult> operation, CancellationToken token)
        {
            if (Application.platform != RuntimePlatform.WebGLPlayer) { return Task.Run(operation, token); }

            // WebGLはスレッドプールを使えないため、呼び出したフレームの中で終える。
            token.ThrowIfCancellationRequested();
            return Task.FromResult(operation());
        }

        /// <summary>
        ///     セーブデータ型に対応するファイルの絶対パスを返す。
        /// </summary>
        /// <param name="dataType"> 対象のセーブデータ型。 </param>
        /// <returns> 本体のファイルの絶対パス。 </returns>
        private string GetFilePath(Type dataType)
        {
            // 保存先はメインスレッドでしか解決できない場合があるため、最初の1回だけ解決する。
            _directoryPath ??= ResolveDirectoryPath();
            return Path.Combine(_directoryPath, CreateFileName(dataType) + FILE_EXTENSION);
        }

        /// <summary>
        ///     セーブデータ型を区別できるファイル名を作る。
        /// </summary>
        /// <param name="dataType"> 対象のセーブデータ型。 </param>
        /// <returns> 拡張子を除くファイル名。 </returns>
        private static string CreateFileName(Type dataType)
        {
            string fullName = dataType.FullName;
            StringBuilder builder = new(fullName.Length);

            // OSごとに使えない文字が違うため、どのOSでも使える文字だけを残す。
            foreach (char character in fullName)
            {
                bool isSafe = char.IsLetterOrDigit(character) || character is '.' or '_' or '+' or '-';
                builder.Append(isSafe ? character : '_');
            }

            // 名前がそのまま使える型では、型名だけで対応するファイルを見つけられるようにする。
            string fileName = builder.ToString();
            if (fileName == fullName && fileName.Length <= MAX_FILE_NAME_LENGTH) { return fileName; }

            // 文字の置き換えや切り詰めで別の型と重ならないよう、元の名前から求めた値を付ける。
            int length = Math.Min(fileName.Length, MAX_FILE_NAME_LENGTH);
            return $"{fileName.Substring(0, length)}_{ComputeStableHash(fullName):x8}";
        }

        /// <summary>
        ///     起動ごとに変わらないハッシュ値を求める。
        /// </summary>
        /// <param name="value"> 対象の文字列。 </param>
        /// <returns> FNV-1aの32ビット値。 </returns>
        private static uint ComputeStableHash(string value)
        {
            const uint offsetBasis = 2166136261;
            const uint prime = 16777619;

            uint hash = offsetBasis;
            unchecked
            {
                // string.GetHashCodeは起動ごとに変わりうるため、ファイル名には固定の計算を使う。
                foreach (char character in value) { hash = (hash ^ character) * prime; }
            }

            return hash;
        }

        #endregion
    }
}
