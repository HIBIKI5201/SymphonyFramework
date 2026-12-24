using System;
using System.Collections.Generic;
using System.Linq;

using SymphonyFramework.Core;
using SymphonyFramework.Debugger;

using UnityEditor;
#if SYMPHONY_ADDRESSABLES
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Build;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.AddressableAssets.Settings.GroupSchemas;
#endif

namespace SymphonyFramework.Editor
{
    /// <summary>
    ///     設定したフォルダのアセットを、Addressablesの専用グループへ登録する。
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         **アセットを変更した直後に登録する。** プレイヤービルドではAddressablesのビルドが
    ///         <c>IPreprocessBuildWithReport</c> より先に走ることがあり、ビルド時の登録だけでは間に合わない。
    ///     </para>
    ///     <para>
    ///         Addressablesが無いプロジェクトでもコンパイルできるよう、依存する処理は
    ///         <c>SYMPHONY_ADDRESSABLES</c>（asmdefのversionDefinesで定義）で囲む。
    ///     </para>
    /// </remarks>
    internal static class AddressableRegistrar
    {
        #region 外部向けAPI

        /// <summary> 登録先のグループ名。中身はすべてこのクラスが管理する。 </summary>
        internal const string GROUP_NAME = Constant.SYMPHONY_FRAMEWORK;

        /// <summary> Addressablesが導入されているか。 </summary>
        internal static bool IsSupported
        {
            get
            {
#if SYMPHONY_ADDRESSABLES
                return true;
#else
                return false;
#endif
            }
        }

        /// <summary>
        ///     検査の項目を登録し、Editorを閉じている間の変更を反映する予約をする。
        /// </summary>
        internal static void Initialize()
        {
#if SYMPHONY_ADDRESSABLES
            AnalyzeSystem.RegisterNewRule<AddressableRegistrationAnalyzeRule>();
#endif
            RequestSync();
        }

        /// <summary>
        ///     未実行の予約を取り消す。
        /// </summary>
        internal static void Shutdown() => EditorApplication.delayCall -= SyncHandler;

        /// <summary>
        ///     自動登録が有効なら、次にEditorの手が空いたときに登録を合わせる予約をする。
        /// </summary>
        internal static void RequestSync()
        {
            if (!IsSupported || !AddressableRegistrationConfig.instance.IsEnabled) { return; }

            // 同じ操作で何度呼ばれても1回だけ実行する。
            EditorApplication.delayCall -= SyncHandler;
            EditorApplication.delayCall += SyncHandler;
        }

        /// <summary>
        ///     自動登録が有効なら、登録をすぐに合わせる。
        /// </summary>
        internal static void SyncIfEnabled()
        {
            if (IsSupported && AddressableRegistrationConfig.instance.IsEnabled) { Sync(); }
        }

        /// <summary>
        ///     登録を設定に合わせる。
        /// </summary>
        /// <returns> 変更した件数。Addressablesが未導入か未初期化で実行できない場合は-1。 </returns>
        internal static int Sync()
        {
#if SYMPHONY_ADDRESSABLES
            // 未初期化のプロジェクトへ、利用者の知らないうちにAddressablesの設定を作らない。
            AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.GetSettings(false);
            if (settings == null)
            {
                Logger.LogDirect(
                    $"[{nameof(AddressableRegistrar)}] Addressablesが初期化されていないため、自動登録を行いませんでした。"
                    + " Window > Asset Management > Addressables > Groups から設定を作成してください。",
                    LogKindEnum.Warning);
                return -1;
            }

            AddressableRegistrationPlanner.Plan plan = CreatePlan(settings);
            if (plan.IsEmpty) { return 0; }

            Apply(settings, plan);
            int count = plan.Registrations.Count + plan.Removals.Count;
            Logger.LogDirect(
                $"[{nameof(AddressableRegistrar)}] グループ '{GROUP_NAME}' を更新しました。"
                + $" 登録・更新: {plan.Registrations.Count}件、解除: {plan.Removals.Count}件");
            return count;
#else
            return -1;
#endif
        }

        #endregion

        #region 内部処理

