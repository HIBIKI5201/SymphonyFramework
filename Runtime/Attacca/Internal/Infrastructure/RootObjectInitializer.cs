using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using SymphonyFramework.PartituraModule;

using UnityEngine;
using UnityEngine.Pool;
using UnityEngine.SceneManagement;

namespace SymphonyFramework.AttaccaModule
{
    /// <summary>
    ///     ロードしたSceneのルートObjectへ、依存注入と非同期初期化を行う。
    /// </summary>
    internal static class RootObjectInitializer
    {
        #region 外部向けAPI

        /// <summary>
        ///     すべてのルートObjectを初期化し、全件が終わるまで待つ。
        /// </summary>
        /// <param name="scene"> ロード済みのScene。 </param>
        /// <param name="token"> 初期化を中断するトークン。 </param>
        /// <returns> 初期化処理を表すTask。 </returns>
        /// <exception cref="InitializationException"> 依存注入または非同期初期化に失敗した場合。 </exception>
        internal static Task InitializeAsync(Scene scene, CancellationToken token)
        {
            List<Task> initializeTasks = null;

            // 利用側の処理から再入されても一覧が混ざらないよう、共有フィールドではなくプールから借りる。
            using (ListPool<GameObject>.Get(out List<GameObject> rootObjects))
            {
                scene.GetRootGameObjects(rootObjects);
                for (int i = 0; i < rootObjects.Count; i++)
                {
                    // 前のルートObjectの初期化で破棄されたものは飛ばす。
                    if (rootObjects[i] != null)
                    {
                        StartInitialize(scene.name, rootObjects[i], ref initializeTasks, token);
                    }
                }
            }

            return initializeTasks == null ? Task.CompletedTask : Task.WhenAll(initializeTasks);
        }

        #endregion

        #region 内部処理

        /// <summary>
        ///     1つのルートObjectの全コンポーネントへ依存を注入し、非同期初期化を始める。
        /// </summary>
        /// <param name="sceneName"> 初期化中のシーン名。 </param>
        /// <param name="rootObject"> 初期化するルートObject。 </param>
        /// <param name="initializeTasks"> 待つTaskの一覧。必要になるまで生成しない。 </param>
        /// <param name="token"> 初期化を中断するトークン。 </param>
        private static void StartInitialize(
            string sceneName,
            GameObject rootObject,
            ref List<Task> initializeTasks,
            CancellationToken token)
        {
            // 初期化処理が注入済みの依存を使えるよう、同じObjectの注入をすべて先に終える。
            using (ListPool<IInjectable>.Get(out List<IInjectable> injectables))
            {
                rootObject.GetComponents(injectables);
                for (int i = 0; i < injectables.Count; i++)
                {
                    Task failure = Inject(sceneName, rootObject.name, injectables[i]);
                    if (failure == null) { continue; }

                    // 開始済みの初期化の完了も待てるよう、ここでは投げずに失敗したTaskとして集める。
                    (initializeTasks ??= new List<Task>()).Add(failure);
                    return;
                }
            }

            using (ListPool<IInitializeAsync>.Get(out List<IInitializeAsync> initializers))
            {
                rootObject.GetComponents(initializers);
                for (int i = 0; i < initializers.Count; i++)
                {
                    (initializeTasks ??= new List<Task>()).Add(
                        InitializeComponentAsync(sceneName, rootObject.name, initializers[i], token));
                }
            }
        }

        /// <summary>
        ///     1つのコンポーネントへ依存を注入する。
        /// </summary>
        /// <param name="sceneName"> 初期化中のシーン名。 </param>
        /// <param name="objectName"> ルートObjectの名前。 </param>
        /// <param name="injectable"> 依存注入を受ける実装。 </param>
        /// <returns> 失敗した場合は、その例外を持つTask。成功した場合はnull。 </returns>
        private static Task Inject(string sceneName, string objectName, IInjectable injectable)
        {
            try
            {
                Partitura.TryAutoInject(injectable);
                return null;
            }
            catch (OperationCanceledException exception)
            {
                // キャンセルは初期化失敗へ包まず、呼び出し側のキャンセル制御へそのまま返す。
                return Task.FromException(exception);
            }
            catch (Exception exception)
            {
                // 失敗したScene、Object、実装型を保持して原因を特定できるようにする。
                return Task.FromException(
                    new InitializationException(sceneName, objectName, injectable.GetType(), exception));
            }
        }

        /// <summary>
        ///     1つのコンポーネントの非同期初期化を文脈付きで実行する。
        /// </summary>
        /// <param name="sceneName"> 初期化中のシーン名。 </param>
        /// <param name="objectName"> ルートObjectの名前。 </param>
        /// <param name="initializer"> 非同期初期化を行う実装。 </param>
        /// <param name="token"> 初期化を中断するトークン。 </param>
        /// <returns> 初期化処理を表すTask。 </returns>
        private static async Task InitializeComponentAsync(
            string sceneName,
            string objectName,
            IInitializeAsync initializer,
            CancellationToken token)
        {
            try
            {
                await initializer.DoInitialize(token);
            }
            catch (OperationCanceledException)
            {
                // キャンセルは初期化失敗へ包まず、呼び出し側のキャンセル制御へそのまま返す。
                throw;
            }
            catch (Exception exception)
            {
                // 失敗したScene、Object、実装型を保持して原因を特定できるようにする。
                throw new InitializationException(sceneName, objectName, initializer.GetType(), exception);
            }
        }

        #endregion
    }
}
