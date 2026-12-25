using System.IO;
using System.Text.RegularExpressions;

using NUnit.Framework;

using SymphonyFramework.Core;

using UnityEditor;

using UnityEngine.UIElements;

namespace SymphonyFramework.Tests
{
    /// <summary>
    ///     Symphony AdministratorのUXMLが、USSを相対パスで正しく参照していることを検証する。
    /// </summary>
    public sealed class AdministratorUxmlStyleSrcTests
    {
        /// <summary> Style要素からsrcを取り出す。 </summary>
        private static readonly Regex StyleSourcePattern = new Regex(
            "<Style\\b[^>]*?\\bsrc=\"(?<source>[^\"]*)\"",
            RegexOptions.Compiled);

        /// <summary> Style要素の開始タグ。srcを取り出せなかったものを検出するために数える。 </summary>
        private static readonly Regex StyleElementPattern = new Regex("<Style\\b", RegexOptions.Compiled);

        /// <summary>
        ///     管理ウィンドウを構成する全UXMLについて、Style要素のsrcが相対パスで、実在するUSSを指すことを検証する。
        /// </summary>
        /// <remarks>
        ///     <c>project://database/Assets/...</c> の形で書くと、Package Managerから導入したプロジェクトでは
        ///     置き場がPackages配下に変わり、インポートのたびにパスの不一致の警告が出る。
        ///     UI Builderで保存するとこの形へ戻るため、テストで検出する。
        /// </remarks>
        [Test]
        public void StyleSrc_AllAdministratorUxml_IsRelativeAndResolves()
        {
            string uitkFolder = EditorConstant.UITK_PATH.TrimEnd('/');
            string[] uxmlGuids = AssetDatabase.FindAssets("t:VisualTreeAsset", new[] { uitkFolder });

            Assert.That(uxmlGuids, Is.Not.Empty,
                $"{uitkFolder} にUXMLが1つも見つかりません。検証対象のパスが変わった可能性があります。");

            foreach (string uxmlGuid in uxmlGuids)
            {
                string uxmlPath = AssetDatabase.GUIDToAssetPath(uxmlGuid);
                string uxmlText = File.ReadAllText(FileUtil.GetPhysicalPath(uxmlPath));

                MatchCollection sources = StyleSourcePattern.Matches(uxmlText);
                Assert.That(sources.Count, Is.EqualTo(StyleElementPattern.Matches(uxmlText).Count),
                    $"{uxmlPath} に、srcを取り出せないStyle要素があります。");

                foreach (Match match in sources)
                {
                    string source = match.Groups["source"].Value;
                    Assert.That(source, Does.Not.Contain("://").And.Not.StartsWith("/"),
                        $"{uxmlPath} のStyle要素のsrcは、UXMLからの相対パスで書いてください。");

                    string stylePath = ResolveRelativePath(uxmlPath, source);
                    Assert.That(AssetDatabase.LoadAssetAtPath<StyleSheet>(stylePath), Is.Not.Null,
                        $"{uxmlPath} のStyle要素のsrcが、実在しない {stylePath} を指しています。");
                }
            }
        }

        /// <summary> UXMLからの相対パスを、アセットパスへ直す。 </summary>
        /// <param name="uxmlPath"> 参照元のアセットパス。 </param>
        /// <param name="source"> srcに書かれた相対パス。 </param>
        /// <returns> 参照先のアセットパス。 </returns>
        private static string ResolveRelativePath(string uxmlPath, string source)
        {
            string directory = uxmlPath.Substring(0, uxmlPath.LastIndexOf('/'));

            foreach (string segment in source.Split('/'))
            {
                directory = segment == ".."
                    ? directory.Substring(0, directory.LastIndexOf('/'))
                    : $"{directory}/{segment}";
            }

            return directory;
        }
    }
}
