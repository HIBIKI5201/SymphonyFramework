#if SYMPHONY_ADDRESSABLES
using System;
using System.Collections.Generic;
using System.Linq;

using UnityEditor;
using UnityEditor.AddressableAssets.Build.AnalyzeRules;
using UnityEditor.AddressableAssets.Settings;

namespace SymphonyFramework.Editor
{
    /// <summary>
    ///     自動登録の設定と実際の登録の食い違いを、Addressables Analyzeで見つけて直す。
    /// </summary>
    [Serializable]
    internal sealed class AddressableRegistrationAnalyzeRule : AnalyzeRule
    {
        #region 外部向けAPI

        /// <summary> Analyzeの画面から直せる。 </summary>
        public override bool CanFix => true;

        /// <summary> Analyzeの画面に出す名前。 </summary>
        public override string ruleName => "Symphony Framework Registration";

        /// <summary>
        ///     食い違いを調べる。
        /// </summary>
        /// <param name="settings"> Addressablesの設定。 </param>
        /// <returns> 食い違いの一覧。 </returns>
        public override List<AnalyzeResult> RefreshAnalysis(AddressableAssetSettings settings)
        {
            ClearAnalysis();
            if (!AddressableRegistrationConfig.instance.IsEnabled)
            {
                return CreateSingleResult("自動登録は無効です。", MessageType.Info);
            }

            AddressableRegistrationPlanner.Plan plan = AddressableRegistrar.CreatePlan(settings);
            if (plan.IsEmpty) { return CreateSingleResult("登録漏れはありません。", MessageType.Info); }

            return plan.Registrations
                .Select(target => CreateResult($"未登録か内容が違う{kDelimiter}{target.Address}", MessageType.Warning))
                .Concat(plan.Removals
                    .Select(entry => CreateResult($"対象から外れた{kDelimiter}{entry.Address}", MessageType.Warning)))
                .ToList();
        }

        /// <summary>
        ///     食い違いを直す。
        /// </summary>
        /// <param name="settings"> Addressablesの設定。 </param>
        public override void FixIssues(AddressableAssetSettings settings)
        {
            if (!AddressableRegistrationConfig.instance.IsEnabled) { return; }

            AddressableRegistrationPlanner.Plan plan = AddressableRegistrar.CreatePlan(settings);
            if (!plan.IsEmpty) { AddressableRegistrar.Apply(settings, plan); }
        }

        #endregion

        #region 内部処理

        private static List<AnalyzeResult> CreateSingleResult(string text, MessageType severity) =>
            new() { CreateResult(text, severity) };

        private static AnalyzeResult CreateResult(string text, MessageType severity) =>
            new() { resultName = text, severity = severity };

        #endregion
    }
}
#endif
