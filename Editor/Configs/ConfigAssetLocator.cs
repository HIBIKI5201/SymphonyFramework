using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using SymphonyFramework.Config;
using SymphonyFramework.Core;
using SymphonyFramework.Debugger;

using UnityEditor;

using UnityEngine;


using Logger = SymphonyFramework.Debugger.Logger;

namespace SymphonyFramework.Editor
{
    /// <summary>
    ///     Runtime設定アセットの場所を特定し、プレイヤービルドへ同梱されるよう登録する。
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         場所は <see cref="EditorBuildSettings" /> のConfig ObjectとしてGUIDで覚えるため、
    ///         利用者がアセットを移動や改名しても見失わない。
    ///     </para>
    ///     <para>
    ///         **7.5以前の <c>Resources</c> にある設定は動かさず、登録もしない。** これまでどおりResourcesから同梱されるため、
    ///         更新しただけで利用側のProject Settingsに差分を出さない。<c>Resources</c> の外へ移せば登録の対象になる。
    ///     </para>
    /// </remarks>
    internal static class ConfigAssetLocator
    {
        #region 外部向けAPI

        /// <summary> 同梱するRuntime設定の型。 </summary>
        internal static readonly IReadOnlyList<Type> RuntimeConfigTypes = new[]
        {
            typeof(FeatureConfig),
            typeof(SceneLoadConfig),
            typeof(AudioConfig),
            typeof(SaveDataConfig),
            typeof(DebugHUDConfig),
        };

        /// <summary>
        ///     設定アセットを探す。
        /// </summary>
        /// <typeparam name="T"> 設定アセットの型。 </typeparam>
        /// <returns> 設定アセット。無い場合と、まだインポートされていない場合はnull。 </returns>
        internal static T Find<T>() where T : ScriptableObject => Find(typeof(T)) as T;

