using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

using SymphonyFramework.Core;
using SymphonyFramework.Debugger;

using UnityEditor;
using UnityEngine;

using FileMode = System.IO.FileMode;
using UnityEngine.Scripting.APIUpdating;

using Logger = SymphonyFramework.Debugger.Logger;

namespace SymphonyFramework.Editor
{
    /// <summary>
    ///     enumを自動生成する。
    /// </summary>
    // 6.x の名前（SymphonyFrameWork.Editor）を使う利用側スクリプトを、Unity の API Updater が書き換えるための対応。
    [MovedFrom(
        true,
        sourceNamespace: "SymphonyFrameWork.Editor",
        sourceAssembly: "SymphonyFrameWork.Editor")]
    public static class EnumGenerator
    {
        #region 外部向けAPI

        /// <summary>
        ///     有効な識別子を抽出し、通常またはフラグ形式のenumソースを生成する。
        /// </summary>
        public static void EnumGenerate(string[] strings, string fileName, bool flag = false)
        {
            EnumGenerate(strings, fileName, flag, true);
        }

        /// <summary>
        ///     指定名の自動生成enumファイルパスを取得する。
        /// </summary>
        public static string GetEnumFilePath(string fileName)
            => $"{EditorConstant.ENUM_PATH}/{fileName}Enum.cs";

        #endregion

        #region 内部処理

        private static readonly Regex IdentifierRegex = new(@"^@?[a-zA-Z_][a-zA-Z0-9_]*$");

        /// <summary>
        ///     C#の予約語。そのままでは識別子にできず、<c>@</c> の前置が要る。
        /// </summary>
        /// <remarks>
        ///     文脈キーワード（<c>var</c>、<c>value</c>、<c>async</c>、<c>record</c> など）は
        ///     識別子として使えるため含めない。
        /// </remarks>
        private static readonly HashSet<string> ReservedWords = new()
        {
            "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked",
            "class", "const", "continue", "decimal", "default", "delegate", "do", "double", "else",
            "enum", "event", "explicit", "extern", "false", "finally", "fixed", "float", "for",
            "foreach", "goto", "if", "implicit", "in", "int", "interface", "internal", "is", "lock",
            "long", "namespace", "new", "null", "object", "operator", "out", "override", "params",
            "private", "protected", "public", "readonly", "ref", "return", "sbyte", "sealed",
            "short", "sizeof", "stackalloc", "static", "string", "struct", "switch", "this",
            "throw", "true", "try", "typeof", "uint", "ulong", "unchecked", "unsafe", "ushort",
            "using", "virtual", "void", "volatile", "while",
        };

        /// <summary>
        ///     enumの列挙子名として使えない名前。コンパイラが値の格納に予約している。
        /// </summary>
        private const string RESERVED_ENUM_MEMBER_NAME = "value__";

        /// <summary> 出力先が使用中のときに再試行するまでの時間。 </summary>
        private const int RETRY_INTERVAL_MILLISECONDS = 500;

