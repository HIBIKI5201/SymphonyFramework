using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

using NUnit.Framework;

using SymphonyFramework.Config;
using SymphonyFramework.Core;
using SymphonyFramework.Debugger;

using UnityEngine;
using UnityEngine.InputSystem;
using Object = UnityEngine.Object;

namespace SymphonyFramework.Tests
{
    /// <summary>
    ///     Debug HUDのDevelopment Build限定化、遅延表示、登録内容の維持を検証する。
    /// </summary>
    public sealed class SymphonyDebugHUDTests
    {
        private RecordingSystemObjectFactory _factory;

        /// <summary> 各テスト用のGameObject生成記録を初期化する。 </summary>
        [SetUp]
        public void SetUp()
        {
            HUD.ResetRuntimeState();
            _factory = new RecordingSystemObjectFactory();
        }

        /// <summary> static状態とテスト用GameObjectを残さない。 </summary>
        [TearDown]
        public void TearDown()
        {
            HUD.ResetRuntimeState();
            _factory.Dispose();
        }

        /// <summary> 通常ビルド条件ではHUD用Componentを生成しない。 </summary>
        [Test]
        public void Initialize_NonDevelopmentBuild_DoesNotCreateComponents()
        {
            using InputAction action = DebugHUDConfig.CreateDefaultToggleAction();

            HUD.Initialize(_factory, action, isDebugBuild: false);

            Assert.That(_factory.ComponentCount, Is.Zero);
            Assert.That(HUD.HasShortcutListener, Is.False);
            Assert.That(HUD.IsVisible, Is.False);
        }

        /// <summary> 通常ビルド条件では追加テキストを保持しない。 </summary>
        [Test]
        public void AddText_NonDevelopmentBuild_DoesNotRetainCallback()
        {
            using InputAction action = DebugHUDConfig.CreateDefaultToggleAction();
            HUD.Initialize(_factory, action, isDebugBuild: false);

            HUD.AddText(() => "release");
            HUD.Show();

            Assert.That(HUD.RegisteredTextCount, Is.Zero);
            Assert.That(_factory.ComponentCount, Is.Zero);
        }

        /// <summary> Development Build条件の初期化ではShortcut Listenerだけを生成する。 </summary>
        [Test]
        public void Initialize_DevelopmentBuild_CreatesShortcutListenerOnly()
        {
            InitializeDevelopmentBuild();

            Assert.That(_factory.Count<HUDShortcutListener>(), Is.EqualTo(1));
            Assert.That(_factory.Count<HUDDrawer>(), Is.Zero);
            Assert.That(HUD.HasShortcutListener, Is.True);
            Assert.That(HUD.IsVisible, Is.False);
        }

        /// <summary> 非表示中のAddTextはDrawerを自動生成しない。 </summary>
        [Test]
        public void AddText_Hidden_DoesNotCreateDrawer()
        {
            InitializeDevelopmentBuild();

            HUD.AddText(() => "hidden");

            Assert.That(HUD.RegisteredTextCount, Is.EqualTo(1));
            Assert.That(_factory.Count<HUDDrawer>(), Is.Zero);
            Assert.That(HUD.IsVisible, Is.False);
        }

        /// <summary> Show時に非表示中の登録内容を生成したDrawerへ反映する。 </summary>
        [Test]
        public void Show_AfterAddText_CreatesDrawerWithRegisteredText()
        {
            InitializeDevelopmentBuild();
            HUD.AddText(() => "registered");

            HUD.Show();

            HUDDrawer drawer = _factory.Last<HUDDrawer>();
            Assert.That(drawer.RegisteredTextCount, Is.EqualTo(1));
            Assert.That(HUD.IsVisible, Is.True);
        }

        /// <summary> Hide後に再表示しても継続テキストを維持する。 </summary>
        [Test]
        public void Hide_ThenShow_PreservesRegisteredText()
        {
            InitializeDevelopmentBuild();
            HUD.AddText(() => "persistent");
            HUD.Show();

            HUD.Hide();
            HUD.Show();

            Assert.That(_factory.Count<HUDDrawer>(), Is.EqualTo(2));
            Assert.That(_factory.Last<HUDDrawer>().RegisteredTextCount, Is.EqualTo(1));
        }

        /// <summary> Toggleを2回呼ぶと表示から非表示へ戻る。 </summary>
        [Test]
        public void Toggle_VisibleState_SwitchesDrawer()
        {
            InitializeDevelopmentBuild();

            HUD.Toggle();
            Assert.That(HUD.IsVisible, Is.True);

            HUD.Toggle();
            Assert.That(HUD.IsVisible, Is.False);
        }

        /// <summary> 初期化とShowをViewModelの状態へ反映する。 </summary>
        [Test]
        public void InitializeAndShow_UpdatesCurrentViewModelState()
        {
            InitializeDevelopmentBuild();

            HUDDto initialized = HUD.CurrentViewModel.State;
            Assert.That(initialized.IsInitialized, Is.True);
            Assert.That(initialized.IsAvailable, Is.True);
            Assert.That(initialized.IsVisible, Is.False);

            HUD.Show();

            Assert.That(HUD.CurrentViewModel.State.IsVisible, Is.True);
        }

