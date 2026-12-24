using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

using NUnit.Framework;

using SymphonyFramework.Editor;

namespace SymphonyFramework.Tests
{
    /// <summary> コマンドラインの入口の形と、対象の選び方を検証する。 </summary>
    public sealed class CommandLineTests
    {
        /// <summary> すべての公開メソッドが <c>-executeMethod</c> から呼べる形をしている。 </summary>
        /// <remarks> 引数を持つものやオーバーロードがあると、Unityは名前だけで呼び出せない。 </remarks>
        [Test]
        public void PublicMethods_Signature_IsCallableFromExecuteMethod()
        {
            MethodInfo[] methods = typeof(CommandLine)
                .GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly);

            Assert.That(methods, Is.Not.Empty);
            Assert.That(methods.Select(method => method.Name), Is.Unique);
            foreach (MethodInfo method in methods)
            {
                Assert.That(method.GetParameters(), Is.Empty, method.Name);
                Assert.That(method.ReturnType, Is.EqualTo(typeof(void)), method.Name);
            }
        }

        /// <summary> 名前の指定が無ければ、除外設定のディレクトリを外す。 </summary>
        [Test]
        public void SelectDirectories_NoNames_ExcludesIgnored()
        {
            string[] result = CommandLine.SelectDirectories(CreateDirectories(), null);

            Assert.That(result, Is.EqualTo(new[] { "Assets/Tools/A" }));
        }

        /// <summary> 名前で指定したディレクトリは、除外設定より優先する。 </summary>
        [Test]
        public void SelectDirectories_NamedIgnored_IsSelected()
        {
            string[] result = CommandLine.SelectDirectories(CreateDirectories(), new[] { "b" });

            Assert.That(result, Is.EqualTo(new[] { "Assets/Tools/B" }));
        }

        /// <summary> 無いディレクトリを指定したら、残りだけで進めず失敗する。 </summary>
        [Test]
        public void SelectDirectories_UnknownName_Throws()
        {
            Assert.That(
                () => CommandLine.SelectDirectories(CreateDirectories(), new[] { "A", "Missing" }),
                Throws.ArgumentException.With.Message.Contains("Missing"));
        }

        /// <summary> 対象が無ければ、何も出力しないまま成功しない。 </summary>
        [Test]
        public void SelectDirectories_Empty_Throws()
        {
            Assert.That(
                () => CommandLine.SelectDirectories(
                    Array.Empty<AssetStoreToolsPackager.PackageDirectoryInfo>(), null),
                Throws.InvalidOperationException);
        }

        /// <summary> 名前の指定が無ければ、新規と更新だけを取り込む。 </summary>
        [Test]
        public void SelectCandidates_NoNames_SelectsNewAndUpdated()
        {
            AssetStoreToolsImportCandidate[] result = CommandLine.SelectCandidates(CreateCandidates(), null);

            Assert.That(result.Select(candidate => candidate.Name), Is.EqualTo(new[] { "New", "Updated" }));
            Assert.That(result.All(candidate => candidate.IsSelected), Is.True);
        }

        /// <summary> 名前で指定すると古いリビジョンへも戻せるが、一致しているものは取り込まない。 </summary>
        [Test]
        public void SelectCandidates_Named_SelectsNewerButNotUpToDate()
        {
            AssetStoreToolsImportCandidate[] result =
                CommandLine.SelectCandidates(CreateCandidates(), new[] { "Newer", "UpToDate" });

            Assert.That(result.Select(candidate => candidate.Name), Is.EqualTo(new[] { "Newer" }));
        }

        /// <summary> 除外されたものとされていないものを1件ずつ作る。 </summary>
        private static IReadOnlyList<AssetStoreToolsPackager.PackageDirectoryInfo> CreateDirectories()
        {
            return new[]
            {
                new AssetStoreToolsPackager.PackageDirectoryInfo { Name = "A", Path = "Assets/Tools/A" },
                new AssetStoreToolsPackager.PackageDirectoryInfo
                {
                    Name = "B",
                    Path = "Assets/Tools/B",
                    IsIgnored = true,
                },
            };
        }

        /// <summary> すべての状態の候補を1件ずつ、状態と同じ名前で作る。 </summary>
        private static IReadOnlyList<AssetStoreToolsImportCandidate> CreateCandidates()
        {
            return ((AssetStoreToolsImportStateEnum[])global::System.Enum.GetValues(typeof(AssetStoreToolsImportStateEnum)))
                .Select(state => new AssetStoreToolsImportCandidate { Name = state.ToString(), State = state })
                .ToArray();
        }
    }
}
