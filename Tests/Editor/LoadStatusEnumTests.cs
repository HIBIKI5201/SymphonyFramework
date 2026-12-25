using System;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using SymphonyFramework.ManuscriptModule;

using UnityEngine;
using UnityEngine.TestTools;

namespace SymphonyFramework.Tests
{
    /// <summary>
    ///     保存先の状態ごとに、読み込みの経路が正しく区別されることを検証する。
    /// </summary>
    public sealed class LoadStatusEnumTests
    {
        private const string BROKEN_JSON = "{ broken";

        /// <summary> 本体を復元できた場合は Loaded になる。 </summary>
        [Test]
        public async Task LoadAsync_ValidJson_ReturnsLoaded()
        {
            StubLoader loader = new() { MainJson = "{\"Value\":7}" };

            LoadResult<Content> result = await loader.LoadAsync(typeof(TestSaveData));

            Assert.That(result.Status, Is.EqualTo(LoadStatusEnum.Loaded));
            Assert.That(((TestSaveData)result.Data).Value, Is.EqualTo(7));
            Assert.That(loader.SetAsideJson, Is.Null);
        }

        /// <summary> 本体も控えも無い場合は CreatedDefault になる。 </summary>
        [Test]
        public async Task LoadAsync_NoData_ReturnsCreatedDefault()
        {
            StubLoader loader = new();

            LoadResult<Content> result = await loader.LoadAsync(typeof(TestSaveData));

            Assert.That(result.Status, Is.EqualTo(LoadStatusEnum.CreatedDefault));
            Assert.That(((TestSaveData)result.Data).Value, Is.EqualTo(TestSaveData.DEFAULT_VALUE));
        }

        /// <summary> 本体が壊れていても、控えがあれば復元して RecoveredFromBackup になる。 </summary>
        [Test]
        public async Task LoadAsync_BrokenMainWithBackup_ReturnsRecoveredFromBackup()
        {
            LogAssert.Expect(LogType.Warning, new Regex("本体データ復元に失敗しました"));
            LogAssert.Expect(LogType.Warning, new Regex("控えから復元しました"));
            StubLoader loader = new() { MainJson = BROKEN_JSON, BackupJson = "{\"Value\":3}" };

            LoadResult<Content> result = await loader.LoadAsync(typeof(TestSaveData));

            Assert.That(result.Status, Is.EqualTo(LoadStatusEnum.RecoveredFromBackup));
            Assert.That(((TestSaveData)result.Data).Value, Is.EqualTo(3));
            Assert.That(loader.SetAsideJson, Is.EqualTo(BROKEN_JSON), "壊れた本体は退避する。");
        }

        /// <summary> 本体が壊れていて控えも無い場合は、既定値で Corrupted になる。 </summary>
        [Test]
        public async Task LoadAsync_BrokenMainWithoutBackup_ReturnsCorrupted()
        {
            LogAssert.Expect(LogType.Warning, new Regex("本体データ復元に失敗しました"));
            LogAssert.Expect(LogType.Warning, new Regex("既定値で生成しました"));
            StubLoader loader = new() { MainJson = BROKEN_JSON };

            LoadResult<Content> result = await loader.LoadAsync(typeof(TestSaveData));

            Assert.That(result.Status, Is.EqualTo(LoadStatusEnum.Corrupted));
            Assert.That(((TestSaveData)result.Data).Value, Is.EqualTo(TestSaveData.DEFAULT_VALUE));
            Assert.That(loader.SetAsideJson, Is.EqualTo(BROKEN_JSON));
        }

        /// <summary> 復元中の中断は破損として扱わず、そのまま伝える。 </summary>
        [Test]
        public void LoadAsync_CanceledWhileRestoring_ThrowsWithoutSettingAside()
        {
            StubLoader loader = new()
            {
                MainJson = "{}",
                OverwriteException = new OperationCanceledException()
            };

            Assert.CatchAsync<OperationCanceledException>(
                async () => await loader.LoadAsync(typeof(TestSaveData)));
            Assert.That(loader.SetAsideJson, Is.Null);
        }

        /// <summary> 検証用のセーブデータ。 </summary>
        [Serializable]
        private sealed class TestSaveData : Content
        {
            public const int DEFAULT_VALUE = 5;

            public int Value = DEFAULT_VALUE;
        }

        /// <summary> 本体と控えのJSONを直接指定できるローダー。 </summary>
        private sealed class StubLoader : LoaderStrategy
        {
            public string MainJson { get; set; }

            public string BackupJson { get; set; }

            public Exception OverwriteException { get; set; }

            public string SetAsideJson { get; private set; }

            protected override bool ExistsCore(Type dataType) => MainJson != null;

            protected override Awaitable<string> LoadJsonAsync(Type dataType, CancellationToken token) =>
                SymphonyFramework.Utility.Awaitable.FromResult(MainJson);

            protected override Awaitable<string> LoadBackupJsonAsync(Type dataType, CancellationToken token) =>
                SymphonyFramework.Utility.Awaitable.FromResult(BackupJson);

            protected override Awaitable SetAsideCorruptedAsync(
                Type dataType,
                string json,
                CancellationToken token)
            {
                SetAsideJson = json;
                return SymphonyFramework.Utility.Awaitable.Completed();
            }

            protected override Awaitable SaveJsonAsync(Type dataType, string json, CancellationToken token) =>
                SymphonyFramework.Utility.Awaitable.Completed();

            protected override Awaitable DeleteCoreAsync(Type dataType, CancellationToken token) =>
                SymphonyFramework.Utility.Awaitable.Completed();

            protected override string SerializeToJson(Type dataType, Content data) => JsonUtility.ToJson(data);

            protected override void OverwriteFromJson(Type dataType, string json, Content data)
            {
                if (OverwriteException != null) { throw OverwriteException; }

                JsonUtility.FromJsonOverwrite(json, data);
            }
        }
    }
}
