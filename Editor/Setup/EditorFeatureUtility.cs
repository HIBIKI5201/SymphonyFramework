using System;

using UnityEditor;

namespace SymphonyFramework.Editor
{
    /// <summary>
    ///     セットアップで扱うEditor機能の有効状態を、既存の設定アセットへ読み書きする。
    /// </summary>
    /// <remarks>
    ///     Editor機能は以前から個別の設定アセットを持つため、新しい保存先を作らずそれらを正本とする。
    ///     セットアップは機能単位のON／OFFだけを扱い、細かな設定はProject Settingsで行う。
    /// </remarks>
    internal static class EditorFeatureUtility
    {
        #region 外部向けAPI

        /// <summary> 全Editor機能を列挙順に返す。 </summary>
        internal static EditorFeatureKindEnum[] AllKinds =>
            (EditorFeatureKindEnum[])Enum.GetValues(typeof(EditorFeatureKindEnum));

        /// <summary>
        ///     指定したEditor機能が有効かを返す。
        /// </summary>
        /// <param name="kind"> 対象の機能。 </param>
        /// <returns> いずれかの自動処理が有効な場合はtrue。 </returns>
        internal static bool IsEnabled(EditorFeatureKindEnum kind)
        {
            switch (kind)
            {
                case EditorFeatureKindEnum.AutoEnumGenerator:
                    AutoEnumGeneratorConfig enumConfig =
                        EditorConfigProvider.GetConfig<AutoEnumGeneratorConfig>();
                    return enumConfig.AutoSceneListUpdate
                        || enumConfig.AutoTagsUpdate
                        || enumConfig.AutoLayerUpdate;

                case EditorFeatureKindEnum.BuildValidation:
                    BuildValidationConfig validationConfig = BuildValidationConfig.instance;
                    return validationConfig.IsUxmlValidationOnBuild
                        || validationConfig.IsFontValidationOnBuild;

                default:
                    return false;
            }
        }

        /// <summary>
        ///     指定したEditor機能の有効状態を設定アセットへ保存する。
        /// </summary>
        /// <remarks>
        ///     既に同じ状態なら何もしない。Project Settingsで行った細かな選択を、セットアップの適用で上書きしないためである。
        /// </remarks>
        /// <param name="kind"> 対象の機能。 </param>
        /// <param name="isEnabled"> 適用する有効状態。 </param>
        internal static void SetEnabled(EditorFeatureKindEnum kind, bool isEnabled)
        {
            if (IsEnabled(kind) == isEnabled) { return; }

            switch (kind)
            {
                case EditorFeatureKindEnum.AutoEnumGenerator:
                    SetAutoEnumGeneratorEnabled(isEnabled);
                    break;

                case EditorFeatureKindEnum.BuildValidation:
                    SetBuildValidationEnabled(isEnabled);
                    break;
            }
        }

        #endregion

        #region 内部処理

        private const string UXML_VALIDATE_FIELD = "_uxmlValidateOnBuild";
        private const string FONT_VALIDATE_FIELD = "_fontValidateOnBuild";

        /// <summary>
        ///     enum自動生成の有効状態を保存する。
        /// </summary>
        /// <remarks>
        ///     有効にする場合は、以前からの既定値と同じくシーン一覧の自動更新だけを有効にする。
        /// </remarks>
        private static void SetAutoEnumGeneratorEnabled(bool isEnabled)
        {
            AutoEnumGeneratorConfig config = EditorConfigProvider.GetConfig<AutoEnumGeneratorConfig>();
            config.AutoSceneListUpdate = isEnabled;
            if (isEnabled) { return; }

            config.AutoTagsUpdate = false;
            config.AutoLayerUpdate = false;
        }

        /// <summary>
        ///     ビルド前検証の有効状態を保存する。
        /// </summary>
        private static void SetBuildValidationEnabled(bool isEnabled)
        {
            BuildValidationConfig config = BuildValidationConfig.instance;
            using SerializedObject serializedConfig = new(config);
            serializedConfig.FindProperty(UXML_VALIDATE_FIELD).boolValue = isEnabled;
            serializedConfig.FindProperty(FONT_VALIDATE_FIELD).boolValue = isEnabled;
            serializedConfig.ApplyModifiedPropertiesWithoutUndo();
            config.SaveSettings();
        }

        #endregion
    }
}
