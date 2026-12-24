using System.Collections.Generic;

using UnityEditor;
using UnityEditor.UIElements;

using UnityEngine.UIElements;

namespace SymphonyFramework.Editor
{
    /// <summary>
    ///     Addressablesへの自動登録のProject Settings画面を提供する。
    /// </summary>
    internal static class AddressableRegistrationSettingProvider
    {
        #region 外部向けAPI

        /// <summary> 設定画面の表示名。 </summary>
        internal const string LABEL = "Addressable Registration";

        /// <summary> Project Settings上の設定パス。 </summary>
        internal const string SELF_PATH = SettingProvider.PROVIDER_PATH + LABEL;

        /// <summary>
        ///     自動登録の設定画面を作成する。
        /// </summary>
        [SettingsProvider]
        internal static SettingsProvider CreateCustomSettingsProvider()
        {
            return new SettingsProvider(SELF_PATH, SettingsScope.Project)
            {
                label = LABEL,
                activateHandler = (_, root) => BuildPage(root),
                keywords = new HashSet<string>(new[] { "addressable", "addressables", "group", "label" }),
            };
        }

        /// <summary>
        ///     ページを構築する。
        /// </summary>
        /// <param name="root"> SettingsProviderから渡されるルート要素。 </param>
        internal static void BuildPage(VisualElement root)
        {
            VisualElement page = SettingsPageUtility.CreatePage(root, LABEL, DocumentPageEnum.EditorTools);
            if (!AddressableRegistrar.IsSupported)
            {
                page.Add(SymphonyTheme.CreateHelp(
                    "Addressables（com.unity.addressables 2.0以降）が導入されていないため、自動登録は動きません。", true));
            }

            page.Add(SymphonyTheme.CreateHelp(
                $"対象フォルダの配下を、Addressablesの '{AddressableRegistrar.GROUP_NAME}' グループへ自動で登録します。"
                + " アドレスはアセットのパスになります。ほかのグループへ登録済みのアセットは、このグループへ移ります。"));

            AddressableRegistrationConfig config = AddressableRegistrationConfig.instance;
            SerializedObject serializedConfig = new(config);
            VisualElement section = SettingsPageUtility.AddSection(page, "Registration");
            AddProperty(section, serializedConfig, "_isEnabled", "Auto Register");
            AddProperty(section, serializedConfig, "_folders", "Folders");

            SettingsPageUtility.WatchSerializedChanges(page, config, () =>
            {
                config.SaveSettings();
                AddressableRegistrar.RequestSync();
            });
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
