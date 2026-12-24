using System;
using System.Linq;

using NUnit.Framework;

using SymphonyFramework.Editor;

namespace SymphonyFramework.Tests
{
    /// <summary> Addressablesへの登録内容の判定を検証する。 </summary>
    public sealed class AddressableRegistrationPlannerTests
    {
        private const string GROUP = "Group";

        private static readonly AddressableRegistrationPlanner.Target TARGET = new("guid", "Assets/Data/A.asset", "label");

        /// <summary> 期待どおりに登録済みなら、差分を出さないよう何も変更しない。 </summary>
        [Test]
        public void Build_AlreadyRegistered_IsEmpty()
        {
            Assert.That(Build(CreateEntry()).IsEmpty, Is.True);
        }

        /// <summary> 未登録なら登録する。 </summary>
        [Test]
        public void Build_Missing_IsRegistered()
        {
            Assert.That(Build().Registrations.Single().Guid, Is.EqualTo("guid"));
        }

        /// <summary> グループ、アドレス、ラベルのどれかが違えば直す。 </summary>
        [Test]
        public void Build_AnyDifference_IsRegistered()
        {
            Assert.That(Build(CreateEntry(group: "Other")).Registrations, Has.Count.EqualTo(1));
            Assert.That(Build(CreateEntry(address: "Renamed")).Registrations, Has.Count.EqualTo(1));
            Assert.That(Build(CreateEntry(labels: Array.Empty<string>())).Registrations, Has.Count.EqualTo(1));
            Assert.That(Build(CreateEntry(labels: new[] { "label", "extra" })).Registrations, Has.Count.EqualTo(1));
        }

        /// <summary> 対象から外れたものは、専用グループの中だけ解除する。 </summary>
        [Test]
        public void Build_NoLongerTarget_IsRemovedOnlyFromOwnGroup()
        {
            AddressableRegistrationPlanner.Plan plan = Build(
                CreateEntry(),
                CreateEntry(guid: "old"),
                CreateEntry(guid: "user", group: "Other"));

            Assert.That(plan.Removals.Select(entry => entry.Guid), Is.EqualTo(new[] { "old" }));
        }

        /// <summary> スクリプトと、ビルドでの扱いが決まっているフォルダのものは登録しない。 </summary>
        [TestCase("Assets/Data/A.asset", true)]
        [TestCase("Assets/Data/EditorIcons/A.png", true)]
        [TestCase("Assets/Data/A.cs", false)]
        [TestCase("Assets/Data/Data.asmdef", false)]
        [TestCase("Assets/Data/Editor/A.asset", false)]
        [TestCase("Assets/Data/Resources/A.asset", false)]
        public void IsRegisterable_Path_ReturnsExpected(string path, bool expected)
        {
            Assert.That(AddressableRegistrationPlanner.IsRegisterable(path), Is.EqualTo(expected));
        }

        /// <summary> 入れ子のフォルダでは深い方の設定を使い、名前の前方一致では取り違えない。 </summary>
        [TestCase("Assets/Data/A.asset", 0)]
        [TestCase("Assets/Data/Enemy/A.asset", 1)]
        [TestCase("Assets/DataOld/A.asset", -1)]
        public void FindFolderIndex_Path_ReturnsDeepest(string path, int expected)
        {
            Assert.That(
                AddressableRegistrationPlanner.FindFolderIndex(path, new[] { "Assets/Data", "Assets/Data/Enemy" }),
                Is.EqualTo(expected));
        }

        /// <summary> 対象1件に対する変更内容を組み立てる。 </summary>
        private static AddressableRegistrationPlanner.Plan Build(params AddressableRegistrationPlanner.Entry[] entries) =>
            AddressableRegistrationPlanner.Build(new[] { TARGET }, entries, GROUP);

        /// <summary> 指定しない項目が対象と一致する登録を作る。 </summary>
        private static AddressableRegistrationPlanner.Entry CreateEntry(
            string guid = "guid",
            string group = GROUP,
            string address = "Assets/Data/A.asset",
            string[] labels = null) =>
            new(guid, group, address, labels ?? new[] { "label" });
    }
}
