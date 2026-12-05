using System;

namespace SymphonyFramework.ManuscriptModule
{
    /// <summary>
    ///     Compositionから<see cref="Manuscript" />へ依存を設定する。
    /// </summary>
    internal static class ManuscriptInitializer
    {
        #region 外部向けAPI

        /// <summary>
        ///     Save Storeへローダーの解決処理を設定する。
        /// </summary>
        /// <param name="loaderResolver"> 現在のConfigに対応するローダーを返す処理。 </param>
        internal static void Initialize(Func<LoaderStrategy> loaderResolver)
        {
            // Compositionが選んだConfigを遅延解決できる形でFacadeへ渡す。
            Manuscript.ConfigureLoaderResolver(loaderResolver);
        }

        #endregion
    }
}
