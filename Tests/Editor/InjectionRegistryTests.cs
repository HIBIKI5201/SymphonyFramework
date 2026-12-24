using System;
using System.Linq;

using NUnit.Framework;

using SymphonyFramework.Core;
using SymphonyFramework.Editor;
using SymphonyFramework.PartituraModule;

using UnityEditor;

using UnityEngine;

using Object = UnityEngine.Object;

namespace SymphonyFramework.Tests
{
    /// <summary> 注入処理の生成と、生成の有無で結果が変わらないことを検証する。 </summary>
    /// <remarks>
    ///     このアセンブリもFrameworkを参照するため、下の対象型の登録コードがコンパイル時に生成される。
    ///     Play Modeの開始時に自動で呼ばれる登録を、ここでは明示的に呼ぶ。
    /// </remarks>
    public sealed class InjectionRegistryTests
    {
        private const string GENERATOR_PATH = "/Generators/SymphonyFramework.Generators.dll";

        /// <summary> Partituraを初期化して生成された登録処理を呼び、サービスを1件登録する。 </summary>
        [SetUp]
        public void SetUp()
        {
            _hostObject = new GameObject("Injection Registry Test Host");
            Partitura.Initialize(_hostObject.AddComponent<HostComponent>());
            Generated.InjectionRegistration.Register();
            _service = new Service();
            Partitura.Register(_service);
        }

        /// <summary> static状態とテスト用GameObjectを解放する。 </summary>
        [TearDown]
        public void TearDown()
        {
            Partitura.ResetRuntimeState();
            Object.DestroyImmediate(_hostObject);
        }

        /// <summary> 注入対象の型に、生成された処理が登録される。 </summary>
        [Test]
        public void Register_InjectableType_HasGeneratedInjector()
        {
            Target target = new();

            Assert.That(InjectionRegistry.TryGetInjector(typeof(Target), out _), Is.True);
            Assert.That(Partitura.TryAutoInject(target), Is.True);
            Assert.That(target.Service, Is.SameAs(_service));
        }

        /// <summary> 生成できない型も、リフレクションで同じように注入される。 </summary>
        [Test]
        public void TryAutoInject_PrivateType_FallsBackToReflection()
        {
            PrivateTarget target = new();

            Assert.That(InjectionRegistry.TryGetInjector(typeof(PrivateTarget), out _), Is.False);
            Assert.That(Partitura.TryAutoInject(target), Is.True);
            Assert.That(target.Service, Is.SameAs(_service));
        }

        /// <summary> CreateInstanceの結果は、生成された処理とリフレクションで一致する。 </summary>
        [Test]
        public void CreateInstance_GeneratedAndReflection_AreEquivalent()
        {
            Assert.That(InjectionRegistry.TryGetFactory(typeof(Created), out _), Is.True);
            Created generated = Partitura.CreateInstance<Created>();

            InjectionRegistry.Remove(typeof(Created));
            Created reflected = Partitura.CreateInstance<Created>();

            Assert.That(generated.Service, Is.SameAs(_service));
            Assert.That(reflected.Service, Is.SameAs(_service));
            Assert.That(generated.Name, Is.EqualTo("a\"b"));
            Assert.That(reflected.Name, Is.EqualTo(generated.Name));
            Assert.That(reflected.Day, Is.EqualTo(generated.Day));
        }

        /// <summary> 未登録の必須サービスは、生成された処理でも同じ例外になる。 </summary>
        [Test]
        public void Resolve_NotRegistered_Throws()
        {
            Assert.That(() => InjectionRegistry.Resolve<Created>(), Throws.TypeOf<NotRegisteredException>());
            Assert.That(InjectionRegistry.Resolve(5), Is.EqualTo(5));
        }

        /// <summary> 登録の引数がnullなら拒否する。 </summary>
        [Test]
        public void Register_Null_Throws()
        {
            Assert.That(() => InjectionRegistry.RegisterInjector(null, _ => { }), Throws.ArgumentNullException);
            Assert.That(() => InjectionRegistry.RegisterFactory(typeof(Target), null), Throws.ArgumentNullException);
        }

        /// <summary> GeneratorのDLLは、どのプラットフォームの実行ファイルにも含まれない。 </summary>
        [Test]
        public void GeneratorDll_Importer_IsAnalyzerOnly()
        {
            PluginImporter importer =
                AssetImporter.GetAtPath(EditorConstant.FRAMEWORK_PATH + GENERATOR_PATH) as PluginImporter;

            Assert.That(importer, Is.Not.Null);
            Assert.That(importer.GetCompatibleWithAnyPlatform(), Is.False);
            Assert.That(importer.GetCompatibleWithEditor(), Is.False);
            Assert.That(AssetDatabase.GetLabels(importer).Contains("RoslynAnalyzer"), Is.True);
        }

        private GameObject _hostObject;
        private Service _service;

        /// <summary> 注入するサービス。 </summary>
        internal sealed class Service { }

        /// <summary> 生成コードから参照できる注入対象。 </summary>
        internal sealed class Target : IInjectable<Service>
        {
            internal Service Service { get; private set; }

            /// <inheritdoc />
            public void Inject(Service arg0) => Service = arg0;
        }

        /// <summary> 生成コードから参照できない注入対象。 </summary>
        private sealed class PrivateTarget : IInjectable<Service>
        {
            internal Service Service { get; private set; }

            /// <inheritdoc />
            public void Inject(Service arg0) => Service = arg0;
        }

        /// <summary> 既定値のある引数を持つ生成対象。 </summary>
        internal sealed class Created
        {
            public Created() { }

            public Created(Service service, string name = "a\"b", DayOfWeek day = DayOfWeek.Friday)
            {
                Service = service;
                Name = name;
                Day = day;
            }

            internal Service Service { get; }
            internal string Name { get; }
            internal DayOfWeek Day { get; }
        }
    }
}
