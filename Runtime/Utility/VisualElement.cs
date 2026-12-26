using System;
using System.Threading.Tasks;
using SymphonyFramework.Debugger;

using UnityEngine;
#if SYMPHONY_ADDRESSABLES
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
#endif
using UnityEngine.UIElements;
using UnityEngine.Scripting.APIUpdating;


using Logger = SymphonyFramework.Debugger.Logger;

namespace SymphonyFramework.Utility
{
    /// <summary>
    ///     VisualElementをC#から制御する基底クラスを提供する。
    /// </summary>
    [UxmlElement]
    // 6.x の名前（SymphonyFrameWork.Utility）を使う利用側スクリプトを、Unity の API Updater が書き換えるための対応。
    [MovedFrom(
        true,
        sourceNamespace: "SymphonyFrameWork.Utility",
        sourceAssembly: "SymphonyFrameWork",
        sourceClassName: "SymphonyVisualElement")]
    public abstract partial class VisualElement : UnityEngine.UIElements.VisualElement
    {
        #region 外部向けAPI

        /// <summary>
        ///     UXMLのパスと読込方法を指定して非同期初期化を開始する。
        /// </summary>
        /// <remarks>
        ///     Resourcesなど同期で読める方式では、派生型のコンストラクタ本体より先に<see cref="Initialize_S"/>が呼ばれる。
        ///     コンストラクタ本体で用意した値を使う派生型は、<c>startsImmediately</c>を受け取るコンストラクタを使う。
        /// </remarks>
        /// <param name="path"> 読み込むUXMLアセットのパス。 </param>
        /// <param name="initializeType"> ルート要素へ適用する初期化設定。 </param>
        /// <param name="loadType"> UXMLアセットの読込方法。 </param>
        public VisualElement(string path, InitializeTypeEnum initializeType = InitializeTypeEnum.All,
            LoadTypeEnum loadType = LoadTypeEnum.Addressable)
        {
            // コンストラクタをブロックせず、利用側が完了を待機できるTaskとして初期化を開始する。
            _path = path;
            _initializeType = initializeType;
            _loadType = loadType;
            InitializeTask = Initialize();
        }

        /// <summary> 初期化処理のTask。初期化を始めていない場合はnull。 </summary>
        public Task InitializeTask { get; private set; }

        /// <summary>
        ///     要素を生成し、初期化が終わってから返す。
        /// </summary>
        /// <typeparam name="T"> 生成する要素の型。 </typeparam>
        /// <returns> 初期化が終わった要素。 </returns>
        public static async UnityEngine.Awaitable<T> CreateAsync<T>() where T : VisualElement, new()
        {
            // 派生型のコンストラクタが終わった後で初期化し、終わる前の要素を利用側へ渡さない。
            T element = new();
            await element.InitializeAsync();
            return element;
        }

        /// <summary>
        ///     初期化を始める。始まっている場合は、その完了を待つTaskを返す。
        /// </summary>
        /// <returns> UXML読込とサブクラス初期化を表すTask。 </returns>
        public Task InitializeAsync()
        {
            // 複数回呼ばれてもUXMLを重ねて展開しないよう、最初の初期化を共有する。
            InitializeTask ??= Initialize();
            return InitializeTask;
        }

        /// <summary>
        ///     ルート要素へ適用する初期化設定を表す。
        /// </summary>
        [Flags]
        public enum InitializeTypeEnum
        {
            #region 外部向けAPI

            /// <summary> 初期化設定を適用しない。 </summary>
            None = 0,

            /// <summary> 絶対位置へ設定する。 </summary>
            Absolute = 1 << 0,

            /// <summary> 親要素の全領域へ広げる。 </summary>
            FullRangth = 1 << 1,

            /// <summary> ポインターの判定対象から除外する。 </summary>
            PickModeIgnore = 1 << 2,

            /// <summary> 全ての初期化設定を適用する。 </summary>
            All = Absolute | FullRangth | PickModeIgnore

            #endregion
        }

        /// <summary>
        ///     UXMLアセットの読込方法を表す。
        /// </summary>
        public enum LoadTypeEnum
        {
            #region 外部向けAPI

            /// <summary> Resourcesから読み込む。 </summary>
            Resources = 0,

            /// <summary> Addressablesから読み込む。 </summary>
            Addressable = 1,

            /// <summary> AssetDatabaseから読み込む。 </summary>
            AssetDataBase = 2

            #endregion
        }

        #endregion

        #region 内部処理

        /// <summary> Editor側から注入されたAssetDatabase用のUXMLローダー。 </summary>
        internal static Func<string, VisualTreeAsset> EditorAssetLoader { get; set; }

        /// <summary>
        ///     UXMLのパスと読込方法を指定し、初期化を始める時期を選んで生成する。
        /// </summary>
        /// <param name="path"> 読み込むUXMLアセットのパス。 </param>
        /// <param name="initializeType"> ルート要素へ適用する初期化設定。 </param>
        /// <param name="loadType"> UXMLアセットの読込方法。 </param>
        /// <param name="startsImmediately">
        ///     falseの場合は、<see cref="InitializeAsync"/>か<see cref="CreateAsync{T}"/>が呼ばれるまで初期化しない。
        /// </param>
        protected VisualElement(
            string path,
            InitializeTypeEnum initializeType,
            LoadTypeEnum loadType,
            bool startsImmediately)
        {
            // 開始を遅らせる場合も、後の初期化で同じ指定を使えるよう保持する。
            _path = path;
            _initializeType = initializeType;
            _loadType = loadType;
            if (startsImmediately) { InitializeTask = Initialize(); }
        }

