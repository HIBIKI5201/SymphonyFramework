using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using SymphonyFramework.Core;
using SymphonyFramework.FermataModule;
using SymphonyFramework.ManuscriptModule;
using SymphonyFramework.AttaccaModule;
using SymphonyFramework.PartituraModule;

using UnityEditor;
using UnityEngine;

using Newtonsoft.Json;
using UnityEngine.Scripting.APIUpdating;

namespace SymphonyFramework.Editor.Debugger
{
    /// <summary>
    ///     MCPや自動化スクリプトからSymphonyのランタイム状態をJSONで読み取るためのツール群。
    /// </summary>
    // 6.x の名前（SymphonyFrameWork.Editor.Debugger）を使う利用側スクリプトを、Unity の API Updater が書き換えるための対応。
    [MovedFrom(
        true,
        sourceNamespace: "SymphonyFrameWork.Editor.Debugger",
        sourceAssembly: "SymphonyFrameWork.Editor",
        sourceClassName: "SymphonyMcpTools")]
    public static class McpTools
    {
        #region 外部向けAPI

        /// <summary>
        ///     Partituraの初期化状態と登録済みインスタンスをJSONで取得する。
        /// </summary>
        /// <returns> 必ず有効なJSON文字列。 </returns>
        public static string GetPartituraJson()
        {
            bool initialized = false;

            try
            {
                // Edit ModeではRuntime状態が存在しないため、未初期化の固定形式を返す。
                initialized = EditorApplication.isPlaying && Partitura.IsInitialized;
                // Edit ModeまたはComposition初期化前は、Runtime APIへ進まず空の状態を返す。
                if (!initialized)
                {
                    return Serialize(new
                    {
                        initialized = false,
                        registrationCount = 0,
                        registrations = Array.Empty<object>()
                    });
                }

                IReadOnlyList<RegistrationInfo> registrationInfos =
                    Partitura.GetRegistrationInfos();
                // 外部自動化へ公開してよい診断情報だけを匿名型へ射影する。
                var registrations = registrationInfos
                    .Select(registrationInfo => new
                    {
                        typeName = GetTypeName(registrationInfo.ServiceType),
                        effectiveLifetime = GetEffectiveLifetime(registrationInfo).ToString(),
                        instanceName = GetInstanceName(registrationInfo.Instance)
                    })
                    .ToArray();

                return Serialize(new
                {
                    initialized = true,
                    registrationCount = registrations.Length,
                    registrations
                });
            }
            catch (Exception exception)
            {
                // 状態取得の失敗もMCP側で解析できるJSONへ変換し、例外を境界外へ漏らさない。
                return SerializeError(initialized, exception);
            }
        }

        /// <summary>
        ///     Attaccaの初期化状態、追跡中シーン、アクティブシーンをJSONで取得する。
        /// </summary>
        /// <returns> 必ず有効なJSON文字列。 </returns>
        public static string GetAttaccaJson()
        {
            bool initialized = false;

            try
            {
                // Edit ModeではRuntime状態が存在しないため、未初期化の固定形式を返す。
                initialized = EditorApplication.isPlaying && Attacca.IsInitialized;
                // Edit ModeまたはComposition初期化前は、Runtime APIへ進まず空の状態を返す。
                if (!initialized)
                {
                    return Serialize(new
                    {
                        initialized = false,
                        scenes = Array.Empty<object>(),
                        activeSceneName = (string)null
                    });
                }

                IReadOnlyList<LoadInfo> sceneInfos = Attacca.GetSceneInfos();
                // 追跡中シーンの公開スナップショットをJSON用の値へ射影する。
                var scenes = sceneInfos
                    .Select(sceneInfo => new
                    {
                        name = sceneInfo.SceneName,
                        state = sceneInfo.State.ToString(),
                        priority = sceneInfo.Priority,
                        progress = sceneInfo.Progress,
                        isActive = sceneInfo.IsActive
                    })
                    .ToArray();
                // 追跡一覧内でアクティブとされたシーン名を同じスナップショットから求める。
                string activeSceneName = sceneInfos
                    .FirstOrDefault(sceneInfo => sceneInfo.IsActive)
                    .SceneName;

                return Serialize(new
                {
                    initialized = true,
                    scenes,
                    activeSceneName
                });
            }
            catch (Exception exception)
            {
                // 状態取得の失敗もMCP側で解析できるJSONへ変換し、例外を境界外へ漏らさない。
                return SerializeError(initialized, exception);
            }
        }

