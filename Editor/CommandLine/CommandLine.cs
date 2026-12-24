using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using SymphonyFramework.Debugger;

using UnityEditor;

using UnityEngine;


using Logger = SymphonyFramework.Debugger.Logger;

namespace SymphonyFramework.Editor
{
    /// <summary>
    ///     Editorツールを、画面の操作なしでコマンドラインから実行する入口。
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Unityの <c>-batchmode -executeMethod SymphonyFramework.Editor.CommandLine.&lt;メソッド名&gt;</c> から呼ぶ。
    ///         設定値は <c>-symphony</c> で始まる引数で渡す。確認のダイアログは出さない。
    ///     </para>
    ///     <para>
    ///         **失敗したときは例外を投げる。** バッチモードのUnityは終了コード1で終わるため、CIが失敗を検知できる。
    ///         <see cref="ImportPackages" /> 以外は処理を終えてから戻るため、<c>-quit</c> を付けて呼ぶ。
    ///     </para>
    /// </remarks>
    public static class CommandLine
    {
        #region 外部向けAPI

        /// <summary>
        ///     Asset Store Toolsのディレクトリをパイプラインの手順どおりに出力する。
        /// </summary>
        /// <remarks>
        ///     引数: <c>-symphonyPipeline</c>（パイプラインの名前かアセットパス。省略時は設定の先頭）、
        ///     <c>-symphonyDirectories</c>（カンマ区切りのディレクトリ名。省略時は除外設定以外のすべて）。
        /// </remarks>
        /// <exception cref="ArgumentException"> 引数が正しくない場合。 </exception>
        /// <exception cref="InvalidOperationException"> 出力できなかった場合。 </exception>
        public static void ExportPackages()
        {
            CommandLineArguments arguments = ReadArguments(PIPELINE_OPTION, DIRECTORIES_OPTION);
            AssetStoreToolsPackagePipeline pipeline = FindPipeline(arguments.GetValue(PIPELINE_OPTION));
            string[] directories = SelectDirectories(
                AssetStoreToolsPackager.GetPackageDirectories(),
                arguments.GetList(DIRECTORIES_OPTION));

            AssetStoreToolsPackagePlan plan = AssetStoreToolsPackager.CreatePlan(directories, pipeline);
            if (plan == null) { throw new InvalidOperationException("出力の計画を作れませんでした。直前のログを確認してください。"); }

            // 画面から出力するときと違い、絞り込みの失敗を確認ウィンドウで見つける人がいない。
            ThrowIfFailed("出力の計画", plan.Failures);

            AssetStoreToolsPackageExportContext context = AssetStoreToolsPackager.Export(plan);
            if (context == null) { throw new InvalidOperationException("出力するディレクトリがありませんでした。"); }

            ThrowIfFailed("パッケージの出力", context.Failures);
            if (Directory.GetFiles(context.ExportFullPath, "*.unitypackage").Length == 0)
            {
                throw new InvalidOperationException($"パッケージが1つも出力されませんでした: {context.ExportFullPath}");
            }

            LogCompleted(nameof(ExportPackages), context.ExportFullPath);
        }

        /// <summary>
        ///     出力済みのフォルダから、新規と更新のパッケージを取り込む。
        /// </summary>
        /// <remarks>
        ///     <para>
        ///         引数: <c>-symphonyImportPath</c>（<c>PackageManifest.json</c> があるフォルダ。必須）、
        ///         <c>-symphonyDirectories</c>（カンマ区切りのディレクトリ名。省略時は新規と更新のすべて）、
        ///         <c>-symphonyTimeout</c>（待機の上限秒数。省略時は600）。
        ///     </para>
        ///     <para>
        ///         **<c>-quit</c> を付けずに呼ぶ。** Unityの取り込みはこのメソッドから戻った後に進むため、
        ///         終わったことを確かめてから終了コードを付けてEditorを閉じる。
        ///     </para>
        /// </remarks>
        /// <exception cref="ArgumentException"> 引数が正しくない場合。 </exception>
        /// <exception cref="InvalidOperationException"> 取り込みを始められなかった場合。 </exception>
        public static void ImportPackages()
        {
            CommandLineArguments arguments =
                ReadArguments(IMPORT_PATH_OPTION, DIRECTORIES_OPTION, TIMEOUT_OPTION);

            // -quitがあると取り込みの前にEditorが閉じ、何もしないまま成功に見える。
            if (Application.isBatchMode && arguments.HasFlag(QUIT_OPTION))
            {
                throw new ArgumentException($"{nameof(ImportPackages)} は {QUIT_OPTION} を付けずに実行してください。");
            }

            string importPath = arguments.GetValue(IMPORT_PATH_OPTION)
                ?? throw new ArgumentException($"引数 '{IMPORT_PATH_OPTION}' を指定してください。");
            int timeoutSeconds = arguments.GetPositiveInt(TIMEOUT_OPTION, DEFAULT_TIMEOUT_SECONDS);

            // マニフェストが無いフォルダは候補が空になり、「更新なし」と区別できないため先に確かめる。
            if (AssetStoreToolsVersionLogStore.LoadManifest(importPath) == null)
            {
                throw new InvalidOperationException($"マニフェストを読み込めませんでした: {importPath}");
            }

            AssetStoreToolsImportCandidate[] candidates = SelectCandidates(
                AssetStoreToolsPackageImporter.BuildCandidates(importPath),
                arguments.GetList(DIRECTORIES_OPTION));

            // 取り込みが同期で進んでも完了を取りこぼさないよう、待機を先に始める。
            CommandLineImportSession.Begin(
                candidates.Select(candidate => new CommandLineImportSession.PendingPackage
                {
                    Name = candidate.Name,
                    Version = candidate.ManifestVersion,
                }),
                timeoutSeconds);

            // 1件でも開始できなければ全体を失敗にする。残りだけの取り込みを成功と誤認させない。
            if (AssetStoreToolsPackageImporter.Import(importPath, candidates) != candidates.Length)
            {
                CommandLineImportSession.Cancel();
                throw new InvalidOperationException("取り込みを始められないパッケージがありました。直前のログを確認してください。");
            }
        }

