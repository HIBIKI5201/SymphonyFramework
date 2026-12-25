using System;
using System.Threading;
using System.Threading.Tasks;
using SymphonyFramework.Debugger;

using UnityEngine;


using Logger = SymphonyFramework.Debugger.Logger;

namespace SymphonyFramework.ManuscriptModule
{
    /// <summary>
    ///     利用側がJSON変換と永続化処理を差し替える抽象Strategyを提供する。
    /// </summary>
    /// <remarks>
    ///     セーブデータのライフサイクルは基底型が保証し、操作は<see cref="Manuscript"/>が呼び出す。
    /// </remarks>
    [Serializable]
    public abstract class LoaderStrategy
    {
        #region 内部処理

        /// <summary>
        ///     指定した型の永続化データが存在するか確認する。
        /// </summary>
        /// <param name="dataType"> 確認するセーブデータ型。 </param>
        /// <returns> 永続化データが存在する場合はtrue。 </returns>
        internal bool Exists(Type dataType)
        {
            // 保存先へ不正な型を渡さないよう、I/Oより先に共通契約を検証する。
            ValidateDataType(dataType);
            return ExistsCore(dataType);
        }

        /// <summary>
        ///     永続化されたJSONを新しいインスタンスへ復元する。
        /// </summary>
        /// <remarks>
        ///     本体が壊れていれば退避して控えを試し、控えも使えない場合だけ既定値を返す。
        ///     どの経路で完了したかは戻り値で区別できる。
        /// </remarks>
        /// <param name="dataType"> 復元するセーブデータ型。 </param>
        /// <param name="token"> 処理を中断するためのトークン。 </param>
        /// <returns> 復元したインスタンスと読み込みの経路。 </returns>
        internal async Task<LoadResult<Content>> LoadAsync(Type dataType, CancellationToken token = default)
        {
            // I/O開始前に型とキャンセル状態を検証する。
            ValidateDataType(dataType);
            token.ThrowIfCancellationRequested();

            string json = await LoadJsonAsync(dataType, token);
            bool hasJson = !string.IsNullOrEmpty(json);

            // 本体を復元できた場合は、控えを読まずに終える。
            if (hasJson && TryRestore(dataType, json, "本体", out Content restored))
            {
                return new LoadResult<Content>(restored, LoadStatusEnum.Loaded);
            }

            // 次の保存で壊れた内容が失われないよう、控えを読む前に退避する。
            if (hasJson) { await SetAsideCorruptedAsync(dataType, json, token); }

            // 本体が無い場合も、保存の途中で終了して控えだけが残った可能性があるため控えを試す。
            string backupJson = await LoadBackupJsonAsync(dataType, token);
            bool hasBackup = !string.IsNullOrEmpty(backupJson);
            if (hasBackup && TryRestore(dataType, backupJson, "控えの", out Content recovered))
            {
                Logger.LogDirect(
                    $"[{GetType().Name}]\n{dataType.Name} を控えから復元しました。",
                    LogKindEnum.Warning);
                return new LoadResult<Content>(recovered, LoadStatusEnum.RecoveredFromBackup);
            }

            Content created = CreateDefault(dataType);

            // 保存値があったのに復元できなかった場合を、初回の読み込みと区別する。
            if (hasJson || hasBackup)
            {
                Logger.LogDirect(
                    $"[{GetType().Name}]\n{dataType.Name} の保存値を復元できないため、既定値で生成しました。",
                    LogKindEnum.Warning);
                return new LoadResult<Content>(created, LoadStatusEnum.Corrupted);
            }

            Logger.LogDirectForDebug($"[{GetType().Name}]\n{dataType.Name} のデータが見つからないので生成しました。");
            return new LoadResult<Content>(created, LoadStatusEnum.CreatedDefault);
        }

        /// <summary>
        ///     永続化されたJSONを既存のインスタンスへ復元する。
        /// </summary>
        /// <remarks> 管理パネルのように、呼び出し側がインスタンスを所有する場合に使う。 </remarks>
        /// <param name="dataType"> 復元するセーブデータ型。 </param>
        /// <param name="target"> 復元結果で上書きするインスタンス。 </param>
        /// <param name="token"> 処理を中断するためのトークン。 </param>
        /// <returns> 読み込みの経路。 </returns>
        internal async Task<LoadStatusEnum> LoadIntoAsync(
            Type dataType,
            Content target,
            CancellationToken token = default)
        {
            // I/O開始前に型、復元先、キャンセル状態を検証する。
            Validate(dataType, target, token);

            LoadResult<Content> result = await LoadAsync(dataType, token);
            try
            {
                // 復元先に前の値を残さないよう、既定値を含む全項目を保存形式の経路で転写する。
                OverwriteFromJson(dataType, SerializeToJson(dataType, result.Data), target);
                target.SaveDate = result.Data.SaveDate;
            }
            finally
            {
                // 転写用のインスタンスが利用側の資源を保持していても、成否に関係なく解放する。
                result.Data.Dispose();
            }

            return result.Status;
        }

