using System;

using NUnit.Framework;

using SymphonyFramework.PartituraModule;

namespace SymphonyFramework.Tests
{
    /// <summary> fake Hostを用いてPartituraの所有権と処理順を検証する。 </summary>
    public sealed class PartituraServiceTests
    {
        /// <summary> 通常登録の重複失敗では新しい候補を解放しない。 </summary>
        [Test]
        public void Register_DuplicateWithoutAutoDispose_DoesNotDisposeCandidate()
        {
            var registry = new PartituraRegistry();
            var host = new FakeServiceHost();
            var service = new PartituraService(registry, host);
            service.Register(
                typeof(ServiceA),
                new ServiceA(),
                LifetimeEnum.Scene,
                disposeOnFailure: false);

            bool registered = service.Register(
                typeof(ServiceA),
                new ServiceA(),
                LifetimeEnum.Scene,
                disposeOnFailure: false);

            Assert.That(registered, Is.False);
            Assert.That(host.DisposeCount, Is.Zero);
        }

        /// <summary> nullのpayloadは登録せずRegistryとHostを変更しない。 </summary>
        [Test]
        public void Register_NullInstance_ReturnsFalseWithoutStateChanges()
        {
            var registry = new PartituraRegistry();
            var host = new FakeServiceHost();
            var service = new PartituraService(registry, host);

            bool registered = service.Register(
                typeof(ServiceA),
                null,
                LifetimeEnum.Persistent,
                disposeOnFailure: true);

            Assert.That(registered, Is.False);
            Assert.That(registry.Contains(typeof(ServiceA)), Is.False);
            Assert.That(host.AttachCount, Is.Zero);
            Assert.That(host.DetachCount, Is.Zero);
            Assert.That(host.DisposeCount, Is.Zero);
        }

        /// <summary> 自動破棄登録の重複失敗では新しい候補を1回解放する。 </summary>
        [Test]
        public void Register_DuplicateWithAutoDispose_DisposesCandidateOnce()
        {
            var registry = new PartituraRegistry();
            var host = new FakeServiceHost();
            var service = new PartituraService(registry, host);
            var duplicate = new ServiceA();
            service.Register(
                typeof(ServiceA),
                new ServiceA(),
                LifetimeEnum.Scene,
                disposeOnFailure: false);

            bool registered = service.Register(
                typeof(ServiceA),
                duplicate,
                LifetimeEnum.Scene,
                disposeOnFailure: true);

            Assert.That(registered, Is.False);
            Assert.That(host.DisposeCount, Is.EqualTo(1));
            Assert.That(host.LastDisposedInstance, Is.SameAs(duplicate));
        }

        /// <summary> Persistent登録だけがHostへAttachを依頼する。 </summary>
        [Test]
        public void Register_PersistentAndScene_AttachesOnlyPersistent()
        {
            var registry = new PartituraRegistry();
            var host = new FakeServiceHost();
            var service = new PartituraService(registry, host);

            service.Register(
                typeof(ServiceA),
                new ServiceA(),
                LifetimeEnum.Persistent,
                disposeOnFailure: false);
            service.Register(
                typeof(ServiceB),
                new ServiceB(),
                LifetimeEnum.Scene,
                disposeOnFailure: false);

            Assert.That(host.AttachCount, Is.EqualTo(1));
        }

        /// <summary> 待機callbackからはHost接続済みの登録状態を観測できる。 </summary>
        [Test]
        public void Register_WaitingAction_InvokesAfterAttach()
        {
            var registry = new PartituraRegistry();
            var host = new FakeServiceHost();
            var service = new PartituraService(registry, host);
            bool wasAttached = false;
            service.RegisterWaitingAction<ServiceA>(
                () => wasAttached = host.AttachCount == 1);

            service.Register(
                typeof(ServiceA),
                new ServiceA(),
                LifetimeEnum.Persistent,
                disposeOnFailure: false);

            Assert.That(wasAttached, Is.True);
        }

        /// <summary> 登録解除ではDetachとRegistry除去だけを行いpayloadを解放しない。 </summary>
        [Test]
        public void Unregister_RegisteredType_DetachesWithoutDispose()
        {
            var registry = new PartituraRegistry();
            var host = new FakeServiceHost();
            var service = new PartituraService(registry, host);
            service.Register(
                typeof(ServiceA),
                new ServiceA(),
                LifetimeEnum.Persistent,
                disposeOnFailure: false);

            bool unregistered = service.Unregister(typeof(ServiceA));

            Assert.That(unregistered, Is.True);
            Assert.That(host.DetachCount, Is.EqualTo(1));
            Assert.That(host.DisposeCount, Is.Zero);
            Assert.That(registry.Contains(typeof(ServiceA)), Is.False);
        }

