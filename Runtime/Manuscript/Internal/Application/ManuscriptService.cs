using System;
using System.Threading;
using System.Threading.Tasks;

using Logger = SymphonyFramework.Debugger.Logger;

namespace SymphonyFramework.ManuscriptModule
{
    /// <summary>
    ///     キャッシュしたセーブデータの読み込み・保存・削除を統括する。
    /// </summary>
    /// <remarks>
    ///     状態は<see cref="EntryRegistry"/>、I/Oと直列化は<see cref="LoaderOperationRunner"/>へ委譲する。
    /// </remarks>
    internal sealed class ManuscriptService
    {
        #region 外部向けAPI

        /// <summary>
        ///     エントリの管理先とローダー操作の実行先を指定して生成する。
        /// </summary>
        /// <param name="registry"> エントリを所有するレジストリ。 </param>
        /// <param name="runner"> ローダー操作の実行先。 </param>
        public ManuscriptService(EntryRegistry registry, LoaderOperationRunner runner)
        {
            // 状態管理とI/Oのどちらが欠けても操作できないため、生成時に拒否する。
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _runner = runner ?? throw new ArgumentNullException(nameof(runner));
        }

        /// <summary> 表示内容が変わりうる操作の完了時に発行される。 </summary>
        /// <remarks> 操作を完了させたスレッドで発行する。 </remarks>
        internal event Action OnStateChanged;

        /// <summary>
        ///     指定型の永続化データが存在するか確認する。
        /// </summary>
        /// <param name="dataType"> 対象のセーブデータ型。 </param>
        /// <returns> 永続化データが存在する場合はtrue。 </returns>
        public bool Exists(Type dataType)
        {
            // 操作中に設定が変わっても同じI/O実装で例外文脈まで揃うよう、先にローダーを固定する。
            LoaderStrategy loader = _runner.GetLoader();
            return LoaderOperationRunner.Execute(
                OperationEnum.Exists,
                dataType,
                loader,
                () => loader.Exists(dataType));
        }

        /// <summary>
        ///     読み込み済みのインスタンスを取得する。
        /// </summary>
        /// <remarks>
        ///     PlayerLoopで進むLoaderを完了不能にしないよう、暗黙の同期読み込みは行わない。
        /// </remarks>
        /// <param name="dataType"> 対象のセーブデータ型。 </param>
        /// <returns> 読み込み済みのインスタンス。 </returns>
        /// <exception cref="InvalidOperationException"> 対象型がまだ読み込まれていない場合。 </exception>
        public Content Get(Type dataType)
        {
            // 判定と取得の間に削除や破棄が割り込まないよう、1回の問い合わせで両方を確定する。
            if (_registry.TryGetLoaded(dataType, out Content content)) { return content; }

            // 既定値キャッシュを永続化データと誤認させないよう、明示的なロード完了を要求する。
            throw new InvalidOperationException(
                $"[{nameof(Manuscript)}] {dataType.Name} はまだ読み込まれていません。"
                + $" 先に await {nameof(Manuscript)}.{nameof(Manuscript.LoadAsync)}<{dataType.Name}>() を呼んでください。");
        }

        /// <summary>
        ///     指定型が読み込み済みか確認する。
        /// </summary>
        /// <param name="dataType"> 対象のセーブデータ型。 </param>
        /// <returns> 読み込み済みの場合はtrue。 </returns>
        public bool IsLoaded(Type dataType) => _registry.IsLoaded(dataType);

        /// <summary>
        ///     指定型の永続化データを読み込み、キャッシュを差し替える。
        /// </summary>
        /// <remarks>
        ///     同じ型の読み込みが進行中なら、その結果を共有する。中断は呼び出しごとに独立する。
        /// </remarks>
        /// <param name="dataType"> 対象のセーブデータ型。 </param>
        /// <param name="token"> この呼び出しの待機を中断するためのトークン。 </param>
        /// <returns> 読み込んだインスタンスと読み込みの経路。 </returns>
        public Task<LoadResult<Content>> LoadAsync(Type dataType, CancellationToken token = default)
        {
            // 開始前に中断された要求では、キャッシュの作成も読み込みの共有も行わない。
            if (token.IsCancellationRequested) { return Task.FromCanceled<LoadResult<Content>>(token); }

            // 加入の判定と登録を1回で行い、同時に呼ばれても読み込みを1つにする。
            LoadOperation operation = _registry.JoinOrAddLoad(dataType, out bool isAdded);
            if (isAdded) { _ = RunLoadAsync(dataType, operation); }

            return operation.WaitAsync(token);
        }

