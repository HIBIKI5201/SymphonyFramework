using SymphonyFramework.Core;
using SymphonyFramework.Debugger;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;


using Logger = SymphonyFramework.Debugger.Logger;

namespace SymphonyFramework.Editor
{
    /// <summary>
    ///     必須パッケージの不足を検出して導入する。
    /// </summary>
    // 6.x の名前（SymphonyFrameWork.Editor）を使う利用側スクリプトを、Unity の API Updater が書き換えるための対応。
    [MovedFrom(
        true,
        sourceNamespace: "SymphonyFrameWork.Editor",
        sourceAssembly: "SymphonyFrameWork.Editor",
        sourceClassName: "SymphonyPackageLoader")]
    public static class PackageLoader
    {
        #region 外部向けAPI

        /// <summary>
        ///     メニューから必須パッケージの確認を開始する。
        /// </summary>
        [MenuItem(EditorConstant.TOOL_MENU_PATH + nameof(PackageLoader), priority = 100)]
        private static void MenuExecution()
        {
            // 利用者が明示的に実行した場合は、不足が無いこともダイアログで通知する。
            CheckAndInstallPackagesAsync(false);
        }

        /// <summary>
        ///     不足しているパッケージを確認なしで導入し、終わるまで待つ。
        /// </summary>
        /// <remarks>
        ///     コマンドラインからの実行用。Editorの画面を止めるため、GUIの操作からは呼ばない。
        /// </remarks>
        /// <returns> 導入を要求したパッケージ名。不足が無ければ空。 </returns>
        /// <exception cref="InvalidOperationException"> Package Managerが失敗を返した場合。 </exception>
        /// <exception cref="TimeoutException"> Package Managerの応答が無い場合。 </exception>
        internal static string[] InstallMissingPackages()
        {
            ListRequest listRequest = Client.List();
            WaitForCompletion(listRequest);

            string[] missingPackages = GetMissingPackages(LoadRequiredPackages(), listRequest.Result);
            if (missingPackages.Length == 0) { return missingPackages; }

            // 1件ずつ追加すると、その都度依存関係の解決が走るため、まとめて1回で要求する。
            WaitForCompletion(Client.AddAndRemove(missingPackages));
            return missingPackages;
        }

        #endregion

        #region 内部処理

        private static readonly string REQUIRE_PACKAGE_LIST_PATH =
            EditorConstant.FRAMEWORK_PATH + "/Editor/PackageLoader/PackageList.txt";

        private const int REQUEST_POLLING_MILLISECONDS = 50;
        private const int REQUEST_TIMEOUT_SECONDS = 600;

        /// <summary>
        ///     同梱リストから、必須パッケージの短縮名を読む。
        /// </summary>
        /// <returns> 空行を除いた短縮名の一覧。 </returns>
        private static string[] LoadRequiredPackages()
        {
            return AssetDatabase.LoadAssetAtPath<TextAsset>(REQUIRE_PACKAGE_LIST_PATH)
                ?.text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(line => line.Trim())
                .ToArray()
                ?? Array.Empty<string>();
        }

        /// <summary>
        ///     Package Managerの要求が終わるまで、呼び出し元を止めて待つ。
        /// </summary>
        /// <param name="request"> 待つ要求。 </param>
        private static void WaitForCompletion(Request request)
        {
            DateTime deadline = DateTime.UtcNow.AddSeconds(REQUEST_TIMEOUT_SECONDS);
            while (!request.IsCompleted)
            {
                if (DateTime.UtcNow >= deadline) { throw new TimeoutException("Package Managerの応答がありませんでした。"); }

                Thread.Sleep(REQUEST_POLLING_MILLISECONDS);
            }

            if (request.Status == StatusCode.Failure)
            {
                throw new InvalidOperationException($"Package Managerが失敗を返しました: {request.Error?.message}");
            }
        }