        /// <summary>
        ///     Manuscriptの初期化状態と機微な内容を除いた登録情報をJSONで取得する。
        /// </summary>
        /// <returns> 必ず有効なJSON文字列。 </returns>
        public static string GetManuscriptJson()
        {
            bool initialized = false;

            try
            {
                // Edit ModeではRuntime状態を検査しないため、未初期化の固定形式を返す。
                initialized = EditorApplication.isPlaying && Manuscript.IsInitialized;
                // Edit ModeまたはComposition初期化前は、セーブ情報へ進まず空の状態を返す。
                if (!initialized)
                {
                    return Serialize(new
                    {
                        initialized = false,
                        entries = Array.Empty<object>()
                    });
                }

                // セーブ内容そのものを除外し、型名と管理状態だけを匿名型へ射影する。
                var entries = Manuscript.GetEntries()
                    .Select(entry => new
                    {
                        typeName = GetTypeName(entry.DataType),
                        saveDate = entry.SaveDate,
                        loaded = entry.IsLoaded
                    })
                    .ToArray();

                return Serialize(new
                {
                    initialized = true,
                    entries
                });
            }
            catch (Exception exception)
            {
                // 状態取得の失敗もMCP側で解析できるJSONへ変換し、例外を境界外へ漏らさない。
                return SerializeError(initialized, exception);
            }
        }

        /// <summary>
        ///     Fermataの初期化状態、全体とカテゴリー別のポーズ状態、IPausable購読件数をJSONで取得する。
        /// </summary>
        /// <returns> 必ず有効なJSON文字列。 </returns>
        public static string GetPauseJson()
        {
            bool initialized = false;

            try
            {
                // Edit ModeではRuntime状態が存在しないため、未初期化の固定形式を返す。
                initialized = EditorApplication.isPlaying && Fermata.IsInitialized;
                // Edit ModeまたはComposition初期化前は、Runtime APIへ進まず空の状態を返す。
                if (!initialized)
                {
                    return Serialize(new
                    {
                        initialized = false,
                        paused = false,
                        pausableSubscriberCount = 0,
                        categories = Array.Empty<object>()
                    });
                }

                return SerializePause(Fermata.CurrentViewModel.State);
            }
            catch (Exception exception)
            {
                // 状態取得の失敗もMCP側で解析できるJSONへ変換し、例外を境界外へ漏らさない。
                return SerializeError(initialized, exception);
            }
        }

        /// <summary>
        ///     Fermataの表示値を、初期化済みの状態としてJSONへ変換する。
        /// </summary>
        /// <param name="state"> 変換する表示値。 </param>
        /// <returns> 全体の状態と、表示名の昇順に並んだカテゴリー別の状態。 </returns>
        internal static string SerializePause(FermataDto state)
        {
            List<object> categories = new(state.Categories.Count);
            foreach (CategoryDto category in state.Categories)
            {
                categories.Add(new
                {
                    name = category.CategoryName,
                    paused = category.IsPaused,
                    pausableCount = category.PausableCount
                });
            }

            return Serialize(new
            {
                initialized = true,
                paused = state.IsPaused,
                pausableSubscriberCount = state.PausableSubscriberCount,
                categories
            });
        }

