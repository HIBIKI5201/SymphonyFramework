using System;
using System.Collections.Generic;

using NUnit.Framework;

using SymphonyFramework.PartituraModule;

using UnityEngine;
using UnityEngine.TestTools;

namespace SymphonyFramework.Tests
{
    /// <summary> PartituraViewModelの初期値、通知抑制、購読解除を検証する。 </summary>
    public sealed class PartituraViewModelTests
    {
        /// <summary> 購読者がいなくても、読み取った時点の登録一覧を返す。 </summary>
        [Test]
        public void Registrations_WithoutSubscriber_ReturnsCurrentItems()
        {
            var registry = new PartituraRegistry();
            registry.TryRegister(
                typeof(ServiceA),
                new ServiceA(),
                LifetimeEnum.Persistent,
                out _);
            var service = new PartituraService(registry, new FakeServiceHost());
            using var viewModel = CreateViewModel(registry, service);

            IReadOnlyList<PartituraViewItem> items = viewModel.Registrations;

            Assert.That(items, Has.Count.EqualTo(1));
            Assert.That(items[0].ServiceTypeName, Is.EqualTo(nameof(ServiceA)));
            Assert.That(items[0].Lifetime, Is.EqualTo(LifetimeEnum.Persistent));
        }

        /// <summary> 登録、解除、破棄のService eventで最新一覧を通知する。 </summary>
        [Test]
        public void ServiceStateChanged_Commands_NotifyLatestItems()
        {
            var registry = new PartituraRegistry();
            var service = new PartituraService(registry, new FakeServiceHost());
            using var viewModel = CreateViewModel(registry, service);
            var notifiedCounts = new List<int>();
            viewModel.OnRegistrationsChanged += items => notifiedCounts.Add(items.Count);

            service.Register(
                typeof(ServiceA),
                new ServiceA(),
                LifetimeEnum.Scene,
                disposeOnFailure: false);
            service.Unregister(typeof(ServiceA));
            service.Register(
                typeof(ServiceB),
                new ServiceB(),
                LifetimeEnum.Persistent,
                disposeOnFailure: false);
            service.Destroy(typeof(ServiceB));

            Assert.That(notifiedCounts, Is.EqualTo(new[] { 1, 0, 1, 0 }));
        }

        /// <summary> 重複登録失敗で状態が変わらない場合は再通知しない。 </summary>
        [Test]
        public void Register_DuplicateType_DoesNotNotifyAgain()
        {
            var registry = new PartituraRegistry();
            var service = new PartituraService(registry, new FakeServiceHost());
            using var viewModel = CreateViewModel(registry, service);
            int notificationCount = 0;
            viewModel.OnRegistrationsChanged += _ => notificationCount++;

            service.Register(
                typeof(ServiceA),
                new ServiceA(),
                LifetimeEnum.Scene,
                disposeOnFailure: false);
            service.Register(
                typeof(ServiceA),
                new ServiceA(),
                LifetimeEnum.Persistent,
                disposeOnFailure: false);

            Assert.That(notificationCount, Is.EqualTo(1));
        }

        /// <summary> Dispose後はService eventから切り離され、多重Disposeも無害になる。 </summary>
        [Test]
        public void Dispose_ServiceStateChanges_DoesNotNotifySubscribers()
        {
            var registry = new PartituraRegistry();
            var service = new PartituraService(registry, new FakeServiceHost());
            var viewModel = CreateViewModel(registry, service);
            int notificationCount = 0;
            viewModel.OnRegistrationsChanged += _ => notificationCount++;
            viewModel.Dispose();

            service.Register(
                typeof(ServiceA),
                new ServiceA(),
                LifetimeEnum.Scene,
                disposeOnFailure: false);

            Assert.That(notificationCount, Is.Zero);
            Assert.DoesNotThrow(viewModel.Dispose);
        }

        /// <summary> 購読した時点では通知せず、読み取れる一覧には現在の登録が入っている。 </summary>
        [Test]
        public void Subscribe_ExistingRegistration_DoesNotNotifyImmediately()
        {
            var registry = new PartituraRegistry();
            var service = new PartituraService(registry, new FakeServiceHost());
            using var viewModel = CreateViewModel(registry, service);
            service.Register(typeof(ServiceA), new ServiceA(), LifetimeEnum.Scene, disposeOnFailure: false);
            int notificationCount = 0;

            viewModel.OnRegistrationsChanged += _ => notificationCount++;

            Assert.That(notificationCount, Is.Zero);
            Assert.That(viewModel.Registrations, Has.Count.EqualTo(1));
        }

        /// <summary> 最後の購読を解除すると追従を止め、次に読み取ったときに最新の一覧を返す。 </summary>
        [Test]
        public void Unsubscribe_LastSubscriber_StopsTrackingUntilRead()
        {
            var registry = new PartituraRegistry();
            var service = new PartituraService(registry, new FakeServiceHost());
            using var viewModel = CreateViewModel(registry, service);
            int notificationCount = 0;
            Action<IReadOnlyList<PartituraViewItem>> handler = _ => notificationCount++;
            viewModel.OnRegistrationsChanged += handler;
            viewModel.OnRegistrationsChanged -= handler;

            service.Register(typeof(ServiceA), new ServiceA(), LifetimeEnum.Scene, disposeOnFailure: false);

            Assert.That(notificationCount, Is.Zero);
            Assert.That(viewModel.Registrations, Has.Count.EqualTo(1));
        }

        /// <summary> 購読者の例外は記録し、登録処理と他の購読者を止めない。 </summary>
        [Test]
        public void ServiceStateChanged_SubscriberThrows_NotifiesRest()
        {
            var registry = new PartituraRegistry();
            var service = new PartituraService(registry, new FakeServiceHost());
            using var viewModel = CreateViewModel(registry, service);
            int notificationCount = 0;
            viewModel.OnRegistrationsChanged += _ => throw new InvalidOperationException("view failure");
            viewModel.OnRegistrationsChanged += _ => notificationCount++;
            LogAssert.Expect(LogType.Exception, "InvalidOperationException: view failure");

            bool registered = service.Register(
                typeof(ServiceA),
                new ServiceA(),
                LifetimeEnum.Scene,
                disposeOnFailure: false);

            Assert.That(registered, Is.True);
            Assert.That(notificationCount, Is.EqualTo(1));
        }

        /// <summary>
        ///     検証対象のViewModelを、Presenterを介して組み立てる。
        /// </summary>
        /// <param name="registry"> 読み取り元のRegistry。 </param>
        /// <param name="service"> 状態変更元のService。 </param>
        /// <returns> 生成したViewModel。 </returns>
        private static PartituraViewModel CreateViewModel(
            PartituraRegistry registry,
            PartituraService service) =>
            new(new PartituraPresenter(service, new PartituraQuery(registry)));

        private sealed class FakeServiceHost : IHost
        {
            /// <inheritdoc />
            public void Attach(object instance) { }

            /// <inheritdoc />
            public void Detach(object instance) { }

            /// <inheritdoc />
            public bool DisposeInstance(object instance) => false;

            /// <inheritdoc />
            public bool IsAlive(object instance) => Partitura.IsAvailableInstance(instance);
        }

        private sealed class ServiceA { }

        private sealed class ServiceB { }
    }
}
