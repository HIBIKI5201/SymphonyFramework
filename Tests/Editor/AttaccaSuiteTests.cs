using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

using NUnit.Framework;

using SymphonyFramework.Exceptions;
using SymphonyFramework.AttaccaModule;
using SymphonyFramework.SuiteModule;

using UnityEditor;

using UnityEngine;
using UnityEngine.TestTools;

namespace SymphonyFramework.Tests
{
    /// <summary>
    ///     AttaccaがSuiteを受け取る操作の、初期化状態と引数検証を検証する。
    /// </summary>
    public sealed class AttaccaSuiteTests
    {
        /// <summary>
        ///     未初期化のロードは初期化前アクセスとして拒否する。
        /// </summary>
        [Test]
        public void LoadAsync_NotInitialized_Throws()
        {
            Assert.That(
                () => Attacca.LoadAsync((SuiteAsset)null),
                Throws.TypeOf<NotInitializedException>());
        }

        /// <summary>
        ///     未初期化のアンロードは初期化前アクセスとして拒否する。
        /// </summary>
        [Test]
        public void UnloadAsync_NotInitialized_Throws()
        {
            Assert.That(
                () => Attacca.UnloadAsync((SuiteAsset)null),
                Throws.TypeOf<NotInitializedException>());
        }

        /// <summary>
        ///     未初期化の状態照会は初期化前アクセスとして拒否する。
        /// </summary>
        [Test]
        public void GetSuiteInfos_NotInitialized_Throws()
        {
            Assert.That(
                () => Attacca.GetSuiteInfos(),
                Throws.TypeOf<NotInitializedException>());
        }

        /// <summary>
        ///     初期化直後は追跡中のブロックが無い。
        /// </summary>
        [Test]
        public void GetSuiteInfos_AfterInitialize_IsEmpty()
        {
            Initialize();

            Assert.That(Attacca.GetSuiteInfos(), Is.Empty);
            Assert.That(Attacca.TryGetSuiteInfo("Town", out _), Is.False);
        }

        /// <summary>
        ///     ロード対象が無い場合は非同期処理を開始せずに拒否する。
        /// </summary>
        [Test]
        public void LoadAsync_NullBlock_Throws()
        {
            Initialize();

            Assert.That(
                () => Attacca.LoadAsync((SuiteAsset)null),
                Throws.TypeOf<ArgumentNullException>());
        }

        /// <summary>
        ///     エントリの無いブロックは開始前に拒否する。
        /// </summary>
        [Test]
        public void LoadAsync_EmptyBlock_Throws()
        {
            Initialize();
            _asset = ScriptableObject.CreateInstance<SuiteAsset>();
            _asset.name = "EmptyBlock";

            Assert.That(
                () => Attacca.LoadAsync(_asset),
                Throws.TypeOf<ArgumentException>());
        }

        /// <summary>
        ///     ResetRuntimeStateで未初期化へ戻す。
        /// </summary>
        [Test]
        public void ResetRuntimeState_AfterInitialize_MakesUninitialized()
        {
            Initialize();
            Assert.That(Attacca.IsInitialized, Is.True);

            Attacca.ResetRuntimeState();

            Assert.That(Attacca.IsInitialized, Is.False);
        }

        /// <summary>
        ///     起動時のSuiteから、整理で残すシーン名を重複なく集める。
        /// </summary>
        [Test]
        public void CollectSuiteSceneNames_MultipleSuites_ReturnsDistinctSceneNames()
        {
            _asset = ScriptableObject.CreateInstance<SuiteAsset>();
            _otherAsset = ScriptableObject.CreateInstance<SuiteAsset>();
            WriteSceneNames(_asset, "Field", "UI");
            WriteSceneNames(_otherAsset, "UI", "Battle");

            Assert.That(
                Attacca.CollectSuiteSceneNames(new[] { _asset, null, _otherAsset }),
                Is.EquivalentTo(new[] { "Field", "UI", "Battle" }));
        }

        /// <summary>
        ///     起動時のSuiteが無い場合は何もせず成功とする。
        /// </summary>
        [Test]
        public async Task LoadInitialSuitesAsync_NoSuites_ReturnsTrue()
        {
            Initialize();

            Assert.That(await Attacca.LoadInitialSuitesAsync(null), Is.True);
            Assert.That(await Attacca.LoadInitialSuitesAsync(new SuiteAsset[] { null }), Is.True);
        }

        /// <summary>
        ///     起動時のSuiteが不正な場合は例外を投げずにログへ出し、失敗として返す。
        /// </summary>
        [Test]
        public async Task LoadInitialSuitesAsync_EmptySuite_LogsAndReturnsFalse()
        {
            Initialize();
            _asset = ScriptableObject.CreateInstance<SuiteAsset>();
            _asset.name = "EmptyBlock";

            LogAssert.Expect(LogType.Exception, new Regex("エントリがありません"));

            Assert.That(await Attacca.LoadInitialSuitesAsync(new[] { _asset }), Is.False);
        }

