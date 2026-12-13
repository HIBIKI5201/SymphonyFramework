using NUnit.Framework;

using SymphonyFramework.Utility;

using UnityEngine;

namespace SymphonyFramework.Tests
{
    /// <summary>
    ///     Unity オブジェクトの識別子ユーティリティを検証する。
    /// </summary>
    public sealed class ObjectIdUtilTests
    {
        /// <summary>
        ///     同じオブジェクトには同じ値、別のオブジェクトには別の値を返す。
        /// </summary>
        [Test]
        public void GetObjectId_SameObjectEqual_DifferentObjectsDiffer()
        {
            ScriptableObject first = ScriptableObject.CreateInstance<ScriptableObject>();
            ScriptableObject second = ScriptableObject.CreateInstance<ScriptableObject>();
            try
            {
                Assert.That(first.GetObjectId(), Is.EqualTo(first.GetObjectId()));
                Assert.That(first.GetObjectId(), Is.Not.EqualTo(second.GetObjectId()));
                Assert.That(first.GetObjectId(), Is.Not.EqualTo(0UL));
            }
            finally
            {
                Object.DestroyImmediate(first);
                Object.DestroyImmediate(second);
            }
        }

        /// <summary>
        ///     参照がない場合は 0 を返す。
        /// </summary>
        [Test]
        public void GetObjectId_Null_ReturnsZero()
        {
            ScriptableObject missing = null;

            Assert.That(missing.GetObjectId(), Is.EqualTo(0UL));
        }
    }
}
