using System.Collections.Generic;

using NUnit.Framework;

using SymphonyFramework.Editor;

namespace SymphonyFramework.Tests
{
    /// <summary> 起動引数の読み取りを検証する。 </summary>
    public sealed class CommandLineArgumentsTests
    {
        private const string NAME = "-symphonyItems";

        /// <summary> 値と、大文字小文字の違う引数名を読める。 </summary>
        [Test]
        public void GetValue_CaseDiffers_ReturnsValue()
        {
            CommandLineArguments arguments = Create("Unity", "-batchmode", "-SYMPHONYITEMS", "Value");

            Assert.That(arguments.GetValue(NAME), Is.EqualTo("Value"));
            Assert.That(arguments.HasFlag("-batchmode"), Is.True);
        }

        /// <summary> 引数が無ければnullを返す。 </summary>
        [Test]
        public void GetValue_Missing_ReturnsNull()
        {
            Assert.That(Create("Unity").GetValue(NAME), Is.Null);
            Assert.That(Create("Unity").GetList(NAME), Is.Null);
        }

        /// <summary> 値の書き忘れを、次の引数や末尾と取り違えない。 </summary>
        [Test]
        public void GetValue_WithoutValue_Throws()
        {
            Assert.That(() => Create(NAME, "-quit").GetValue(NAME), Throws.ArgumentException);
            Assert.That(() => Create(NAME).GetValue(NAME), Throws.ArgumentException);
        }

        /// <summary> 知らない <c>-symphony</c> 引数は綴りの誤りとして拒否し、Unityの引数は無視する。 </summary>
        [Test]
        public void Constructor_UnknownSymphonyArgument_Throws()
        {
            Assert.That(
                () => Create("-symphonyItem", "A"),
                Throws.ArgumentException.With.Message.Contains("-symphonyItem"));
            Assert.That(() => Create("-logFile", "-"), Throws.Nothing);
        }

        /// <summary> 空の要素と重複を取り除く。 </summary>
        [Test]
        public void GetList_Separated_TrimsAndRemovesDuplicates()
        {
            IReadOnlyList<string> result = Create(NAME, " A, ,B,a").GetList(NAME);

            Assert.That(result, Is.EqualTo(new[] { "A", "B" }));
        }

        /// <summary> 区切りだけの値は、対象なしとして進めず失敗する。 </summary>
        [Test]
        public void GetList_OnlySeparators_Throws()
        {
            Assert.That(() => Create(NAME, ",").GetList(NAME), Throws.ArgumentException);
        }

        /// <summary> 省略時は全候補、指定時は候補の表記で返す。 </summary>
        [Test]
        public void GetChoices_ReturnsKnownValues()
        {
            Assert.That(Create().GetChoices(NAME, "scene", "tags"), Is.EqualTo(new[] { "scene", "tags" }));
            Assert.That(Create(NAME, "TAGS").GetChoices(NAME, "scene", "tags"), Is.EqualTo(new[] { "tags" }));
            Assert.That(() => Create(NAME, "tag").GetChoices(NAME, "scene", "tags"), Throws.ArgumentException);
        }

        /// <summary> 正の整数だけを受け付ける。 </summary>
        [Test]
        public void GetPositiveInt_InvalidValue_Throws()
        {
            Assert.That(Create().GetPositiveInt(NAME, 5), Is.EqualTo(5));
            Assert.That(Create(NAME, "30").GetPositiveInt(NAME, 5), Is.EqualTo(30));
            Assert.That(() => Create(NAME, "0").GetPositiveInt(NAME, 5), Throws.ArgumentException);
            Assert.That(() => Create(NAME, "x").GetPositiveInt(NAME, 5), Throws.ArgumentException);
        }

        /// <summary> <see cref="NAME" /> だけを受け付ける引数を作る。 </summary>
        private static CommandLineArguments Create(params string[] arguments) => new(arguments, NAME);
    }
}
