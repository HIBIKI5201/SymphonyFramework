using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using SymphonyFramework.Exceptions;

using UnityEngine;

namespace SymphonyFramework.ManuscriptModule
{
    /// <summary>
    ///     プロジェクト設定に従ってセーブデータを一括管理する。
    /// </summary>
    /// <remarks> 引数を検証して<see cref="ManuscriptService"/>へ転送し、状態は保持しない。 </remarks>
    public static class Manuscript
    {
        #region 外部向けAPI

        /// <summary>
        ///     指定型の永続化データが存在するか確認する。
        /// </summary>
        /// <exception cref="OperationException"> ローダーまたは保存先で存在確認に失敗した場合。 </exception>
        public static bool Exists<T>() where T : Content, new()
        {
            // ジェネリック制約で保証した型をType版の共通検証と処理へ渡す。
            return Exists(typeof(T));
        }

        /// <summary>
        ///     指定型の永続化データが存在するか確認する。
        /// </summary>
        /// <exception cref="OperationException"> ローダーまたは保存先で存在確認に失敗した場合。 </exception>
        public static bool Exists(Type dataType)
        {
            // 保存先へ副作用を発生させる前に公開APIの型契約を検証する。
            ValidateDataType(dataType);
            return EnsureInitialized().Exists(dataType);
        }

        /// <summary>
        ///     読み込み済みのインスタンスを取得する。
        /// </summary>
        /// <remarks> 暗黙の読み込みは行わず、初回取得前に<see cref="LoadAsync{T}"/>をawaitする。 </remarks>
        /// <exception cref="InvalidOperationException"> 対象型がまだ読み込まれていない場合。 </exception>
        public static T Get<T>() where T : Content, new()
        {
            // 型安全な戻り値を提供しつつ、取得条件はType版へ集約する。
            return (T)Get(typeof(T));
        }

        /// <summary>
        ///     読み込み済みのインスタンスを取得する。
        /// </summary>
        /// <remarks>
        ///     暗黙の読み込みは行わず、初回取得前に<see cref="LoadAsync(Type, CancellationToken)"/>をawaitする。
        /// </remarks>
        /// <exception cref="InvalidOperationException"> 対象型がまだ読み込まれていない場合。 </exception>
        public static Content Get(Type dataType)
        {
            // 未読込時に既定値キャッシュを返さないよう、Serviceの明示的な取得経路へ渡す。
            ValidateDataType(dataType);
            return EnsureInitialized().Get(dataType);
        }

        /// <summary>
        ///     指定型が読み込み済みか確認する。
        /// </summary>
        public static bool IsLoaded<T>() where T : Content, new()
        {
            // ジェネリック型をType版へ集約し、読み込み済み判定を一経路に保つ。
            return IsLoaded(typeof(T));
        }

        /// <summary>
        ///     指定型が読み込み済みか確認する。
        /// </summary>
        public static bool IsLoaded(Type dataType)
        {
            // 未初期化や無効な型を読み込み状態のfalseと混同させず、契約違反として通知する。
            ValidateDataType(dataType);
            return EnsureInitialized().IsLoaded(dataType);
        }

        /// <summary>
        ///     指定型の保存済みデータをキャッシュへ非同期に読み込む。
        /// </summary>
        /// <exception cref="OperationException"> ローダーまたは保存先で読み込みに失敗した場合。 </exception>
        /// <exception cref="OperationCanceledException"> 呼び出し側から処理が中断された場合。 </exception>
        public static Awaitable<T> LoadAsync<T>(CancellationToken token = default)
            where T : Content, new()
        {
            // Unity Awaitableへ変換する前に型と初期化状態を確定する。
            ValidateDataType(typeof(T));
            ManuscriptService service = EnsureInitialized();

            // 読み込みで差し替わったキャッシュを型付きで返すTaskを、呼び出しごとのAwaitableへ変換する。
            return SymphonyFramework.Utility.Awaitable.FromTask(LoadDataAsync<T>(service, token));
        }

