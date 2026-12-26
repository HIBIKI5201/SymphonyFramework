using System.Text.RegularExpressions;
using System.Threading.Tasks;

using NUnit.Framework;

using UnityEngine;
using UnityEngine.TestTools;

namespace SymphonyFramework.Tests
{
    /// <summary> VisualElementの初期化を始める時期と、初期化の共有を検証する。 </summary>
    public sealed class VisualElementTests
    {
        /// <summary> 開始を遅らせた要素は、InitializeAsyncを呼ぶまで初期化しない。 </summary>
        [Test]
        public void Constructor_NotStartsImmediately_DoesNotInitialize()
        {
            ProbeElement element = new(false);

            Assert.That(element.InitializeTask, Is.Null);
        }

        /// <summary> InitializeAsyncを複数回呼んでも、初期化は1回だけ実行する。 </summary>
        [Test]
        public void InitializeAsync_CalledTwice_SharesSingleInitialization()
        {
            // パスが空の初期化はエラーを1回だけ残すため、重複した実行はログの数で検出できる。
            LogAssert.Expect(LogType.Error, new Regex("failed initialize"));
            ProbeElement element = new(false);

            Task first = element.InitializeAsync();
            Task second = element.InitializeAsync();

            Assert.That(second, Is.SameAs(first));
            Assert.That(first.IsCompleted, Is.True);
            LogAssert.NoUnexpectedReceived();
        }

        /// <summary> 生成と同時に始めた初期化は、InitializeAsyncでやり直さない。 </summary>
        [Test]
        public void InitializeAsync_AlreadyStarted_ReturnsExistingTask()
        {
            LogAssert.Expect(LogType.Error, new Regex("failed initialize"));
            ProbeElement element = new(true);
            Task started = element.InitializeTask;

            Assert.That(element.InitializeAsync(), Is.SameAs(started));
            LogAssert.NoUnexpectedReceived();
        }

        /// <summary> UXMLを使わずに初期化の開始だけを確認する要素。 </summary>
        private sealed class ProbeElement : SymphonyFramework.Utility.VisualElement
        {
            /// <summary>
            ///     初期化を始める時期を選んで生成する。
            /// </summary>
            /// <param name="startsImmediately"> 生成と同時に始める場合はtrue。 </param>
            internal ProbeElement(bool startsImmediately)
                : base(string.Empty, InitializeTypeEnum.None, LoadTypeEnum.Resources, startsImmediately)
            {
            }

            /// <summary>
            ///     何もせずに完了する。
            /// </summary>
            /// <param name="root"> ルート要素。 </param>
            /// <returns> 完了済みのAwaitable。 </returns>
            protected override Awaitable Initialize_S(UnityEngine.UIElements.VisualElement root) =>
                SymphonyFramework.Utility.Awaitable.Completed();
        }
    }
}
