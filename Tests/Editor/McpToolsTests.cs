using System;

using System.IO;
using System.Linq;

using SymphonyFramework.Editor.Debugger;
using SymphonyFramework.FermataModule;

using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace SymphonyFramework.Tests
{
    /// <summary> 未初期化時のSymphonyMcpToolsが有効なJSONを返すことを検証する。 </summary>
    public sealed class SymphonyMcpToolsTests
    {
        /// <summary> Partituraが未初期化でも例外なく有効なJSONを返すことを検証する。 </summary>
        [Test]
        public void GetPartituraJson_WhenUninitialized_ReturnsValidJson()
        {
            AssertUninitializedJson(McpTools.GetPartituraJson);
        }

        /// <summary> Attaccaが未初期化でも例外なく有効なJSONを返すことを検証する。 </summary>
        [Test]
        public void GetAttaccaJson_WhenUninitialized_ReturnsValidJson()
        {
            JObject result = AssertUninitializedJson(McpTools.GetAttaccaJson);

            Assert.That(result["scenes"], Is.Empty);
            Assert.That(result["activeSceneName"].Type, Is.EqualTo(JTokenType.Null));
        }

        /// <summary> Manuscriptが未初期化でも例外なく有効なJSONを返すことを検証する。 </summary>
        [Test]
        public void GetManuscriptJson_WhenUninitialized_ReturnsValidJson()
        {
            AssertUninitializedJson(McpTools.GetManuscriptJson);
        }

        /// <summary> Fermataが未初期化でも例外なく有効なJSONを返すことを検証する。 </summary>
        [Test]
        public void GetPauseJson_WhenUninitialized_ReturnsValidJson()
        {
            JObject result = AssertUninitializedJson(McpTools.GetPauseJson);

            Assert.That(result["categories"], Is.Empty);
        }

        /// <summary> カテゴリー別のポーズ状態と件数がJSONへ含まれる。 </summary>
        [Test]
        public void SerializePause_IncludesCategories()
        {
            FermataDto state = new(true, 3, new[]
            {
                new CategoryDto("IGameplayPausable", true, 2),
                new CategoryDto("IUiPausable", false, 1),
            });

            JObject result = JObject.Parse(McpTools.SerializePause(state));

            Assert.That(result.Value<bool>("paused"), Is.True);
            Assert.That(result.Value<int>("pausableSubscriberCount"), Is.EqualTo(3));
            Assert.That(result["categories"].Count(), Is.EqualTo(2));
            Assert.That(result["categories"][0].Value<string>("name"), Is.EqualTo("IGameplayPausable"));
            Assert.That(result["categories"][0].Value<bool>("paused"), Is.True);
            Assert.That(result["categories"][1].Value<int>("pausableCount"), Is.EqualTo(1));
        }

        /// <summary>
        ///     ログファイルが無くても空の有効なJSONを返す。
        /// </summary>
        [Test]
        public void ReadLogFileJson_MissingFile_ReturnsEmptyResult()
        {
            string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "Log.txt");

            JObject result = JObject.Parse(McpTools.ReadLogFileJson(path, 200));

            Assert.That(result.Value<bool>("exists"), Is.False);
            Assert.That(result.Value<int>("totalLineCount"), Is.Zero);
            Assert.That(result.Value<int>("returnedLineCount"), Is.Zero);
            Assert.That(result.Value<bool>("truncated"), Is.False);
            Assert.That(result["lines"], Is.Empty);
        }

        /// <summary>
        ///     上限を超えるログでは直近の行を元の順序で返す。
        /// </summary>
        [Test]
        public void ReadLogFileJson_MoreLinesThanLimit_ReturnsLatestLinesInOrder()
        {
            string directoryPath = CreateTemporaryDirectory();
            string path = Path.Combine(directoryPath, "Log.txt");

            try
            {
                File.WriteAllLines(path, new[] { "line1", "line2", "line3", "line4", "line5" });

                JObject result = JObject.Parse(McpTools.ReadLogFileJson(path, 3));

                Assert.That(result.Value<bool>("exists"), Is.True);
                Assert.That(result.Value<int>("totalLineCount"), Is.EqualTo(5));
                Assert.That(result.Value<int>("returnedLineCount"), Is.EqualTo(3));
                Assert.That(result.Value<bool>("truncated"), Is.True);
                Assert.That(
                    result["lines"].ToObject<string[]>(),
                    Is.EqualTo(new[] { "line3", "line4", "line5" }));
            }
            finally
            {
                Directory.Delete(directoryPath, recursive: true);
            }
        }

        /// <summary>
        ///     取得上限が範囲外でも例外を投げずエラーJSONを返す。
        /// </summary>
        [TestCase(0)]
        [TestCase(1001)]
        public void ReadLogFileJson_LimitOutsideRange_ReturnsErrorJson(int maxLines)
        {
            string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "Log.txt");
            string json = null;

            Assert.DoesNotThrow(() => json = McpTools.ReadLogFileJson(path, maxLines));

            JObject result = JObject.Parse(json);
            Assert.That(result.Value<string>("error"), Is.Not.Empty);
        }

        /// <summary>
        ///     引用符を含むログ行を壊さずJSONへ変換する。
        /// </summary>
        [Test]
        public void ReadLogFileJson_LogContainingQuotes_ReturnsValidJson()
        {
            string directoryPath = CreateTemporaryDirectory();
            string path = Path.Combine(directoryPath, "Log.txt");
            const string expectedLine = "message: \"quoted\"";

            try
            {
                File.WriteAllText(path, expectedLine);

                JObject result = null;
                Assert.DoesNotThrow(
                    () => result = JObject.Parse(McpTools.ReadLogFileJson(path, 1)));

                Assert.That(result["lines"].ToObject<string[]>(), Is.EqualTo(new[] { expectedLine }));
            }
            finally
            {
                Directory.Delete(directoryPath, recursive: true);
            }
        }

        /// <summary> 呼び出しが例外を投げず、未初期化を示すJSONを返すことを検証する。 </summary>
        /// <param name="getJson"> 検証対象のJSON取得処理。 </param>
        private static JObject AssertUninitializedJson(Func<string> getJson)
        {
            string json = null;
            Assert.DoesNotThrow(() => json = getJson());

            JObject result = null;
            Assert.DoesNotThrow(() => result = JObject.Parse(json));
            Assert.That(result.Value<bool>("initialized"), Is.False);
            return result;
        }

        /// <summary>
        ///     テスト専用の一時ディレクトリを作成する。
        /// </summary>
        /// <returns> 作成したディレクトリの絶対パス。 </returns>
        private static string CreateTemporaryDirectory()
        {
            string directoryPath = Path.Combine(
                Path.GetTempPath(),
                "SymphonyMcpTools_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directoryPath);
            return directoryPath;
        }
    }
}