        /// <summary>
        ///     シーン、タグ、レイヤー、Audio Groupのenumを生成する。
        /// </summary>
        /// <remarks>
        ///     引数: <c>-symphonyEnums</c>（<c>scene</c>、<c>tags</c>、<c>layers</c>、<c>audio</c> のカンマ区切り。省略時はすべて）。
        ///     Project Settingsの自動更新の設定にかかわらず生成する。
        /// </remarks>
        /// <exception cref="ArgumentException"> 引数が正しくない場合。 </exception>
        /// <exception cref="IOException"> ファイルへ書き込めなかった場合。 </exception>
        public static void GenerateEnums()
        {
            IReadOnlyList<string> targets = ReadArguments(ENUMS_OPTION)
                .GetChoices(ENUMS_OPTION, ENUM_SCENE, ENUM_TAGS, ENUM_LAYERS, ENUM_AUDIO);

            foreach (string target in targets)
            {
                switch (target)
                {
                    case ENUM_SCENE: AutoEnumGenerator.SceneListEnumGenerate(false); break;
                    case ENUM_TAGS: AutoEnumGenerator.TagsEnumGenerate(false); break;
                    case ENUM_LAYERS: AutoEnumGenerator.LayersEnumGenerate(false); break;
                    case ENUM_AUDIO: AutoEnumGenerator.AudioEnumGenerate(false); break;
                }
            }

            // 生成ごとではなく、すべて書き終えてから一度だけ反映する。
            AssetDatabase.Refresh();
            LogCompleted(nameof(GenerateEnums), string.Join(", ", targets));
        }

        /// <summary>
        ///     Project Settingsに設定したポーズカテゴリーのinterfaceを生成する。
        /// </summary>
        /// <exception cref="ArgumentException"> 使えない引数がある場合。 </exception>
        /// <exception cref="IOException"> ファイルへ書き込めなかった場合。 </exception>
        public static void GeneratePauseCategories()
        {
            ReadArguments();
            PauseCategoryGenerator.Generate();
            LogCompleted(nameof(GeneratePauseCategories), PauseCategoryGenerator.GeneratePath);
        }

        /// <summary>
        ///     <c>FolderStructure.md</c> のうち、存在しないフォルダを生成する。
        /// </summary>
        /// <exception cref="ArgumentException"> 使えない引数がある場合。 </exception>
        /// <exception cref="IOException"> フォルダ構成の定義を読めなかった場合。 </exception>
        public static void GenerateFolders()
        {
            ReadArguments();
            LogCompleted(nameof(GenerateFolders), $"{FolderGenerator.CreateMissingFolders()}件のフォルダを作成しました。");
        }

        /// <summary>
        ///     <c>PackageList.txt</c> の推奨パッケージのうち、不足しているものを導入する。
        /// </summary>
        /// <exception cref="ArgumentException"> 使えない引数がある場合。 </exception>
        /// <exception cref="InvalidOperationException"> Package Managerが失敗を返した場合。 </exception>
        /// <exception cref="TimeoutException"> Package Managerの応答が無い場合。 </exception>
        public static void InstallPackages()
        {
            ReadArguments();
            string[] installed = PackageLoader.InstallMissingPackages();
            LogCompleted(
                nameof(InstallPackages),
                installed.Length == 0 ? "不足しているパッケージはありません。" : string.Join(", ", installed));
        }