        /// <summary>
        ///     指定型のキャッシュを保存先へ非同期に書き込む。
        /// </summary>
        /// <param name="dataType"> 対象のセーブデータ型。 </param>
        /// <param name="token"> 処理を中断するためのトークン。 </param>
        /// <returns> 保存の完了を表すTask。 </returns>
        public async Task SaveAsync(Type dataType, CancellationToken token = default)
        {
            using (await _runner.EnterAsync(dataType, token))
            {
                // 先行する読み込みや削除が差し替えた後の内容を保存するため、順番が来てから取得する。
                Content content = _registry.GetOrCreate(dataType).Content;
                LoaderStrategy loader = _runner.GetLoader();

                // 保存日時の更新と復元をStrategyへ委ね、失敗には操作文脈を付与する。
                await LoaderOperationRunner.ExecuteAsync(
                    OperationEnum.Save,
                    dataType,
                    loader,
                    () => loader.SaveAsync(dataType, content, token));

                // 保存に成功したキャッシュは保存先と一致するため、読み込み済みとして扱う。
                _registry.MarkLoaded(dataType, content);
            }

            RaiseStateChanged();
        }

        /// <summary>
        ///     指定型の永続化データを削除し、キャッシュを既定値へ差し替える。
        /// </summary>
        /// <remarks> 削除または既定値の生成に失敗した場合は、未読み込み状態を維持する。 </remarks>
        /// <param name="dataType"> 対象のセーブデータ型。 </param>
        /// <param name="token"> 処理を中断するためのトークン。 </param>
        /// <returns> 削除の完了を表すTask。 </returns>
        public async Task DeleteAsync(Type dataType, CancellationToken token = default)
        {
            try
            {
                using (await _runner.EnterAsync(dataType, token))
                {
                    // 削除と既定値の生成を同じローダーへ固定する。
                    LoaderStrategy loader = _runner.GetLoader();

                    // 削除中のキャッシュを読み込み済みとして取得させないよう、I/Oより先に状態を解除する。
                    EntryEntity entry = _registry.GetOrCreate(dataType);
                    _registry.MarkUnloaded(dataType);

                    await LoaderOperationRunner.ExecuteAsync(
                        OperationEnum.Delete,
                        dataType,
                        loader,
                        () => loader.DeleteAsync(dataType, token));

                    // 保存値が無い読み込みとして、Strategyが定める既定状態へ差し替える。
                    LoadResult<Content> result = await LoaderOperationRunner.ExecuteAsync(
                        OperationEnum.Load,
                        dataType,
                        loader,
                        () => loader.LoadAsync(dataType, token));
                    ReplaceContent(entry, result.Data);
                }
            }
            finally
            {
                // 途中で失敗しても未読み込みへ変わっているため、成否に関係なく表示へ反映する。
                RaiseStateChanged();
            }
        }

        /// <summary>
        ///     現在選択されているローダーを取得する。
        /// </summary>
        /// <remarks> 未解決の場合はresolverから取得する。 </remarks>
        /// <returns> 現在のローダー。 </returns>
        public LoaderStrategy GetCurrentLoader() => _runner.GetLoader();

        /// <summary>
        ///     ローダーとキャッシュを破棄する。
        /// </summary>
        /// <remarks> 次回アクセス時にローダーを再解決する。 </remarks>
        public void Reset()
        {
            // 次回操作へ変更後のConfigを反映できるよう、解決済みローダーを先に破棄する。
            _runner.ResetLoader();

            // 実際にキャッシュ状態が変わった場合だけ、表示側へ破棄を通知する。
            if (_registry.Clear()) { RaiseStateChanged(); }
        }