        /// <summary>
        ///     予約した登録を行う。インポートやコンパイルの途中なら次の機会まで待つ。
        /// </summary>
        private static void SyncHandler()
        {
            EditorApplication.delayCall -= SyncHandler;

            // この間はAddressablesの設定を読み込めない。
            if (EditorApplication.isUpdating || EditorApplication.isCompiling)
            {
                EditorApplication.delayCall += SyncHandler;
                return;
            }

            SyncIfEnabled();
        }

#if SYMPHONY_ADDRESSABLES
        /// <summary>
        ///     設定と現在の登録を比べ、変更内容を組み立てる。
        /// </summary>
        /// <param name="settings"> Addressablesの設定。 </param>
        /// <returns> 変更内容。 </returns>
        internal static AddressableRegistrationPlanner.Plan CreatePlan(AddressableAssetSettings settings)
        {
            IReadOnlyList<AddressableRegistrationPlanner.Target> targets = CollectTargets();
            AddressableAssetGroup group = settings.FindGroup(GROUP_NAME);

            List<AddressableAssetEntry> entries = new();
            if (group != null) { entries.AddRange(group.entries); }

            entries.AddRange(targets
                .Select(target => settings.FindAssetEntry(target.Guid))
                .Where(entry => entry != null && entry.parentGroup != group));

            return AddressableRegistrationPlanner.Build(
                targets,
                entries
                    .Select(entry => new AddressableRegistrationPlanner.Entry(
                        entry.guid, entry.parentGroup.Name, entry.address, entry.labels))
                    .ToArray(),
                GROUP_NAME);
        }

        /// <summary>
        ///     変更内容をAddressablesの設定へ反映して保存する。
        /// </summary>
        /// <param name="settings"> Addressablesの設定。 </param>
        /// <param name="plan"> 変更内容。 </param>
        internal static void Apply(AddressableAssetSettings settings, AddressableRegistrationPlanner.Plan plan)
        {
            AddressableAssetGroup group = settings.FindGroup(GROUP_NAME);
            if (group == null)
            {
                group = settings.CreateGroup(
                    GROUP_NAME, false, true, false, null,
                    typeof(ContentUpdateGroupSchema), typeof(BundledAssetGroupSchema));
            }

            foreach (AddressableRegistrationPlanner.Target target in plan.Registrations)
            {
                AddressableAssetEntry entry = settings.CreateOrMoveEntry(target.Guid, group, true, false);
                // Addressablesが受け付けない種類のアセットは、残りの登録を止めずに読み飛ばす。
                if (entry == null) { continue; }

                entry.SetAddress(target.Address, false);
                foreach (string label in entry.labels.Where(label => label != target.Label).ToArray())
                {
                    entry.SetLabel(label, false, false, false);
                }

                entry.SetLabel(target.Label, true, true, false);
            }

            foreach (AddressableRegistrationPlanner.Entry entry in plan.Removals)
            {
                settings.RemoveAssetEntry(entry.Guid, false);
            }

            // 1件ごとに通知すると件数分の再描画が起きるため、最後に1回だけ知らせる。
            settings.SetDirty(AddressableAssetSettings.ModificationEvent.BatchModification, null, true, true);
            EditorUtility.SetDirty(group);
            AssetDatabase.SaveAssetIfDirty(group);
            AssetDatabase.SaveAssetIfDirty(settings);
        }

        /// <summary>
        ///     対象フォルダの配下から、登録すべきアセットを集める。
        /// </summary>
        private static IReadOnlyList<AddressableRegistrationPlanner.Target> CollectTargets()
        {
            IReadOnlyList<(string Path, string Label)> folders = AddressableRegistrationConfig.instance.Folders;
            // 検索対象が空だとFindAssetsはプロジェクト全体を返す。
            if (folders.Count == 0) { return Array.Empty<AddressableRegistrationPlanner.Target>(); }

            string[] folderPaths = folders.Select(folder => folder.Path).ToArray();
            List<AddressableRegistrationPlanner.Target> targets = new();
            foreach (string guid in AssetDatabase.FindAssets(string.Empty, folderPaths).Distinct())
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetDatabase.IsValidFolder(path) || !AddressableRegistrationPlanner.IsRegisterable(path)) { continue; }

                int index = AddressableRegistrationPlanner.FindFolderIndex(path, folderPaths);
                if (index >= 0)
                {
                    targets.Add(new AddressableRegistrationPlanner.Target(guid, path, folders[index].Label));
                }
            }

            return targets;
        }
#endif

        #endregion
    }
}
