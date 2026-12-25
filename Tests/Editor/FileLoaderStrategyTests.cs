using System;
using System.IO;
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
    ///     ファイル保存が、本体・控え・退避の3つのファイルを正しく使い分けることを検証する。
    /// </summary>
    public sealed class FileLoaderStrategyTests
    {
        private string _directoryPath;
        private TemporaryFileLoader _loader;

        /// <summary> テストごとに空の保存先を用意する。 </summary>
        [SetUp]
        public void SetUp()
        {
            _directoryPath = Path.Combine(Path.GetTempPath(), "SymphonyFileLoader_" + Guid.NewGuid().ToString("N"));
            _loader = new TemporaryFileLoader(_directoryPath);
        }

        /// <summary> 保存先を残さない。 </summary>
        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_directoryPath)) { Directory.Delete(_directoryPath, true); }
        }

        /// <summary> 保存した値を読み戻せ、一時ファイルは残らない。 </summary>
        [Test]
        public async Task SaveAsync_ThenLoadAsync_RoundTripsWithoutTemporaryFile()
        {
            await _loader.SaveAsync(typeof(TestSaveData), new TestSaveData { Value = 42 });

            LoadResult<Content> result = await _loader.LoadAsync(typeof(TestSaveData));

            Assert.That(result.Status, Is.EqualTo(LoadStatusEnum.Loaded));
            Assert.That(((TestSaveData)result.Data).Value, Is.EqualTo(42));
            Assert.That(Directory.GetFiles(_directoryPath, "*.tmp"), Is.Empty);
        }

        /// <summary> 2回目の保存で、前の本体が控えになる。 </summary>
        [Test]
        public async Task SaveAsync_Twice_KeepsPreviousAsBackup()
        {
            await _loader.SaveAsync(typeof(TestSaveData), new TestSaveData { Value = 1 });
            await _loader.SaveAsync(typeof(TestSaveData), new TestSaveData { Value = 2 });
            File.Delete(MainPath());

            LoadResult<Content> result = await LoadRecoveredAsync();

            Assert.That(result.Status, Is.EqualTo(LoadStatusEnum.RecoveredFromBackup));
            Assert.That(((TestSaveData)result.Data).Value, Is.EqualTo(1));
        }

        /// <summary> 壊れた本体は退避され、次の保存でも控えを上書きしない。 </summary>
        [Test]
        public async Task LoadAsync_BrokenMain_SetsAsideAndKeepsBackup()
        {
            await _loader.SaveAsync(typeof(TestSaveData), new TestSaveData { Value = 1 });
            await _loader.SaveAsync(typeof(TestSaveData), new TestSaveData { Value = 2 });
            File.WriteAllText(MainPath(), "{ broken");
            LogAssert.Expect(LogType.Warning, new Regex("本体データ復元に失敗しました"));

            LoadResult<Content> result = await LoadRecoveredAsync();
            await _loader.SaveAsync(typeof(TestSaveData), result.Data);

            Assert.That(result.Status, Is.EqualTo(LoadStatusEnum.RecoveredFromBackup));
            Assert.That(File.ReadAllText(MainPath() + ".corrupted"), Is.EqualTo("{ broken"));
            Assert.That(File.ReadAllText(MainPath() + ".bak"), Does.Not.Contain("broken"));
        }

        /// <summary> 中断した保存は、前の保存値を変えない。 </summary>
        [Test]
        public async Task SaveAsync_Canceled_KeepsPreviousFile()
        {
            await _loader.SaveAsync(typeof(TestSaveData), new TestSaveData { Value = 1 });
            using CancellationTokenSource cancellation = new();
            cancellation.Cancel();

            Assert.CatchAsync<OperationCanceledException>(async () => await _loader.SaveAsync(
                typeof(TestSaveData),
                new TestSaveData { Value = 2 },
                cancellation.Token));

            LoadResult<Content> result = await _loader.LoadAsync(typeof(TestSaveData));
            Assert.That(((TestSaveData)result.Data).Value, Is.EqualTo(1));
        }

        /// <summary> 削除すると、控えを含む全てのファイルが消える。 </summary>
        [Test]
        public async Task DeleteAsync_RemovesMainAndBackup()
        {
            await _loader.SaveAsync(typeof(TestSaveData), new TestSaveData { Value = 1 });
            await _loader.SaveAsync(typeof(TestSaveData), new TestSaveData { Value = 2 });

            await _loader.DeleteAsync(typeof(TestSaveData));

            Assert.That(_loader.Exists(typeof(TestSaveData)), Is.False);
            Assert.That(Directory.GetFiles(_directoryPath), Is.Empty);
        }

        /// <summary> 保存した本体のパスを返す。 </summary>
        /// <returns> 本体のファイルの絶対パス。 </returns>
        private string MainPath() => Directory.GetFiles(_directoryPath, "*.json")[0];

        /// <summary> 控えからの復元を示す警告を想定して読み込む。 </summary>
        /// <returns> 読み込みの結果。 </returns>
        private Task<LoadResult<Content>> LoadRecoveredAsync()
        {
            LogAssert.Expect(LogType.Warning, new Regex("控えから復元しました"));
            return _loader.LoadAsync(typeof(TestSaveData));
        }

        /// <summary> 検証用のセーブデータ。 </summary>
        [Serializable]
        private sealed class TestSaveData : Content
        {
            public int Value;
        }

        /// <summary> 一時フォルダへ保存するローダー。 </summary>
        private sealed class TemporaryFileLoader : FileLoaderStrategy
        {
            private readonly string _path;

            public TemporaryFileLoader(string path)
            {
                _path = path;
            }

            protected override string ResolveDirectoryPath() => _path;

            protected override string SerializeToJson(Type dataType, Content data) => JsonUtility.ToJson(data);

            protected override void OverwriteFromJson(Type dataType, string json, Content data) =>
                JsonUtility.FromJsonOverwrite(json, data);
        }
    }
}
