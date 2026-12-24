using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;

using NUnit.Framework;

using SymphonyFramework.Core;
using SymphonyFramework.Debugger;

using UnityEngine;
using UnityEngine.TestTools;

using Logger = SymphonyFramework.Debugger.Logger;

namespace SymphonyFramework.Tests
{
    /// <summary> 開発環境だけに含まれるログとツールの契約を検証する。 </summary>
    public sealed class LoggerDebugSymbolTests
    {
        /// <summary> 開発環境用のメソッドは、3つの条件のどれか1つで有効になる。 </summary>
        /// <param name="type"> 対象の型。 </param>
        /// <param name="methodName"> 対象のメソッド名。 </param>
        [TestCase(typeof(Logger), nameof(Logger.LogDirectForDebug))]
        [TestCase(typeof(Logger), nameof(Logger.LogTextForDebug))]
        [TestCase(typeof(Logger), nameof(Logger.AddTextForDebug))]
        [TestCase(typeof(Logger), nameof(Logger.NewTextForDebug))]
        [TestCase(typeof(StopWatch), nameof(StopWatch.Start))]
        [TestCase(typeof(StopWatch), nameof(StopWatch.Stop))]
        public void DebugMethod_Conditions_AreEditorDevelopmentBuildAndSymbol(Type type, string methodName)
        {
            IEnumerable<string> conditions = type.GetMethod(methodName)
                .GetCustomAttributes<ConditionalAttribute>()
                .Select(attribute => attribute.ConditionString);

            Assert.That(
                conditions,
                Is.EquivalentTo(new[] { "UNITY_EDITOR", "DEVELOPMENT_BUILD", Constant.DEBUG_SYMBOL }));
        }

        /// <summary> Editorでは開発環境用のログが出力される。 </summary>
        [Test]
        public void LogDirectForDebug_InEditor_Logs()
        {
            LogAssert.Expect(LogType.Warning, new Regex("開発用の警告"));

            Logger.LogDirectForDebug("開発用の警告", LogKindEnum.Warning);
        }

        /// <summary> 蓄積したログも、開発環境用のメソッドだけで1件として出力できる。 </summary>
        [Test]
        public void LogTextForDebug_AccumulatedLines_LogsOnce()
        {
            LogAssert.Expect(LogType.Log, new Regex("1行目\\s+2行目"));

            Logger.NewTextForDebug("1行目");
            Logger.AddTextForDebug("2行目");
            Logger.LogTextForDebug();
        }

        /// <summary> Editorは開発環境として扱う。 </summary>
        [Test]
        public void IsDebugEnvironment_InEditor_IsTrue()
        {
            Assert.That(Logger.IsDebugEnvironment, Is.True);
        }
    }
}
