using SymphonyFramework.Core;
using SymphonyFramework.Debugger;

using UnityEditor;

namespace SymphonyFramework.Editor
{
    /// <summary>
    ///     Symphony Debug HUDのEditorメニュー入口を提供する。
    /// </summary>
    internal static class DebugHUDMenu
    {
        #region 外部向けAPI

        /// <summary>
        ///     Symphony Debug HUDを表示する。
        /// </summary>
        [MenuItem(MENU_PATH + nameof(HUD.Show))]
        private static void Show()
        {
            // UnityのMenuItemからRuntime HUDの公開入口へ処理を委譲する。
            HUD.Show();
        }

        /// <summary>
        ///     Symphony Debug HUDを非表示にする。
        /// </summary>
        [MenuItem(MENU_PATH + nameof(HUD.Hide))]
        private static void Hide()
        {
            // UnityのMenuItemからRuntime HUDの公開入口へ処理を委譲する。
            HUD.Hide();
        }

        #endregion

        #region 内部処理

        private const string MENU_PATH =
            EditorConstant.TOOL_MENU_PATH + nameof(HUD) + "/";

        #endregion
    }
}
