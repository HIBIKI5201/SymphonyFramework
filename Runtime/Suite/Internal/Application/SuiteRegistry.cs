using System;
using System.Collections.Generic;

namespace SymphonyFramework.SuiteModule
{
    /// <summary>
    ///     追跡中Suiteと、シーンごとの保持元を保持する。
    /// </summary>
    /// <remarks>
    ///     **シーンをアンロードしてよいかの判断材料は、すべてこの型が持つ。**
    ///     ブロックからシーンへの対応と、シーンから保持ブロックへの逆引きを同時に更新する。
    /// </remarks>
    internal sealed class SuiteRegistry
    {
        #region 外部向けAPI

        /// <summary> 追跡中の全ブロック。 </summary>
        internal IReadOnlyDictionary<string, SuiteLoadEntity> Entities => _entities;

        /// <summary>
        ///     ブロックを追跡対象へ登録する。
        /// </summary>
        /// <param name="entity"> 登録するブロック。 </param>
        /// <exception cref="ArgumentNullException"> entityがnullの場合。 </exception>
        internal void Register(SuiteLoadEntity entity)
        {
            if (entity == null) { throw new ArgumentNullException(nameof(entity)); }

            // 同名の再登録は呼び出し側が事前に弾く契約のため、ここでは上書きしない。
            _entities.Add(entity.SuiteName, entity);
        }

        /// <summary>
        ///     ブロック名から追跡中のブロックを取得する。
        /// </summary>
        /// <param name="suiteName"> 取得するブロック名。 </param>
        /// <param name="entity"> 取得できたブロック。 </param>
        /// <returns> 追跡中の場合はtrue。 </returns>
        internal bool TryGet(string suiteName, out SuiteLoadEntity entity) =>
            _entities.TryGetValue(suiteName ?? string.Empty, out entity);

        /// <summary>
        ///     ブロックを追跡対象から取り除く。
        /// </summary>
        /// <param name="suiteName"> 取り除くブロック名。 </param>
        /// <returns> 取り除いた場合はtrue。 </returns>
        /// <remarks>
        ///     シーンの保持は取り除かない。**先に保持を解いてから呼ぶこと。**
        /// </remarks>
        internal bool Remove(string suiteName) =>
            _entities.Remove(suiteName ?? string.Empty);

        /// <summary>
        ///     指定したブロックがシーンを保持していることを記録する。
        /// </summary>
        /// <param name="sceneName"> 保持されるシーン名。 </param>
        /// <param name="suiteName"> 保持するブロック名。 </param>
        internal void AddHolder(string sceneName, string suiteName)
        {
            if (!_sceneHolders.TryGetValue(sceneName, out HashSet<string> holders))
            {
                holders = new HashSet<string>(StringComparer.Ordinal);
                _sceneHolders.Add(sceneName, holders);
            }

            if (!holders.Add(suiteName)) { return; }

            if (!_heldScenes.TryGetValue(suiteName, out HeldSceneSet heldScenes))
            {
                heldScenes = new HeldSceneSet();
                _heldScenes.Add(suiteName, heldScenes);
            }

            heldScenes.Add(sceneName);
        }

        /// <summary>
        ///     指定したブロックによるシーンの保持を解く。
        /// </summary>
        /// <param name="sceneName"> 保持を解くシーン名。 </param>
        /// <param name="suiteName"> 保持を解くブロック名。 </param>
        /// <returns> どのブロックも保持しなくなり、一時保持も無い場合はtrue。 </returns>
        internal bool ReleaseHolder(string sceneName, string suiteName)
        {
            if (!_sceneHolders.TryGetValue(sceneName, out HashSet<string> holders))
            {
                return !_temporarilyHeldScenes.Contains(sceneName);
            }

            if (holders.Remove(suiteName)
                && _heldScenes.TryGetValue(suiteName, out HeldSceneSet heldScenes)
                && heldScenes.Remove(sceneName))
            {
                _heldScenes.Remove(suiteName);
            }

            if (holders.Count > 0) { return false; }

            // 保持元が0件になった対応は残さず、辞書を膨らませない。
            _sceneHolders.Remove(sceneName);
            return !_temporarilyHeldScenes.Contains(sceneName);
        }

        /// <summary>
        ///     シーンの切り替えが終わるまで、指定したシーンを保持する。
        /// </summary>
        /// <param name="sceneName"> 保持するシーン名。 </param>
        /// <remarks>
        ///     前後の両方にあるシーンは、前のブロックを先に解くと保持が一度空になる。その間の保持者になる。
        /// </remarks>
        internal void AddTemporaryHold(string sceneName) =>
            _temporarilyHeldScenes.Add(sceneName);

        /// <summary>
        ///     切り替えのための一時保持をすべて解く。
        /// </summary>
        internal void ClearTemporaryHolds() => _temporarilyHeldScenes.Clear();

        /// <summary>
        ///     指定したブロックだけがシーンを保持しているか確認する。
        /// </summary>
        /// <param name="sceneName"> 確認するシーン名。 </param>
        /// <param name="suiteName"> 確認するブロック名。 </param>
        /// <returns> 保持元がそのブロックだけの場合はtrue。 </returns>
        internal bool IsHeldOnlyBy(string sceneName, string suiteName) =>
            _sceneHolders.TryGetValue(sceneName, out HashSet<string> holders)
            && holders.Count == 1
            && holders.Contains(suiteName);

