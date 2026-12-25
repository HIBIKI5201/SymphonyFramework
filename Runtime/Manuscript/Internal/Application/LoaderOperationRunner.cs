using System;
using System.Threading;
using System.Threading.Tasks;

namespace SymphonyFramework.ManuscriptModule
{
    /// <summary>
    ///     ローダーの解決、操作の直列化、失敗時の例外変換をまとめて行う。
    /// </summary>
    /// <remarks>
    ///     キャッシュを扱う<see cref="ManuscriptService"/>と、扱わない<see cref="DetachedContentService"/>が
    ///     同じ保存先を触るため、両者で1つのインスタンスを共有する。
    /// </remarks>
    internal sealed class LoaderOperationRunner
    {
        #region 外部向けAPI

        /// <summary>
        ///     ローダーの解決処理を指定して生成する。
        /// </summary>
        /// <param name="loaderResolver"> 現在のConfigに対応するローダーを返す処理。 </param>
        public LoaderOperationRunner(Func<LoaderStrategy> loaderResolver)
        {
            // I/Oの実装を解決できなければ何も実行できないため、生成時に拒否する。
            _loaderResolver = loaderResolver ?? throw new ArgumentNullException(nameof(loaderResolver));
        }

        /// <summary>
        ///     現在のローダーを返す。
        /// </summary>
        /// <remarks> 未解決の場合はresolverから取得し、<see cref="ResetLoader"/>まで使い続ける。 </remarks>
        /// <returns> 現在のローダー。 </returns>
        public LoaderStrategy GetLoader()
        {
            int generation;
            lock (_lock)
            {
                // 全操作で保存形式と保存先を揃えるため、解決済みなら再利用する。
                if (_cachedLoader != null) { return _cachedLoader; }

                generation = _loaderGeneration;
            }

            // 解決処理は外部のコードなので、ロックの外で呼ぶ。
            LoaderStrategy resolved = _loaderResolver();

            // Config未設定を後続のNullReferenceExceptionにせず、初期化契約の違反として通知する。
            if (resolved == null)
            {
                throw new InvalidOperationException(
                    $"[{nameof(Manuscript)}] ローダーの解決結果がnullです。");
            }

            lock (_lock)
            {
                // 解決中に破棄されていれば古い設定の結果なので、キャッシュせずこの操作だけで使う。
                if (generation != _loaderGeneration) { return resolved; }

                // 同時に解決した操作がある場合は、先にキャッシュされた方へ揃える。
                _cachedLoader ??= resolved;
                return _cachedLoader;
            }
        }

        /// <summary>
        ///     解決済みのローダーを破棄し、次の操作で解決し直す。
        /// </summary>
        public void ResetLoader()
        {
            lock (_lock)
            {
                // 解決中の操作が古い結果をキャッシュしないよう、世代も進める。
                _cachedLoader = null;
                _loaderGeneration++;
            }
        }

        /// <summary>
        ///     指定型の操作の順番を待つ。
        /// </summary>
        /// <param name="dataType"> 操作するセーブデータ型。 </param>
        /// <param name="token"> 待機を中断するためのトークン。 </param>
        /// <returns> 破棄すると次の操作へ順番を渡すハンドル。 </returns>
        public Task<KeyedOperationGate.Releaser> EnterAsync(Type dataType, CancellationToken token) =>
            _gate.EnterAsync(dataType, token);

        /// <summary>
        ///     ローダーの同期操作へ、操作対象の文脈を付けて実行する。
        /// </summary>
        /// <typeparam name="TResult"> 操作の結果の型。 </typeparam>
        /// <param name="operation"> 実行する操作。 </param>
        /// <param name="dataType"> 操作対象のセーブデータ型。 </param>
        /// <param name="loader"> 操作に使用するローダー。 </param>
        /// <param name="execute"> 実行するローダー処理。 </param>
        /// <returns> 操作の結果。 </returns>
        public static TResult Execute<TResult>(
            OperationEnum operation,
            Type dataType,
            LoaderStrategy loader,
            Func<TResult> execute)
        {
            try
            {
                return execute();
            }
            catch (Exception ex) when (ShouldWrap(ex))
            {
                // 保存先固有の例外へ、操作・データ型・ローダー型を付けて公開する。
                throw new OperationException(operation, dataType, loader.GetType(), ex);
            }
        }

        /// <summary>
        ///     ローダーの非同期操作へ、操作対象の文脈を付けて実行する。
        /// </summary>
        /// <typeparam name="TResult"> 操作の結果の型。 </typeparam>
        /// <param name="operation"> 実行する操作。 </param>
        /// <param name="dataType"> 操作対象のセーブデータ型。 </param>
        /// <param name="loader"> 操作に使用するローダー。 </param>
        /// <param name="execute"> 実行するローダー処理。 </param>
        /// <returns> 操作の結果。 </returns>
        public static async Task<TResult> ExecuteAsync<TResult>(
            OperationEnum operation,
            Type dataType,
            LoaderStrategy loader,
            Func<Task<TResult>> execute)
        {
            try
            {
                return await execute();
            }
            catch (Exception ex) when (ShouldWrap(ex))
            {
                // 保存形式やI/O固有の例外を、利用側が一貫して扱える例外へ変換する。
                throw new OperationException(operation, dataType, loader.GetType(), ex);
            }
        }

        /// <summary>
        ///     結果を返さないローダーの非同期操作へ、操作対象の文脈を付けて実行する。
        /// </summary>
        /// <param name="operation"> 実行する操作。 </param>
        /// <param name="dataType"> 操作対象のセーブデータ型。 </param>
        /// <param name="loader"> 操作に使用するローダー。 </param>
        /// <param name="execute"> 実行するローダー処理。 </param>
        /// <returns> 操作の完了を表すTask。 </returns>
        public static async Task ExecuteAsync(
            OperationEnum operation,
            Type dataType,
            LoaderStrategy loader,
            Func<Task> execute)
        {
            try
            {
                await execute();
            }
            catch (Exception ex) when (ShouldWrap(ex))
            {
                // 保存形式やI/O固有の例外を、利用側が一貫して扱える例外へ変換する。
                throw new OperationException(operation, dataType, loader.GetType(), ex);
            }
        }

        #endregion

        #region 内部処理

        private readonly object _lock = new();
        private readonly KeyedOperationGate _gate = new();
        private readonly Func<LoaderStrategy> _loaderResolver;

        private LoaderStrategy _cachedLoader;
        private int _loaderGeneration;

        /// <summary>
        ///     例外へ操作の文脈を付ける必要があるか判定する。
        /// </summary>
        /// <param name="exception"> 判定する例外。 </param>
        /// <returns> 中断でも、文脈を付け終えた例外でもない場合はtrue。 </returns>
        private static bool ShouldWrap(Exception exception) =>
            exception is not OperationCanceledException && exception is not OperationException;

        #endregion
    }
}