        /// <summary>
        ///     指定型の保存済みデータをキャッシュへ非同期に読み込む。
        /// </summary>
        /// <exception cref="OperationException"> ローダーまたは保存先で読み込みに失敗した場合。 </exception>
        /// <exception cref="OperationCanceledException"> 呼び出し側から処理が中断された場合。 </exception>
        public static Awaitable LoadAsync(Type dataType, CancellationToken token = default)
        {
            // 無効な型ではロードTaskや既定値キャッシュを生成しない。
            ValidateDataType(dataType);

            // 重複ロード中は同じTaskが返るが、FromTaskが呼び出しごとに新しい
            // Awaitableを作るため、Awaitableを共有できないという制約と両立する。
            Task loadTask = EnsureInitialized().LoadAsync(dataType, token);
            return SymphonyFramework.Utility.Awaitable.FromTask(loadTask);
        }

        /// <summary>
        ///     指定型の保存済みデータをキャッシュへ非同期に読み込み、読み込みの経路も返す。
        /// </summary>
        /// <remarks>
        ///     保存値が無かったのか、壊れていたのかを区別したい場合に使う。
        /// </remarks>
        /// <typeparam name="T"> 対象のセーブデータ型。 </typeparam>
        /// <param name="token"> この呼び出しの待機を中断するためのトークン。 </param>
        /// <returns> 読み込んだインスタンスと読み込みの経路。 </returns>
        /// <exception cref="OperationException"> ローダーまたは保存先で読み込みに失敗した場合。 </exception>
        /// <exception cref="OperationCanceledException"> 呼び出し側から処理が中断された場合。 </exception>
        public static Awaitable<LoadResult<T>> LoadWithResultAsync<T>(CancellationToken token = default)
            where T : Content, new()
        {
            // Unity Awaitableへ変換する前に型と初期化状態を確定する。
            ValidateDataType(typeof(T));
            ManuscriptService service = EnsureInitialized();
            return SymphonyFramework.Utility.Awaitable.FromTask(LoadResultAsync<T>(service, token));
        }

        /// <summary>
        ///     指定型の保存済みデータをキャッシュへ非同期に読み込み、読み込みの経路も返す。
        /// </summary>
        /// <param name="dataType"> 対象のセーブデータ型。 </param>
        /// <param name="token"> この呼び出しの待機を中断するためのトークン。 </param>
        /// <returns> 読み込んだインスタンスと読み込みの経路。 </returns>
        /// <exception cref="OperationException"> ローダーまたは保存先で読み込みに失敗した場合。 </exception>
        /// <exception cref="OperationCanceledException"> 呼び出し側から処理が中断された場合。 </exception>
        public static Awaitable<LoadResult<Content>> LoadWithResultAsync(
            Type dataType,
            CancellationToken token = default)
        {
            // 無効な型ではロードTaskや既定値キャッシュを生成しない。
            ValidateDataType(dataType);
            return SymphonyFramework.Utility.Awaitable.FromTask(EnsureInitialized().LoadAsync(dataType, token));
        }

        /// <summary>
        ///     指定型のキャッシュを保存先へ非同期に書き込む。
        /// </summary>
        /// <exception cref="OperationException"> ローダーまたは保存先で保存に失敗した場合。 </exception>
        /// <exception cref="OperationCanceledException"> 呼び出し側から処理が中断された場合。 </exception>
        public static Awaitable SaveAsync<T>(CancellationToken token = default)
            where T : Content, new() => SaveAsync(typeof(T), token);

        /// <summary>
        ///     指定型のキャッシュを保存先へ非同期に書き込む。
        /// </summary>
        /// <exception cref="OperationException"> ローダーまたは保存先で保存に失敗した場合。 </exception>
        /// <exception cref="OperationCanceledException"> 呼び出し側から処理が中断された場合。 </exception>
        public static Awaitable SaveAsync(Type dataType, CancellationToken token = default)
        {
            // 保存日時や保存先を変更する前に、公開APIの型契約を検証する。
            ValidateDataType(dataType);
            return SymphonyFramework.Utility.Awaitable.FromTask(EnsureInitialized().SaveAsync(dataType, token));
        }

