using System;

namespace SymphonyFramework.Utility
{
    /// <summary> <see cref="SymphonyTask" />の完了状態を持つもの。 </summary>
    internal interface ISymphonyTaskSource
    {
        /// <summary> 完了しているかを返す。 </summary>
        /// <param name="token"> タスクを発行したときの世代。 </param>
        /// <returns> 成功、失敗、キャンセルのいずれかで終わっていればtrue。 </returns>
        bool IsCompleted(short token);

        /// <summary> 完了後に続ける処理を登録する。 </summary>
        /// <param name="continuation"> 続ける処理。 </param>
        /// <param name="token"> タスクを発行したときの世代。 </param>
        void OnCompleted(Action continuation, short token);

        /// <summary> 結果を回収する。失敗とキャンセルは例外で通知する。 </summary>
        /// <param name="token"> タスクを発行したときの世代。 </param>
        void GetResult(short token);
    }

    /// <summary> 結果を持つ<see cref="SymphonyTask{T}" />の完了状態を持つもの。 </summary>
    /// <typeparam name="T"> 結果の型。 </typeparam>
    internal interface ISymphonyTaskSource<out T> : ISymphonyTaskSource
    {
        /// <summary> 結果を回収する。失敗とキャンセルは例外で通知する。 </summary>
        /// <param name="token"> タスクを発行したときの世代。 </param>
        /// <returns> 処理の結果。 </returns>
        new T GetResult(short token);
    }
}