        /// <summary>
        ///     サブクラス固有の初期化処理を行う。
        /// </summary>
        /// <param name="root"> 読み込んだUXMLのコンテナ。 </param>
        /// <returns> サブクラス固有の初期化処理を表すAwaitable。 </returns>
        protected abstract UnityEngine.Awaitable Initialize_S(UnityEngine.UIElements.VisualElement root);

        private readonly string _path;
        private readonly InitializeTypeEnum _initializeType;
        private readonly LoadTypeEnum _loadType;

        /// <summary>
        ///     UXMLを読み込み、ルート要素とサブクラスを初期化する。
        /// </summary>
        /// <returns> UXML読込とサブクラス初期化を表すTask。 </returns>
        private async Task Initialize()
        {
            // 読込先を特定できない場合は、実行環境でも確認できるエラーを残して初期化を中止する。
            if (string.IsNullOrEmpty(_path))
            {
                Logger.LogDirect($"{name} failed initialize", LogKindEnum.Error);
                return;
            }

            // 読み込めなかった場合は、原因を読込側がログへ残しているため、何も設定せずに終える。
            if (!await LoadAndCloneTreeAsync()) { return; }

            ApplyRootSettings();

            try
            {
                // 共通のルート設定が整った後で、派生型にUI要素の取得と初期化を委ねる。
                await Initialize_S(this);
            }
            catch (Exception exception)
            {
                // InitializeTaskは待機されない場合があり、失敗を観測しないまま
                // 初期化途中のUIだけが残る。原因を追えるようConsoleへ必ず残し、
                // 待機側の契約は変えずに再送出する。
                Logger.LogException(exception);
                throw;
            }
        }

        /// <summary>
        ///     指定された方式でUXMLを読み込み、この要素へ展開する。
        /// </summary>
        /// <returns> 展開できた場合はtrue。 </returns>
        private async Task<bool> LoadAndCloneTreeAsync()
        {
            // 指定された保存方式だけを使用し、異なるローダー間で暗黙のフォールバックを行わない。
            switch (_loadType)
            {
                case LoadTypeEnum.Resources:
                    return TryCloneTree(Resources.Load<VisualTreeAsset>(_path));

                case LoadTypeEnum.Addressable:
#if SYMPHONY_ADDRESSABLES
                    return await LoadAndCloneAddressableAsync();
#else
                    Logger.LogDirect(
                        $"Addressablesが導入されていないため、UXMLを読み込めませんでした: {_path}", LogKindEnum.Error);
                    return false;
#endif

                case LoadTypeEnum.AssetDataBase:
                    // RuntimeからUnityEditorを参照せず、Editor側が注入したローダー経由でAssetDatabaseを使う。
                    // Playerでは注入されないため、Editor専用の方式であることを開発環境のログで知らせる。
                    if (EditorAssetLoader == null)
                    {
                        Logger.LogDirectForDebug("AssetDataBaseを使用したロードはエディタ専用です");
                    }

                    return TryCloneTree(EditorAssetLoader?.Invoke(_path));

                default:
                    return TryCloneTree(null);
            }
        }

#if SYMPHONY_ADDRESSABLES
        /// <summary>
        ///     AddressablesからUXMLを読み込み、この要素へ展開する。
        /// </summary>
        /// <returns> 展開できた場合はtrue。 </returns>
        private async Task<bool> LoadAndCloneAddressableAsync()
        {
            AsyncOperationHandle<VisualTreeAsset> handle = Addressables.LoadAssetAsync<VisualTreeAsset>(_path);

            try
            {
                await handle.Task;

                // Addressablesが成功した場合だけ結果を採用し、失敗は実行環境で確認できるエラーにする。
                if (handle.Status != AsyncOperationStatus.Succeeded)
                {
                    Logger.LogDirect(
                        $"Failed to load UXML file \nfrom : {_path} \nusing Addressables", LogKindEnum.Error);
                    return false;
                }

                return TryCloneTree(handle.Result);
            }
            finally
            {
                // 展開が終わる前に解放するとアセットが破棄されるため、成否が決まった後で解放する。
                if (handle.IsValid()) { Addressables.Release(handle); }
            }
        }
#endif

        /// <summary>
        ///     読み込んだUXMLを、この要素へ展開する。
        /// </summary>
        /// <param name="treeAsset"> 読み込んだUXML。読み込めなかった場合はnull。 </param>
        /// <returns> 展開した場合はtrue。 </returns>
        private bool TryCloneTree(VisualTreeAsset treeAsset)
        {
            // 方式固有の処理が結果を返さなかった場合も、実行環境で追跡できるエラーを残す。
            if (treeAsset == null)
            {
                Logger.LogDirect($"Failed to load UXML file \nfrom : {_path}", LogKindEnum.Error);
                return false;
            }

            treeAsset.CloneTree(this);
            return true;
        }

        /// <summary>
        ///     指定された初期化設定をルート要素へ適用する。
        /// </summary>
        private void ApplyRootSettings()
        {
            // 入力を子へ伝播させず、ルート自身もポインター判定から除外する指定をまとめて適用する。
            if ((_initializeType & InitializeTypeEnum.PickModeIgnore) != 0)
            {
                RegisterCallback<KeyDownEvent>(e => e.StopPropagation());
                pickingMode = PickingMode.Ignore;
            }

            // 親のレイアウトフローから独立させる指定だけ、絶対位置へ切り替える。
            if ((_initializeType & InitializeTypeEnum.Absolute) != 0) { style.position = Position.Absolute; }

            // 親領域全体を使用する指定では、幅と高さを同じタイミングで100%へ揃える。
            if ((_initializeType & InitializeTypeEnum.FullRangth) != 0)
            {
                style.height = Length.Percent(100);
                style.width = Length.Percent(100);
            }
        }

        #endregion
    }
}
