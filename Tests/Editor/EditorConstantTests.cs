using System.IO;
using System.Linq;
using System.Reflection;

using NUnit.Framework;

using SymphonyFramework.Core;

namespace SymphonyFramework.Tests
{
    /// <summary> Editor用定数のパス解決と、書き換えられないことを検証する。 </summary>
    public sealed class EditorConstantTests
    {
        /// <summary> どのソースから呼んでも、Frameworkの導入形態で判定する。 </summary>
        [Test]
        public void IsPackage_CalledFromTests_MatchesInstalledLocation()
        {
            string packageManifest = "Packages/" + Constant.SYMPHONY_PACKAGE + "/package.json";

            Assert.That(EditorConstant.IsPackage(), Is.EqualTo(File.Exists(Path.GetFullPath(packageManifest))));
        }

        /// <summary> 仮想パスと絶対パスは、どちらもpackage.jsonのあるルートを指す。 </summary>
        [Test]
        public void FrameworkPath_AnyInstallation_ContainsPackageManifest()
        {
            Assert.That(File.Exists(Path.GetFullPath(EditorConstant.FRAMEWORK_PATH + "/package.json")), Is.True);
            Assert.That(
                File.Exists(Path.Combine(EditorConstant.GetFrameworkAbsolutePath(), "package.json")),
                Is.True);
        }

        /// <summary> 公開する値は、外部から代入できるフィールドにしない。 </summary>
        [Test]
        public void PublicFields_AreNotAssignable()
        {
            string[] assignable = typeof(EditorConstant)
                .GetFields(BindingFlags.Public | BindingFlags.Static)
                .Where(field => !field.IsLiteral && !field.IsInitOnly)
                .Select(field => field.Name)
                .ToArray();

            Assert.That(assignable, Is.Empty);
        }

        /// <summary> 非推奨の旧名は、移行先と同じ値を持つ。 </summary>
        [Test]
        public void ObsoleteMembers_ReturnSameValueAsReplacement()
        {
#pragma warning disable CS0618 // 移行期間中の旧名を検証する。
            Assert.That(EditorConstant.PROJCET_SETTING_FILE_PATH, Is.EqualTo(EditorConstant.PROJECT_SETTING_FILE_PATH));
            Assert.That(Constant.TOOL_MENU_PATH, Is.EqualTo(EditorConstant.TOOL_MENU_PATH));
            Assert.That(Constant.TOOL_MENU_SETTING_PATH, Is.EqualTo(EditorConstant.TOOL_MENU_SETTING_PATH));
            Assert.That(Constant.WINDOW_MENU_PATH, Is.EqualTo(EditorConstant.WINDOW_MENU_PATH));
            Assert.That(Constant.GetFrameworkAbsolutePath(), Is.EqualTo(EditorConstant.GetFrameworkAbsolutePath()));
#pragma warning restore CS0618
        }
    }
}
