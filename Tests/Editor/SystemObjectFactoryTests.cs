using System;

using NUnit.Framework;

using SymphonyFramework.Composition;

using UnityEngine;

namespace SymphonyFramework.Tests
{
    /// <summary> システムオブジェクトの親子関係を検証する。 </summary>
    public sealed class SystemObjectFactoryTests
    {
        private GameObject _root;

        /// <summary> 生成物の親を用意する。 </summary>
        [SetUp]
        public void SetUp() => _root = new GameObject("Root");

        /// <summary> 親を破棄する。 </summary>
        [TearDown]
        public void TearDown()
        {
            if (_root) { UnityEngine.Object.DestroyImmediate(_root); }
        }

        /// <summary> 生成物はルートの子になり、ルートと一緒に破棄される。 </summary>
        [Test]
        public void CreateObject_RootDestroyed_DestroysCreatedObjects()
        {
            SystemObjectFactory factory = new(_root.transform);

            GameObject created = factory.CreateObject("Object");
            AudioSource component = factory.CreateComponent<AudioSource>("Component");

            Assert.That(created.name, Is.EqualTo("Object"));
            Assert.That(created.transform.parent, Is.EqualTo(_root.transform));
            Assert.That(component.transform.parent, Is.EqualTo(_root.transform));

            UnityEngine.Object.DestroyImmediate(_root);

            Assert.That(created == null, Is.True);
            Assert.That(component == null, Is.True);
        }

        /// <summary> 親の無いFactoryは作れない。 </summary>
        [Test]
        public void Constructor_NullRoot_Throws()
        {
            Assert.That(() => new SystemObjectFactory(null), Throws.TypeOf<ArgumentNullException>());
        }
    }
}