        /// <summary>
        ///     指定型の保存済みデータを削除し、キャッシュを既定値へ戻す。
        /// </summary>
        /// <exception cref="OperationException"> ローダーまたは保存先で削除または再読み込みに失敗した場合。 </exception>
        /// <exception cref="OperationCanceledException"> 呼び出し側から処理が中断された場合。 </exception>
        public static Awaitable DeleteAsync<T>(CancellationToken token = default)
            where T : Content, new() => DeleteAsync(typeof(T), token);

        /// <summary>
        ///     指定型の保存済みデータを削除し、キャッシュを既定値へ戻す。
        /// </summary>
        /// <exception cref="OperationException"> ローダーまたは保存先で削除または再読み込みに失敗した場合。 </exception>
        /// <exception cref="OperationCanceledException"> 呼び出し側から処理が中断された場合。 </exception>
        public static Awaitable DeleteAsync(Type dataType, CancellationToken token = default)
        {
            // 削除やキャッシュ状態の変更を始める前に、公開APIの型契約を検証する。
            ValidateDataType(dataType);
            return SymphonyFramework.Utility.Awaitable.FromTask(EnsureInitialized().DeleteAsync(dataType, token));
        }

        /// <summary>
        ///     キャッシュされている全エントリのスナップショットを取得する。
        /// </summary>
        /// <returns> <see cref="Type.FullName"/>のordinal昇順で並んだ読み取り専用一覧。 </returns>
        /// <exception cref="NotInitializedException"> Manuscriptが未初期化の場合。 </exception>
        public static IReadOnlyList<EntryInfo> GetEntries()
        {
            // 他のAPIと同じく、未初期化を空の一覧で隠さず明示する例外にする。
            EnsureInitialized();
            return _query.GetInfos();
        }

        #endregion

        #region 内部処理

        private static ManuscriptService _service;
        private static ManuscriptQuery _query;
        private static ManuscriptViewModel _viewModel;
        private static ManuscriptViewStore _viewStore;

        /// <summary> Save Storeが初期化済みかどうか。 </summary>
        internal static bool IsInitialized => _service != null;

        /// <summary> 状態表示に接続するViewModel。 </summary>
        /// <remarks>
        ///     未初期化の場合はnull。<see cref="OnCurrentViewModelChanged"/>で差し替えを検知する。
        /// </remarks>
        internal static ManuscriptViewModel CurrentViewModel => _viewModel;

        /// <summary> Viewの操作と問い合わせを受け付ける現在のStore。 </summary>
        /// <remarks> 未初期化の場合はnull。操作のたびに現在値を取得する。 </remarks>
        internal static ManuscriptViewStore CurrentViewStore => _viewStore;

        /// <summary> <see cref="CurrentViewModel"/>が差し替わったときに発行される。 </summary>
        /// <remarks> Save DataはEdit Modeでも初期化されるため、Play Mode遷移以外でも発行される。 </remarks>
        internal static event Action OnCurrentViewModelChanged;

        /// <summary>
        ///     ローダーとキャッシュを破棄する。
        /// </summary>
        /// <remarks> EditorのProject Settingsから呼び出し、次回アクセス時にConfigから再解決する。 </remarks>
        internal static void RefreshLoader()
        {
            // Project Settingsの変更を次回アクセス時のローダー解決へ反映する。
            ResetRuntimeState();
        }

        /// <summary>
        ///     Compositionが解決したローダーの取得処理を設定する。
        /// </summary>
        /// <param name="loaderResolver"> 現在のConfigに対応するローダーを返す処理。 </param>
        internal static void ConfigureLoaderResolver(
            Func<LoaderStrategy> loaderResolver)
        {
            // 初期化不能な構成を作らないよう、解決処理が無い設定を拒否する。
            if (loaderResolver == null) { throw new ArgumentNullException(nameof(loaderResolver)); }

            // 再設定前の購読とキャッシュを解放し、古いConfigの状態を残さない。
            _viewModel?.Dispose();
            _service?.Reset();

            // 同じRegistryをCommand、Query、ViewModel、ViewStoreで共有し、状態と表示の参照先を揃える。
            EntryRegistry registry = new();
            LoaderOperationRunner runner = new(loaderResolver);
            _service = new ManuscriptService(registry, runner);
            _query = new ManuscriptQuery(registry);
            _viewModel = new ManuscriptViewModel(_query, _service);
            _viewStore = new ManuscriptViewStore(_query, _service, new DetachedContentService(runner));

            // Editor表示が新しいViewModelとViewStoreを取得できるよう、Composition完了後に差し替えを通知する。
            OnCurrentViewModelChanged?.Invoke();
        }