        /// <summary>
        ///     UXML/USSの依存とフォント設定を検証する。ビルド前検証の有効設定にはよらない。
        /// </summary>
        /// <remarks>
        ///     引数: <c>-symphonyValidations</c>（<c>uxml</c>、<c>fonts</c> のカンマ区切り。省略時はすべて）。
        /// </remarks>
        /// <exception cref="ArgumentException"> 引数が正しくない場合。 </exception>
        /// <exception cref="InvalidOperationException"> 不備が見つかった場合。 </exception>
        public static void ValidateBuild()
        {
            IReadOnlyList<string> targets = ReadArguments(VALIDATIONS_OPTION)
                .GetChoices(VALIDATIONS_OPTION, VALIDATION_UXML, VALIDATION_FONTS);
            BuildValidationConfig config = BuildValidationConfig.instance;

            // 1回の実行で直す箇所をすべて示せるよう、最初の不備では止めない。
            List<string> failures = new();
            foreach (string target in targets)
            {
                BuildValidationReport report = target == VALIDATION_UXML
                    ? UxmlDependencyValidator.Validate(config)
                    : FontSettingsValidator.Validate(config);
                if (report.HasErrors) { failures.Add(report.CreateMessage()); }
                else { Logger.LogDirect(report.CreateMessage()); }
            }

            ThrowIfFailed("ビルドの検証", failures);
        }

        /// <summary>
        ///     Project Settingsで指定したフォルダの登録を、Addressablesへ合わせる。自動登録が無効でも実行する。
        /// </summary>
        /// <exception cref="ArgumentException"> 使えない引数がある場合。 </exception>
        /// <exception cref="InvalidOperationException"> Addressablesが未導入か未初期化の場合。 </exception>
        public static void SyncAddressables()
        {
            ReadArguments();
            int changedCount = AddressableRegistrar.Sync();
            if (changedCount < 0) { throw new InvalidOperationException("Addressablesが導入または初期化されていません。"); }

            LogCompleted(nameof(SyncAddressables), $"{changedCount}件の登録を更新しました。");
        }

        /// <summary>
        ///     利用側スクリプトの6.xの名前を7.0.0の名前へ書き換える。
        /// </summary>
        /// <remarks>
        ///     引数: <c>-symphonyCheckOnly</c>（書き換えず、対象が残っていれば失敗させる）。
        ///     旧名によるコンパイルエラーがある状態では、Unityの引数 <c>-ignorecompilererrors</c> を併用する。
        /// </remarks>
        /// <exception cref="ArgumentException"> 使えない引数がある場合。 </exception>
        /// <exception cref="InvalidOperationException"> 書き換えられないファイルがあるか、確認だけの実行で対象が残っている場合。 </exception>
        public static void MigrateLegacyNames()
        {
            bool isCheckOnly = ReadArguments(CHECK_ONLY_OPTION).HasFlag(CHECK_ONLY_OPTION);
            IReadOnlyList<string> remaining = LegacyNameMigration.Migrate(isCheckOnly);
            ThrowIfFailed("6.xの名前の書き換え", remaining);
            LogCompleted(nameof(MigrateLegacyNames), "書き換えが残っているスクリプトはありません。");
        }

        #endregion

        #region 内部処理

        internal const string PIPELINE_OPTION = CommandLineArguments.PREFIX + "Pipeline";
        internal const string DIRECTORIES_OPTION = CommandLineArguments.PREFIX + "Directories";
        internal const string IMPORT_PATH_OPTION = CommandLineArguments.PREFIX + "ImportPath";
        internal const string TIMEOUT_OPTION = CommandLineArguments.PREFIX + "Timeout";
        internal const string ENUMS_OPTION = CommandLineArguments.PREFIX + "Enums";
        internal const string VALIDATIONS_OPTION = CommandLineArguments.PREFIX + "Validations";
        internal const string CHECK_ONLY_OPTION = CommandLineArguments.PREFIX + "CheckOnly";

        private const string QUIT_OPTION = "-quit";
        private const string ENUM_SCENE = "scene";
        private const string ENUM_TAGS = "tags";
        private const string ENUM_LAYERS = "layers";
        private const string ENUM_AUDIO = "audio";
        private const string VALIDATION_UXML = "uxml";
        private const string VALIDATION_FONTS = "fonts";
        private const int DEFAULT_TIMEOUT_SECONDS = 600;

