using System;
using System.Collections.Generic;

using NUnit.Framework;

using SymphonyFramework.PartituraModule;

using UnityEngine;

namespace SymphonyFramework.Tests
{
    /// <summary> PartituraQueryのInfo／Dto変換とスナップショット性を検証する。 </summary>
    public sealed class PartituraQueryTests
    {
        /// <summary> 登録Info一覧を型の完全名のordinal昇順で返す。 </summary>
        [Test]
        public void GetInfos_MultipleServices_ReturnsOrdinalOrder()
        {
            var registry = new PartituraRegistry();
            registry.TryRegister(
                typeof(ZebraService),
                new ZebraService(),
                LifetimeEnum.Scene,
                out _);
            registry.TryRegister(
                typeof(AlphaService),
                new AlphaService(),
                LifetimeEnum.Persistent,
                out _);
            registry.TryRegister(
                typeof(MiddleService),
                new MiddleService(),
                LifetimeEnum.Scene,
                out _);
            var query = new PartituraQuery(registry);

            IReadOnlyList<RegistrationInfo> registrationInfos =
                query.GetInfos();

            Assert.That(
                new[]
                {
                    registrationInfos[0].ServiceType,
                    registrationInfos[1].ServiceType,
                    registrationInfos[2].ServiceType
                },
                Is.EqualTo(new[]
                {
                    typeof(AlphaService),
                    typeof(MiddleService),
                    typeof(ZebraService)
                }));
        }

        /// <summary> 点検索で登録値をInfoへ変換し、未登録型ではdefaultを返す。 </summary>
        [Test]
        public void TryGetInfo_RegisteredAndMissingTypes_ReturnsExpectedResults()
        {
            var registry = new PartituraRegistry();
            var instance = new AlphaService();
            registry.TryRegister(
                typeof(AlphaService),
                instance,
                LifetimeEnum.Persistent,
                out _);
            var query = new PartituraQuery(registry);

            bool found = query.TryGetInfo(
                typeof(AlphaService),
                out RegistrationInfo registrationInfo);
            bool missing = query.TryGetInfo(
                typeof(MiddleService),
                out RegistrationInfo missingInfo);

            Assert.That(found, Is.True);
            Assert.That(registrationInfo.ServiceType, Is.EqualTo(typeof(AlphaService)));
            Assert.That(registrationInfo.Instance, Is.SameAs(instance));
            Assert.That(registrationInfo.Lifetime, Is.EqualTo(LifetimeEnum.Persistent));
            Assert.That(missing, Is.False);
            Assert.That(missingInfo, Is.EqualTo(default(RegistrationInfo)));
        }

        /// <summary> payload取得と登録有無をRegistryから読み取る。 </summary>
        [Test]
        public void InstanceQueries_RegisteredType_ReturnsPayloadAndContains()
        {
            var registry = new PartituraRegistry();
            var instance = new AlphaService();
            registry.TryRegister(
                typeof(AlphaService),
                instance,
                LifetimeEnum.Scene,
                out _);
            var query = new PartituraQuery(registry);

            bool found = query.TryGetInstance(
                typeof(AlphaService),
                out object foundInstance);

            Assert.That(found, Is.True);
            Assert.That(foundInstance, Is.SameAs(instance));
            Assert.That(query.Contains(typeof(AlphaService)), Is.True);
            Assert.That(query.Contains(typeof(MiddleService)), Is.False);
        }

        /// <summary> 取得済みInfo／Dto一覧は後続のRegistry変更から独立している。 </summary>
        [Test]
        public void Snapshots_RegistryChangesAfterRead_PreservePreviousCounts()
        {
            var registry = new PartituraRegistry();
            registry.TryRegister(
                typeof(AlphaService),
                new AlphaService(),
                LifetimeEnum.Scene,
                out _);
            var query = new PartituraQuery(registry);
            IReadOnlyList<RegistrationInfo> previousInfos = query.GetInfos();
            IReadOnlyList<PartituraViewItem> previousDtos = ReadItems(query);

            registry.TryRegister(
                typeof(MiddleService),
                new MiddleService(),
                LifetimeEnum.Persistent,
                out _);

            Assert.That(previousInfos, Has.Count.EqualTo(1));
            Assert.That(previousDtos, Has.Count.EqualTo(1));
            Assert.That(query.GetInfos(), Has.Count.EqualTo(2));
            Assert.That(ReadItems(query), Has.Count.EqualTo(2));
        }

        /// <summary> 通常objectの実行時型名をDtoのinstance名に使用する。 </summary>
        [Test]
        public void PushDtos_RegularObject_UsesRuntimeTypeName()
        {
            var registry = new PartituraRegistry();
            registry.TryRegister(
                typeof(AlphaService),
                new AlphaService(),
                LifetimeEnum.Scene,
                out _);
            var query = new PartituraQuery(registry);

            PartituraViewItem serviceDto = ReadItems(query)[0];

            Assert.That(serviceDto.ServiceTypeName, Is.EqualTo(nameof(AlphaService)));
            Assert.That(serviceDto.InstanceName, Is.EqualTo(nameof(AlphaService)));
            Assert.That(serviceDto.Lifetime, Is.EqualTo(LifetimeEnum.Scene));
        }

        /// <summary> 破棄済みUnity ObjectをDtoでは安全な表示文字列へ変換する。 </summary>
        [Test]
        public void PushDtos_DestroyedUnityObject_UsesDestroyedLabel()
        {
            var gameObject = new GameObject("Service Object");
            Transform instance = gameObject.transform;
            var registry = new PartituraRegistry();
            registry.TryRegister(
                typeof(Transform),
                instance,
                LifetimeEnum.Persistent,
                out _);
            UnityEngine.Object.DestroyImmediate(gameObject);
            var query = new PartituraQuery(registry);

            PartituraViewItem serviceDto = ReadItems(query)[0];

            Assert.That(serviceDto.InstanceName, Is.EqualTo("(Destroyed)"));
        }

        /// <summary> 破棄済みのUnity Objectが残っている型は、登録済みとして扱わない。 </summary>
        [Test]
        public void Contains_DestroyedUnityObject_ReturnsFalse()
        {
            var gameObject = new GameObject("Service Object");
            Transform instance = gameObject.transform;
            var registry = new PartituraRegistry();
            registry.TryRegister(
                typeof(Transform),
                instance,
                LifetimeEnum.Scene,
                out _);
            var query = new PartituraQuery(registry);
            Assert.That(query.Contains(typeof(Transform)), Is.True);

            UnityEngine.Object.DestroyImmediate(gameObject);

            Assert.That(query.Contains(typeof(Transform)), Is.False);
        }

        /// <summary>
        ///     Queryが渡す更新値を、確認できる一覧へ写し取る。
        /// </summary>
        /// <param name="query"> 読み取るQuery。 </param>
        /// <returns> 渡された順の一覧。 </returns>
        private static IReadOnlyList<PartituraViewItem> ReadItems(PartituraQuery query)
        {
            var items = new List<PartituraViewItem>();
            query.PushDtos((in PartituraDto dto) => items.Add(new PartituraViewItem(in dto)));
            return items;
        }

        private sealed class AlphaService { }

        private sealed class MiddleService { }

        private sealed class ZebraService { }
    }
}
