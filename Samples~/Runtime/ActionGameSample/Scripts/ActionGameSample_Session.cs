using System;

using SymphonyFramework.Utility;

namespace SymphonyFramework.Samples.ActionGameSample
{
    /// <summary> 1回の挑戦の終わり方。 </summary>
    public enum ActionGameSample_ResultEnum
    {
        /// <summary> ゴールした。 </summary>
        Cleared,

        /// <summary> 敵、針、穴、時間切れでミスした。 </summary>
        Missed,

        /// <summary> ポーズ画面からタイトルへ戻った。 </summary>
        Quit,
    }

    /// <summary>
    ///     タイトルを出てから戻るまでの、1回のゲームの状態。
    /// </summary>
    /// <remarks>
    ///     Unityのオブジェクトに触れないため、テストから直接作れる。
    ///     画面とステージはPartituraから受け取り、互いを知らずに同じ状態を見る。
    /// </remarks>
    public sealed class ActionGameSample_Session
    {
        private const int INITIAL_LIVES = 3;

        private readonly ActionGameSample_SaveData _save;
        private SymphonyTaskCompletionSource<ActionGameSample_ResultEnum> _attempt;

        /// <summary> 記録を更新する先を受け取る。Partitura.CreateInstanceが引数を解決する。 </summary>
        /// <param name="save"> 最高記録を持つセーブデータ。 </param>
        public ActionGameSample_Session(ActionGameSample_SaveData save)
        {
            _save = save ?? throw new ArgumentNullException(nameof(save));
        }

        /// <summary> 挑戦が始まった。ステージはこれを受けて、プレイヤー、敵、コインを置き直す。 </summary>
        public event Action AttemptStarted;

        public int StageNumber { get; private set; }
        public int Coins { get; private set; }
        public int Lives { get; private set; }

        /// <summary> プレイした秒数の合計。ポーズと暗転は含まない。 </summary>
        public float Seconds { get; private set; }

        /// <summary> このステージの残り秒数。 </summary>
        public float RemainingSeconds { get; private set; }

        /// <summary> 操作を受け付けているか。 </summary>
        public bool IsPlaying => _attempt != null;

        /// <summary> 新しいゲームを始める。 </summary>
        public void Begin()
        {
            StageNumber = 0;
            Coins = 0;
            Lives = INITIAL_LIVES;
            Seconds = 0f;
        }

        /// <summary> 次のステージへ進む。 </summary>
        public void EnterNextStage() => StageNumber++;

        /// <summary> 現在のステージに1回挑戦し、終わり方を待つ。ミスの場合は残機を減らし、集めたコインを戻す。 </summary>
        /// <param name="limitSeconds"> 制限時間。 </param>
        /// <returns> 挑戦の終わり方。 </returns>
        public async SymphonyTask<ActionGameSample_ResultEnum> PlayAttemptAsync(float limitSeconds)
        {
            int coinsBefore = Coins;
            RemainingSeconds = limitSeconds;
            _attempt = new SymphonyTaskCompletionSource<ActionGameSample_ResultEnum>();
            AttemptStarted?.Invoke();

            ActionGameSample_ResultEnum result = await _attempt.Task;

            if (result == ActionGameSample_ResultEnum.Missed)
            {
                Lives--;
                Coins = coinsBefore;
            }

            return result;
        }

        /// <summary> 挑戦を終える。同じフレームに複数の原因が重なっても、最初の1つだけを受け付ける。 </summary>
        /// <param name="result"> 終わり方。 </param>
        /// <returns> この呼び出しで終わったならtrue。 </returns>
        public bool TryFinishAttempt(ActionGameSample_ResultEnum result)
        {
            // 待っている側が次の挑戦を始めてもよいよう、完了させる前に手放す。
            SymphonyTaskCompletionSource<ActionGameSample_ResultEnum> attempt = _attempt;
            _attempt = null;
            return attempt != null && attempt.TrySetResult(result);
        }

        /// <summary> コインを1枚加える。 </summary>
        public void AddCoin() => Coins++;

        /// <summary> 時間を進める。制限時間を使い切るとミスになる。 </summary>
        /// <param name="deltaSeconds"> 進める秒数。 </param>
        public void Tick(float deltaSeconds)
        {
            if (!IsPlaying) { return; }

            Seconds += deltaSeconds;
            RemainingSeconds = Math.Max(0f, RemainingSeconds - deltaSeconds);

            if (RemainingSeconds <= 0f) { TryFinishAttempt(ActionGameSample_ResultEnum.Missed); }
        }

        /// <summary> 結果をセーブデータの最高記録へ反映する。 </summary>
        /// <param name="isCompleted"> 全ステージを終えたか。時間の記録は終えた場合だけ残す。 </param>
        /// <returns> 記録を更新したならtrue。 </returns>
        public bool TryUpdateRecord(bool isCompleted)
        {
            bool isBestCoins = Coins > _save.BestCoins;
            bool isBestTime = isCompleted && (_save.BestSeconds <= 0f || Seconds < _save.BestSeconds);

            if (isBestCoins) { _save.BestCoins = Coins; }

            if (isBestTime) { _save.BestSeconds = Seconds; }

            return isBestCoins || isBestTime;
        }
    }
}