        /// <summary>
        ///     ランタイム状態を初期化する。
        /// </summary>
        /// <remarks> Domain Reloadの有無に依存せず同じ状態へ戻す。 </remarks>
        internal static void ResetRuntimeState()
        {
            // Composition自体は維持し、ローダーとキャッシュだけを次回利用前の状態へ戻す。
            _service?.Reset();
        }

        /// <summary>
        ///     現在選択されているローダーを取得する。
        /// </summary>
        /// <remarks> Adaptorが選んだ実装は公開せず、状態表示用のEditorウィンドウからのみ参照する。 </remarks>
        internal static LoaderStrategy GetCurrentLoader() => EnsureInitialized().GetCurrentLoader();

        /// <summary>
        ///     読み込んだインスタンスを型付きで返す。
        /// </summary>
        /// <typeparam name="T"> 対象のセーブデータ型。 </typeparam>
        /// <param name="service"> 処理を委譲するService。 </param>
        /// <param name="token"> 処理を中断するためのトークン。 </param>
        /// <returns> 読み込み後のインスタンス。 </returns>
        private static async Task<T> LoadDataAsync<T>(
            ManuscriptService service,
            CancellationToken token)
            where T : Content, new()
        {
            // 完了直後に別の操作が割り込んでも失敗しないよう、読み込みの結果が持つ内容を返す。
            LoadResult<Content> result = await service.LoadAsync(typeof(T), token);
            return (T)result.Data;
        }

        /// <summary>
        ///     読み込んだインスタンスと経路を型付きで返す。
        /// </summary>
        /// <typeparam name="T"> 対象のセーブデータ型。 </typeparam>
        /// <param name="service"> 処理を委譲するService。 </param>
        /// <param name="token"> 処理を中断するためのトークン。 </param>
        /// <returns> 読み込んだインスタンスと読み込みの経路。 </returns>
        private static async Task<LoadResult<T>> LoadResultAsync<T>(
            ManuscriptService service,
            CancellationToken token)
            where T : Content, new()
        {
            // 経路を保ったまま、内容だけを利用側の型へ変換する。
            LoadResult<Content> result = await service.LoadAsync(typeof(T), token);
            return new LoadResult<T>((T)result.Data, result.Status);
        }

        /// <summary>
        ///     Compositionからローダーが注入済みであることを確認する。
        /// </summary>
        /// <returns> 処理を委譲するService。 </returns>
        private static ManuscriptService EnsureInitialized()
        {
            // 未初期化をNullReferenceExceptionへ遅延させず、必要なCompositionを明示する例外へ変換する。
            return _service ?? throw new NotInitializedException(typeof(Manuscript));
        }

        /// <summary>
        ///     ストアで扱える既定コンストラクタ付き具象型か検証する。
        /// </summary>
        private static void ValidateDataType(Type dataType)
        {
            // 型情報が無い要求はリフレクションへ渡さず、引数違反として通知する。
            if (dataType == null) { throw new ArgumentNullException(nameof(dataType)); }

            // 抽象型や未構築のジェネリック型は既定値キャッシュを生成できないため拒否する。
            if (!dataType.IsClass || dataType.IsAbstract || dataType.IsGenericTypeDefinition)
            {
                throw new ArgumentException("セーブ対象は new() 可能な具象クラスにしてください。", nameof(dataType));
            }

            // 保存値が無い場合に既定インスタンスを生成できることを保証する。
            if (dataType.GetConstructor(Type.EmptyTypes) == null)
            {
                throw new ArgumentException("デフォルトコンストラクタが必要です。", nameof(dataType));
            }

            // 保存日時と破棄の共通ライフサイクルを持たない型は保存対象にしない。
            if (!typeof(Content).IsAssignableFrom(dataType))
            {
                throw new ArgumentException($"{nameof(Content)} を継承した型を指定してください。", nameof(dataType));
            }
        }

        #endregion
    }
}
