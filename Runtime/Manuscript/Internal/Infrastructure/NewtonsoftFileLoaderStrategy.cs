using System;

using Newtonsoft.Json;

namespace SymphonyFramework.ManuscriptModule
{
    /// <summary>
    ///     Newtonsoft.Jsonとファイルを使用する具象I/Oを提供する。
    /// </summary>
    [Serializable]
    internal sealed class NewtonsoftFileLoaderStrategy : FileLoaderStrategy
    {
        #region 内部処理

        private static readonly JsonSerializerSettings _settings = new()
        {
            ObjectCreationHandling = ObjectCreationHandling.Replace
        };

        /// <summary>
        ///     セーブデータをNewtonsoft.Json形式へ変換する。
        /// </summary>
        /// <param name="dataType"> セーブデータの型。 </param>
        /// <param name="data"> 変換するセーブデータ。 </param>
        /// <returns> 保存するJSON。 </returns>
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
        /// <param name="dataType"> セーブデータの型。 </param>
        /// <param name="json"> 読み込んだJSON。 </param>
        /// <param name="data"> 上書きするセーブデータ。 </param>
        protected override void OverwriteFromJson(Type dataType, string json, Content data)
        {
            // 既定値のコレクションへ保存値を足さないよう、既存値を置換して復元する。
            JsonConvert.PopulateObject(json, data, _settings);
        }

        #endregion
    }
}