        /// <summary> AddTextとRemoveTextをViewModelの登録数へ反映する。 </summary>
        [Test]
        public void AddAndRemoveText_UpdatesRegisteredTextCount()
        {
            InitializeDevelopmentBuild();
            Func<string> textFunc = () => "state";

            HUD.AddText(textFunc);
            Assert.That(HUD.CurrentViewModel.State.RegisteredTextCount, Is.EqualTo(1));

            HUD.RemoveText(textFunc);
            Assert.That(HUD.CurrentViewModel.State.RegisteredTextCount, Is.Zero);
        }

        /// <summary> 終了処理から呼べるよう、終了後のテキスト解除は何もしない。 </summary>
        [Test]
        public void RemoveText_AfterReset_DoesNothing()
        {
            InitializeDevelopmentBuild();
            Func<string> textFunc = () => "state";
            HUD.AddText(textFunc);

            HUD.ResetRuntimeState();

            Assert.DoesNotThrow(() => HUD.RemoveText(textFunc));
        }

        /// <summary> ResetはListener、Drawer、登録内容をすべて解放する。 </summary>
        [Test]
        public void ResetRuntimeState_AfterInitialization_ReleasesOwnedState()
        {
            InitializeDevelopmentBuild();
            HUD.AddText(() => "reset");
            HUD.Show();

            HUD.ResetRuntimeState();

            Assert.That(HUD.HasShortcutListener, Is.False);
            Assert.That(HUD.IsVisible, Is.False);
            Assert.That(HUD.RegisteredTextCount, Is.Zero);
            Assert.That(_factory.AliveObjectCount, Is.Zero);
        }

        /// <summary> 戻り値の無い公開メソッドは、開発環境以外のビルドで呼び出しごと取り除かれる。 </summary>
        /// <param name="methodName"> 対象のメソッド名。 </param>
        /// <param name="hasTextFunc"> 文字列生成処理を引数に取る場合はtrue。 </param>
        [TestCase(nameof(HUD.Show), false)]
        [TestCase(nameof(HUD.Hide), false)]
        [TestCase(nameof(HUD.AddText), true)]
        [TestCase(nameof(HUD.RemoveText), true)]
        public void PublicMethod_ReturnsVoid_IsConditionalOnDebugEnvironment(
            string methodName,
            bool hasTextFunc)
        {
            Type[] parameterTypes = hasTextFunc ? new[] { typeof(Func<string>) } : Type.EmptyTypes;
            string[] conditions = typeof(HUD)
                .GetMethod(methodName, parameterTypes)
                .GetCustomAttributes(typeof(ConditionalAttribute), false)
                .Cast<ConditionalAttribute>()
                .Select(attribute => attribute.ConditionString)
                .ToArray();

            Assert.That(
                conditions,
                Is.EquivalentTo(new[] { "UNITY_EDITOR", "DEVELOPMENT_BUILD", Constant.DEBUG_SYMBOL }));
        }

        /// <summary> 既定ActionでDevelopment Build条件を初期化する。 </summary>
        private void InitializeDevelopmentBuild()
        {
            using InputAction action = DebugHUDConfig.CreateDefaultToggleAction();
            HUD.Initialize(_factory, action, isDebugBuild: true);
        }

        /// <summary> 生成したComponentとGameObjectを記録するテスト用Factory。 </summary>
        private sealed class RecordingSystemObjectFactory : ISystemObjectFactory, IDisposable
        {
            private readonly List<Component> _components = new();
            private readonly List<GameObject> _objects = new();

            /// <summary> 生成したComponentの総数。 </summary>
            internal int ComponentCount => _components.Count;

            /// <summary> 現在生存しているGameObjectの数。 </summary>
            internal int AliveObjectCount => _objects.Count(gameObject => gameObject);

            /// <inheritdoc />
            public GameObject CreateObject(string name)
            {
                GameObject gameObject = new(name);
                _objects.Add(gameObject);
                return gameObject;
            }

            /// <inheritdoc />
            public T CreateComponent<T>(string name) where T : Component
            {
                T component = CreateObject(name).AddComponent<T>();
                _components.Add(component);
                return component;
            }

            /// <summary> 指定Component型の生成数を返す。 </summary>
            internal int Count<T>() where T : Component => _components.Count(component => component is T);

            /// <summary> 最後に生成した指定型Componentを返す。 </summary>
            internal T Last<T>() where T : Component => _components.OfType<T>().Last();

            /// <summary> 残っているテスト用GameObjectを破棄する。 </summary>
            public void Dispose()
            {
                foreach (GameObject gameObject in _objects)
                {
                    if (gameObject) { Object.DestroyImmediate(gameObject); }
                }

                _components.Clear();
                _objects.Clear();
            }
        }
    }
}
