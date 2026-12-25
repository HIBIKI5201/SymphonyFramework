using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using SymphonyFramework.ManuscriptModule;

using UnityEngine;

namespace SymphonyFramework.Tests
{
    /// <summary>
    ///     同時に呼ばれた読み込み・保存・削除の順序と、呼び出しごとの中断を検証する。
    /// </summary>
    public sealed class ManuscriptServiceTests
    {
        private PendingLoader _loader;
        private ManuscriptService _service;

        /// <summary> 完了を外から決めるローダーでServiceを構築する。 </summary>
        [SetUp]
        public void SetUp()
        {
            _loader = new PendingLoader();
            _service = new ManuscriptService(new EntryRegistry(), new LoaderOperationRunner(() => _loader));
        }

        /// <summary> 同じ型の同時の読み込みは、保存先を1回だけ読む。 </summary>
        [Test]
        public async Task LoadAsync_Concurrent_SharesOneLoad()
        {
            Task<LoadResult<Content>> first = _service.LoadAsync(typeof(TestSaveData));
            Task<LoadResult<Content>> second = _service.LoadAsync(typeof(TestSaveData));
            _loader.CompleteNextLoad("{\"Value\":4}");

            Content firstData = (await first).Data;
            Content secondData = (await second).Data;

            Assert.That(_loader.Log, Is.EqualTo(new[] { "load" }));
            Assert.That(secondData, Is.SameAs(firstData));
        }

        /// <summary> 片方の中断は、もう片方の待機と読み込み自体に影響しない。 </summary>
        [Test]
        public async Task LoadAsync_OneCallerCanceled_OtherCallerCompletes()
        {
            using CancellationTokenSource cancellation = new();
            Task<LoadResult<Content>> canceled = _service.LoadAsync(typeof(TestSaveData), cancellation.Token);
            Task<LoadResult<Content>> remaining = _service.LoadAsync(typeof(TestSaveData));

            cancellation.Cancel();

            Assert.CatchAsync<OperationCanceledException>(async () => await canceled);
            Assert.That(_loader.LastLoadToken.IsCancellationRequested, Is.False);

            _loader.CompleteNextLoad("{\"Value\":4}");
            Assert.That(((TestSaveData)(await remaining).Data).Value, Is.EqualTo(4));
        }

        /// <summary> 待つ呼び出しが無くなったら、読み込み自体を中断して結果を反映しない。 </summary>
        [Test]
        public void LoadAsync_AllCallersCanceled_CancelsSharedLoad()
        {
            using CancellationTokenSource cancellation = new();
            Task<LoadResult<Content>> canceled = _service.LoadAsync(typeof(TestSaveData), cancellation.Token);

            cancellation.Cancel();

            Assert.CatchAsync<OperationCanceledException>(async () => await canceled);
            Assert.That(_loader.LastLoadToken.IsCancellationRequested, Is.True);

            _loader.CompleteNextLoad("{\"Value\":4}");
            Assert.That(_service.IsLoaded(typeof(TestSaveData)), Is.False);
        }

        /// <summary> 読み込み中の保存は、読み込みが終わってから始まる。 </summary>
        [Test]
        public async Task SaveAsync_WhileLoading_WaitsForLoad()
        {
            Task<LoadResult<Content>> load = _service.LoadAsync(typeof(TestSaveData));
            Task save = _service.SaveAsync(typeof(TestSaveData));
            Assert.That(_loader.Log, Is.EqualTo(new[] { "load" }));

            _loader.CompleteNextLoad("{\"Value\":4}");
            await load;
            await save;

            Assert.That(_loader.Log, Is.EqualTo(new[] { "load", "save" }));
            Assert.That(_loader.SavedJson, Does.Contain("4"), "読み込んだ値を保存し、既定値で上書きしない。");
        }

