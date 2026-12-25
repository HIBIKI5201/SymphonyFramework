using System;
using System.Collections.Generic;

namespace SymphonyFramework.ManuscriptModule
{
    /// <summary>
    ///     セーブデータ型ごとのEntityを所有する。
    /// </summary>
    /// <remarks> 排他制御を一括で持ち、Service側へ公開しない。 </remarks>
    internal sealed class EntryRegistry
    {
        #region 外部向けAPI

        /// <summary> 保持状態が変化するたびに増える版番号。 </summary>
        /// <remarks>
        ///     エントリの作成、読み込み状態の変化、全消去で増える。
        ///     キャッシュ内容の書き換えでは増えないため、保存日時の変化は検出できない。
        /// </remarks>
        public int Version
        {
            get
            {
                lock (_lock)
                {
                    // 版番号と状態を同じ同期単位で読み取る。
                    return _version;
                }
            }
        }

        /// <summary>
        ///     指定型のエントリを取得または作成する。
        /// </summary>
        /// <remarks> 新規作成時は既定値を使用し、永続化データを読み込まない。 </remarks>
        /// <param name="dataType"> 対象のセーブデータ型。 </param>
        /// <returns> 既存または新規作成したエントリ。 </returns>
        public EntryEntity GetOrCreate(Type dataType)
        {
            // 内容を保持する既存エントリは、読み込み済みかどうかに関係なく再利用する。
            if (TryGetEntry(dataType, out EntryEntity existing)) { return existing; }

            // コンストラクタは利用側のコードなので、ロックの外で既定値のキャッシュを作る。
            EntryEntity created = new(dataType, (Content)Activator.CreateInstance(dataType));

            lock (_lock)
            {
                // 作成中に別の呼び出しが登録していなければ、この既定値を登録する。
                if (!_entries.TryGetValue(dataType, out existing))
                {
                    _entries.Add(dataType, created);
                    _version++;
                    return created;
                }
            }

            // 先に登録された方を正本とし、使わない既定値は破棄する。
            created.ReleaseContent();
            return existing;
        }

        /// <summary>
        ///     指定型が読み込み済みとして記録されているか確認する。
        /// </summary>
        /// <param name="dataType"> 対象のセーブデータ型。 </param>
        /// <returns> 読み込み済みの場合はtrue。 </returns>
        public bool IsLoaded(Type dataType)
        {
            lock (_lock)
            {
                // 既定値のキャッシュ作成だけでは、永続化データの読み込み済みと扱わない。
                return _entries.TryGetValue(dataType, out EntryEntity entry) && entry.IsLoaded;
            }
        }

        /// <summary>
        ///     読み込み済みのインスタンスを取得する。
        /// </summary>
        /// <param name="dataType"> 対象のセーブデータ型。 </param>
        /// <param name="content"> 読み込み済みのインスタンス。未読み込みの場合はnull。 </param>
        /// <returns> 読み込み済みの場合はtrue。 </returns>
        public bool TryGetLoaded(Type dataType, out Content content)
        {
            lock (_lock)
            {
                // 読み込み状態と内容を同じ同期単位で読み、途中の変化を混ぜない。
                bool isLoaded = _entries.TryGetValue(dataType, out EntryEntity entry) && entry.IsLoaded;
                content = isLoaded ? entry.Content : null;
                return isLoaded;
            }
        }

        /// <summary>
        ///     エントリの内容を、読み込みが終わったインスタンスへ差し替える。
        /// </summary>
        /// <param name="entry"> 読み込みの開始時に取得したエントリ。 </param>
        /// <param name="content"> 読み込んだインスタンス。 </param>
        /// <param name="previous"> 差し替え前のインスタンス。差し替えなかった場合はnull。 </param>
        /// <returns> 差し替えた場合はtrue。エントリが消去済みの場合はfalse。 </returns>
        public bool TryReplaceLoaded(EntryEntity entry, Content content, out Content previous)
        {
            lock (_lock)
            {
                // 読み込み中に全消去されたエントリへは、古い結果を反映しない。
                if (!_entries.TryGetValue(entry.DataType, out EntryEntity current)
                    || !ReferenceEquals(current, entry))
                {
                    previous = null;
                    return false;
                }

                previous = entry.ReplaceLoaded(content);
                _version++;
                return true;
            }
        }

        /// <summary>
        ///     指定インスタンスが現在のキャッシュと同一の場合だけ読み込み済みにする。
        /// </summary>
        /// <param name="dataType"> 対象のセーブデータ型。 </param>
        /// <param name="content"> 読み込みに使用したインスタンス。 </param>
        public void MarkLoaded(Type dataType, Content content)
        {
            lock (_lock)
            {
                // エントリが消去済み、または既に読み込み済みなら状態を変更しない。
                if (!_entries.TryGetValue(dataType, out EntryEntity entry)
                    || entry.IsLoaded)
                {
                    return;
                }

                // 読み込み中に差し替えられていない現在のインスタンスだけを完了状態へ進める。
                if (entry.MarkLoadedIfCurrent(content)) { _version++; }
            }
        }

