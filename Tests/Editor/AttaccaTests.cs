using System;
using System.Threading.Tasks;

using NUnit.Framework;

using SymphonyFramework.AttaccaModule;
using SymphonyFramework.Exceptions;
using SymphonyFramework.SuiteModule;

using UnityEngine;

namespace SymphonyFramework.Tests
{
    /// <summary>
    ///     AttaccaがSuiteの保持中シーンを単体アンロードから守る契約を検証する。
    /// </summary>
    public sealed class AttaccaTests
    {
        /// <summary>
        ///     Suiteが保持中のシーンは、何もアンロードせず失敗として返す。
        /// </summary>
        [Test]
        public async Task UnloadAsync_SceneHeldBySuite_ReturnsFalse()
        {
            Attacca.Initialize();
            Attacca.CurrentSuiteRegistry.AddHolder("Field", "Town");

            Awaitable<bool> unload = Attacca.UnloadAsync("Field");

            Assert.That(await unload, Is.False);
        }

        /// <summary>
        ///     複数指定に保持中のシーンが1つでも含まれる場合は、どれもアンロードしない。
        /// </summary>
        [Test]
        public async Task UnloadAsync_ScenesContainHeldScene_ReturnsFalse()
        {
            Attacca.Initialize();
            Attacca.CurrentSuiteRegistry.AddHolder("Field", "Town");

            Awaitable<bool> unload = Attacca.UnloadAsync(new[] { "Title", "Field" });

            Assert.That(await unload, Is.False);
        }

        /// <summary>
        ///     Suiteが保持中のシーンからの切り替えは、何も始めず失敗として返す。
        /// </summary>
        [Test]
        public async Task CrossLoadAsync_PreviousHeldBySuite_ReturnsFalse()
        {
            Attacca.Initialize();
            Attacca.CurrentSuiteRegistry.AddHolder("Field", "Town");

            Awaitable<bool> crossLoad = Attacca.CrossLoadAsync("Field", "Title");

            Assert.That(await crossLoad, Is.False);
        }

        /// <summary>
        ///     未初期化のStrettoと、同じシーンへの切り替えを、処理の開始前に拒否する。
        /// </summary>
        [Test]
        public void CrossLoadAsync_InvalidArguments_Throws()
        {
            Attacca.Initialize();

            Assert.Throws<ArgumentException>(() => Attacca.CrossLoadAsync(default(Stretto)));
            Assert.Throws<ArgumentException>(() => Attacca.CrossLoadAsync("Title", "Title"));
            Assert.Throws<ArgumentException>(() => Attacca.CrossLoadAsync(null, "Title"));
        }

        /// <summary>
        ///     段階を分けられない順序を、処理の開始前に拒否する。
        /// </summary>
        /// <param name="order"> 検証する順序。 </param>
        [TestCase(CrossLoadOrderEnum.UnloadFirst)]
        [TestCase(CrossLoadOrderEnum.Parallel)]
        public void PrepareCrossLoadAsync_OrderWithoutStages_Throws(CrossLoadOrderEnum order)
        {
            Attacca.Initialize();

            Assert.Throws<ArgumentException>(() => Attacca.PrepareCrossLoadAsync(
                new Stretto(new Movimento("Title"), new Movimento("Field"), order)));
        }

        /// <summary>
        ///     切り替えが無い間は、状態を取得できない。
        /// </summary>
        [Test]
        public void TryGetStrettoInfo_NotRunning_ReturnsFalse()
        {
            Attacca.Initialize();

            Assert.That(Attacca.TryGetStrettoInfo(out _), Is.False);
        }

        /// <summary>
        ///     未初期化のAttaccaでは切り替えられない。
        /// </summary>
        [Test]
        public void CrossLoadAsync_NotInitialized_Throws()
        {
            Assert.Throws<NotInitializedException>(() => Attacca.CrossLoadAsync("Title", "Field"));
        }

        /// <summary>
        ///     ResetRuntimeStateはSuiteの保持情報も破棄し、次回Play Modeへ持ち越さない。
        /// </summary>
        [Test]
        public void ResetRuntimeState_ClearsSuiteHolders()
        {
            Attacca.Initialize();
            SuiteRegistry previous = Attacca.CurrentSuiteRegistry;
            previous.AddHolder("Field", "Town");

            Attacca.ResetRuntimeState();
            Assert.That(previous.IsHeldByAnyBlock("Field"), Is.False);
            Assert.That(Attacca.CurrentSuiteRegistry, Is.Null);

            Attacca.Initialize();
            Assert.That(Attacca.CurrentSuiteRegistry.IsHeldByAnyBlock("Field"), Is.False);
        }

        /// <summary>
        ///     テストごとに未初期化の状態から始める。
        /// </summary>
        [SetUp]
        public void SetUp()
        {
            Attacca.ResetRuntimeState();
        }

        /// <summary>
        ///     テストで初期化した状態を残さない。
        /// </summary>
        [TearDown]
        public void TearDown()
        {
            Attacca.ResetRuntimeState();
        }
    }
}
