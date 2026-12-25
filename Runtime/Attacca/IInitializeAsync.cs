using System.Threading;
using System.Threading.Tasks;
using UnityEngine.Scripting.APIUpdating;

namespace SymphonyFramework.AttaccaModule
{
    /// <summary>
    ///     非同期で初期化するインターフェース。
    /// </summary>
    // 6.x の名前（SymphonyFrameWork.System.SceneLoad）を使う利用側スクリプトを、Unity の API Updater が書き換えるための対応。
    [MovedFrom(
        true,
        sourceNamespace: "SymphonyFrameWork.System.SceneLoad",
        sourceAssembly: "SymphonyFrameWork")]
    public interface IInitializeAsync
    {
        #region 外部向けAPI

        /// <summary> 実行中または完了済みの初期化処理。 </summary>
        public Task InitializeTask { get; protected set; }

        /// <summary> 初期化処理が成功して終わっているかを示す。失敗とキャンセルは含まない。 </summary>
        public bool IsDone => InitializeTask != null && InitializeTask.IsCompletedSuccessfully;

        /// <summary>
        ///     初期化を開始する。
        /// </summary>
        /// <returns> 初期化処理を表すTask。 </returns>
        public Task DoInitialize() => DoInitialize(CancellationToken.None);

        /// <summary>
        ///     中断できる初期化を開始する。実行中なら、その完了を待つ。
        /// </summary>
        /// <param name="token"> 初期化を中断するトークン。実行中の初期化へ加わった場合は待機だけを中断する。 </param>
        /// <returns> 初期化処理を表すTask。 </returns>
        /// <remarks> 失敗またはキャンセルで終わっている場合は、もう一度初期化する。 </remarks>
        public async Task DoInitialize(CancellationToken token)
        {
            // 完了済みの初期化は再実行せず、同じ状態を維持する。
            if (IsDone) { return; }

            // 並行する呼び出しで初期化を二重に走らせず、実行中のTaskへ合流する。
            if (InitializeTask != null && !InitializeTask.IsCompleted)
            {
                await SharedTaskWaiter.WaitAsync(InitializeTask, token);
                return;
            }

            token.ThrowIfCancellationRequested();

            // 実行中のTaskを公開してから待機し、並行する呼び出しが同じ進行状態を参照できるようにする。
            InitializeTask = InitializeAsync(token);
            await InitializeTask;

            // 完了後は実装固有のTaskを保持せず、完了状態だけを軽量なTaskで表す。
            InitializeTask = Task.CompletedTask;
        }

        #endregion

        #region 内部処理

        /// <summary>
        ///     初期化のフローを実装する。
        /// </summary>
        /// <returns> 実装固有の初期化処理を表すTask。 </returns>
        protected Task InitializeAsync();

        /// <summary>
        ///     中断できる初期化のフローを実装する。
        /// </summary>
        /// <param name="token"> ロードの取り消しで初期化が不要になったときにキャンセルされるトークン。 </param>
        /// <returns> 実装固有の初期化処理を表すTask。 </returns>
        /// <remarks> 実装しない場合は、トークンを受け取らない <see cref="InitializeAsync()" /> を使う。 </remarks>
        protected Task InitializeAsync(CancellationToken token) => InitializeAsync();

        #endregion
    }
}