        /// <summary>
        ///     必須パッケージ一覧とインストール済み一覧を比較し、不足分の導入を確認する。
        /// </summary>
        /// <param name="isEnterEditor"> Editor起動時の自動確認の場合はtrue。 </param>
        private static async void CheckAndInstallPackagesAsync(bool isEnterEditor)
        {
            // Package Managerが要求を受け付けられない初期化前なら、確認処理を開始しない。
            if (Client.List() == null) { return; }

            // 不足判定の基準にするインストール済み一覧を非同期で取得する。
            PackageCollection installedPackages = await GetInstalledPackagesAsync();

            // 一覧の取得に失敗した場合は、不正確な不足判定と追加要求を行わない。
            if (installedPackages == null) { return; }

            string[] missingPackages = GetMissingPackages(LoadRequiredPackages(), installedPackages);

            // 不足が無ければ手動実行時だけ完了を示し、不足があれば利用者の同意後に導入する。
            if (missingPackages.Length < 1)
            {
                if (!isEnterEditor && EditorUtility.DisplayDialog($"{nameof(PackageLoader)}",
                        "全てのパッケージがインストールされています",
                        "OK"))
                {
                }
            }
            else
            {
                if (EditorUtility.DisplayDialog($"{nameof(PackageLoader)}",
                        "以下のパッケージをインストールします\n" + string.Join('\n', missingPackages),
                        "OK", "Cancel"))
                {
                    // 利用者が同意した場合だけPackage Managerへ変更要求を送る。
                    await InstallPackageAsync(missingPackages);
                }
            }
        }

        /// <summary>
        ///     インストール済みパッケージを返す。
        /// </summary>
        /// <returns> Package Managerから取得したインストール済みパッケージ一覧。 </returns>
        private static async Task<PackageCollection> GetInstalledPackagesAsync()
        {
            // Package Managerの応答待ちでEditorが停止しないよう、進捗表示と非同期待機を組み合わせる。
            EditorUtility.DisplayProgressBar(nameof(PackageLoader), "パッケージを確認中", 0);

            ListRequest listRequest = Client.List();

            float timer = Time.time;
            // 応答が無い要求で待ち続けないよう、60秒を上限に非同期で待機する。
            await SymphonyFramework.Utility.Awaitable.WaitWhile(
                () => !listRequest.IsCompleted && Time.time <= timer + 60);

            EditorUtility.ClearProgressBar();

            // 上限を超えた場合は、後続の結果確認に先立って利用者へ通知する。
            if (timer + 60 < Time.time)
            {
                EditorUtility.DisplayDialog(nameof(PackageLoader), "タイムアウトしました", "OK");
            }

            // Package Managerが失敗を返した場合は、部分的な一覧を不足判定へ渡さない。
            if (listRequest.Status == StatusCode.Failure)
            {
                Logger.LogDirect("Failed to fetch package list: " + listRequest.Error.message, LogKindEnum.Error);
                return null;
            }

            return listRequest.Result;
        }

        /// <summary>
        ///     必須パッケージのうち未導入のものを返す。
        /// </summary>
        private static string[] GetMissingPackages(string[] required, PackageCollection installedPackages)
        {
            ConcurrentBag<string> missingPackages = new();

            // 各候補を独立して照合し、並列処理から安全に不足一覧へ集約する。
            Parallel.ForEach(required, pkg =>
            {
                string fullPackageName = "com.unity." + pkg;

                // インストール済み一覧に完全名が無い候補だけを導入対象にする。
                if (!installedPackages.Any(installedPkg => installedPkg.name == fullPackageName))
                {
                    missingPackages.Add(fullPackageName);
                }
            });

            return missingPackages.ToArray();
        }

        /// <summary>
        ///     指定したパッケージを導入する。
        /// </summary>
        /// <param name="packageNames"> Package Managerへ追加する完全パッケージ名一覧。 </param>
        /// <returns> 全パッケージ追加処理を表すTask。 </returns>
        private static async Task InstallPackageAsync(string[] packageNames)
        {
            // すべての追加要求を先に開始し、個別の完了待ちを並行して進める。
            IEnumerable<Task> tasks = packageNames.Select(async name =>
            {
                AddRequest addRequest = Client.Add(name);

                // Package Managerの完了を待つ間もEditorスレッドへ制御を戻す。
                while (!addRequest.IsCompleted) { await Task.Yield(); }

                // 1件の失敗で他の追加要求を中断せず、各結果をConsoleへ残す。
                if (addRequest.Status == StatusCode.Failure)
                {
                    Logger.LogDirect("Failed to install package: " + addRequest.Error.message, LogKindEnum.Error);
                }
                else { Logger.LogDirect("Package installed: " + name); }
            });

            // 呼び出し元へ戻る前に、開始したすべての追加要求を完了させる。
            await Task.WhenAll(tasks);
        }

        #endregion
    }
}