        /// <summary>
        ///     Debugログファイルの直近の行をJSONで取得する。
        /// </summary>
        /// <param name="maxLines"> 取得する最大行数。1以上1000以下。 </param>
        /// <returns> 必ず有効なJSON文字列。 </returns>
        public static string GetLogFileJson(int maxLines = DEFAULT_LOG_LINE_COUNT)
        {
            string logFilePath = null;

            try
            {
                // 呼び出し直前までの待機ログをファイルへ反映してから読み取る。
                DebugLogFileWriter.Flush();
                logFilePath = EditorConstant.ResolveDebugLogFileAbsolutePath(
                    Application.dataPath);
                return ReadLogFileJson(logFilePath, maxLines);
            }
            catch (Exception exception)
            {
                // パス解決やフラッシュの失敗も、MCPが解析できるJSONへ変換する。
                return SerializeLogError(logFilePath, false, exception.GetBaseException().Message);
            }
        }

        #endregion

        #region 内部処理

        /// <summary> MCPで取得する既定のログ行数。 </summary>
        private const int DEFAULT_LOG_LINE_COUNT = 200;

        /// <summary> MCPで一度に取得できる最小ログ行数。 </summary>
        private const int MIN_LOG_LINE_COUNT = 1;

        /// <summary> MCPで一度に取得できる最大ログ行数。 </summary>
        private const int MAX_LOG_LINE_COUNT = 1000;

        /// <summary>
        ///     型の診断用表示名を取得する。
        /// </summary>
        /// <param name="type"> 表示する型。 </param>
        /// <returns> 型の完全名または短い型名。 </returns>
        private static string GetTypeName(Type type)
        {
            return type?.FullName ?? type?.Name;
        }

        /// <summary>
        ///     登録情報から診断上の実効登録方式を判定する。
        /// </summary>
        /// <param name="registrationInfo"> 登録方式とpayloadを持つ公開スナップショット。 </param>
        /// <returns> Componentでは記録された登録方式、それ以外はScene。 </returns>
        private static LifetimeEnum GetEffectiveLifetime(
            RegistrationInfo registrationInfo)
        {
            // Componentは階層移動の有無が挙動へ影響するため、記録された登録方式を返す。
            if (registrationInfo.Instance is UnityEngine.Component) { return registrationInfo.Lifetime; }

            // Component以外はPersistent指定でも階層移動が起きず、Sceneと同じ挙動になる。
            return LifetimeEnum.Scene;
        }

        /// <summary>
        ///     登録済みインスタンスの診断用表示名を取得する。
        /// </summary>
        /// <param name="instance"> 登録済みインスタンス。 </param>
        /// <returns> ComponentではGameObject名、それ以外ではUnity Object名または型名。 </returns>
        private static string GetInstanceName(object instance)
        {
            // Componentは破棄済み判定をUnityのnull規則で行い、所属GameObject名を表示する。
            if (instance is UnityEngine.Component component)
            {
                return component == null ? "(Destroyed)" : component.gameObject.name;
            }

            // その他のUnity Objectも破棄済み状態を区別し、利用可能ならObject名を表示する。
            if (instance is UnityEngine.Object unityObject)
            {
                return unityObject == null ? "(Destroyed)" : unityObject.name;
            }

            // 通常のCLRオブジェクトは名前を持たないため、型名を診断用表示へ使う。
            return instance?.GetType().Name;
        }

        /// <summary>
        ///     指定した読み取り結果をJSONへ変換する。
        /// </summary>
        /// <param name="value"> JSONへ変換する読み取り結果。 </param>
        /// <returns> インデント済みのJSON文字列。 </returns>
        private static string Serialize(object value)
        {
            // 自動化スクリプトから目視確認もしやすいインデント形式で統一する。
            return JsonConvert.SerializeObject(value, Formatting.Indented);
        }

