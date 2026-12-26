using System;
using System.Collections.Generic;

namespace SymphonyFramework.AttaccaModule
{
    /// <summary>
    ///     Scene RegistryとEntityを公開InfoまたはView用Dtoへ変換する。
    /// </summary>
    internal sealed class LoadQuery
    {
        #region 外部向けAPI

        /// <summary>
        ///     読み取り対象のRegistryを指定してQueryを生成する。
        /// </summary>
        /// <param name="registry"> Scene Entityを所有するRegistry。 </param>
        internal LoadQuery(LoadRegistry registry)
        {
            // Queryの生存期間を読み取り対象のRegistryへ固定する。
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        }

        /// <summary>
        ///     読み取り対象のRegistryと、変更の通知元を指定してQueryを生成する。
        /// </summary>
        /// <param name="registry"> 読み取り対象の追跡状態。 </param>
        /// <param name="service"> 追跡状態の変更を通知するService。 </param>
        /// <exception cref="ArgumentNullException"> いずれかの引数がnullの場合。 </exception>
        internal LoadQuery(LoadRegistry registry, LoadService service)
            : this(registry)
        {
            _service = service ?? throw new ArgumentNullException(nameof(service));
        }

        /// <summary> 読み取り結果が変わり得るときに発行する。通知元を持たないQueryでは発行しない。 </summary>
        internal event Action OnStateChanged
        {
            add { if (_service != null) { _service.OnStateChanged += value; } }
            remove { if (_service != null) { _service.OnStateChanged -= value; } }
        }

        /// <summary>
        ///     指定したSceneの公開スナップショットを取得する。
        /// </summary>
        /// <param name="sceneName"> 取得するシーン名。 </param>
        /// <param name="sceneInfo"> 取得できた公開スナップショット。 </param>
        /// <returns> 追跡中のSceneを取得できた場合はtrue。 </returns>
        internal bool TryGetInfo(string sceneName, out LoadInfo sceneInfo)
        {
            // Registryが追跡していないSceneは公開状態として返せない。
            if (!_registry.TryGet(sceneName, out LoadEntity entity))
            {
                sceneInfo = default;
                return false;
            }

            // Entityと同じ取得時点のActive Scene情報から不変な公開値を生成する。
            string activeSceneName = _registry.ActiveSceneName;
            sceneInfo = CreateInfo(entity, activeSceneName);
            return true;
        }

        /// <summary>
        ///     追跡中Sceneの公開スナップショット一覧を返す。
        /// </summary>
        /// <returns> Scene名のordinal昇順で並んだ変更不能な一覧。 </returns>
        internal IReadOnlyList<LoadInfo> GetInfos()
        {
            // 呼び出しごとの結果順を固定し、Active Scene名も一覧全体で同じ時点の値を使う。
            List<LoadEntity> entities = GetSortedEntities();
            string activeSceneName = _registry.ActiveSceneName;
            LoadInfo[] sceneInfos = new LoadInfo[entities.Count];

            // 可変なEntityを外部へ渡さず、各要素を不変な公開値へ変換する。
            for (int i = 0; i < entities.Count; i++) { sceneInfos[i] = CreateInfo(entities[i], activeSceneName); }

            return Array.AsReadOnly(sceneInfos);
        }

        /// <summary>
        ///     追跡中SceneのView用更新値一覧を返す。
        /// </summary>
        /// <returns> Scene名のordinal昇順で並んだ変更不能な一覧。 </returns>
        internal IReadOnlyList<LoadDto> GetDtos()
        {
            // 表示更新の比較が安定するよう、順序とActive Sceneの取得時点を一覧全体で揃える。
            List<LoadEntity> entities = GetSortedEntities();
            string activeSceneName = _registry.ActiveSceneName;
            LoadDto[] sceneDtos = new LoadDto[entities.Count];

            // 表示に必要な値だけをEntityから切り出し、内部状態への参照を残さない。
            for (int i = 0; i < entities.Count; i++)
            {
                LoadEntity entity = entities[i];
                sceneDtos[i] = new LoadDto(
                    entity.Name,
                    entity.State,
                    entity.Priority,
                    entity.Progress,
                    IsActive(entity.Name, activeSceneName));
            }

            return Array.AsReadOnly(sceneDtos);
        }

        /// <summary>
        ///     進行中の切り替えから公開用のスナップショットを作る。
        /// </summary>
        /// <param name="entity"> 進行中の切り替え。 </param>
        /// <returns> 作成したスナップショット。 </returns>
        internal static StrettoInfo CreateInfo(CrossLoadEntity entity) =>
            new(
                entity.State,
                entity.Progress,
                entity.Order,
                entity.FromSceneNames,
                entity.ToSceneNames);

        #endregion

        #region 内部処理

        private readonly LoadRegistry _registry;
        private readonly LoadService _service;

        /// <summary>
        ///     Entityから公開スナップショットを生成する。
        /// </summary>
        /// <param name="entity"> 変換元Entity。 </param>
        /// <param name="activeSceneName"> 取得時点のActive Scene名。 </param>
        /// <returns> 公開スナップショット。 </returns>
        private static LoadInfo CreateInfo(
            LoadEntity entity,
            string activeSceneName) =>
            new(
                entity.Name,
                entity.State,
                entity.Priority,
                entity.Progress,
                IsActive(entity.Name, activeSceneName));

        /// <summary>
        ///     2つのScene名が同じActive Sceneを示すか判定する。
        /// </summary>
        /// <param name="sceneName"> 判定するScene名。 </param>
        /// <param name="activeSceneName"> 取得時点のActive Scene名。 </param>
        /// <returns> 一致する場合はtrue。 </returns>
        private static bool IsActive(string sceneName, string activeSceneName) =>
            string.Equals(sceneName, activeSceneName, StringComparison.Ordinal);

        /// <summary>
        ///     RegistryのEntityをScene名のordinal昇順で複製する。
        /// </summary>
        /// <returns> 並べ替え済みEntity一覧。 </returns>
        private List<LoadEntity> GetSortedEntities()
        {
            // Registryの列挙順を公開契約に漏らさないよう、複製してから名前順へ揃える。
            List<LoadEntity> entities = new(_registry.Entities.Values);
            entities.Sort(CompareEntities);
            return entities;
        }

        /// <summary>
        ///     2つのEntityをScene名のordinal順で比較する。
        /// </summary>
        /// <param name="left"> 左辺のEntity。 </param>
        /// <param name="right"> 右辺のEntity。 </param>
        /// <returns> 比較結果。 </returns>
        private static int CompareEntities(
            LoadEntity left,
            LoadEntity right) =>
            StringComparer.Ordinal.Compare(left.Name, right.Name);

        #endregion
    }
}
