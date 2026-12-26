using System;

using SymphonyFramework.Core;
using SymphonyFramework.Debugger;

using Logger = SymphonyFramework.Debugger.Logger;

namespace SymphonyFramework.PartituraModule
{
    /// <summary>
    ///     アプリケーションで共有するサービスの登録と取得を管理する。
    /// </summary>
    /// <remarks>
    ///     Component、interface、通常のクラスを登録でき、Scene登録ではシーン階層を維持する。
    /// </remarks>
    public static partial class Partitura
    {
        #region 外部向けAPI

        /// <summary>
        ///     指定されたインスタンスをPartituraに登録する。
        /// </summary>
        /// <typeparam name="T"> 登録するインスタンスの型。 </typeparam>
        /// <param name="instance"> 登録するインスタンス。 </param>
        /// <param name="type"> PersistentまたはSceneの登録方式。 </param>
        public static bool Register<T>(T instance, LifetimeEnum type = DEFAULT_LIFETIME) where T : class
        {
            return Register(typeof(T), instance, type);
        }

        /// <summary>
        ///     指定されたインスタンスをPartituraに登録する。
        /// </summary>
        /// <param name="type"> 登録時のキーとして使用する実行時型。 </param>
        /// <param name="instance"> 登録するインスタンス。 </param>
        /// <param name="lifetime"> PersistentまたはSceneの登録方式。 </param>
        public static bool Register(Type type, object instance, LifetimeEnum lifetime = DEFAULT_LIFETIME)
        {
            return RegisterCore(
                type,
                instance,
                lifetime,
                disposeOnFailure: false);
        }

        /// <summary>
        ///     指定されたインスタンスを登録する。
        /// </summary>
        /// <typeparam name="T"> 登録するインスタンスの型。 </typeparam>
        /// <param name="instance"> 登録するインスタンス。 </param>
        /// <param name="type"> PersistentまたはSceneの登録方式。 </param>
        /// <returns> 登録できた場合はtrue。 </returns>
        /// <remarks> 型重複で登録に失敗した場合は候補を自動解放する。 </remarks>
        public static bool RegisterWithAutoDispose<T>(
            T instance,
            LifetimeEnum type = DEFAULT_LIFETIME)
            where T : class
        {
            return RegisterWithAutoDispose(
                typeof(T),
                instance,
                type);
        }

        /// <summary>
        ///     指定されたインスタンスを登録する。
        /// </summary>
        /// <param name="type"> 登録時のキーとして使用する実行時型。 </param>
        /// <param name="instance"> 登録するインスタンス。 </param>
        /// <param name="lifetime"> PersistentまたはSceneの登録方式。 </param>
        /// <returns> 登録できた場合はtrue。 </returns>
        /// <remarks> 型重複で登録に失敗した場合は候補を自動解放する。 </remarks>
        public static bool RegisterWithAutoDispose(
            Type type,
            object instance,
            LifetimeEnum lifetime = DEFAULT_LIFETIME)
        {
            return RegisterCore(
                type,
                instance,
                lifetime,
                disposeOnFailure: true);
        }

        /// <summary>
        ///     指定したインスタンスをPartituraから登録解除する。
        /// </summary>
        /// <typeparam name="T"> 登録解除するインスタンスの型。 </typeparam>
        /// <param name="instance"> 現在の登録と同一か確認するインスタンス。 </param>
        /// <remarks> 未初期化の場合は何も登録されていないものとしてfalseを返す。 </remarks>
        /// <returns> 同一インスタンスの登録を解除できた場合はtrue。 </returns>
        public static bool Unregister<T>(T instance) where T : class
        {
            return UnregisterSameInstance(typeof(T), instance);
        }

        /// <summary>
        ///     指定したタイプをPartituraから登録解除する。
        /// </summary>
        /// <param name="type"> 登録解除する実行時型。 </param>
        /// <remarks> 未初期化の場合は何も登録されていないものとしてfalseを返す。 </remarks>
        /// <returns> 登録を解除できた場合はtrue。 </returns>
        public static bool Unregister(Type type)
        {
            // null引数は状態によらず呼び出し側の誤りなので、未初期化判定より先に検証する。
            if (type == null) { throw new ArgumentNullException(nameof(type)); }

            // 終了処理でOrchestratorが解放した後の解除は失敗ではない。
            // 警告ログを出さずに返し、終了のたびにコンソールへ積まないようにする。
            if (!IsInitialized) { return false; }

            bool unregistered = _service.Unregister(type);

            // 登録が無い型の解除要求だけを警告し、呼び出し側へ失敗を返す。
            if (!unregistered)
            {
                Logger.LogDirectForDebug($"{type.Name}は登録されていません。", LogKindEnum.Warning);
                return false;
            }

            // 開発環境向け解除ログが有効な場合だけ、正常な状態変更を記録する。
            if (PartituraLogOption.IsDestroyInstanceLogEnabled)
            {
                Logger.LogDirectForDebug($"{type.Name}が登録解除されました。");
            }
            return true;
        }

        /// <summary>
        ///     指定した型のインスタンスをPartituraから登録解除する。
        /// </summary>
        /// <typeparam name="T"> 登録解除するインスタンスの型。 </typeparam>
        /// <remarks> 未初期化の場合は何も登録されていないものとしてfalseを返す。 </remarks>
        /// <returns> 登録を解除できた場合はtrue。 </returns>
        public static bool Unregister<T>() where T : class
        {
            return Unregister(typeof(T));
        }