        /// <summary>
        ///     状態読み取り中の失敗を例外送出せずJSONへ変換する。
        /// </summary>
        /// <param name="initialized"> 失敗前に確認できた初期化状態。 </param>
        /// <param name="exception"> 読み取り中に発生した例外。 </param>
        /// <returns> エラーメッセージを含む有効なJSON文字列。 </returns>
        private static string SerializeError(bool initialized, Exception exception)
        {
            try
            {
                // 取得済みの初期化状態と根本例外だけを安定したエラー形式へ変換する。
                return Serialize(new
                {
                    initialized,
                    error = exception.GetBaseException().Message
                });
            }
            catch
            {
                // 例外情報自体をシリアライズできない場合も、JSON契約だけは維持する。
                return "{\"initialized\":false,\"error\":\"State inspection failed.\"}";
            }
        }

        /// <summary>
        ///     Debugログの読み取り失敗をJSONへ変換する。
        /// </summary>
        /// <param name="logFilePath"> 読み取り対象の絶対パス。 </param>
        /// <param name="exists"> ログファイルが存在するか。 </param>
        /// <param name="error"> 失敗理由。 </param>
        /// <returns> エラーを含む有効なJSON文字列。 </returns>
        private static string SerializeLogError(string logFilePath, bool exists, string error)
        {
            try
            {
                // 正常系と同じフィールドを保ち、失敗時だけerrorを追加する。
                return Serialize(new
                {
                    exists,
                    path = logFilePath,
                    totalLineCount = 0,
                    returnedLineCount = 0,
                    truncated = false,
                    lines = Array.Empty<string>(),
                    error
                });
            }
            catch
            {
                // 例外情報自体をシリアライズできない場合も、JSON契約だけは維持する。
                return "{\"exists\":false,\"error\":\"Log file inspection failed.\"}";
            }
        }

        /// <summary>
        ///     指定したDebugログファイルの直近の行をJSONで読み取る。
        /// </summary>
        /// <param name="logFilePath"> 読み取り対象の絶対パス。 </param>
        /// <param name="maxLines"> 取得する最大行数。 </param>
        /// <returns> 必ず有効なJSON文字列。 </returns>
        internal static string ReadLogFileJson(string logFilePath, int maxLines)
        {
            // MCPレスポンスの肥大化を防ぐため、受け付ける行数を明示的に制限する。
            if (maxLines < MIN_LOG_LINE_COUNT || maxLines > MAX_LOG_LINE_COUNT)
            {
                return SerializeLogError(
                    logFilePath,
                    File.Exists(logFilePath),
                    $"maxLines must be between {MIN_LOG_LINE_COUNT} and {MAX_LOG_LINE_COUNT}.");
            }

            try
            {
                // ログがまだ生成されていない状態は、空の正常な読み取り結果として返す。
                if (!File.Exists(logFilePath))
                {
                    return Serialize(new
                    {
                        exists = false,
                        path = logFilePath,
                        totalLineCount = 0,
                        returnedLineCount = 0,
                        truncated = false,
                        lines = Array.Empty<string>()
                    });
                }

                // ファイル全体をメモリへ載せず、直近maxLines行だけをキューへ保持する。
                Queue<string> latestLines = new(maxLines);
                int totalLineCount = 0;

                foreach (string line in File.ReadLines(logFilePath))
                {
                    totalLineCount++;
                    latestLines.Enqueue(line);

                    if (latestLines.Count > maxLines) { latestLines.Dequeue(); }
                }

                string[] lines = latestLines.ToArray();
                return Serialize(new
                {
                    exists = true,
                    path = logFilePath,
                    totalLineCount,
                    returnedLineCount = lines.Length,
                    truncated = totalLineCount > lines.Length,
                    lines
                });
            }
            catch (Exception exception)
            {
                // 読み取り競合や権限不足をMCP境界外へ漏らさない。
                return SerializeLogError(
                    logFilePath,
                    File.Exists(logFilePath),
                    exception.GetBaseException().Message);
            }
        }

        #endregion
    }
}
