using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace SymphonyFramework.Editor
{
    /// <summary>
    ///     ビルドの直前に、設定アセットの登録漏れを直す。
    /// </summary>
    /// <remarks>
    ///     登録はEditorの起動時にも行う。その後にPreloaded Assetsから外されたり、設定を移動されたりした場合に、
    ///     設定の無いプレイヤーができるのを防ぐ。
    /// </remarks>
    internal sealed class ConfigBuildProcessor : IPreprocessBuildWithReport
    {
        #region 外部向けAPI

        /// <summary> 内容の検証より先に登録を整える実行順。 </summary>
        public int callbackOrder => REGISTRATION_ORDER;

        /// <summary>
        ///     設定アセットとAddressablesの登録を整える。
        /// </summary>
        public void OnPreprocessBuild(BuildReport report)
        {
            ConfigAssetLocator.SyncRegistration();
            AddressableRegistrar.SyncIfEnabled();
        }

        #endregion

        #region 内部処理

        private const int REGISTRATION_ORDER = -400;

        #endregion
    }
}
