using System;
using System.Threading;
using System.Threading.Tasks;

namespace SymphonyFramework.ManuscriptModule
{
    /// <summary>
    ///     キャッシュを経由せず、呼び出し側が所有するインスタンスを読み書きする。
    /// </summary>
    /// <remarks>
    ///     Editorの管理パネル専用。レジストリと状態変更の通知には触れない。
    ///     キャッシュ側の操作と同じ保存先を触るため、順番は<see cref="LoaderOperationRunner"/>で共有する。
    /// </remarks>
    internal sealed class DetachedContentService
    {
        #region 外部向けAPI

        /// <summary>
        ///     ローダー操作の実行先を指定して生成する。
        /// </summary>
        /// <param name="runner"> <see cref="ManuscriptService"/>と共有する実行先。 </param>
        public DetachedContentService(LoaderOperationRunner runner)
        {
            // 実行先が無ければどの操作も成立しないため、生成時に拒否する。
            _runner = runner ?? throw new ArgumentNullException(nameof(runner));
        }

        /// <summary>
        ///     指定インスタンスへ永続化データを読み込む。
        /// </summary>
        /// <param name="dataType"> 対象のセーブデータ型。 </param>
        /// <param name="target"> 読み込み先のインスタンス。 </param>
        /// <param name="token"> 処理を中断するためのトークン。 </param>
        /// <returns> 読み込みの経路。 </returns>
        public async Task<LoadStatusEnum> LoadAsync(
            Type dataType,
            Content target,
            CancellationToken token = default)
        {
            // 不変条件違反はローダーの失敗へ包まず、I/O開始前に呼び出し側へ返す。
            ValidateContent(dataType, target, nameof(target));

            using (await _runner.EnterAsync(dataType, token))
            {
                // 操作中に設定が変わっても、同じI/O実装で最後まで処理する。
                LoaderStrategy loader = _runner.GetLoader();
                return await LoaderOperationRunner.ExecuteAsync(
                    OperationEnum.Load,
                    dataType,
                    loader,
                    () => loader.LoadIntoAsync(dataType, target, token));
            }
        }

        /// <summary>
        ///     指定インスタンスを保存先へ書き込む。
        /// </summary>
        /// <param name="dataType"> 対象のセーブデータ型。 </param>
        /// <param name="source"> 保存するインスタンス。 </param>
        /// <param name="token"> 処理を中断するためのトークン。 </param>
        /// <returns> 保存の完了を表すTask。 </returns>
        public async Task SaveAsync(
            Type dataType,
            Content source,
            CancellationToken token = default)
        {
            // 不変条件違反はローダーの失敗へ包まず、I/O開始前に呼び出し側へ返す。
            ValidateContent(dataType, source, nameof(source));

            using (await _runner.EnterAsync(dataType, token))
            {
                // 操作中に設定が変わっても、同じI/O実装で最後まで処理する。
                LoaderStrategy loader = _runner.GetLoader();
                await LoaderOperationRunner.ExecuteAsync(
                    OperationEnum.Save,
                    dataType,
                    loader,
                    () => loader.SaveAsync(dataType, source, token));
            }
        }

        /// <summary>
        ///     指定型の永続化データを削除する。
        /// </summary>
        /// <param name="dataType"> 対象のセーブデータ型。 </param>
        /// <param name="token"> 処理を中断するためのトークン。 </param>
        /// <returns> 削除の完了を表すTask。 </returns>
        public async Task DeleteAsync(Type dataType, CancellationToken token = default)
        {
            // 不正な型はローダーの失敗へ包まず、保存先へ触れる前に呼び出し側へ返す。
            LoaderStrategy.ValidateDataType(dataType);

            using (await _runner.EnterAsync(dataType, token))
            {
                // 操作中に設定が変わっても、同じI/O実装で最後まで処理する。
                LoaderStrategy loader = _runner.GetLoader();
                await LoaderOperationRunner.ExecuteAsync(
                    OperationEnum.Delete,
                    dataType,
                    loader,
                    () => loader.DeleteAsync(dataType, token));
            }
        }

        #endregion

        #region 内部処理

        private readonly LoaderOperationRunner _runner;

        /// <summary>
        ///     型とインスタンスが対応するか検証する。
        /// </summary>
        /// <param name="dataType"> 対象のセーブデータ型。 </param>
        /// <param name="content"> 読み込み先または保存元。 </param>
        /// <param name="parameterName"> インスタンス引数の名前。 </param>
        private static void ValidateContent(Type dataType, Content content, string parameterName)
        {
            // 型契約を先に確定し、以降のインスタンス判定を安全に行う。
            LoaderStrategy.ValidateDataType(dataType);

            // 復元先または保存元が無い要求は、ローダーへ渡す前に拒否する。
            if (content == null) { throw new ArgumentNullException(parameterName); }

            // 指定型と実体が異なると保存形式の型契約が崩れるため拒否する。
            if (!dataType.IsInstanceOfType(content))
            {
                throw new ArgumentException(
                    $"{dataType.Name} のインスタンスを指定してください。",
                    parameterName);
            }
        }

        #endregion
    }
}
