using System;
using UnityEngine.Scripting.APIUpdating;

namespace SymphonyFramework.ManuscriptModule
{
    /// <summary>
    ///     キャッシュされたセーブデータの読み取り用スナップショットを表す。
    /// </summary>
    // 6.x の名前（SymphonyFrameWork.System.SaveSystem）を使う利用側スクリプトを、Unity の API Updater が書き換えるための対応。
    [MovedFrom(
        true,
        sourceNamespace: "SymphonyFrameWork.System.SaveSystem",
        sourceAssembly: "SymphonyFrameWork",
        sourceClassName: "SaveDataEntryInfo")]
    public readonly struct EntryInfo
    {
        #region 外部向けAPI

        /// <summary>
        ///     セーブデータ型とキャッシュインスタンスから生成する。
        /// </summary>
        /// <remarks>
        ///     <see cref="ManuscriptQuery"/>が生成し、利用側は<see cref="Manuscript.GetEntries"/>で取得する。
        /// </remarks>
        internal EntryInfo(Type dataType, Content data, bool isLoaded)
        {
            // Queryが取得した同一時点の型、内容、読み込み状態を一組として公開する。
            DataType = dataType;
            Data = data;
            IsLoaded = isLoaded;
        }

        /// <summary> キャッシュされたセーブデータの型。 </summary>
        public Type DataType { get; }

        /// <summary> キャッシュされているセーブデータ。 </summary>
        public Content Data { get; }

        /// <summary> 永続化データを読み込み済みかどうか。 </summary>
        /// <remarks>
        ///     キャッシュは初回アクセス時に既定値で作られるため、<see cref="Data"/>の存在とは別に管理する。
        /// </remarks>
        public bool IsLoaded { get; }

        /// <summary> キャッシュされているセーブデータの最終保存日時。 </summary>
        public string SaveDate => Data?.SaveDate;

        #endregion
    }
}
