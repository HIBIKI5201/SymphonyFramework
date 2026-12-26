using System;

using UnityEngine;

namespace SymphonyFramework.ManuscriptModule
{
    /// <summary>
    ///     JsonUtilityとファイルを使用する具象I/Oを提供する。
    /// </summary>
    [Serializable]
    internal sealed class JsonUtilityFileLoaderStrategy : FileLoaderStrategy
    {
        #region 内部処理

        /// <summary>
        ///     セーブデータをJsonUtility形式へ変換する。
        /// </summary>
        /// <param name="dataType"> セーブデータの型。 </param>
        /// <param name="data"> 変換するセーブデータ。 </param>
        /// <returns> 保存するJSON。 </returns>
        protected override string SerializeToJson(Type dataType, Content data)
        {
            // 開発中だけ読みやすい形へ整形し、製品ビルドでは書き込む量を減らす。
            return JsonUtility.ToJson(data, JsonFormat.IsIndented);
        }

        /// <summary>
        ///     JsonUtility形式を既存インスタンスへ上書きする。
        /// </summary>
        /// <param name="dataType"> セーブデータの型。 </param>
        /// <param name="json"> 読み込んだJSON。 </param>
        /// <param name="data"> 上書きするセーブデータ。 </param>
        protected override void OverwriteFromJson(Type dataType, string json, Content data)
        {
            // 保存値に無い項目へ既定値を残すため、渡されたインスタンスへ上書きする。
            JsonUtility.FromJsonOverwrite(json, data);
        }

        #endregion
    }
}
