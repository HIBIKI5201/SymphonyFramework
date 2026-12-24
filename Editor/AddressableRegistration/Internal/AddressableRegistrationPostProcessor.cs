using System.Collections.Generic;
using System.Linq;

using UnityEditor;

namespace SymphonyFramework.Editor
{
    /// <summary>
    ///     対象フォルダの変更を検知し、Addressablesの登録を予約する。
    /// </summary>
    internal sealed class AddressableRegistrationPostProcessor : AssetPostprocessor
    {
        #region 内部処理

        /// <summary>
        ///     対象フォルダに関わる変更があったときだけ予約する。
        /// </summary>
        private static void OnPostprocessAllAssets(
            string[] importedAssets,
            string[] deletedAssets,
            string[] movedAssets,
            string[] movedFromAssetPaths)
        {
            AddressableRegistrationConfig config = AddressableRegistrationConfig.instance;
            if (!AddressableRegistrar.IsSupported || !config.IsEnabled) { return; }

            string[] folders = config.Folders.Select(folder => folder.Path).ToArray();
            IEnumerable<string> changedPaths = importedAssets
                .Concat(deletedAssets)
                .Concat(movedAssets)
                .Concat(movedFromAssetPaths);

            // 対象フォルダ自体の移動も、配下のアドレスが変わるため拾う。
            if (changedPaths.Any(path =>
                    folders.Contains(path) || AddressableRegistrationPlanner.FindFolderIndex(path, folders) >= 0))
            {
                AddressableRegistrar.RequestSync();
            }
        }

        #endregion
    }
}