        /// <summary> 明示破棄ではpayloadを解放してRegistryから除去する。 </summary>
        [Test]
        public void Destroy_RegisteredType_DisposesAndRemoves()
        {
            var registry = new PartituraRegistry();
            var host = new FakeServiceHost();
            var service = new PartituraService(registry, host);
            service.Register(
                typeof(ServiceA),
                new ServiceA(),
                LifetimeEnum.Persistent,
                disposeOnFailure: false);

            bool destroyed = service.Destroy(typeof(ServiceA));

            Assert.That(destroyed, Is.True);
            Assert.That(host.DisposeCount, Is.EqualTo(1));
            Assert.That(host.DetachCount, Is.EqualTo(1));
            Assert.That(registry.Contains(typeof(ServiceA)), Is.False);
            Assert.That(
                host.OperationLog,
                Is.EqualTo("Attach,Detach,Dispose,"));
        }

        /// <summary> Service経由で2種類の待機callbackを個別に解除できる。 </summary>
        [Test]
        public void WaitingActions_UnregisteredThroughService_DoNotInvoke()
        {
            var registry = new PartituraRegistry();
            var host = new FakeServiceHost();
            var service = new PartituraService(registry, host);
            int parameterlessCount = 0;
            int payloadCount = 0;
            Action parameterlessAction = () => parameterlessCount++;
            Action<ServiceA> payloadAction = _ => payloadCount++;
            service.RegisterWaitingAction<ServiceA>(parameterlessAction);
            service.RegisterWaitingAction(payloadAction);

            service.UnregisterWaitingAction<ServiceA>(parameterlessAction);
            service.UnregisterWaitingAction(payloadAction);
            service.Register(
                typeof(ServiceA),
                new ServiceA(),
                LifetimeEnum.Scene,
                disposeOnFailure: false);

            Assert.That(parameterlessCount, Is.Zero);
            Assert.That(payloadCount, Is.Zero);
        }

        /// <summary> 成功した状態変更だけを論理更新1回につき1回通知する。 </summary>
        [Test]
        public void StateChanges_SuccessAndFailure_NotifiesExpectedCount()
        {
            var registry = new PartituraRegistry();
            var host = new FakeServiceHost();
            var service = new PartituraService(registry, host);
            int notificationCount = 0;
            service.OnStateChanged += () => notificationCount++;

            service.Register(
                typeof(ServiceA),
                new ServiceA(),
                LifetimeEnum.Scene,
                disposeOnFailure: false);
            service.Register(
                typeof(ServiceA),
                new ServiceA(),
                LifetimeEnum.Scene,
                disposeOnFailure: false);
            service.Unregister(typeof(ServiceB));
            service.Unregister(typeof(ServiceA));

            Assert.That(notificationCount, Is.EqualTo(2));
        }

        /// <summary> Attach失敗時はRegistryをrollbackして通常候補を解放しない。 </summary>
        [Test]
        public void Register_AttachThrowsWithoutAutoDispose_RollsBackWithoutDispose()
        {
            var registry = new PartituraRegistry();
            var host = new FakeServiceHost { ThrowOnAttach = true };
            var service = new PartituraService(registry, host);

            Assert.Throws<InvalidOperationException>(() => service.Register(
                typeof(ServiceA),
                new ServiceA(),
                LifetimeEnum.Persistent,
                disposeOnFailure: false));

            Assert.That(registry.Contains(typeof(ServiceA)), Is.False);
            Assert.That(host.DisposeCount, Is.Zero);
        }

        /// <summary> Attach失敗時はRegistryをrollbackして自動破棄候補を解放する。 </summary>
        [Test]
        public void Register_AttachThrowsWithAutoDispose_RollsBackAndDisposes()
        {
            var registry = new PartituraRegistry();
            var host = new FakeServiceHost { ThrowOnAttach = true };
            var service = new PartituraService(registry, host);

            Assert.Throws<InvalidOperationException>(() => service.Register(
                typeof(ServiceA),
                new ServiceA(),
                LifetimeEnum.Persistent,
                disposeOnFailure: true));

            Assert.That(registry.Contains(typeof(ServiceA)), Is.False);
            Assert.That(host.DisposeCount, Is.EqualTo(1));
        }

        /// <summary> 破棄済みの登録が残っている型は、新しい候補で登録し直せる。 </summary>
        [Test]
        public void Register_ExistingInstanceIsDead_ReplacesRegistration()
        {
            var registry = new PartituraRegistry();
            var host = new FakeServiceHost();
            var service = new PartituraService(registry, host);
            var dead = new ServiceA();
            var replacement = new ServiceA();
            service.Register(typeof(ServiceA), dead, LifetimeEnum.Scene, disposeOnFailure: false);
            host.DeadInstance = dead;

            bool registered = service.Register(
                typeof(ServiceA),
                replacement,
                LifetimeEnum.Scene,
                disposeOnFailure: false);

            Assert.That(registered, Is.True);
            Assert.That(registry.TryGet(typeof(ServiceA), out RegistrationEntity entity), Is.True);
            Assert.That(entity.Instance, Is.SameAs(replacement));
        }

