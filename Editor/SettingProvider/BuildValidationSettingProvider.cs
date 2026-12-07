using System.Collections.Generic;

using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace SymphonyFramework.Editor
{
    /// <summary>
    ///     ビルド前検証のProject Settings画面を提供する。
    /// </summary>
    internal sealed class BuildValidationSettingProvider
    {
        #region 外部向けAPI

        /// <summary> 設定画面の表示名。 </summary>
        internal const string LABEL = "Build Validation";

        /// <summary> Project Settings上の設定パス。 </summary>
        internal const string SELF_PATH = SettingProvider.PROVIDER_PATH + LABEL;

        /// <summary>
        ///     ビルド前検証の設定画面を作成する。
        /// </summary>
        [SettingsProvider]
        internal static SettingsProvider CreateCustomSettingsProvider()
        {
            return new SettingsProvider(SELF_PATH, SettingsScope.Project)
            {
                label = LABEL,
                activateHandler = (_, root) => BuildPage(root),
                keywords = new HashSet<string>(new[] { "build", "uxml", "uss", "font", "TMP", "validation" }),
            };
        }

        /// <summary>
        ///     ページを構築する。画面を開くたびに設定を読み直す。
        /// </summary>
        /// <param name="root"> SettingsProviderから渡されるルート要素。 </param>
        internal static void BuildPage(VisualElement root)
        {
            BuildValidationConfig config = BuildValidationConfig.instance;
            // 初めて開いたときに共有設定を保存し、Editor起動時には生成しない。
            config.SaveSettings();

            VisualElement page = SettingsPageUtility.CreatePage(root, LABEL, DocumentPageEnum.BuildValidation);
            page.Add(SymphonyTheme.CreateHelp(
                "Validate On Buildを有効にした検証だけがビルド前に実行されます。"
                + " 手動実行はTools > SymphonyFramework > Build Validationから行えます。"));

            SerializedObject serializedConfig = new(config);

            VisualElement uxml = SettingsPageUtility.AddSection(page, "UXML");
            AddProperty(uxml, serializedConfig, "_uxmlValidateOnBuild", "Validate On Build");
            AddProperty(uxml, serializedConfig, "_forceReimport", "Force Reimport");
            AddProperty(uxml, serializedConfig, "_roots", "Roots");
            uxml.Add(SymphonyTheme.CreateHelp("Rootsが空の場合はAssets内の全UXMLを検証します。"));

            VisualElement font = SettingsPageUtility.AddSection(page, "Font");
            AddProperty(font, serializedConfig, "_fontValidateOnBuild", "Validate On Build");
            AddProperty(font, serializedConfig, "_textMeshPro", "TextMesh Pro");
            AddProperty(font, serializedConfig, "_uiToolkit", "UI Toolkit");
            AddProperty(font, serializedConfig, "_uiToolkitTextSettings", "UI Toolkit Text Settings");
            AddProperty(font, serializedConfig, "_requiredCharacters", "Required Characters");
            AddProperty(font, serializedConfig, "_requireMultiAtlas", "Require Multi Atlas");

            // どの編集経路で変わっても、ProjectSettings配下のファイルへ保存する。
            SettingsPageUtility.WatchSerializedChanges(page, config, config.SaveSettings);
        }

        #endregion

        #region 内部処理

        /// <summary>
        ///     シリアライズ項目を、子を含めて編集できる欄として追加する。
        /// </summary>
        private static void AddProperty(
            VisualElement parent,
            SerializedObject serializedConfig,
            string propertyName,
            string label)
        {
            PropertyField field = new(serializedConfig.FindProperty(propertyName), label) { name = propertyName };
            field.AddToClassList("symphony-field");
            field.Bind(serializedConfig);
            parent.Add(field);
        }

        #endregion
    }
}
