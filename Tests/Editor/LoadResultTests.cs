using System;

using NUnit.Framework;

using SymphonyFramework.ManuscriptModule;

namespace SymphonyFramework.Tests
{
    /// <summary>
    ///     読み込みの結果が、内容と経路を一組で保持する契約を検証する。
    /// </summary>
    public sealed class LoadResultTests
    {
        /// <summary> 渡した内容と経路をそのまま公開する。 </summary>
        [Test]
        public void Constructor_DataAndStatus_AreExposed()
        {
            TestSaveData data = new();

            LoadResult<TestSaveData> result = new(data, LoadStatusEnum.RecoveredFromBackup);

            Assert.That(result.Data, Is.SameAs(data));
            Assert.That(result.Status, Is.EqualTo(LoadStatusEnum.RecoveredFromBackup));
        }

        /// <summary> 検証用のセーブデータ。 </summary>
        [Serializable]
        private sealed class TestSaveData : Content
        {
        }
    }
}
