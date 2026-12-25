using System;
using System.Text.RegularExpressions;

using NUnit.Framework;

using SymphonyFramework.Debugger;

using UnityEngine;
using UnityEngine.TestTools;

namespace SymphonyFramework.Tests
{
    /// <summary> DebugHUDViewModelの差分通知と破棄契約を検証する。 </summary>
    public sealed class DebugHUDViewModelTests
    {
        private HUDViewModel _viewModel;

        /// <summary> 各テスト用ViewModelを生成する。 </summary>
        [SetUp]
        public void SetUp() => _viewModel = new HUDViewModel();

        /// <summary> ViewModelを破棄する。 </summary>
        [TearDown]
        public void TearDown() => _viewModel?.Dispose();

        /// <summary> 異なるDtoでは値を更新し、購読者へ1回通知する。 </summary>
        [Test]
        public void SetState_ChangedDto_UpdatesStateAndNotifiesOnce()
        {
            HUDDto state = new(true, true, false, 0);
            int notifiedCount = 0;
            HUDDto received = default;
            _viewModel.OnStateChanged += value =>
            {
                notifiedCount++;
                received = value;
            };

            _viewModel.SetState(state);

            Assert.That(notifiedCount, Is.EqualTo(1));
            Assert.That(received, Is.EqualTo(state));
            Assert.That(_viewModel.State, Is.EqualTo(state));
        }

        /// <summary> 同値Dtoでは重複通知しない。 </summary>
        [Test]
        public void SetState_EquivalentDto_DoesNotNotifyAgain()
        {
            HUDDto state = new(true, true, false, 2);
            _viewModel.SetState(state);
            int notifiedCount = 0;
            _viewModel.OnStateChanged += _ => notifiedCount++;

            _viewModel.SetState(state);

            Assert.That(notifiedCount, Is.Zero);
        }

        /// <summary> 購読者の例外は記録し、更新した側へ伝播させない。 </summary>
        [Test]
        public void SetState_ObserverThrows_LogsAndKeepsState()
        {
            HUDDto state = new(true, true, true, 0);
            _viewModel.OnStateChanged += _ => throw new InvalidOperationException("observer");
            LogAssert.Expect(LogType.Exception, new Regex("observer"));

            Assert.DoesNotThrow(() => _viewModel.SetState(state));

            Assert.That(_viewModel.State, Is.EqualTo(state));
        }

        /// <summary> 破棄後は通知せず、更新を拒否する。多重破棄は無害である。 </summary>
        [Test]
        public void Dispose_AfterSubscription_StopsNotifications()
        {
            int notifiedCount = 0;
            _viewModel.OnStateChanged += _ => notifiedCount++;
            _viewModel.Dispose();
            _viewModel.Dispose();

            Assert.Throws<ObjectDisposedException>(() =>
                _viewModel.SetState(new HUDDto(true, true, true, 1)));
            Assert.That(notifiedCount, Is.Zero);
        }
    }
}