        /// <summary>
        ///     指定インスタンスをJSONへ変換して永続化する。
        /// </summary>
        /// <param name="dataType"> 保存するセーブデータ型。 </param>
        /// <param name="data"> 保存するインスタンス。 </param>
        /// <param name="token"> 処理を中断するためのトークン。 </param>
        internal async Task SaveAsync(
            Type dataType,
            Content data,
            CancellationToken token = default)
        {
            // シリアライズやI/Oより先に型、保存内容、キャンセル状態を検証する。
            Validate(dataType, data, token);

            // 書き込み失敗時にメモリ上の保存日時だけが進まないよう、更新前の値を退避する。
            string previousSaveDate = data.SaveDate;
            data.UpdateSaveDate();

            try
            {
                // 保存日時を含む現在状態を派生形式へ変換し、派生先のI/Oへ渡す。
                string json = SerializeToJson(dataType, data);
                await SaveJsonAsync(dataType, json, token);
            }
            catch
            {
                // 永続化に失敗した場合は、保存済み状態を示す日時を操作前へ戻して再送出する。
                data.SaveDate = previousSaveDate;
                throw;
            }

            Logger.LogDirectForDebug($"[{GetType().Name}]\nデータをセーブしました。 date : {data.SaveDate}\n{data}");
        }

        /// <summary>
        ///     指定した型の永続化データを削除する。
        /// </summary>
        /// <param name="dataType"> 削除するセーブデータ型。 </param>
        /// <param name="token"> 処理を中断するためのトークン。 </param>
        internal async Task DeleteAsync(Type dataType, CancellationToken token = default)
        {
            // 無効な型や開始前のキャンセルでは保存先へ副作用を発生させない。
            ValidateDataType(dataType);
            token.ThrowIfCancellationRequested();
            await DeleteCoreAsync(dataType, token);
        }

        /// <summary>
        ///     派生ローダー固有の保存先にデータが存在するか確認する。
        /// </summary>
        protected abstract bool ExistsCore(Type dataType);

        /// <summary>
        ///     派生ローダー固有の保存先からJSONを読み込む。
        /// </summary>
        protected abstract Awaitable<string> LoadJsonAsync(Type dataType, CancellationToken token);

        /// <summary>
        ///     派生ローダー固有の控えからJSONを読み込む。
        /// </summary>
        /// <remarks>
        ///     本体が無いか、復元できなかった場合だけ呼ばれる。控えを持つローダーがoverrideする。
        /// </remarks>
        /// <param name="dataType"> 対象のセーブデータ型。 </param>
        /// <param name="token"> 処理を中断するためのトークン。 </param>
        /// <returns> 控えのJSON。控えが無い場合はnullか空文字列。 </returns>
        protected virtual Awaitable<string> LoadBackupJsonAsync(Type dataType, CancellationToken token)
        {
            // 控えを持たないローダーでは、控えが無いものとして既定値の生成へ進める。
            return SymphonyFramework.Utility.Awaitable.FromResult(string.Empty);
        }

        /// <summary>
        ///     復元できなかった本体を、次の保存で失われない場所へ退避する。
        /// </summary>
        /// <remarks>
        ///     既定では何もしない。退避先を持つローダーがoverrideする。
        ///     ここで例外を出すと、壊れた内容を失わないよう読み込み全体が失敗する。
        /// </remarks>
        /// <param name="dataType"> 対象のセーブデータ型。 </param>
        /// <param name="json"> 復元できなかったJSON。 </param>
        /// <param name="token"> 処理を中断するためのトークン。 </param>
        protected virtual Awaitable SetAsideCorruptedAsync(
            Type dataType,
            string json,
            CancellationToken token)
        {
            // 退避先を持たないローダーでは、保存先を変更せずに完了する。
            return SymphonyFramework.Utility.Awaitable.Completed();
        }

