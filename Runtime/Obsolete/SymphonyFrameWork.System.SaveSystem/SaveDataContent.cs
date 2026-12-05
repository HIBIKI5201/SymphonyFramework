namespace SymphonyFrameWork.System.SaveSystem
{
    /// <summary>
    ///     6.x のセーブデータの基底型。<see cref="SymphonyFramework.ManuscriptModule.Content" /> を継承する。
    /// </summary>
    /// <remarks>
    ///     7.0.0 の移行期間だけ残す。8.0.0 で削除する。
    ///     保存キーは利用側のデータ型の名前なので、基底型を書き換えても既存のセーブデータはそのまま読める。
    /// </remarks>
    [global::System.Serializable]
    [global::System.Obsolete("SaveDataContent は Content（名前空間 SymphonyFramework.ManuscriptModule）へ改名しました。8.0.0 で削除します。")]
    public abstract class SaveDataContent : SymphonyFramework.ManuscriptModule.Content
    {
    }
}
