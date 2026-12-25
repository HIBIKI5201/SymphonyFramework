using System;
using System.Collections.Generic;

using NUnit.Framework;

using SymphonyFramework.SonorityModule;

namespace SymphonyFramework.Tests
{
    /// <summary>
    ///     差し替えた出力先へ、再生・停止・音量変更が正しく渡ることを検証する。
    /// </summary>
    public sealed class IAudioOutputPortTests
    {
        private FakeOutput _output;
        private SonorityService _service;

        /// <summary> 呼び出しを記録する出力先でServiceを構築する。 </summary>
        [SetUp]
        public void SetUp()
        {
            _output = new FakeOutput();
            _service = new SonorityService(_output);
        }

        /// <summary> 再生ごとに違うハンドルを発行し、1つだけを止められる。 </summary>
        [Test]
        public void TryPlay_Twice_IssuesDistinctHandles()
        {
            SoundRequest request = new("SE", "Jump");

            Assert.That(_service.TryPlay(request, out SoundHandle first), Is.True);
            Assert.That(_service.TryPlay(request, out SoundHandle second), Is.True);
            _service.Stop(first);

            Assert.That(second, Is.Not.EqualTo(first));
            Assert.That(_service.IsPlaying(first), Is.False);
            Assert.That(_service.IsPlaying(second), Is.True);
        }

        /// <summary> 出力先が鳴らせない場合は、無効なハンドルを返す。 </summary>
        [Test]
        public void TryPlay_OutputRejects_ReturnsInvalidHandle()
        {
            _output.CanPlay = false;

            Assert.That(_service.TryPlay(new SoundRequest("SE", "Jump"), out SoundHandle handle), Is.False);
            Assert.That(handle.IsValid, Is.False);
        }

        /// <summary> 名前を持たない既定値の指定を拒否する。 </summary>
        [Test]
        public void TryPlay_DefaultRequest_Throws()
        {
            Assert.Throws<ArgumentException>(() => _service.TryPlay(default, out _));
        }

        /// <summary> 無効なハンドルの操作は、出力先へ渡さない。 </summary>
        [Test]
        public void Stop_InvalidHandle_DoesNotReachOutput()
        {
            _service.Stop(default);

            Assert.That(_service.IsPlaying(default), Is.False);
            Assert.That(_output.StopCount, Is.Zero);
        }

        /// <summary> 差し替えると前の出力先を解放し、以後は新しい出力先へ渡す。 </summary>
        [Test]
        public void ReplaceOutput_ReleasesPreviousAndUsesNew()
        {
            FakeOutput replacement = new();

            _service.ReplaceOutput(replacement);
            _service.SetVolumeRatio("BGM", 0.5f);

            Assert.That(_output.ReleaseCount, Is.EqualTo(1));
            Assert.That(_output.Volumes, Is.Empty);
            Assert.That(replacement.Volumes["BGM"], Is.EqualTo(0.5f));
        }

        /// <summary> 使用中の出力先を渡しても解放しない。 </summary>
        [Test]
        public void ReplaceOutput_SameInstance_DoesNotRelease()
        {
            _service.ReplaceOutput(_output);

            Assert.That(_output.ReleaseCount, Is.Zero);
        }

        /// <summary> 呼び出しを記録する出力先。 </summary>
        private sealed class FakeOutput : IAudioOutputPort
        {
            private readonly HashSet<SoundHandle> _playing = new();

            public bool CanPlay { get; set; } = true;

            public int StopCount { get; private set; }

            public int ReleaseCount { get; private set; }

            public Dictionary<string, float> Volumes { get; } = new();

            public bool TryPlay(SoundHandle handle, SoundRequest request) => CanPlay && _playing.Add(handle);

            public void Stop(SoundHandle handle)
            {
                StopCount++;
                _playing.Remove(handle);
            }

            public bool IsPlaying(SoundHandle handle) => _playing.Contains(handle);

            public void SetVolume(string groupName, float ratio) => Volumes[groupName] = ratio;

            public void Release() => ReleaseCount++;
        }
    }
}
