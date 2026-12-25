using System;
using System.Collections.Generic;

using Logger = SymphonyFramework.Debugger.Logger;

namespace SymphonyFramework.PartituraModule
{
    // 登録の確認と、登録済みインスタンスの取得を行う部分。
    public static partial class Partitura
    {
        #region 外部向けAPI

        /// <summary>
        ///     指定型のインスタンスが登録されているか確認する。
        /// </summary>
        public static bool IsRegistered<T>() where T : class
        {
            return IsRegistered(typeof(T));
        }

        /// <summary>
        ///     指定したインスタンスが現在の登録と同一か確認する。
        /// </summary>
        /// <typeparam name="T"> 登録キーとして確認する型。 </typeparam>
        /// <param name="instance"> 現在の登録と同一か確認するインスタンス。 </param>
        /// <remarks> 未初期化の場合と、破棄済みのUnity Objectはfalseを返す。 </remarks>
        /// <returns> 利用可能な同一インスタンスが登録されている場合はtrue。 </returns>
        public static bool IsRegistered<T>(T instance) where T : class
        {
            return IsAvailableInstance(instance) && IsSameRegisteredInstance(typeof(T), instance);
        }

        /// <summary>
        ///     実行時型のインスタンスが登録されているか確認する。
        /// </summary>
        /// <remarks> 未初期化の場合と、登録したUnity Objectが破棄済みの場合はfalseを返す。 </remarks>
        public static bool IsRegistered(Type type)
        {
            // null引数は状態によらず呼び出し側の誤りなので、未初期化判定より先に検証する。
            if (type == null) { throw new ArgumentNullException(nameof(type)); }

            // 未初期化時は登録が存在しないものとして扱う。
            if (!IsInitialized) { return false; }

            return _query.Contains(type);
        }

        /// <summary>
        ///     登録中Serviceの不変なスナップショット一覧を取得する。
        /// </summary>
        /// <remarks> 未初期化の場合は何も登録されていないものとして空一覧を返す。 </remarks>
        /// <returns> 型の完全名を基準にordinal昇順で並んだ登録情報一覧。 </returns>
        public static IReadOnlyList<RegistrationInfo> GetRegistrationInfos()
        {
            // 未初期化時もQueryと同じ具象型の空一覧を返し、観測可能な型の差を作らない。
            if (!IsInitialized) { return _emptyRegistrationInfos; }

            return _query.GetInfos();
        }

        /// <summary>
        ///     指定した型の登録情報を不変なスナップショットとして取得する。
        /// </summary>
        /// <param name="serviceType"> 検索する登録キー。 </param>
        /// <param name="registrationInfo"> 取得できた登録情報。 </param>
        /// <remarks> 未初期化の場合は何も登録されていないものとしてfalseを返す。 </remarks>
        /// <returns> 登録情報を取得できた場合はtrue。 </returns>
        public static bool TryGetRegistrationInfo(
            Type serviceType,
            out RegistrationInfo registrationInfo)
        {
            // null引数は状態によらず呼び出し側の誤りなので、未初期化判定より先に検証する。
            if (serviceType == null) { throw new ArgumentNullException(nameof(serviceType)); }

            // 未初期化時は出力を既定値へ揃え、登録が無いものとして扱う。
            if (!IsInitialized)
            {
                registrationInfo = default;
                return false;
            }

            return _query.TryGetInfo(serviceType, out registrationInfo);
        }

        /// <summary>
        ///     登録済みであることが必須のインスタンスを取得する。
        /// </summary>
        /// <typeparam name="T"> 取得したい必須サービスの型。 </typeparam>
        /// <returns> 登録済みのインスタンス。 </returns>
        /// <exception cref="NotRegisteredException"> 指定型が登録されていない場合。 </exception>
        public static T Get<T>() where T : class
        {
            // 必須取得では未初期化を未登録と区別して通知する。
            EnsureInitialized();
            // 開発環境向け取得ログが有効な場合だけ、要求された型を記録する。
            if (PartituraLogOption.IsGetInstanceLogEnabled)
            {
                Logger.AddTextForDebug(
                    $"Partitura\n{typeof(T).Name}の取得がリクエストされました。");
            }

            // 通常のnullと破棄済みUnity Objectを、どちらも必須サービスの欠落として扱う。
            T instance = _query.TryGetInstance(
                typeof(T),
                out object registeredInstance)
                ? (T)registeredInstance
                : default;
            if (!IsAvailableInstance(instance)) { throw new NotRegisteredException(typeof(T)); }

            return instance;
        }

