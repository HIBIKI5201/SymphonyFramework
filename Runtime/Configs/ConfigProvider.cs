using System;
using System.Collections.Generic;

using SymphonyFramework.Core;

using UnityEngine;

namespace SymphonyFramework.Config
{
    /// <summary>
    ///     Symphony Frameworkの設定アセットを取得する。
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         ビルドでは、設定アセットをPreloaded Assetsとして同梱する。Unityが最初のシーンより前に読み込むため、
    ///         メモリ上のインスタンスを探すだけで同期的に取得できる。
    ///     </para>
    ///     <para>
    ///         7.5以前に作られた設定は <c>Resources</c> に残っているため、見つからなければそこから読む。
    ///     </para>
    /// </remarks>
    internal static class ConfigProvider
    {
        #region 外部向けAPI

        /// <summary>
        ///     Editorでの設定アセットの探し方。Editor側から注入する。
        /// </summary>
        /// <remarks>
        ///     EditorではPreloaded Assetsが読み込まれているとは限らず、メモリ上に作りかけの設定もあり得る。
        ///     RuntimeからUnityEditorを参照せずにアセットを特定するための差し替え口である。
        /// </remarks>
        internal static Func<Type, ScriptableObject> EditorConfigResolver { get; set; }

        /// <summary>
        ///     指定した型の設定アセットを取得する。
        /// </summary>
        /// <typeparam name="T"> 取得する設定アセットの型。 </typeparam>
        /// <returns> 設定アセット。見つからない場合はnull。 </returns>
        /// <remarks>
        ///     Playerでは設定アセットが差し替わらないため、最初に見つけたものを使い回す。
        ///     Editorでは作り直しや移動があり得るため、毎回 <see cref="EditorConfigResolver" /> に尋ねる。
        /// </remarks>
        public static T GetConfig<T>() where T : ScriptableObject
        {
            if (!Application.isEditor) { return GetCached(FindPlayerConfig<T>); }

            T resolved = EditorConfigResolver?.Invoke(typeof(T)) as T;
            return resolved ? resolved : Resources.Load<T>(ResourcePath<T>.VALUE);
        }

        /// <summary>
        ///     保持している設定アセットがあれば返し、無ければ探して保持する。
        /// </summary>
        /// <typeparam name="T"> 取得する設定アセットの型。 </typeparam>
        /// <param name="find"> 設定アセットを探す処理。 </param>
        /// <returns> 設定アセット。見つからない場合はnull。 </returns>
        internal static T GetCached<T>(Func<T> find) where T : ScriptableObject
        {
            // 破棄済みの参照は返さず、探し直す。
            if (_cache.TryGetValue(typeof(T), out ScriptableObject cached) && cached) { return (T)cached; }

            T config = find();
            if (config) { _cache[typeof(T)] = config; }

            return config;
        }

        /// <summary> 保持している設定アセットの参照を捨てる。 </summary>
        internal static void ClearCache() => _cache.Clear();

        #endregion

        #region 内部処理

        private static readonly Dictionary<Type, ScriptableObject> _cache = new();

        /// <summary> Playerへ同梱された設定アセットを探す。 </summary>
        /// <typeparam name="T"> 探す設定アセットの型。 </typeparam>
        /// <returns> 設定アセット。見つからない場合はnull。 </returns>
        private static T FindPlayerConfig<T>() where T : ScriptableObject
        {
            T[] preloaded = Resources.FindObjectsOfTypeAll<T>();
            return 0 < preloaded.Length ? preloaded[0] : Resources.Load<T>(ResourcePath<T>.VALUE);
        }

        /// <summary> 7.5以前の設定アセットを読む、Resources内のパスを型ごとに保持する。 </summary>
        /// <typeparam name="T"> 設定アセットの型。 </typeparam>
        private static class ResourcePath<T>
        {
            /// <summary> Resourcesからの相対パス。 </summary>
            internal static readonly string VALUE = $"{Constant.SYMPHONY_FRAMEWORK}/{typeof(T).Name}";
        }

        #endregion
    }
}
