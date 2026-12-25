using System.IO;

using SymphonyFramework.Core;

using NUnit.Framework;

namespace SymphonyFramework.Tests
{
    /// <summary>
    ///     各サブシステムがサービス名のフォルダ（<c>Runtime/Partitura/</c>、<c>Runtime/Fermata/</c> など）にある契約を検証する。
    /// </summary>
    /// <remarks>
    ///     フォルダ名の変更は、移動漏れや旧名の再作成に気づきにくい。
    ///     旧置き場の <c>Runtime/Service/</c>、<c>Runtime/Services/</c>、<c>Runtime/Scenes/</c> などが復活していないことも併せて見る。
    /// </remarks>
    public sealed class RuntimeFolderLayoutTests
    {
        /// <summary> 旧置き場の Runtime/Service/ と Runtime/Scenes/ は残っていない。 </summary>
        [Test]
        public void RuntimeService_OldFolder_DoesNotExist()
        {
            string runtime = Path.Combine(EditorConstant.FRAMEWORK_PATH, "Runtime");

            Assert.That(
                Directory.Exists(Path.Combine(runtime, "Service")),
                Is.False,
                "Runtime/Service/ の各サブシステムはサービス名のフォルダへ移しました（7.0.0、#225）。");
            Assert.That(
                Directory.Exists(Path.Combine(runtime, "Scenes")),
                Is.False,
                "Runtime/Scenes/ は Runtime/Attacca/ と Runtime/Suite/ へ分離しました（7.0.0）。");
        }

        /// <summary> Fermata と IPausable は Runtime/Fermata/ にあり、旧置き場 Runtime/Pause/ には残っていない。 </summary>
        [Test]
        public void Fermata_LivesInRuntimeFermata()
        {
            string runtime = Path.Combine(EditorConstant.FRAMEWORK_PATH, "Runtime");
            string fermata = Path.Combine(runtime, "Fermata");

            Assert.That(File.Exists(Path.Combine(fermata, "Fermata.cs")), Is.True, "Fermata.cs が Runtime/Fermata/ にありません。");
            Assert.That(File.Exists(Path.Combine(fermata, "IPausable.cs")), Is.True, "IPausable.cs が Runtime/Fermata/ にありません。");
            Assert.That(Directory.Exists(Path.Combine(runtime, "Pause")), Is.False, "Runtime/Pause/ は Runtime/Fermata/ へ移しました（7.0.0）。");
        }

        /// <summary> Partitura は Runtime/Partitura/ にあり、旧置き場には残っていない。 </summary>
        [Test]
        public void Partitura_LivesInRuntimePartitura()
        {
            string runtime = Path.Combine(EditorConstant.FRAMEWORK_PATH, "Runtime");

            Assert.That(
                File.Exists(Path.Combine(runtime, "Partitura", "Partitura.cs")),
                Is.True,
                "Partitura.cs が Runtime/Partitura/ にありません。");
            Assert.That(
                Directory.Exists(Path.Combine(runtime, "Services")),
                Is.False,
                "Runtime/Services/ は Runtime/Partitura/ へ移しました（7.0.0）。");
            Assert.That(
                Directory.Exists(Path.Combine(runtime, "Service", "ServiceLocator")),
                Is.False,
                "Runtime/Service/ServiceLocator/ は Runtime/Partitura/ へ移しました（7.0.0、#225）。");
        }

        /// <summary> Attacca と Suite は Runtime/Attacca/ と Runtime/Suite/ にあり、旧置き場には残っていない。 </summary>
        [Test]
        public void AttaccaAndSuite_LiveInOwnRuntimeFolders()
        {
            string runtime = Path.Combine(EditorConstant.FRAMEWORK_PATH, "Runtime");

            Assert.That(
                File.Exists(Path.Combine(runtime, "Attacca", "Attacca.cs")),
                Is.True,
                "Attacca.cs が Runtime/Attacca/ にありません。");
            Assert.That(
                File.Exists(Path.Combine(runtime, "Suite", "SuiteAsset.cs")),
                Is.True,
                "SuiteAsset.cs が Runtime/Suite/ にありません。");
            Assert.That(
                Directory.Exists(Path.Combine(runtime, "Service", "SceneLoader")),
                Is.False,
                "Runtime/Service/SceneLoader/ は Runtime/Attacca/ へ移しました（7.0.0、#232）。");
            Assert.That(
                Directory.Exists(Path.Combine(runtime, "Service", "SceneBlock")),
                Is.False,
                "Runtime/Service/SceneBlock/ は Runtime/Suite/ へ移しました（7.0.0、#232）。");
        }

        /// <summary> Manuscript と Sonority は Runtime/Manuscript/ と Runtime/Sonority/ にあり、旧置き場には残っていない。 </summary>
        [Test]
        public void ManuscriptAndSonority_LiveInOwnRuntimeFolders()
        {
            string runtime = Path.Combine(EditorConstant.FRAMEWORK_PATH, "Runtime");

            Assert.That(
                File.Exists(Path.Combine(runtime, "Manuscript", "Manuscript.cs")),
                Is.True,
                "Manuscript.cs が Runtime/Manuscript/ にありません。");
            Assert.That(
                File.Exists(Path.Combine(runtime, "Sonority", "Sonority.cs")),
                Is.True,
                "Sonority.cs が Runtime/Sonority/ にありません。");
            Assert.That(
                Directory.Exists(Path.Combine(runtime, "SaveData")),
                Is.False,
                "Runtime/SaveData/ は Runtime/Manuscript/ へ移しました（7.0.0）。");
            Assert.That(
                Directory.Exists(Path.Combine(runtime, "Audio")),
                Is.False,
                "Runtime/Audio/ は Runtime/Sonority/ へ移しました（7.0.0）。");
            Assert.That(
                Directory.Exists(Path.Combine(runtime, "Service", "SaveSystem")),
                Is.False,
                "Runtime/Service/SaveSystem/ は Runtime/Manuscript/ へ移しました（7.0.0、#225）。");
            Assert.That(
                Directory.Exists(Path.Combine(runtime, "Service", "Audio")),
                Is.False,
                "Runtime/Service/Audio/ は Runtime/Sonority/ へ移しました（7.0.0、#225）。");
        }

        /// <summary> 旧名の Runtime/System/ は残っていない。 </summary>
        [Test]
        public void RuntimeSystem_OldFolderName_DoesNotExist()
        {
            Assert.That(
                Directory.Exists(Path.Combine(EditorConstant.FRAMEWORK_PATH, "Runtime", "System")),
                Is.False,
                "Runtime/System/ は使いません（Issue #106、7.0.0 #225）。");
        }

        /// <summary> Orchestrator は Runtime/Composition/ にあり、旧置き場 Runtime/Orchestrator/ は残っていない。 </summary>
        [Test]
        public void Orchestrator_LivesInRuntimeComposition()
        {
            string runtime = Path.Combine(EditorConstant.FRAMEWORK_PATH, "Runtime");

            Assert.That(
                File.Exists(Path.Combine(runtime, "Composition", "Internal", "Orchestrator.cs")),
                Is.True,
                "Orchestrator.cs が Runtime/Composition/Internal/ にありません。");
            Assert.That(
                Directory.Exists(Path.Combine(runtime, "Orchestrator")),
                Is.False,
                "Runtime/Orchestrator/ は Runtime/Composition/ へ移しました（7.0.0）。");
        }
    }
}
