using System;
using System.Collections.Generic;

using NUnit.Framework;

using SymphonyFramework.Editor;

namespace SymphonyFramework.Tests
{
    /// <summary> コマンドラインからのインポートの完了判定を検証する。 </summary>
    public sealed class CommandLineImportSessionTests
    {
        private static readonly DateTime NOW = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        private static readonly CommandLineImportSession.PendingPackage[] PACKAGES =
        {
            new() { Name = "A", Version = 2 },
            new() { Name = "B", Version = 1 },
        };

        /// <summary> すべてのリビジョンが一致し、Editorが止まっていれば完了とする。 </summary>
        [Test]
        public void Evaluate_AllVersionsMatch_IsCompleted()
        {
            Assert.That(Evaluate(2, 1), Is.EqualTo(CommandLineImportSession.StateEnum.Completed));
        }

        /// <summary> コンパイル中は、リビジョンが一致していても待つ。 </summary>
        [Test]
        public void Evaluate_Busy_IsWaiting()
        {
            Assert.That(Evaluate(2, 1, isBusy: true), Is.EqualTo(CommandLineImportSession.StateEnum.Waiting));
        }

        /// <summary> 古いリビジョンが残っている間は完了にしない。 </summary>
        [Test]
        public void Evaluate_OldVersion_IsWaitingUntilDeadline()
        {
            Assert.That(Evaluate(1, 1), Is.EqualTo(CommandLineImportSession.StateEnum.Waiting));
            Assert.That(
                Evaluate(1, 1, isExpired: true),
                Is.EqualTo(CommandLineImportSession.StateEnum.TimedOut));
        }

        /// <summary> 期限を過ぎても、取り込みが終わっていれば成功とする。 </summary>
        [Test]
        public void Evaluate_CompletedAtDeadline_IsCompleted()
        {
            Assert.That(
                Evaluate(2, 1, isExpired: true),
                Is.EqualTo(CommandLineImportSession.StateEnum.Completed));
        }

        /// <summary> 未導入と、リビジョンが違うものを残りとして返す。 </summary>
        [Test]
        public void GetRemainingNames_MissingAndOld_AreReturned()
        {
            IReadOnlyList<string> result = CommandLineImportSession.GetRemainingNames(
                PACKAGES, new Dictionary<string, int> { ["A"] = 1 });

            Assert.That(result, Is.EqualTo(new[] { "A", "B" }));
        }

        /// <summary> 導入済みのリビジョンを指定して判定する。 </summary>
        private static CommandLineImportSession.StateEnum Evaluate(
            int versionA, int versionB, bool isBusy = false, bool isExpired = false)
        {
            return CommandLineImportSession.Evaluate(
                PACKAGES,
                new Dictionary<string, int> { ["A"] = versionA, ["B"] = versionB },
                isBusy,
                NOW,
                isExpired ? NOW : NOW.AddSeconds(1));
        }
    }
}