        /// <summary> 破棄済みの候補は登録しない。 </summary>
        [Test]
        public void Register_DeadCandidate_ReturnsFalse()
        {
            var registry = new PartituraRegistry();
            var dead = new ServiceA();
            var service = new PartituraService(registry, new FakeServiceHost { DeadInstance = dead });

            Assert.That(
                service.Register(typeof(ServiceA), dead, LifetimeEnum.Scene, disposeOnFailure: false),
                Is.False);
            Assert.That(registry.Contains(typeof(ServiceA)), Is.False);
        }

        /// <summary> 掃除は破棄済みの登録だけを除去し、通知を1回にまとめる。 </summary>
        [Test]
        public void RemoveDeadRegistrations_MixedEntries_RemovesOnlyDead()
        {
            var registry = new PartituraRegistry();
            var host = new FakeServiceHost();
            var service = new PartituraService(registry, host);
            var dead = new ServiceA();
            service.Register(typeof(ServiceA), dead, LifetimeEnum.Scene, disposeOnFailure: false);
            service.Register(typeof(ServiceB), new ServiceB(), LifetimeEnum.Scene, disposeOnFailure: false);
            host.DeadInstance = dead;
            int notificationCount = 0;
            service.OnStateChanged += () => notificationCount++;

            Assert.That(service.RemoveDeadRegistrations(), Is.EqualTo(1));
            Assert.That(service.RemoveDeadRegistrations(), Is.Zero);

            Assert.That(registry.Contains(typeof(ServiceA)), Is.False);
            Assert.That(registry.Contains(typeof(ServiceB)), Is.True);
            Assert.That(notificationCount, Is.EqualTo(1));
        }

        /// <summary> 解放処理の中から同じ型を破棄しても、二重に解放しない。 </summary>
        [Test]
        public void Destroy_ReentrantFromDispose_DisposesOnce()
        {
            var registry = new PartituraRegistry();
            var host = new FakeServiceHost();
            var service = new PartituraService(registry, host);
            service.Register(typeof(ServiceA), new ServiceA(), LifetimeEnum.Scene, disposeOnFailure: false);
            bool? reentrantResult = null;
            host.OnDispose = () => reentrantResult = service.Destroy(typeof(ServiceA));

            Assert.That(service.Destroy(typeof(ServiceA)), Is.True);

            Assert.That(reentrantResult, Is.False);
            Assert.That(host.DisposeCount, Is.EqualTo(1));
        }

        /// <summary> 解放処理が失敗しても、登録を残さず変更を通知する。 </summary>
        [Test]
        public void Destroy_DisposeThrows_RemovesAndNotifies()
        {
            var registry = new PartituraRegistry();
            var host = new FakeServiceHost
            {
                OnDispose = () => throw new InvalidOperationException("Dispose failed."),
            };
            var service = new PartituraService(registry, host);
            service.Register(typeof(ServiceA), new ServiceA(), LifetimeEnum.Scene, disposeOnFailure: false);
            int notificationCount = 0;
            service.OnStateChanged += () => notificationCount++;

            Assert.Throws<InvalidOperationException>(() => service.Destroy(typeof(ServiceA)));

            Assert.That(registry.Contains(typeof(ServiceA)), Is.False);
            Assert.That(notificationCount, Is.EqualTo(1));
        }

        private sealed class FakeServiceHost : IHost
        {
            internal int AttachCount { get; private set; }
            internal int DetachCount { get; private set; }
            internal int DisposeCount { get; private set; }
            internal object LastDisposedInstance { get; private set; }
            internal bool ThrowOnAttach { get; set; }
            internal object DeadInstance { get; set; }
            internal Action OnDispose { get; set; }
            internal string OperationLog { get; private set; } = string.Empty;

            /// <inheritdoc />
            public void Attach(object instance)
            {
                AttachCount++;
                OperationLog += "Attach,";
                if (ThrowOnAttach)
                {
                    throw new InvalidOperationException("Attach failed.");
                }
            }

            /// <inheritdoc />
            public void Detach(object instance)
            {
                DetachCount++;
                OperationLog += "Detach,";
            }

            /// <inheritdoc />
            public bool DisposeInstance(object instance)
            {
                DisposeCount++;
                OperationLog += "Dispose,";
                LastDisposedInstance = instance;
                OnDispose?.Invoke();
                return true;
            }

            /// <inheritdoc />
            public bool IsAlive(object instance) =>
                instance != null && !ReferenceEquals(instance, DeadInstance);
        }

        private sealed class ServiceA { }

        private sealed class ServiceB { }
    }
}