        /// <summary> nullのSuiteの照会は拒否する。 </summary>
        [Test]
        public void TryGetSuiteInfo_NullSuite_Throws()
        {
            Initialize();

            Assert.That(
                () => Attacca.TryGetSuiteInfo((SuiteAsset)null, out _),
                Throws.TypeOf<ArgumentNullException>());
            Assert.That(
                () => Attacca.IsLoaded((SuiteAsset)null),
                Throws.TypeOf<ArgumentNullException>());
        }

        /// <summary> アセットでの照会は、同名の別アセットの状態を返さない。 </summary>
        [Test]
        public void TryGetSuiteInfo_SameNameOtherAsset_ReturnsFalse()
        {
            Initialize();
            _asset = ScriptableObject.CreateInstance<SuiteAsset>();
            _asset.name = "Town";
            _otherAsset = ScriptableObject.CreateInstance<SuiteAsset>();
            _otherAsset.name = "Town";
            Track(_asset);

            Assert.That(Attacca.IsLoaded(_asset), Is.True);
            Assert.That(Attacca.TryGetSuiteInfo(_asset, out SuiteInfo info), Is.True);
            Assert.That(info.SuiteName, Is.EqualTo("Town"));
            Assert.That(Attacca.IsLoaded(_otherAsset), Is.False);
            Assert.That(Attacca.TryGetSuiteInfo("Town", out _), Is.True);
        }

#pragma warning disable CS0618 // 統合前のSuiteからの転送そのものを検証する。
        /// <summary> 非推奨の Suite は Attacca と同じ状態を返す。 </summary>
        [Test]
        public void ObsoleteSuite_ForwardsToAttacca()
        {
            Initialize();
            _asset = ScriptableObject.CreateInstance<SuiteAsset>();
            _asset.name = "Town";
            Track(_asset);

            Assert.That(Suite.IsLoaded("Town"), Is.True);
            Assert.That(Suite.TryGetInfo("Town", out SuiteInfo info), Is.True);
            Assert.That(info.SuiteName, Is.EqualTo("Town"));
            Assert.That(Suite.GetInfos(), Is.EqualTo(Attacca.GetSuiteInfos()));
            Assert.That(() => Suite.LoadAsync(null), Throws.TypeOf<ArgumentNullException>());
            Assert.That(() => Suite.UnloadAsync(null), Throws.TypeOf<ArgumentNullException>());
        }
#pragma warning restore CS0618

        /// <summary>
        ///     シーンをロードせず、アセットを追跡中として登録する。
        /// </summary>
        /// <param name="asset"> 登録するアセット。 </param>
        private static void Track(SuiteAsset asset)
        {
            Attacca.CurrentSuiteRegistry.Register(new SuiteLoadEntity(
                asset.SuiteName,
                SymphonyFramework.Utility.ObjectIdUtil.GetObjectId(asset),
                Array.Empty<IReadOnlyList<string>>(),
                new Dictionary<string, int>(),
                new HashSet<string>()));
        }

        /// <summary> テストの間だけ存在させるアセット。 </summary>
        private SuiteAsset _asset;

        /// <summary> 複数のSuiteを扱うテストで使う2つ目のアセット。 </summary>
        private SuiteAsset _otherAsset;

        /// <summary>
        ///     テストごとに未初期化の状態から始める。
        /// </summary>
        [SetUp]
        public void SetUp()
        {
            // Domain Reloadが無効な環境でも、前のテストの状態を持ち越さない。
            Attacca.ResetRuntimeState();
        }

        /// <summary>
        ///     テストごとの初期化と生成物を破棄する。
        /// </summary>
        [TearDown]
        public void TearDown()
        {
            Attacca.ResetRuntimeState();

            if (_asset != null) { UnityEngine.Object.DestroyImmediate(_asset); }
            if (_otherAsset != null) { UnityEngine.Object.DestroyImmediate(_otherAsset); }

            _asset = null;
            _otherAsset = null;
        }

        /// <summary>
        ///     Inspectorと同じ経路でエントリのシーン名を書き込む。
        /// </summary>
        /// <param name="asset"> 書き込む対象のアセット。 </param>
        /// <param name="sceneNames"> エントリのシーン名。 </param>
        private static void WriteSceneNames(SuiteAsset asset, params string[] sceneNames)
        {
            SerializedObject serialized = new(asset);
            SerializedProperty entries = serialized.FindProperty("_entries");
            entries.arraySize = sceneNames.Length;

            for (int i = 0; i < sceneNames.Length; i++)
            {
                entries.GetArrayElementAtIndex(i).FindPropertyRelative("_sceneName").stringValue = sceneNames[i];
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        ///     シーンを操作しないまま初期化する。
        /// </summary>
        private static void Initialize()
        {
            // 初期化状態の検証だけを行うため、初期化するだけでシーンは操作しない。
            Attacca.Initialize();
        }
    }
}
