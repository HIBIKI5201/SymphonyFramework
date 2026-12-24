using System;
using System.Collections.Generic;
using System.Linq;

namespace SymphonyFramework.Editor
{
    /// <summary>
    ///     登録すべきアセットと現在の登録を比べ、変更が要るものだけを選ぶ。
    /// </summary>
    /// <remarks>
    ///     Addressablesの型に触れない判定だけを持つ。変更が無いものを触るとグループのアセットに差分が出て、
    ///     チームでの作業中に無用なコンフリクトを生むため、ここで取り除く。
    /// </remarks>
    internal static class AddressableRegistrationPlanner
    {
        #region 外部向けAPI

        /// <summary> 登録すべきアセット1件。 </summary>
        internal readonly struct Target
        {
            internal Target(string guid, string address, string label)
            {
                Guid = guid;
                Address = address;
                Label = label;
            }

            internal string Guid { get; }
            internal string Address { get; }
            internal string Label { get; }
        }

        /// <summary> 現在の登録1件。 </summary>
        internal readonly struct Entry
        {
            internal Entry(string guid, string groupName, string address, IEnumerable<string> labels)
            {
                Guid = guid;
                GroupName = groupName;
                Address = address;
                Labels = labels.ToArray();
            }

            internal string Guid { get; }
            internal string GroupName { get; }
            internal string Address { get; }
            internal IReadOnlyList<string> Labels { get; }
        }

        /// <summary> 登録の変更内容。 </summary>
        internal readonly struct Plan
        {
            internal Plan(IReadOnlyList<Target> registrations, IReadOnlyList<Entry> removals)
            {
                Registrations = registrations;
                Removals = removals;
            }

            /// <summary> 新しく登録するか、内容を直すもの。 </summary>
            internal IReadOnlyList<Target> Registrations { get; }

            /// <summary> 専用グループから外すもの。 </summary>
            internal IReadOnlyList<Entry> Removals { get; }

            /// <summary> 変更が無いか。 </summary>
            internal bool IsEmpty => Registrations.Count == 0 && Removals.Count == 0;
        }

        /// <summary>
        ///     変更内容を組み立てる。
        /// </summary>
        /// <param name="targets"> 登録すべきアセット。 </param>
        /// <param name="entries"> 現在の登録。専用グループの全件と、対象アセットの登録を含める。 </param>
        /// <param name="groupName"> 専用グループの名前。 </param>
        /// <returns> 変更内容。 </returns>
        internal static Plan Build(
            IReadOnlyList<Target> targets,
            IReadOnlyList<Entry> entries,
            string groupName)
        {
            Dictionary<string, Entry> entriesByGuid = entries
                .GroupBy(entry => entry.Guid, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
            HashSet<string> targetGuids = new(targets.Select(target => target.Guid), StringComparer.Ordinal);

            Target[] registrations = targets
                .Where(target => !entriesByGuid.TryGetValue(target.Guid, out Entry entry)
                    || !IsUpToDate(target, entry, groupName))
                .ToArray();

            // 外すのは専用グループの中だけにし、利用者が作ったグループの登録は消さない。
            Entry[] removals = entriesByGuid.Values
                .Where(entry => entry.GroupName == groupName && !targetGuids.Contains(entry.Guid))
                .ToArray();
            return new Plan(registrations, removals);
        }

        /// <summary>
        ///     Addressablesへ登録できる種類のアセットか判定する。
        /// </summary>
        /// <param name="path"> アセットのパス。フォルダは渡さない。 </param>
        /// <returns> 登録できる場合はtrue。 </returns>
        internal static bool IsRegisterable(string path)
        {
            // Editorフォルダのものはビルドに含められず、Resourcesのものは二重に同梱される。
            string[] folders = path.Split('/');
            if (folders.Contains("Editor", StringComparer.OrdinalIgnoreCase)
                || folders.Contains("Resources", StringComparer.OrdinalIgnoreCase))
            {
                return false;
            }

            return !UnsupportedExtensions.Any(
                extension => path.EndsWith(extension, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        ///     パスを含むフォルダのうち、最も深いものを探す。
        /// </summary>
        /// <param name="path"> アセットのパス。 </param>
        /// <param name="folders"> 対象フォルダのパス。 </param>
        /// <returns> フォルダの添字。どれにも含まれない場合は-1。 </returns>
        internal static int FindFolderIndex(string path, IReadOnlyList<string> folders)
        {
            int result = -1;
            for (int i = 0; i < folders.Count; i++)
            {
                if (string.IsNullOrEmpty(folders[i])
                    || !path.StartsWith(folders[i] + "/", StringComparison.Ordinal))
                {
                    continue;
                }

                if (result < 0 || folders[i].Length > folders[result].Length) { result = i; }
            }

            return result;
        }

        #endregion

        #region 内部処理

        /// <summary> Addressablesが登録を受け付けない拡張子。 </summary>
        private static readonly string[] UnsupportedExtensions =
        {
            ".cs", ".dll", ".asmdef", ".asmref", ".js", ".boo",
        };

        /// <summary>
        ///     グループ、アドレス、ラベルがすべて期待どおりか判定する。
        /// </summary>
        private static bool IsUpToDate(Target target, Entry entry, string groupName) =>
            entry.GroupName == groupName
            && entry.Address == target.Address
            && entry.Labels.Count == 1
            && entry.Labels[0] == target.Label;

        #endregion
    }
}
