using Newtonsoft.Json;
using System;
using UnityEngine.Scripting.APIUpdating;

namespace SymphonyFramework.ManuscriptModule
{
    /// <summary>
    ///     Newtonsoft.JsonとPlayerPrefsを使用するsealedな具象I/Oを提供する。
    /// </summary>
    [Serializable]
    // 型の名前空間とアセンブリ名はSaveDataConfigの[SerializeReference]へ焼かれている。
    // これが無いと、6.x以前に保存したConfigアセットでローダーが解決できなくなる。
    // [MovedFrom]は1つしか付けられないため、2.x以前の旧型名（NewtonsoftSaveDataLoader）での保存は対象外とした。
    [MovedFrom(
        true,
        sourceNamespace: "SymphonyFrameWork.System.SaveSystem",
        sourceAssembly: "SymphonyFrameWork",
        sourceClassName: "NewtonsoftSaveDataLoaderStrategy")]
    internal sealed class NewtonsoftLoaderStrategy : PlayerPrefsLoaderStrategy
    {
        #region 内部処理

        private static readonly JsonSerializerSettings _settings = new()
        {
            ObjectCreationHandling = ObjectCreationHandling.Replace
        };

        /// <summary>
        ///     セーブデータをNewtonsoft.Json形式へ変換する。
        /// </summary>
        protected override string SerializeToJson(Type dataType, Content data)
        {
            // 開発中だけ読みやすい形へ整形し、製品ビルドでは書き込む量を減らす。
            return JsonConvert.SerializeObject(
                data,
                JsonFormat.IsIndented ? Formatting.Indented : Formatting.None);
        }

        /// <summary>
        ///     Newtonsoft.Json形式を既存インスタンスへ上書きする。
        /// </summary>
        protected override void OverwriteFromJson(Type dataType, string json, Content data)
        {
            // 保存されていないコレクション要素を残さないよう、既存値を置換して復元する。
            JsonConvert.PopulateObject(json, data, _settings);
        }

        #endregion
    }
}
