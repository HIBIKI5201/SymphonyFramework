using System.Collections;

using NUnit.Framework;

using SymphonyFramework.PartituraModule;

using UnityEngine.TestTools;

namespace SymphonyFramework.Tests
{
    /// <summary> 生成された注入処理が、Play Modeの開始時に自動で登録されることを検証する。 </summary>
    public sealed class InjectionRegistryRuntimeTests
    {
        /// <summary> 利用側が何も呼ばなくても、対象型の処理が登録されている。 </summary>
        [UnityTest]
        public IEnumerator PlayMode_Started_RegistersGeneratedInjector()
        {
            yield return null;

            Assert.That(InjectionRegistry.TryGetInjector(typeof(Target), out _), Is.True);
        }

        /// <summary> 注入するサービス。 </summary>
        internal sealed class Service { }

        /// <summary> 登録コードの生成対象。 </summary>
        internal sealed class Target : IInjectable<Service>
        {
            /// <inheritdoc />
            public void Inject(Service arg0) { }
        }
    }
}
