using System;
using System.Collections.Generic;

using NUnit.Framework;

using SymphonyFramework.PartituraModule;

using UnityEngine;

namespace SymphonyFramework.Tests
{
    /// <summary> Partituraの公開登録情報Queryを検証する。 </summary>
    public sealed class PartituraRegistrationInfoTests
    {
        /// <summary> 各テスト用のService HostでFacadeを初期化する。 </summary>
        [SetUp]
        public void SetUp()
        {
            _hostObject = new GameObject("Partitura Test Host");
            HostComponent host =
                _hostObject.AddComponent<HostComponent>();
            Partitura.Initialize(host);
        }

        /// <summary> static状態とテスト用GameObjectを解放する。 </summary>
        [TearDown]
        public void TearDown()
        {
            Partitura.ResetRuntimeState();
            if (_hostObject != null)
            {
                UnityEngine.Object.DestroyImmediate(_hostObject);
            }
        }

        private GameObject _hostObject;

        /// <summary> 登録一覧を型名順の公開Infoとして返す。 </summary>
        [Test]
        public void GetRegistrationInfos_RegisteredServices_ReturnsSortedInfos()
        {
            var zebra = new ZebraService();
            var alpha = new AlphaService();
            Partitura.Register(
                typeof(ZebraService),
                zebra,
                LifetimeEnum.Scene);
            Partitura.Register(
                typeof(AlphaService),
                alpha,
                LifetimeEnum.Persistent);

            IReadOnlyList<RegistrationInfo> registrationInfos =
                Partitura.GetRegistrationInfos();

            Assert.That(registrationInfos, Has.Count.EqualTo(2));
            Assert.That(registrationInfos[0].ServiceType, Is.EqualTo(typeof(AlphaService)));
            Assert.That(registrationInfos[0].Instance, Is.SameAs(alpha));
            Assert.That(registrationInfos[0].Lifetime, Is.EqualTo(LifetimeEnum.Persistent));
            Assert.That(registrationInfos[1].ServiceType, Is.EqualTo(typeof(ZebraService)));
            Assert.That(registrationInfos[1].Instance, Is.SameAs(zebra));
        }

        /// <summary> 点検索は登録値を返し、未登録型とnull入力を契約どおり処理する。 </summary>
        [Test]
        public void TryGetRegistrationInfo_RegisteredMissingAndNullTypes_UsesTryContract()
        {
            var instance = new AlphaService();
            Partitura.Register(instance, LifetimeEnum.Scene);

            bool found = Partitura.TryGetRegistrationInfo(
                typeof(AlphaService),
                out RegistrationInfo registrationInfo);
            bool missing = Partitura.TryGetRegistrationInfo(
                typeof(ZebraService),
                out RegistrationInfo missingInfo);

            Assert.That(found, Is.True);
            Assert.That(registrationInfo.Instance, Is.SameAs(instance));
            Assert.That(missing, Is.False);
            Assert.That(missingInfo, Is.EqualTo(default(RegistrationInfo)));
            Assert.Throws<ArgumentNullException>(() =>
                Partitura.TryGetRegistrationInfo(null, out _));
        }

        private sealed class AlphaService { }

        private sealed class ZebraService { }
    }
}