        /// <summary>
        ///     出力するディレクトリのパスを選ぶ。
        /// </summary>
        /// <param name="directories"> 対象フォルダの直下にあるディレクトリ。 </param>
        /// <param name="names"> 指定された名前。nullなら除外設定以外のすべてを選ぶ。 </param>
        /// <returns> 選んだディレクトリのパス。 </returns>
        /// <exception cref="ArgumentException"> 指定された名前のディレクトリが無い場合。 </exception>
        /// <exception cref="InvalidOperationException"> 選べるディレクトリが無い場合。 </exception>
        internal static string[] SelectDirectories(
            IReadOnlyList<AssetStoreToolsPackager.PackageDirectoryInfo> directories,
            IReadOnlyList<string> names)
        {
            ThrowIfUnknown(names, directories.Select(directory => directory.Name));

            // 名前で指定されたときは、除外設定より指定を優先する。
            string[] selected = directories
                .Where(directory => names == null
                    ? !directory.IsIgnored
                    : names.Contains(directory.Name, StringComparer.OrdinalIgnoreCase))
                .Select(directory => directory.Path)
                .ToArray();
            if (selected.Length == 0) { throw new InvalidOperationException("出力するディレクトリがありませんでした。"); }

            return selected;
        }

        /// <summary>
        ///     取り込む候補を選ぶ。
        /// </summary>
        /// <param name="candidates"> マニフェストから作った候補。 </param>
        /// <param name="names"> 指定された名前。nullなら新規と更新を選ぶ。 </param>
        /// <returns> 選択済みにした候補。リビジョンが一致しているものは含まない。 </returns>
        /// <exception cref="ArgumentException"> 指定された名前の候補が無い場合。 </exception>
        internal static AssetStoreToolsImportCandidate[] SelectCandidates(
            IReadOnlyList<AssetStoreToolsImportCandidate> candidates,
            IReadOnlyList<string> names)
        {
            ThrowIfUnknown(names, candidates.Select(candidate => candidate.Name));

            List<AssetStoreToolsImportCandidate> selected = new();
            foreach (AssetStoreToolsImportCandidate candidate in candidates)
            {
                // 完了をリビジョンの一致で判定するため、既に一致しているものは取り込まない。
                bool isTarget = candidate.State != AssetStoreToolsImportStateEnum.UpToDate
                    && (names == null
                        ? candidate.State != AssetStoreToolsImportStateEnum.Newer
                        : names.Contains(candidate.Name, StringComparer.OrdinalIgnoreCase));
                candidate.IsSelected = isTarget;
                if (isTarget) { selected.Add(candidate); }
            }

            return selected.ToArray();
        }

        /// <summary>
        ///     起動引数を読む。
        /// </summary>
        /// <param name="allowedNames"> 呼び出すツールが受け付ける引数名。 </param>
        private static CommandLineArguments ReadArguments(params string[] allowedNames)
            => new(Environment.GetCommandLineArgs(), allowedNames);

        /// <summary>
        ///     名前かアセットパスから出力パイプラインを探す。
        /// </summary>
        /// <param name="nameOrPath"> 名前かアセットパス。nullなら設定の先頭を使う。 </param>
        private static AssetStoreToolsPackagePipeline FindPipeline(string nameOrPath)
        {
            AssetStoreToolsPackagePipeline[] pipelines = AssetStoreToolsPackagerData.Pipelines
                .Where(pipeline => pipeline != null)
                .ToArray();
            if (nameOrPath == null)
            {
                if (pipelines.Length == 0)
                {
                    throw new InvalidOperationException("Project Settingsに出力パイプラインが登録されていません。");
                }

                return pipelines[0];
            }

            AssetStoreToolsPackagePipeline found = pipelines.FirstOrDefault(
                pipeline => string.Equals(pipeline.name, nameOrPath, StringComparison.OrdinalIgnoreCase));

            // Project Settingsへ登録していないパイプラインも、アセットパスなら使えるようにする。
            if (found == null) { found = AssetDatabase.LoadAssetAtPath<AssetStoreToolsPackagePipeline>(nameOrPath); }
            if (found == null) { throw new ArgumentException($"出力パイプライン '{nameOrPath}' が見つかりません。"); }

            return found;
        }

        /// <summary>
        ///     指定された名前のうち、存在しないものがあれば失敗させる。
        /// </summary>
        private static void ThrowIfUnknown(IReadOnlyList<string> names, IEnumerable<string> existingNames)
        {
            string[] unknown = names?.Except(existingNames, StringComparer.OrdinalIgnoreCase).ToArray();
            if (unknown is { Length: > 0 })
            {
                throw new ArgumentException($"ディレクトリが見つかりません: {string.Join(", ", unknown)}");
            }
        }

        /// <summary>
        ///     失敗が1件でもあれば、すべてを載せた例外を投げる。
        /// </summary>
        private static void ThrowIfFailed(string operation, IReadOnlyList<string> failures)
        {
            if (failures.Count == 0) { return; }

            throw new InvalidOperationException($"{operation}に失敗しました。\n{string.Join("\n", failures)}");
        }

        /// <summary>
        ///     終えたツールと結果をログへ残す。
        /// </summary>
        private static void LogCompleted(string methodName, string result)
            => Logger.LogDirect($"[{nameof(CommandLine)}.{methodName}]\n完了しました: {result}");

        #endregion
    }
}