        /// <summary>
        ///     指定したインスタンスが現在の登録と同一の場合だけ破棄する。
        /// </summary>
        /// <typeparam name="T"> 破棄したいインスタンスの型。 </typeparam>
        /// <param name="instance"> 現在の登録と同一か確認するインスタンス。 </param>
        /// <remarks> 未初期化、未登録、別インスタンスの登録はいずれも警告を出さずfalseを返す。 </remarks>
        /// <returns> 同一インスタンスの登録を破棄できた場合はtrue。 </returns>
        public static bool Destroy<T>(T instance) where T : class
        {
            // 現在の登録と同一参照でない候補から、別のインスタンスを破棄させない。
            if (!IsSameRegisteredInstance(typeof(T), instance)) { return false; }

            return Destroy<T>();
        }

        /// <summary>
        ///     指定した型のインスタンスを破棄する。
        /// </summary>
        /// <typeparam name="T">破棄したいインスタンスの型。</typeparam>
        /// <remarks> 未初期化の場合は何も登録されていないものとしてfalseを返す。 </remarks>
        public static bool Destroy<T>() where T : class
        {
            // 解除と同じく、警告ログを出さずに返す。
            if (!IsInitialized) { return false; }

            Type type = typeof(T);

            // 登録の除去とpayloadの解放を委ね、未登録型だけを警告して失敗を返す。
            if (!_service.Destroy(type))
            {
                Logger.LogDirectForDebug($"{type.Name}は登録されていません", LogKindEnum.Warning);
                return false;
            }

            // 開発環境向け破棄ログが有効な場合だけ、正常な状態変更を記録する。
            if (PartituraLogOption.IsDestroyInstanceLogEnabled)
            {
                Logger.LogDirectForDebug($"{typeof(T).Name}が破棄されました");
            }
            return true;
        }

        #endregion

        #region 内部処理

        private const LifetimeEnum DEFAULT_LIFETIME = LifetimeEnum.Scene;

        /// <summary>
        ///     指定したインスタンスが現在の登録と同一の場合だけ登録解除する。
        /// </summary>
        /// <param name="type"> 登録解除する実行時型。 </param>
        /// <param name="instance"> 現在の登録と同一か確認するインスタンス。 </param>
        /// <returns> 同一インスタンスの登録を解除できた場合はtrue。 </returns>
        /// <remarks>
        ///     型引数を持てない <see cref="Component" /> の自動解除と、
        ///     <see cref="Unregister{T}(T)" /> が共有する。
        ///     未初期化、未登録、別インスタンスの登録はいずれも警告を出さずfalseを返す。
        /// </remarks>
        internal static bool UnregisterSameInstance(Type type, object instance)
        {
            // 現在の登録と同一参照でない候補から、別のインスタンスを解除させない。
            if (!IsSameRegisteredInstance(type, instance)) { return false; }

            return Unregister(type);
        }

        /// <summary>
        ///     登録入力を検証してServiceへ転送する。
        /// </summary>
        private static bool RegisterCore(
            Type type,
            object instance,
            LifetimeEnum lifetime,
            bool disposeOnFailure)
        {
            // 登録状態を保持できるCompositionが構築済みであることを保証する。
            EnsureInitialized();

            // 型の検証結果を一貫させるため、payloadより先に登録キーの欠落を拒否する。
            if (type == null) { throw new ArgumentNullException(nameof(type)); }

            // 登録キーとpayloadの型対応が壊れた状態をRegistryへ保存させない。
            if (instance != null && !type.IsInstanceOfType(instance))
            {
                throw new ArgumentException(
                    $"{type.FullName} として登録できるインスタンスを指定してください。",
                    nameof(instance));
            }

            // enumの未定義値ではHostの所有方針を決められないため、登録前に拒否する。
            if (lifetime != LifetimeEnum.Scene
                && lifetime != LifetimeEnum.Persistent)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(lifetime),
                    lifetime,
                    "有効な登録方式を指定してください。");
            }

            // 入力検証後に、失敗時の所有権方針を含めてServiceへ登録を委ねる。
            bool registered = _service.Register(
                type,
                instance,
                lifetime,
                disposeOnFailure);

            // 登録ログが有効な場合だけ、payload名と登録方式を記録する。
            if (registered) { LogRegistered(type, instance, lifetime); }

            return registered;
        }

        /// <summary>
        ///     登録したインスタンスの名前と登録方式を、開発環境のログへ記録する。
        /// </summary>
        /// <param name="type"> 登録した型。 </param>
        /// <param name="instance"> 登録したインスタンス。 </param>
        /// <param name="lifetime"> 登録方式。 </param>
        [global::System.Diagnostics.Conditional("UNITY_EDITOR"),
         global::System.Diagnostics.Conditional("DEVELOPMENT_BUILD"),
         global::System.Diagnostics.Conditional(Constant.DEBUG_SYMBOL)]
        private static void LogRegistered(Type type, object instance, LifetimeEnum lifetime)
        {
            if (!PartituraLogOption.IsSetInstanceLogEnabled) { return; }

            string instanceName = instance is UnityEngine.Component component
                ? component.name
                : instance.GetType().Name;
            string lifetimeName = lifetime switch
            {
                LifetimeEnum.Scene => "Scene",
                LifetimeEnum.Persistent => "Persistent",
                _ => string.Empty
            };
            Logger.LogDirectForDebug($"{type.Name}クラスの{instanceName}が{lifetimeName}登録されました");
        }

        #endregion
    }
}