        /// <summary>
        ///     派生ローダー固有の保存先へJSONを書き込む。
        /// </summary>
        protected abstract Awaitable SaveJsonAsync(Type dataType, string json, CancellationToken token);

        /// <summary>
        ///     派生ローダー固有の保存先からデータを削除する。
        /// </summary>
        protected abstract Awaitable DeleteCoreAsync(Type dataType, CancellationToken token);

        /// <summary>
        ///     指定インスタンスを派生ローダーのJSON形式へ変換する。
        /// </summary>
        protected abstract string SerializeToJson(Type dataType, Content data);

        /// <summary>
        ///     JSONの内容を既存のセーブデータへ上書きする。
        /// </summary>
        protected abstract void OverwriteFromJson(Type dataType, string json, Content data);

        /// <summary>
        ///     JSONを新しいインスタンスへ復元する。
        /// </summary>
        /// <param name="dataType"> 復元するセーブデータ型。 </param>
        /// <param name="json"> 復元するJSON。 </param>
        /// <param name="sourceName"> ログへ出す復元元の名前。 </param>
        /// <param name="restored"> 復元したインスタンス。失敗した場合はnull。 </param>
        /// <returns> 復元できた場合はtrue。 </returns>
        private bool TryRestore(Type dataType, string json, string sourceName, out Content restored)
        {
            // 保存時に存在しなかった項目へ型の既定値を残すため、既定状態のインスタンスへ上書きする。
            Content content = CreateDefault(dataType);

            try
            {
                OverwriteFromJson(dataType, json, content);
                restored = content;
                return true;
            }
            catch (OperationCanceledException)
            {
                // 中断はデータの破損ではないため、退避や控えの復元へ進めず呼び出し側へ返す。
                content.Dispose();
                throw;
            }
            catch (Exception ex)
            {
                // 途中まで上書きされたインスタンスは使わず、破損として次の復元元へ進める。
                content.Dispose();
                restored = null;
                Logger.LogDirect(
                    $"[{GetType().Name}]\n{dataType.Name} の{sourceName}データ復元に失敗しました。\n{ex.Message}",
                    LogKindEnum.Warning);
                return false;
            }
        }

        /// <summary>
        ///     指定型の既定状態を表すインスタンスを作る。
        /// </summary>
        /// <param name="dataType"> 生成するセーブデータ型。 </param>
        /// <returns> 保存日時を持たない新しいインスタンス。 </returns>
        private static Content CreateDefault(Type dataType)
        {
            // 利用側のデフォルトコンストラクタを既定値の正本とし、未保存の状態を日時で区別する。
            Content content = (Content)Activator.CreateInstance(dataType);
            content.ClearSaveDate();
            return content;
        }

        /// <summary>
        ///     セーブデータ型、インスタンス、キャンセル状態を検証する。
        /// </summary>
        private static void Validate(Type dataType, Content data, CancellationToken token)
        {
            // 型契約を先に確定し、以降のインスタンス判定を安全に行う。
            ValidateDataType(dataType);

            // 復元先または保存元が無い要求は、Serializerへ渡す前に拒否する。
            if (data == null) { throw new ArgumentNullException(nameof(data)); }

            // 指定型と実体が異なると保存形式の型契約が崩れるため拒否する。
            if (!dataType.IsInstanceOfType(data))
            {
                throw new ArgumentException($"{dataType.Name} のインスタンスを指定してください。", nameof(data));
            }

            // 検証中に届いたキャンセルでもI/Oを開始しない。
            token.ThrowIfCancellationRequested();
        }

        /// <summary>
        ///     セーブ対象として生成可能な具象型であることを検証する。
        /// </summary>
        internal static void ValidateDataType(Type dataType)
        {
            // 型情報が無い要求は後続のリフレクションへ渡さず、引数違反として通知する。
            if (dataType == null) { throw new ArgumentNullException(nameof(dataType)); }

            // 既定値生成と基底ライフサイクルの両方を保証できる具象クラスだけを受け入れる。
            if (!dataType.IsClass
                || dataType.IsAbstract
                || dataType.IsGenericTypeDefinition
                || dataType.GetConstructor(Type.EmptyTypes) == null
                || !typeof(Content).IsAssignableFrom(dataType))
            {
                throw new ArgumentException(
                    $"セーブ対象は {nameof(Content)} を継承したデフォルトコンストラクタ付き具象クラスにしてください。",
                    nameof(dataType));
            }
        }

        #endregion
    }
}