        /// <summary>
        ///     AssetDatabase更新の所有者を指定してenumソースを生成する。
        /// </summary>
        /// <param name="strings"> enumの列挙子候補。 </param>
        /// <param name="fileName"> 生成するenumの型名。 </param>
        /// <param name="flag"> Flags形式で生成する場合はtrue。 </param>
        /// <param name="refreshAssetDatabase"> 生成後にAssetDatabaseを更新する場合はtrue。 </param>
        /// <remarks>
        ///     書き終えてから戻る。非同期にすると、コマンドラインから実行したときに書き込みの途中でEditorが終了し、
        ///     失敗の例外も呼び出し側へ届かない。
        /// </remarks>
        /// <exception cref="IOException"> 再試行してもファイルへ書き込めなかった場合。 </exception>
        internal static void EnumGenerate(
            string[] strings,
            string fileName,
            bool flag,
            bool refreshAssetDatabase)
        {
            // 出力内容を作る前に候補を列挙子名へ解決し、使えない候補と重複を取り除く。
            IReadOnlyList<string> hash = ResolveEnumMemberNames(strings);

            // 自動生成物は利用側のAssets/Scripts/SymphonyFramework配下へ置き、手編集を前提にしない。
            CreateResourcesFolder($"{EditorConstant.ENUM_PATH}/");

            // 書き込み前に出力先と全ソース行を確定し、途中状態の内容を生成しない。
            string enumFilePath = GetEnumFilePath(fileName);
            IEnumerable<string> content = !flag
                ? NormalEnumGenerate(fileName, hash)
                : FlagEnumGenerate(fileName, hash);

            // 設定を正本として既存の生成物を上書きし、他プロセスが使用中の場合だけ再試行する。
            int maxRetries = 5;

            for (int attempt = 1; attempt <= maxRetries; attempt++)
            {
                try
                {
                    using (FileStream stream = new(enumFilePath, FileMode.Create, FileAccess.Write, FileShare.None))
                    using (StreamWriter writer = new(stream, Encoding.UTF8))
                    {
                        foreach (string line in content)
                        {
                            writer.WriteLine(line);
                        }
                    }

                    // 書き込み完了後だけインポートし、必要な呼び出し経路ではAssetDatabase全体も更新する。
                    File.SetLastAccessTime(enumFilePath, DateTime.Now);
                    AssetDatabase.ImportAsset(enumFilePath, ImportAssetOptions.ForceUpdate);
                    if (refreshAssetDatabase) { AssetDatabase.Refresh(); }

                    Logger.LogDirect($"{fileName}Enumを生成しました");
                    return;
                }
                catch (IOException e)
                {
                    // 最終試行でも書き込めない場合だけ例外を戻し、呼び出し側へ失敗を伝える。
                    if (attempt == maxRetries)
                    {
                        Logger.LogDirect($"ファイル書き込みに失敗しました（{enumFilePath}）：{e.Message}", LogKindEnum.Error);
                        throw;
                    }

                    // Unityや外部エディタがファイルを解放する猶予を置いてから再試行する。
                    Logger.LogDirect($"ファイルが使用中のため再試行します（{attempt}/{maxRetries}）...", LogKindEnum.Warning);
                    Thread.Sleep(RETRY_INTERVAL_MILLISECONDS);
                }
            }
        }

        /// <summary>
        ///     候補文字列を、そのまま生成できるenumの列挙子名へ解決する。
        /// </summary>
        /// <remarks>
        ///     <para>
        ///         生成物は利用側の <c>Assets/Scripts/</c> 配下へ書き出され、そのままコンパイルされる。
        ///         ここを通過した名前がコンパイルできなければ、利用者のプロジェクトが壊れる。
        ///     </para>
        ///     <para>
        ///         予約語は除外せず <c>@</c> を前置してエスケープする。除外すると、その名前のシーンが
        ///         <c>SceneListEnum</c> から消えて <c>Attacca</c> から参照できなくなり、
        ///         利用者の意図を壊すためである。
        ///     </para>
        /// </remarks>
        /// <param name="strings"> enumの列挙子候補。 </param>
        /// <returns> 先頭が <c>None</c> の、重複を除いた列挙子名。 </returns>
        internal static IReadOnlyList<string> ResolveEnumMemberNames(IEnumerable<string> strings)
        {
            List<string> members = new();
            HashSet<string> seen = new();

            foreach (string candidate in new[] { "None" }.Concat(strings ?? Array.Empty<string>()))
            {
                string member = ResolveEnumMemberName(candidate);

                // 使えない候補と、既に同じ列挙子名へ解決済みの候補は生成対象へ含めない。
                if (member == null || !seen.Add(member)) { continue; }

                members.Add(member);
            }

            return members;
        }

        /// <summary>
        ///     候補1件を列挙子名へ解決する。
        /// </summary>
        /// <param name="candidate"> 解決する候補。 </param>
        /// <returns> 列挙子名。生成対象にできない場合はnull。 </returns>
        private static string ResolveEnumMemberName(string candidate)
        {
            // C#の識別子として使用できない候補は、生成後のコンパイルエラーを避けるため除外する。
            if (string.IsNullOrEmpty(candidate) || !IdentifierRegex.IsMatch(candidate))
            {
                Logger.LogDirect($"無効な文字で始まっているか無効な文字が含まれているため'{candidate}'を除外しました", LogKindEnum.Warning);
                return null;
            }

            // 候補が既に@付きでも、判定と生成は素の名前を基準に行う。
            string bare = candidate.TrimStart('@');

            // value__はコンパイラがenumの値の格納に使う名前で、@を付けても列挙子にできない。
            if (bare == RESERVED_ENUM_MEMBER_NAME)
            {
                Logger.LogDirect($"'{candidate}'はenumの列挙子名として予約されているため除外しました", LogKindEnum.Warning);
                return null;
            }

            // 予約語は除外せず、@を前置した識別子として生成する。名前を消さずにコンパイルを通す。
            if (ReservedWords.Contains(bare))
            {
                Logger.LogDirect($"'{bare}'はC#の予約語のため、'@{bare}'として生成します", LogKindEnum.Warning);
                return $"@{bare}";
            }

            return bare;
        }