        /// <summary> 順番待ちの中断は、その操作だけを取りやめて後続を進める。 </summary>
        [Test]
        public async Task SaveAsync_CanceledWhileWaiting_DoesNotBlockNext()
        {
            using CancellationTokenSource cancellation = new();
            Task<LoadResult<Content>> load = _service.LoadAsync(typeof(TestSaveData));
            Task canceledSave = _service.SaveAsync(typeof(TestSaveData), cancellation.Token);
            Task nextSave = _service.SaveAsync(typeof(TestSaveData));

            cancellation.Cancel();
            Assert.CatchAsync<OperationCanceledException>(async () => await canceledSave);

            _loader.CompleteNextLoad(string.Empty);
            await load;
            await nextSave;

            Assert.That(_loader.Log, Is.EqualTo(new[] { "load", "save" }));
        }

        /// <summary> 読み直すと、キャッシュは新しいインスタンスへ差し替わる。 </summary>
        [Test]
        public async Task LoadAsync_Reload_ReplacesInstance()
        {
            Task<LoadResult<Content>> firstLoad = _service.LoadAsync(typeof(TestSaveData));
            _loader.CompleteNextLoad("{\"Value\":1}");
            Content first = (await firstLoad).Data;

            Task<LoadResult<Content>> secondLoad = _service.LoadAsync(typeof(TestSaveData));
            Assert.That(_service.Get(typeof(TestSaveData)), Is.SameAs(first), "読み終わるまで前の内容を返す。");
            _loader.CompleteNextLoad("{\"Value\":2}");
            Content second = (await secondLoad).Data;

            Assert.That(second, Is.Not.SameAs(first));
            Assert.That(_service.Get(typeof(TestSaveData)), Is.SameAs(second));
        }

        /// <summary> 削除に失敗しても、未読み込みになったことを通知する。 </summary>
        [Test]
        public async Task DeleteAsync_LoaderFails_NotifiesUnloadedState()
        {
            Task<LoadResult<Content>> load = _service.LoadAsync(typeof(TestSaveData));
            _loader.CompleteNextLoad(string.Empty);
            await load;
            _loader.DeleteException = new InvalidOperationException("delete failure");
            int notifiedCount = 0;
            _service.OnStateChanged += () => notifiedCount++;

            Assert.ThrowsAsync<OperationException>(
                async () => await _service.DeleteAsync(typeof(TestSaveData)));

            Assert.That(_service.IsLoaded(typeof(TestSaveData)), Is.False);
            Assert.That(notifiedCount, Is.EqualTo(1));
        }

        /// <summary> 検証用のセーブデータ。 </summary>
        [Serializable]
        private sealed class TestSaveData : Content
        {
            public int Value;
        }

        /// <summary> 読み込みの完了を外から決め、操作の順番を記録するローダー。 </summary>
        private sealed class PendingLoader : LoaderStrategy
        {
            private readonly Queue<AwaitableCompletionSource<string>> _pendingLoads = new();

            public List<string> Log { get; } = new();

            public string SavedJson { get; private set; }

            public Exception DeleteException { get; set; }

            public CancellationToken LastLoadToken { get; private set; }

            /// <summary> 最も古い読み込みを、指定したJSONで完了させる。 </summary>
            /// <param name="json"> 読み込んだことにするJSON。 </param>
            public void CompleteNextLoad(string json) => _pendingLoads.Dequeue().SetResult(json);

            protected override bool ExistsCore(Type dataType) => SavedJson != null;

            protected override Awaitable<string> LoadJsonAsync(Type dataType, CancellationToken token)
            {
                Log.Add("load");
                LastLoadToken = token;
                AwaitableCompletionSource<string> source = new();
                _pendingLoads.Enqueue(source);
                return source.Awaitable;
            }

            protected override Awaitable SaveJsonAsync(Type dataType, string json, CancellationToken token)
            {
                Log.Add("save");
                SavedJson = json;
                return SymphonyFramework.Utility.Awaitable.Completed();
            }

            protected override Awaitable DeleteCoreAsync(Type dataType, CancellationToken token)
            {
                if (DeleteException != null) { throw DeleteException; }

                return SymphonyFramework.Utility.Awaitable.Completed();
            }

            protected override string SerializeToJson(Type dataType, Content data) => JsonUtility.ToJson(data);

            protected override void OverwriteFromJson(Type dataType, string json, Content data) =>
                JsonUtility.FromJsonOverwrite(json, data);
        }
    }
}