        /// <summary>
        ///     設定アセットを探す。
        /// </summary>
        /// <param name="type"> 設定アセットの型。 </param>
        /// <returns> 設定アセット。無い場合と、まだインポートされていない場合はnull。 </returns>
        internal static ScriptableObject Find(Type type)
        {
            if (EditorBuildSettings.TryGetConfigObject(GetConfigKey(type), out ScriptableObject registered)
                && type.IsInstanceOfType(registered))
            {
                return registered;
            }

            ScriptableObject asset = Load(GetDefaultPath(type), type);
            if (asset == null) { asset = Load(GetLegacyPath(type), type); }
            if (asset != null) { return asset; }

            // Resourcesの外へ移した直後など、まだ登録されていない場所にある設定を型で探す。
            string[] paths = AssetDatabase.FindAssets($"t:{type.Name}", new[] { "Assets" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(path => Load(path, type) != null)
                .OrderBy(path => path, StringComparer.Ordinal)
                .ToArray();
            if (paths.Length == 0) { return null; }

            if (paths.Length > 1)
            {
                Logger.LogDirect(
                    $"[{nameof(ConfigAssetLocator)}] {type.Name} が複数あります。'{paths[0]}' を使います。"
                    + $" 残りは削除してください: {string.Join(", ", paths.Skip(1))}",
                    LogKindEnum.Warning);
            }

            return Load(paths[0], type);
        }

        /// <summary>
        ///     設定アセットが、未インポートのものを含めて存在するか判定する。
        /// </summary>
        /// <remarks>
        ///     クローン直後はインポート前のため <see cref="Find(Type)" /> がnullになる。
        ///     そこで新しく作ると既存の設定を既定値で上書きするため、ディスク上の有無も確かめる。
        /// </remarks>
        /// <param name="type"> 設定アセットの型。 </param>
        /// <returns> 存在する場合はtrue。 </returns>
        internal static bool Exists(Type type)
        {
            if (Find(type) != null || File.Exists(GetDefaultPath(type)) || File.Exists(GetLegacyPath(type)))
            {
                return true;
            }

            // 登録があるのに読めない場合は、移動先の設定が未インポートか、設定が削除されたかのどちらかである。
            return EditorBuildSettings.GetConfigObjectNames().Contains(GetConfigKey(type))
                && Directory.EnumerateFiles("Assets", $"{type.Name}*.asset", SearchOption.AllDirectories).Any();
        }

        /// <summary>
        ///     設定アセットを新しく作る。
        /// </summary>
        /// <param name="config"> 保存するインスタンス。 </param>
        /// <returns> 作成したパス。 </returns>
        internal static string Create(ScriptableObject config)
        {
            Type type = config.GetType();

            // 既存の設定がResourcesにあるプロジェクトでは、設定の置き場を2か所に分けない。
            string path = RuntimeConfigTypes.Any(other => File.Exists(GetLegacyPath(other)))
                ? GetLegacyPath(type)
                : GetDefaultPath(type);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            AssetDatabase.CreateAsset(config, path);
            AssetDatabase.SaveAssets();
            return path;
        }

        /// <summary>
        ///     Resourcesの外にある設定を、Config ObjectとPreloaded Assetsへ登録する。
        /// </summary>
        /// <returns> 登録内容を変えた場合はtrue。 </returns>
        internal static bool SyncRegistration()
        {
            List<UnityEngine.Object> preloadedAssets = new(PlayerSettings.GetPreloadedAssets());
            bool isPreloadedChanged = false;
            bool isConfigObjectChanged = false;

            foreach (Type type in RuntimeConfigTypes)
            {
                ScriptableObject config = Find(type);
                if (config == null || !RequiresRegistration(AssetDatabase.GetAssetPath(config), type)) { continue; }

                string key = GetConfigKey(type);
                if (!EditorBuildSettings.TryGetConfigObject(key, out ScriptableObject registered) || registered != config)
                {
                    EditorBuildSettings.AddConfigObject(key, config, true);
                    isConfigObjectChanged = true;
                }

                if (!preloadedAssets.Contains(config))
                {
                    preloadedAssets.Add(config);
                    isPreloadedChanged = true;
                }
            }

            // 既に登録済みなら書き戻さず、Project Settingsに不要な差分を出さない。
            if (isPreloadedChanged) { PlayerSettings.SetPreloadedAssets(preloadedAssets.ToArray()); }
            if (!isPreloadedChanged && !isConfigObjectChanged) { return false; }

            AssetDatabase.SaveAssets();
            return true;
        }

        /// <summary>
        ///     ビルドへ同梱するために登録が要る場所か判定する。
        /// </summary>
        /// <param name="path"> 設定アセットのパス。 </param>
        /// <param name="type"> 設定アセットの型。 </param>
        /// <returns> 登録が要る場合はtrue。7.5以前の既定の場所ならfalse。 </returns>
        internal static bool RequiresRegistration(string path, Type type) =>
            !string.IsNullOrEmpty(path)
            && !string.Equals(path, GetLegacyPath(type), StringComparison.Ordinal);

        /// <summary> 新しく作るときのパスを取得する。 </summary>
        internal static string GetDefaultPath(Type type) => $"{Constant.SETTINGS_RUNTIME_PATH}/{type.Name}.asset";

        /// <summary> 7.5以前に作られていたパスを取得する。 </summary>
        internal static string GetLegacyPath(Type type) => $"{Constant.RESOURCES_RUNTIME_PATH}/{type.Name}.asset";

        /// <summary> Config Objectとして登録するときの名前を取得する。 </summary>
        internal static string GetConfigKey(Type type) => $"{Constant.SYMPHONY_PACKAGE}.{type.Name}";

        #endregion

        #region 内部処理

        /// <summary>
        ///     指定した型として読める場合だけアセットを返す。
        /// </summary>
        private static ScriptableObject Load(string path, Type type) =>
            AssetDatabase.LoadAssetAtPath(path, type) as ScriptableObject;

        #endregion
    }
}