        /// <summary>
        ///     指定型の読み込み済み状態を解除する。
        /// </summary>
        /// <param name="dataType"> 対象のセーブデータ型。 </param>
        public void MarkUnloaded(Type dataType)
        {
            lock (_lock)
            {
                // 未登録または未読み込みのエントリでは、観測可能な状態変化が無いため何もしない。
                if (!_entries.TryGetValue(dataType, out EntryEntity entry)
                    || !entry.IsLoaded)
                {
                    return;
                }

                // 読み込み状態の解除と版番号の更新を同じロック内で確定する。
                entry.MarkUnloaded();
                _version++;
            }
        }

        /// <summary>
        ///     進行中の読み込みへ加わり、無ければ新しい読み込みを登録して加わる。
        /// </summary>
        /// <param name="dataType"> 対象のセーブデータ型。 </param>
        /// <param name="isAdded"> 新しい読み込みを登録した場合はtrue。呼び出し側が処理を開始する。 </param>
        /// <returns> 結果を待つ読み込み。 </returns>
        public LoadOperation JoinOrAddLoad(Type dataType, out bool isAdded)
        {
            lock (_lock)
            {
                // 判定と登録の間に別の呼び出しが割り込んで、読み込みが二重に始まらないようにする。
                if (_loads.TryGetValue(dataType, out LoadOperation current) && current.TryJoin())
                {
                    isAdded = false;
                    return current;
                }

                // 中断を決めた読み込みが残っている場合も、新しい読み込みで置き換える。
                LoadOperation added = new();
                added.TryJoin();
                _loads[dataType] = added;
                isAdded = true;
                return added;
            }
        }

        /// <summary>
        ///     終わった読み込みの登録を解除する。
        /// </summary>
        /// <param name="dataType"> 対象のセーブデータ型。 </param>
        /// <param name="operation"> 終わった読み込み。 </param>
        public void RemoveLoad(Type dataType, LoadOperation operation)
        {
            lock (_lock)
            {
                // 後から始まった別の読み込みを、古い読み込みの終了で解除しない。
                if (_loads.TryGetValue(dataType, out LoadOperation current) && ReferenceEquals(current, operation))
                {
                    _loads.Remove(dataType);
                }
            }
        }

        /// <summary>
        ///     保持している全エントリの複製を取得する。
        /// </summary>
        /// <remarks> バックグラウンドのロードと競合しないよう、ロック内で複製する。 </remarks>
        /// <returns> 保持順のEntity一覧。 </returns>
        public IReadOnlyList<EntryEntity> GetEntities()
        {
            lock (_lock)
            {
                // ロック外の列挙中にバックグラウンド処理がコレクションを変更しないよう複製する。
                return new List<EntryEntity>(_entries.Values);
            }
        }

        /// <summary>
        ///     全エントリと進行中の読み込みの登録を消去する。
        /// </summary>
        /// <returns> 消去する対象があった場合はtrue。 </returns>
        public bool Clear()
        {
            List<EntryEntity> removed;
            lock (_lock)
            {
                // エントリと進行中の読み込みのどちらも無ければ、版番号を不要に進めない。
                if (_entries.Count <= 0 && _loads.Count <= 0) { return false; }

                removed = new List<EntryEntity>(_entries.Values);

                // 進行中の読み込みは、登録の解除とエントリの消去によって新しい状態へ反映されなくなる。
                _entries.Clear();
                _loads.Clear();
                _version++;
            }

            // 利用側の破棄処理は、ロックの外で呼ぶ。
            foreach (EntryEntity entry in removed) { entry.ReleaseContent(); }

            return true;
        }

        #endregion

        #region 内部処理

        private readonly object _lock = new();
        private readonly Dictionary<Type, EntryEntity> _entries = new();
        private readonly Dictionary<Type, LoadOperation> _loads = new();

        private int _version;

        /// <summary>
        ///     登録済みのエントリを取得する。
        /// </summary>
        /// <param name="dataType"> 対象のセーブデータ型。 </param>
        /// <param name="entry"> 登録済みのエントリ。 </param>
        /// <returns> 登録済みの場合はtrue。 </returns>
        private bool TryGetEntry(Type dataType, out EntryEntity entry)
        {
            lock (_lock)
            {
                // 作成の要否を、ロックを保持したまま利用側のコードを呼ばずに判定する。
                return _entries.TryGetValue(dataType, out entry);
            }
        }

        #endregion
    }
}