        /// <summary>
        ///     いずれかのブロックがシーンを保持しているか確認する。
        /// </summary>
        /// <param name="sceneName"> 確認するシーン名。 </param>
        /// <returns> 保持しているブロックか、切り替えの一時保持がある場合はtrue。 </returns>
        internal bool IsHeldByAnyBlock(string sceneName) =>
            _sceneHolders.ContainsKey(sceneName) || _temporarilyHeldScenes.Contains(sceneName);

        /// <summary>
        ///     指定したブロックがシーンを保持しているか確認する。
        /// </summary>
        /// <param name="sceneName"> 確認するシーン名。 </param>
        /// <param name="suiteName"> 確認するブロック名。 </param>
        /// <returns> 保持している場合はtrue。 </returns>
        internal bool IsHeldBy(string sceneName, string suiteName) =>
            _sceneHolders.TryGetValue(sceneName, out HashSet<string> holders)
            && holders.Contains(suiteName);

        /// <summary>
        ///     ブロック以外の経路でロードされたシーンとして記録する。
        /// </summary>
        /// <param name="sceneName"> 記録するシーン名。 </param>
        /// <remarks>
        ///     **記録したシーンは、どのブロックのアンロードでもアンロードしない。**
        ///     利用側が自分でロードしたシーンを、フレームワークが勝手に落とさないための印である。
        /// </remarks>
        internal void MarkExternallyHeld(string sceneName) =>
            _externallyHeldScenes.Add(sceneName);

        /// <summary>
        ///     ブロック以外の経路でロードされたという記録を消す。
        /// </summary>
        /// <param name="sceneName"> 既にロードされていないシーン名。 </param>
        /// <remarks> 残すと、次にブロックがロードした同名のシーンをアンロードできなくなる。 </remarks>
        internal void ClearExternallyHeld(string sceneName) =>
            _externallyHeldScenes.Remove(sceneName);

        /// <summary>
        ///     ブロック以外の経路でロードされたシーンか確認する。
        /// </summary>
        /// <param name="sceneName"> 確認するシーン名。 </param>
        /// <returns> ブロック外で保持されている場合はtrue。 </returns>
        internal bool IsExternallyHeld(string sceneName) =>
            _externallyHeldScenes.Contains(sceneName);

        /// <summary>
        ///     指定したブロックが保持しているシーン名を取得する。
        /// </summary>
        /// <param name="suiteName"> 取得するブロック名。 </param>
        /// <returns> 保持しているシーン名。決定的な順序へ揃える。 </returns>
        internal IReadOnlyList<string> GetHeldSceneNames(string suiteName) =>
            _heldScenes.TryGetValue(suiteName ?? string.Empty, out HeldSceneSet heldScenes)
                ? heldScenes.GetSnapshot()
                : Array.Empty<string>();

        /// <summary>
        ///     追跡状態をすべて破棄する。
        /// </summary>
        internal void Clear()
        {
            // Domain Reloadが無効でも、Play Mode間で保持情報を持ち越さない。
            _entities.Clear();
            _sceneHolders.Clear();
            _heldScenes.Clear();
            _externallyHeldScenes.Clear();
            _temporarilyHeldScenes.Clear();
        }

        #endregion

        #region 内部処理

        private readonly Dictionary<string, SuiteLoadEntity> _entities =
            new(StringComparer.Ordinal);

        private readonly Dictionary<string, HashSet<string>> _sceneHolders =
            new(StringComparer.Ordinal);

        private readonly Dictionary<string, HeldSceneSet> _heldScenes =
            new(StringComparer.Ordinal);

        private readonly HashSet<string> _externallyHeldScenes =
            new(StringComparer.Ordinal);

        private readonly HashSet<string> _temporarilyHeldScenes =
            new(StringComparer.Ordinal);

        /// <summary>
        ///     1つのブロックが保持するシーン名と、公開用の並べ替え済み一覧を持つ。
        /// </summary>
        private sealed class HeldSceneSet
        {
            #region 外部向けAPI

            /// <summary>
            ///     シーン名を加える。
            /// </summary>
            /// <param name="sceneName"> 加えるシーン名。 </param>
            internal void Add(string sceneName)
            {
                _sceneNames.Add(sceneName);
                _snapshot = null;
            }

            /// <summary>
            ///     シーン名を取り除く。
            /// </summary>
            /// <param name="sceneName"> 取り除くシーン名。 </param>
            /// <returns> 1件も残らない場合はtrue。 </returns>
            internal bool Remove(string sceneName)
            {
                _sceneNames.Remove(sceneName);
                _snapshot = null;
                return _sceneNames.Count == 0;
            }

            /// <summary>
            ///     Ordinal順に並んだ変更不能な一覧を返す。
            /// </summary>
            /// <returns> 保持が変わるまで同じ一覧。 </returns>
            internal IReadOnlyList<string> GetSnapshot()
            {
                if (_snapshot != null) { return _snapshot; }

                // 進捗の通知ごとに作り直さないよう、保持が変わったときだけ並べ替える。
                string[] sceneNames = new string[_sceneNames.Count];
                _sceneNames.CopyTo(sceneNames);
                Array.Sort(sceneNames, StringComparer.Ordinal);
                _snapshot = Array.AsReadOnly(sceneNames);
                return _snapshot;
            }

            #endregion

            #region 内部処理

            private readonly HashSet<string> _sceneNames = new(StringComparer.Ordinal);
            private IReadOnlyList<string> _snapshot;

            #endregion
        }

        #endregion
    }
}
