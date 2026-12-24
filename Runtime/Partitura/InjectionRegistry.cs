using System;
using System.Collections.Generic;
using System.ComponentModel;

namespace SymphonyFramework.PartituraModule
{
    /// <summary>
    ///     コンパイル時に生成した注入処理を、型ごとに保持する。
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         **利用側のコードから直接呼ばない。** Source Generatorが、このアセンブリを参照する各アセンブリへ
    ///         登録コードを生成する。生成コードは利用側のアセンブリに入るため、公開型にしている。
    ///     </para>
    ///     <para>
    ///         登録の無い型は <see cref="Partitura" /> がリフレクションで処理する。登録の有無で結果は変わらない。
    ///     </para>
    ///     <para>
    ///         型に対応する静的な処理だけを持ち、実行中の状態を持たない。そのためPlay Modeの終了時にも消さず、
    ///         次の開始時に同じ内容で上書きする。
    ///     </para>
    /// </remarks>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public static class InjectionRegistry
    {
        #region 外部向けAPI

        /// <summary>
        ///     依存を解決して対象へ渡す処理を登録する。
        /// </summary>
        /// <param name="type"> 注入対象の実際の型。 </param>
        /// <param name="injector"> 注入処理。 </param>
        /// <exception cref="ArgumentNullException"> 引数がnullの場合。 </exception>
        public static void RegisterInjector(Type type, Action<IInjectable> injector)
        {
            if (type == null) { throw new ArgumentNullException(nameof(type)); }

            _injectors[type] = injector ?? throw new ArgumentNullException(nameof(injector));
        }

        /// <summary>
        ///     依存を解決してインスタンスを生成する処理を登録する。
        /// </summary>
        /// <param name="type"> 生成する型。 </param>
        /// <param name="factory"> 生成処理。 </param>
        /// <exception cref="ArgumentNullException"> 引数がnullの場合。 </exception>
        public static void RegisterFactory(Type type, Func<object> factory)
        {
            if (type == null) { throw new ArgumentNullException(nameof(type)); }

            _factories[type] = factory ?? throw new ArgumentNullException(nameof(factory));
        }

        /// <summary>
        ///     コンストラクタの必須の引数を、Partituraの登録から解決する。
        /// </summary>
        /// <typeparam name="T"> 引数の型。 </typeparam>
        /// <returns> 登録済みのインスタンス。 </returns>
        /// <exception cref="NotRegisteredException"> 登録が無い場合。 </exception>
        public static T Resolve<T>() =>
            Partitura.TryGet(typeof(T), out object instance)
                ? (T)instance
                : throw new NotRegisteredException(typeof(T));

        /// <summary>
        ///     既定値のあるコンストラクタの引数を、Partituraの登録から解決する。
        /// </summary>
        /// <typeparam name="T"> 引数の型。 </typeparam>
        /// <param name="defaultValue"> 登録が無い場合に使う既定値。 </param>
        /// <returns> 登録済みのインスタンス。登録が無ければ既定値。 </returns>
        public static T Resolve<T>(T defaultValue) =>
            Partitura.TryGet(typeof(T), out object instance) ? (T)instance : defaultValue;

        #endregion

        #region 内部処理

        private static readonly Dictionary<Type, Action<IInjectable>> _injectors = new();
        private static readonly Dictionary<Type, Func<object>> _factories = new();

        /// <summary>
        ///     登録済みの注入処理を取得する。
        /// </summary>
        internal static bool TryGetInjector(Type type, out Action<IInjectable> injector) =>
            _injectors.TryGetValue(type, out injector);

        /// <summary>
        ///     登録済みの生成処理を取得する。
        /// </summary>
        internal static bool TryGetFactory(Type type, out Func<object> factory) =>
            _factories.TryGetValue(type, out factory);

        /// <summary>
        ///     型の登録を取り除く。テストで登録の無い状態を作るために使う。
        /// </summary>
        internal static void Remove(Type type)
        {
            _injectors.Remove(type);
            _factories.Remove(type);
        }

        #endregion
    }
}
