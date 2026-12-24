using System;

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
        public static T GetConfig<T>() where T : ScriptableObject
        {
            if (Application.isEditor)
            {
                T resolved = EditorConfigResolver?.Invoke(typeof(T)) as T;
                if (resolved != null) { return resolved; }
            }
            else
            {
                T[] preloaded = Resources.FindObjectsOfTypeAll<T>();
                if (preloaded.Length > 0) { return preloaded[0]; }
            }

            return Resources.Load<T>($"{Constant.SYMPHONY_FRAMEWORK}/{typeof(T).Name}");
        }

        #endregion
    }
}
