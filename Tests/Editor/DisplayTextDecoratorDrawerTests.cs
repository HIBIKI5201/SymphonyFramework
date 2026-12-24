using System.Reflection;

using NUnit.Framework;

using SymphonyFramework.Editor;

using UnityEngine;

namespace SymphonyFramework.Tests
{
    /// <summary> DisplayTextDecoratorDrawerが、描画しない環境でも生成できる契約を検証する。 </summary>
    public sealed class DisplayTextDecoratorDrawerTests
    {
        /// <summary>
        ///     生成しただけではGUIStyleを作らない。
        /// </summary>
        /// <remarks>
        ///     検索インデックスのワーカーはGUIスキンを読み込まずにDrawerを生成する。
        ///     その環境はテストで再現できないため、生成時にEditorStylesへ触れていないことを
        ///     GUIStyleが未生成であることで確かめる。
        /// </remarks>
        [Test]
        public void Constructor_WithoutDrawing_DoesNotCreateStyle()
        {
            FieldInfo field = typeof(DisplayTextDecoratorDrawer).GetField(
                "_style",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, "GUIStyleの保持先が見つかりません。");
            Assert.That(field.FieldType, Is.EqualTo(typeof(GUIStyle)));

            DisplayTextDecoratorDrawer drawer = new();

            Assert.That(field.GetValue(drawer), Is.Null);
        }
    }
}
