using System;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace SymphonyFramework.ManuscriptModule
{
    /// <summary>
    ///     JsonUtilityとPlayerPrefsを使用するsealedな具象I/Oを提供する。
    /// </summary>
    [Serializable]
    // 型の名前空間とアセンブリ名はSaveDataConfigの[SerializeReference]へ焼かれている。
    // これが無いと、6.x以前に保存したConfigアセットでローダーが解決できなくなる。
    // [MovedFrom]は1つしか付けられないため、2.x以前の旧型名（JsonUtilitySaveDataLoader）での保存は対象外とした。
    [MovedFrom(
        true,
        sourceNamespace: "SymphonyFrameWork.System.SaveSystem",
        sourceAssembly: "SymphonyFrameWork",
        sourceClassName: "JsonUtilitySaveDataLoaderStrategy")]
    internal sealed class JsonUtilityLoaderStrategy : PlayerPrefsLoaderStrategy
    {
        #region 内部処理

        /// <summary>
        ///     セーブデータをJsonUtility形式へ変換する。
        /// </summary>
        protected override string SerializeToJson(Type dataType, Content data)
        {
            // 開発中だけ読みやすい形へ整形し、製品ビルドでは書き込む量を減らす。
            return JsonUtility.ToJson(data, JsonFormat.IsIndented);
        }

        /// <summary>
        ///     JsonUtility形式を既存インスタンスへ上書きする。
        /// </summary>
        protected override void OverwriteFromJson(Type dataType, string json, Content data)
        {
            // 保存値に無い項目へ既定値を残すため、渡されたインスタンスへ上書きする。
            JsonUtility.FromJsonOverwrite(json, data);
        }

        #endregion
    }
}