        /// <summary>
        ///     指定した型の登録済みインスタンスを取得する。
        /// </summary>
        /// <typeparam name="T"> 取得するインスタンスの型。 </typeparam>
        /// <param name="result"> 取得できた登録済みインスタンス。 </param>
        /// <remarks> 未初期化の場合は何も登録されていないものとしてfalseを返す。 </remarks>
        /// <returns> インスタンスを取得できた場合はtrue。 </returns>
        public static bool TryGet<T>(out T result) where T : class
        {
            // 未初期化時は出力を既定値へ揃え、登録が無いものとして扱う。
            if (!IsInitialized)
            {
                result = default;
                return false;
            }

            // 登録payloadを取得し、通常のnullと破棄済みUnity Objectを除外する。
            result = _query.TryGetInstance(
                typeof(T),
                out object registeredInstance)
                ? (T)registeredInstance
                : default;
            if (IsAvailableInstance(result)) { return true; }

            // 取得不能な参照を呼び出し側へ漏らさないよう、失敗時は既定値へ戻す。
            result = default;
            return false;
        }

        #endregion

        #region 内部処理

        // 初期化済みのGetRegistrationInfosはPartituraQueryがArray.AsReadOnlyで返すため、
        // 未初期化の空一覧も同じ具象型に揃える。状態によって戻り値の型が変わると、
        // Countプロパティの有無のように利用側から観測できる差になる。
        private static readonly IReadOnlyList<RegistrationInfo> _emptyRegistrationInfos =
            Array.AsReadOnly(Array.Empty<RegistrationInfo>());

        /// <summary>
        ///     型を指定して登録済みインスタンスを取得する。
        /// </summary>
        /// <param name="serviceType"> 取得するサービス型。 </param>
        /// <param name="instance"> 取得できた登録済みインスタンス。 </param>
        /// <returns> 取得できた場合はtrue。 </returns>
        /// <remarks>
        ///     型引数を持てないコンストラクタ注入のための内部専用の入口である。
        ///     未初期化と破棄済みUnity Objectの扱いは <see cref="TryGet{T}(out T)" /> と同じにする。
        ///     公開APIへは広げない。
        /// </remarks>
        internal static bool TryGet(Type serviceType, out object instance)
        {
            instance = null;

            // 未初期化時は登録が存在しないものとして扱う。
            if (!IsInitialized || serviceType == null) { return false; }

            // 通常のnullと破棄済みUnity Objectを、どちらも未取得として返す。
            if (!_query.TryGetInstance(serviceType, out object registeredInstance)) { return false; }
            if (!IsAvailableInstance(registeredInstance)) { return false; }

            instance = registeredInstance;
            return true;
        }

        /// <summary>
        ///     指定したインスタンスが現在の登録と同一参照か判定する。
        /// </summary>
        /// <param name="type"> 登録キーとして確認する実行時型。 </param>
        /// <param name="instance"> 現在の登録と比べるインスタンス。 </param>
        /// <returns> 初期化済みで、同一参照が登録されている場合はtrue。 </returns>
        /// <remarks> インスタンスを受け取る解除・破棄・登録確認の判定をここへ揃える。 </remarks>
        private static bool IsSameRegisteredInstance(Type type, object instance)
        {
            // 未初期化または候補がnullなら、比べる登録は存在しない。
            if (!IsInitialized) { return false; }
            if (type == null || instance == null) { return false; }

            return _query.TryGetInstance(type, out object registeredInstance)
                && ReferenceEquals(instance, registeredInstance);
        }

        /// <summary>
        ///     登録payloadが利用可能か判定する。
        /// </summary>
        /// <param name="instance"> 判定する登録payload。 </param>
        /// <returns> 現在利用可能な参照の場合はtrue。 </returns>
        internal static bool IsAvailableInstance(object instance)
        {
            // 通常のnullは登録payloadとして利用できない。
            if (instance == null) { return false; }

            // Unity Objectだけは独自のnull演算子を通し、破棄済み参照も取得不能とする。
            return instance is not UnityEngine.Object unityObject
                || unityObject != null;
        }

        #endregion
    }
}