        /// <summary>
        ///     リソースフォルダが無ければ生成する。
        /// </summary>
        /// <returns> フォルダまたはAssembly Definitionを生成・変更した場合はtrue。 </returns>
        private static bool CreateResourcesFolder(string resourcesPath)
        {
            bool hasAssetChanges = false;

            // 既存の利用側フォルダを上書きせず、出力先が無い場合だけ作成する。
            if (!Directory.Exists(resourcesPath))
            {
                Directory.CreateDirectory(resourcesPath);
                AssetDatabase.ImportAsset(resourcesPath, ImportAssetOptions.ForceUpdate);
                hasAssetChanges = true;
            }

            // Assembly Definitionの生成前後を比較し、実際にAssetDatabase更新が必要かを判定する。
            string enumAsmdefPath =
                EditorConstant.ENUM_PATH + "/SymphonyFramework.Enum.asmdef";
            string previousEnumAsmdef = File.Exists(enumAsmdefPath)
                ? File.ReadAllText(enumAsmdefPath)
                : null;

            // enum用asmdefを用意し、PackageInitializerと同じくFrameworkへの参照を入れる。
            AssemblyGenerator.CreateEnumAssembly(
                EditorConstant.ENUM_PATH + "/SymphonyFramework.Enum",
                EditorConstant.FRAMEWORK_PATH + "/SymphonyFramework");

            hasAssetChanges |= !File.Exists(enumAsmdefPath) ||
                               previousEnumAsmdef != File.ReadAllText(enumAsmdefPath);
            return hasAssetChanges;
        }

        /// <summary>
        ///     通常のenumを生成する。
        /// </summary>
        /// <param name="fileName"> 生成するenumの型名。 </param>
        /// <param name="hash"> 重複除去済みの列挙子名。 </param>
        /// <returns> 通常enumを構成するソース行。 </returns>
        private static IEnumerable<string> NormalEnumGenerate(string fileName, IReadOnlyList<string> hash)
        {
            // 型宣言を先頭に置き、検証済みの候補を現在の列挙順で連結する。
            IEnumerable<string> content = new[]
            {
                "/// <summary>\n"
                + "///     Symphony Frameworkが自動生成した列挙型。\n"
                + "/// </summary>\n"
                + "public enum " + fileName + "Enum : int\n{"
            };

            content = content.Concat(hash.SelectMany((s, i) => new[]
            {
                $"    /// <summary> {s.TrimStart('@')}を表す。 </summary>",
                $"    {s} = {i},"
            }));
            content = content.Append("}");

            return content;
        }

        /// <summary>
        ///     Flags属性付きenumのソース行を生成する。
        /// </summary>
        private static IEnumerable<string> FlagEnumGenerate(string fileName, IReadOnlyList<string> hash)
        {
            // Flags属性と型宣言を先頭に置き、候補をビット位置へ割り当てる。
            IEnumerable<string> content = new[]
            {
                "using System;\n\n"
                + "/// <summary>\n"
                + "///     Symphony Frameworkが自動生成したフラグ列挙型。\n"
                + "/// </summary>\n"
                + "[Flags]\npublic enum " + fileName + "Enum : int\n{"
            };

            content = content.Concat(hash.SelectMany((s, i) => new[]
            {
                $"    /// <summary> {s.TrimStart('@')}を表す。 </summary>",
                $"    {s} = 1 << {i},"
            }));
            content = content.Append("}");

            return content;
        }

        /// <summary>
        ///     デバッグメニューからenum出力先とAssembly Definitionを生成する。
        /// </summary>
        [MenuItem(EditorConstant.TOOL_MENU_PATH + "Debug/" + nameof(CreateResourcesFolder), priority = 1000)]
        private static void CreateResourceFolderDebug()
        {
            bool hasAssetChanges = CreateResourcesFolder($"{EditorConstant.ENUM_PATH}/");
            // フォルダまたはasmdefが変わった場合だけAssetDatabase全体を更新する。
            if (hasAssetChanges) { AssetDatabase.Refresh(); }
        }

        #endregion
    }
}