        #endregion

        #region 内部処理

        private readonly EntryRegistry _registry;
        private readonly LoaderOperationRunner _runner;

        /// <summary>
        ///     共有する読み込みを実行し、結果を待っている全ての呼び出しへ伝える。
        /// </summary>
        /// <param name="dataType"> 対象のセーブデータ型。 </param>
        /// <param name="operation"> 結果を共有する読み込み。 </param>
        /// <returns> 読み込みの終了を表すTask。例外は<paramref name="operation"/>へ伝え、ここでは送出しない。 </returns>
        private async Task RunLoadAsync(Type dataType, LoadOperation operation)
        {
            LoadResult<Content> result = default;
            Exception failure = null;

            try
            {
                using (await _runner.EnterAsync(dataType, operation.Token))
                {
                    result = await LoadIntoRegistryAsync(dataType, operation.Token);
                }
            }
            catch (Exception exception)
            {
                // 失敗と中断は、共有を解除してから待っている呼び出しへ伝える。
                failure = exception;
            }

            // 完了を知った呼び出しがすぐ読み直しても、終わった読み込みへ加わらないよう先に解除する。
            _registry.RemoveLoad(dataType, operation);
            RaiseStateChanged();

            if (failure == null) { operation.Complete(result); }
            else { operation.Fail(failure); }
        }

        /// <summary>
        ///     保存先から読み込んだインスタンスで、キャッシュを差し替える。
        /// </summary>
        /// <param name="dataType"> 対象のセーブデータ型。 </param>
        /// <param name="token"> 処理を中断するためのトークン。 </param>
        /// <returns> 読み込んだインスタンスと読み込みの経路。 </returns>
        private async Task<LoadResult<Content>> LoadIntoRegistryAsync(Type dataType, CancellationToken token)
        {
            // 読み込み中の型も一覧へ出せるよう、I/O開始前に既定値のキャッシュを確保する。
            EntryEntity entry = _registry.GetOrCreate(dataType);
            LoaderStrategy loader = _runner.GetLoader();

            LoadResult<Content> result = await LoaderOperationRunner.ExecuteAsync(
                OperationEnum.Load,
                dataType,
                loader,
                () => loader.LoadAsync(dataType, token));

            // 中断を見ないローダーが完了しても、待つ呼び出しが無い結果は反映しない。
            if (token.IsCancellationRequested)
            {
                result.Data.Dispose();
                throw new OperationCanceledException(token);
            }

            ReplaceContent(entry, result.Data);
            return result;
        }

        /// <summary>
        ///     読み込んだインスタンスへキャッシュを差し替え、前のインスタンスを破棄する。
        /// </summary>
        /// <param name="entry"> 操作の開始時に取得したエントリ。 </param>
        /// <param name="content"> 差し替えるインスタンス。 </param>
        private void ReplaceContent(EntryEntity entry, Content content)
        {
            // 操作中にキャッシュが全消去された場合は、古い設定の結果を新しい状態へ混ぜない。
            if (!_registry.TryReplaceLoaded(entry, content, out Content previous))
            {
                content.Dispose();
                throw new InvalidOperationException(
                    $"[{nameof(Manuscript)}] {entry.DataType.Name} の処理中にローダーの設定が変わりました。もう一度読み込んでください。");
            }

            // 前のインスタンスはキャッシュが所有していたため、利用側の破棄処理をロックの外で呼ぶ。
            previous?.Dispose();
        }

        /// <summary>
        ///     状態変更を通知する。
        /// </summary>
        /// <remarks> 表示の失敗を保存操作へ伝播させない。 </remarks>
        private void RaiseStateChanged()
        {
            try
            {
                // ViewModelの更新を操作完了と同じスレッドで同期的に通知する。
                OnStateChanged?.Invoke();
            }
            catch (Exception exception)
            {
                // 表示側の失敗を完了済みの保存操作へ逆流させず、診断可能なログだけを残す。
                Logger.LogException(exception);
            }
        }

        #endregion
    }
}
