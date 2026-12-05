using SymphonyFramework.Core;
using SymphonyFramework.Debugger;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.Scripting.APIUpdating;


using Logger = SymphonyFramework.Debugger.Logger;

namespace SymphonyFramework.Editor
{
    /// <summary>
    ///     SymphonyFrameworkの管理パネルを表示する。
    /// </summary>
    // 6.x の名前（SymphonyFrameWork.Editor）を使う利用側スクリプトを、Unity の API Updater が書き換えるための対応。
    [MovedFrom(
        true,
        sourceNamespace: "SymphonyFrameWork.Editor",
        sourceAssembly: "SymphonyFrameWork.Editor",
        sourceClassName: "SymphonyAdministrator")]
    public sealed class Administrator : EditorWindow
    {
        #region 外部向けAPI

        /// <summary> 管理パネルを構成するUXMLファイルの基準パス。 </summary>
        // パッケージ導入とAssets直置きのどちらでも同じUXMLを解決できる基準パスを使用する。
        public static string UITK_UXML_PATH = EditorConstant.UITK_PATH + "UXML/";

        /// <summary>
        ///     管理パネルを表示する。
        /// </summary>
        [MenuItem(Constant.WINDOW_MENU_PATH + WINDOW_NAME, priority = 0)]
        public static void ShowWindow()
        {
            // 同じ種類のEditorWindowを再利用し、メニュー名とタイトルを一致させる。
            Administrator window = GetWindow<Administrator>();
            window.titleContent = new GUIContent(WINDOW_NAME);
        }

        #endregion

        #region 内部処理

        private const string WINDOW_NAME = "Symphony Administrator";

        private FermataWindow _pauseWindow;
        private PartituraWindow _partituraWindow;
        private AttaccaWindow _sceneLoaderWindow;
        private SuiteWindow _sceneBlockWindow;
        private AutoEnumGeneratorWindow _generatorWindow;
        private ManuscriptWindow _saveDataRegistryWindow;
        private DebugHUDWindow _debugHUDWindow;

        /// <summary>
        ///     UXMLから管理パネルを構築する。
        /// </summary>
        private void OnEnable()
        {
            // UXMLをロードできた場合だけ、各パネルを取得してWindow側の購読解除対象として保持する。
            TemplateContainer container = LoadWindow();

            // 読み込み成功時は子パネルを保持し、失敗時は構築不能を診断できるよう通知する。
            if (container != null)
            {
                _pauseWindow = container.Q<FermataWindow>();
                _partituraWindow = container.Q<PartituraWindow>();
                _sceneLoaderWindow = container.Q<AttaccaWindow>();
                _sceneBlockWindow = container.Q<SuiteWindow>();
                _generatorWindow = container.Q<AutoEnumGeneratorWindow>();
                _saveDataRegistryWindow = container.Q<ManuscriptWindow>();
                _debugHUDWindow = container.Q<DebugHUDWindow>();
            }
            else
            {
                Logger.LogDirect("ウィンドウがロードできませんでした", LogKindEnum.Warning);
            }
        }

        /// <summary>
        ///     保持中の管理パネルリソースを解放する。
        /// </summary>
        /// <remarks>
        ///     各パネルは状態変更eventを購読しており、Editor更新ごとのpollingは行わない。
        /// </remarks>
        private void OnDisable()
        {
            // OnEnableで開始した長寿命な購読を対で解除し、Window破棄後のコールバックを防ぐ。
            _pauseWindow?.Dispose();
            _partituraWindow?.Dispose();
            _sceneLoaderWindow?.Dispose();
            _sceneBlockWindow?.Dispose();
            _saveDataRegistryWindow?.Dispose();
            _debugHUDWindow?.Dispose();
            _pauseWindow = null;
            _partituraWindow = null;
            _sceneLoaderWindow = null;
            _sceneBlockWindow = null;
            _saveDataRegistryWindow = null;
            _debugHUDWindow = null;
        }

        /// <summary>
        ///     管理パネルのUXMLを読み込む。
        /// </summary>
        /// <returns> インスタンス化した管理ウィンドウのルート要素。 </returns>
        private TemplateContainer LoadWindow()
        {
            // 再有効化時に古いVisualElementとその匿名ラムダ購読をルートから切り離す。
            rootVisualElement.Clear();

            // パッケージ導入とAssets直置きの双方を解決する共通基準パスからUXMLを取得する。
            VisualTreeAsset windowTree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(
                EditorConstant.UITK_PATH + "SymphonyWindow.uxml");
            ;
            // UXMLが見つかった場合だけツリーを構築し、見つからなければ診断を残す。
            if (windowTree != null)
            {
                // 読み込んだツリーをWindowへ追加し、子パネル検索用のルートを返す。
                TemplateContainer windowElement = windowTree.Instantiate();
                rootVisualElement.Add(windowElement);
                return windowElement;
            }

            // UXMLが見つからない場合は、不完全なルートを返さず呼び出し側へ失敗を伝える。
            Logger.LogDirect("ウィンドウが見つかりません", LogKindEnum.Error);
            return null;
        }

        #endregion
    }
}
