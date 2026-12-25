using System;
using System.Text;

using NUnit.Framework;

using SymphonyFramework.Debugger;

namespace SymphonyFramework.Tests
{
    /// <summary> HUDへ表示する統計の書式を検証する。 </summary>
    public sealed class HUDTextWriterTests
    {
        /// <summary> 1フレームの時間を、桁区切りではなく小数第1位までのミリ秒で書く。 </summary>
        [TestCase(0.01f, "FPS: 100 (10.0 ms)")]
        [TestCase(0.0166f, "FPS: 60 (16.6 ms)")]
        [TestCase(0.002f, "FPS: 500 (2.0 ms)")]
        [TestCase(0f, "FPS: NaN (NaN ms)")]
        public void AppendFrameRate_DeltaTime_WritesFpsAndMilliseconds(float deltaTime, string expected)
        {
            StringBuilder text = new();

            HUDTextWriter.AppendFrameRate(text, deltaTime);

            Assert.That(text.ToString(), Is.EqualTo(expected + Environment.NewLine));
        }

        /// <summary> メモリ量は、桁に応じた最大の単位で書く。 </summary>
        [TestCase(0L, "Mono: 0 B")]
        [TestCase(1023L, "Mono: 1023 B")]
        [TestCase(1536L, "Mono: 1.50 KB")]
        [TestCase(5L * 1024 * 1024, "Mono: 5.00 MB")]
        [TestCase(3L * 1024 * 1024 * 1024, "Mono: 3.00 GB")]
        public void AppendMemory_Bytes_WritesLargestUnit(long bytes, string expected)
        {
            StringBuilder text = new();

            HUDTextWriter.AppendMemory(text, "Mono", bytes);

            Assert.That(text.ToString(), Is.EqualTo(expected + Environment.NewLine));
        }
    }
}
