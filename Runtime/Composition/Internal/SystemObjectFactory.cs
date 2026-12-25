using System;

using SymphonyFramework.Core;

using UnityEngine;

namespace SymphonyFramework.Composition
{
    /// <summary>
    ///     システムオブジェクトを、永続オブジェクトの子として生成する。
    /// </summary>
    /// <remarks>
    ///     シーン遷移での保持と破棄は親のルートが担う。ルートを破棄すれば、生成物も一緒に破棄される。
    /// </remarks>
    internal sealed class SystemObjectFactory : ISystemObjectFactory
    {
        #region 外部向けAPI

        /// <summary>
        ///     生成物の親を指定して生成する。
        /// </summary>
        /// <param name="root"> シーン遷移をまたいで保持されるルート。 </param>
        /// <exception cref="ArgumentNullException"> <paramref name="root"/>がnullか破棄済みの場合。 </exception>
        internal SystemObjectFactory(Transform root)
        {
            if (!root) { throw new ArgumentNullException(nameof(root)); }

            _root = root;
        }

        /// <inheritdoc />
        public GameObject CreateObject(string name)
        {
            GameObject gameObject = new(name);
            gameObject.transform.SetParent(_root, false);
            return gameObject;
        }

        /// <inheritdoc />
        public T CreateComponent<T>(string name) where T : Component =>
            CreateObject(name).AddComponent<T>();

        #endregion

        #region 内部処理

        private readonly Transform _root;

        #endregion
    }
}
