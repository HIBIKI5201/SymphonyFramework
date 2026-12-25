using System;
using System.Collections.Generic;

using NUnit.Framework;

using SymphonyFramework.Composition;

namespace SymphonyFramework.Tests
{
    /// <summary> 終了処理が、途中の失敗で止まらないことを検証する。 </summary>
    public sealed class OrchestratorShutdownTests
    {
        /// <summary> 同期フェーズを外してから、構築順の逆順で解放する。 </summary>
        [Test]
        public void RunShutdownActions_NoFailure_RunsInReverseOrder()
        {
            List<string> calls = new();

            List<Exception> exceptions = Orchestrator.RunShutdownActions(
                () => calls.Add("Loop"),
                new Action[] { () => calls.Add("First"), () => calls.Add("Second") });

            Assert.That(calls, Is.EqualTo(new[] { "Loop", "Second", "First" }));
            Assert.That(exceptions, Is.Null);
        }

        /// <summary> 同期フェーズの取り外しに失敗しても、全サブシステムを解放する。 </summary>
        [Test]
        public void RunShutdownActions_UninstallThrows_StillRunsEveryReset()
        {
            List<string> calls = new();
            InvalidOperationException uninstallFailure = new("loop");
            InvalidOperationException resetFailure = new("reset");

            List<Exception> exceptions = Orchestrator.RunShutdownActions(
                () => throw uninstallFailure,
                new Action[] { () => calls.Add("First"), () => throw resetFailure });

            Assert.That(calls, Is.EqualTo(new[] { "First" }));
            Assert.That(exceptions, Is.EqualTo(new Exception[] { uninstallFailure, resetFailure }));
        }
    }
}
