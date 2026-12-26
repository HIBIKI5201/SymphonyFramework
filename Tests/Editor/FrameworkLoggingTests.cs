using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

using SymphonyFramework.Core;

using NUnit.Framework;

namespace SymphonyFramework.Tests
{
    /// <summary>
    ///     フレームワーク内のログが <c>SymphonyDebugLogger</c> 経由に統一されている契約を検証する。
    /// </summary>
    /// <remarks>
    ///     <c>UnityEngine.Debug</c> を直接呼ぶと、Editorの購読者が拾えず
    ///     Debugログファイルへ残らない。統一の維持は目視では続かないため、配置を機械的に見る。
    /// </remarks>
    public sealed class FrameworkLoggingTests
    {
        /// <summary>
        ///     ログの集約先そのものであり、Unity標準の出力を直接呼ぶことが役割であるファイル。
        /// </summary>
        private static readonly string[] LoggerImplementationFiles =
        {
            "Runtime/Debug/Logger.cs",
            "Core/Internal/LogRelay.cs",
            // ログの出力先そのもの。書き込みに失敗したことは、その出力先へは残せない。
            "Editor/Debug/DebugLogFileWriter.cs",
        };

        /// <summary> <c>Debug.Log</c> 系の直接呼び出し。 </summary>
        private static readonly Regex DirectDebugLogPattern =
            new(@"\bDebug\s*\.\s*Log(Warning|Error|Exception|Format)?\s*\(", RegexOptions.Compiled);

        /// <summary> 実行環境を見分けるプリプロセッサ。 </summary>
        private static readonly Regex EnvironmentDirectivePattern =
            new(@"^\s*#\s*(if|elif)\b.*\b(UNITY_EDITOR|DEVELOPMENT_BUILD|SymphonyDebug)\b", RegexOptions.Compiled);

        /// <summary> Debug HUDをリリースビルドから取り除くための条件。 </summary>
        private const string DEBUG_HUD_DIRECTIVE = "#if UNITY_EDITOR || DEVELOPMENT_BUILD || SymphonyDebug";

        /// <summary> <see cref="DEBUG_HUD_DIRECTIVE" /> を使ってよい場所。 </summary>
        /// <remarks>
        ///     条件付きメソッドは呼び出しを消すだけで、型と描画処理はリリースビルドに残る。
        ///     HUDは実装ごと含めないため、HUD自身と、それを初期化する箇所に限って認める。
        /// </remarks>
        private static readonly string[] DebugHudSources =
        {
            "Runtime/Debug/DebugHUD/",
            "Runtime/Composition/Internal/Orchestrator.cs",
        };

        /// <summary> コメント行は対象外。規約の説明としてAPI名が出るため。 </summary>
        private static readonly Regex CommentLinePattern = new(@"^\s*(//|/\*|\*)", RegexOptions.Compiled);

        /// <summary> パッケージ本体がUnity標準のログAPIを直接呼ばない。 </summary>
        [Test]
        public void FrameworkSource_AllAreas_DoesNotCallUnityDebugLogDirectly()
        {
            List<string> violations = new();

            foreach (string area in new[] { "Runtime", "Core", "Editor" })
            {
                violations.AddRange(FindDirectDebugLogCalls(area));
            }

            Assert.That(
                violations,
                Is.Empty,
                "ログは SymphonyDebugLogger 経由に統一します。"
                + " Unity標準のDebugを直接呼ぶとDebugログファイルへ残りません。"
                + $"\n{string.Join("\n", violations)}");
        }

        /// <summary> Runtimeは環境の違いをプリプロセッサで書き分けない。 </summary>
        /// <remarks>
        ///     開発環境だけの処理は、条件付きメソッド（<c>~ForDebug</c>）の呼び出しへ統一する。
        ///     Unityのバージョン差を吸収する <c>#if UNITY_6000_4_OR_NEWER</c> などは対象外。
        ///     Debug HUDを取り除く条件だけは、<see cref="DebugHudSources" /> の中で認める。
        /// </remarks>
        [Test]
        public void RuntimeSource_Environment_DoesNotUsePreprocessor()
        {
            string root = Path.Combine(EditorConstant.FRAMEWORK_PATH, "Runtime");
            Assert.That(Directory.Exists(root), Is.True, $"'{root}' が見つかりません。");

            List<string> violations = new();
            foreach (string path in Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories))
            {
                string relative = Path
                    .GetRelativePath(EditorConstant.FRAMEWORK_PATH, path)
                    .Replace("\\", "/");
                bool isDebugHudSource = Array.Exists(
                    DebugHudSources,
                    source => relative.StartsWith(source, StringComparison.Ordinal));

                string[] lines = File.ReadAllLines(path);
                for (int index = 0; index < lines.Length; index++)
                {
                    if (!EnvironmentDirectivePattern.IsMatch(lines[index])) { continue; }
                    if (isDebugHudSource && lines[index].Trim() == DEBUG_HUD_DIRECTIVE) { continue; }

                    violations.Add($"{path}:{index + 1} {lines[index].Trim()}");
                }
            }

            Assert.That(violations, Is.Empty, string.Join("\n", violations));
        }

        /// <summary>
        ///     指定した領域から <c>Debug.Log</c> 系の直接呼び出しを探す。
        /// </summary>
        /// <param name="area"> パッケージルートからの相対ディレクトリ。 </param>
        /// <returns> 違反箇所の一覧。 </returns>
        private static IEnumerable<string> FindDirectDebugLogCalls(string area)
        {
            string root = Path.Combine(EditorConstant.FRAMEWORK_PATH, area);

            Assert.That(Directory.Exists(root), Is.True, $"'{root}' が見つかりません。");

            foreach (string path in Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories))
            {
                string relative = Path
                    .GetRelativePath(EditorConstant.FRAMEWORK_PATH, path)
                    .Replace("\\", "/");

                if (Array.IndexOf(LoggerImplementationFiles, relative) >= 0) { continue; }

                string[] lines = File.ReadAllLines(path);

                for (int index = 0; index < lines.Length; index++)
                {
                    if (CommentLinePattern.IsMatch(lines[index])) { continue; }
                    if (!DirectDebugLogPattern.IsMatch(lines[index])) { continue; }

                    yield return $"{relative}:{index + 1} {lines[index].Trim()}";
                }
            }
        }
    }
}
