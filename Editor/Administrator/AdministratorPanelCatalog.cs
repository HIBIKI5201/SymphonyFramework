using System;
using System.Collections.Generic;
using System.Linq;

using SymphonyFramework.Config;

namespace SymphonyFramework.Editor
{
    /// <summary>
    ///     Administratorのパネルと、カテゴリー・表示名・必要な機能・設定画面の対応を持つ。
    /// </summary>
    /// <remarks>
    ///     UIに触れない対応表として切り出し、EditModeテストで対応の漏れを検証できるようにしている。
    /// </remarks>
    internal static class AdministratorPanelCatalog
    {
        #region 外部向けAPI

        /// <summary> 全パネル。Administratorに並ぶ順。 </summary>
        internal static IReadOnlyList<AdministratorPanelKindEnum> AllPanels { get; } =
            (AdministratorPanelKindEnum[])Enum.GetValues(typeof(AdministratorPanelKindEnum));

        /// <summary> 全カテゴリー。タブに並ぶ順。 </summary>
        internal static IReadOnlyList<AdministratorCategoryEnum> AllCategories { get; } =
            (AdministratorCategoryEnum[])Enum.GetValues(typeof(AdministratorCategoryEnum));

        /// <summary>
        ///     パネルが属するカテゴリーを返す。
        /// </summary>
        /// <param name="kind"> 対象のパネル。 </param>
        /// <returns> カテゴリー。 </returns>
        internal static AdministratorCategoryEnum GetCategory(AdministratorPanelKindEnum kind) => kind switch
        {
            AdministratorPanelKindEnum.Fermata
                or AdministratorPanelKindEnum.Partitura
                or AdministratorPanelKindEnum.Attacca
                or AdministratorPanelKindEnum.Suite
                or AdministratorPanelKindEnum.Manuscript
                or AdministratorPanelKindEnum.Sonority
                or AdministratorPanelKindEnum.DebugHUD => AdministratorCategoryEnum.Runtime,
            _ => AdministratorCategoryEnum.Editor,
        };

        /// <summary>
        ///     カテゴリーに属するパネルを並び順で返す。
        /// </summary>
        /// <param name="category"> 対象のカテゴリー。 </param>
        /// <returns> パネルの一覧。 </returns>
        internal static IReadOnlyList<AdministratorPanelKindEnum> GetPanels(AdministratorCategoryEnum category) =>
            AllPanels.Where(kind => GetCategory(kind) == category).ToArray();

        /// <summary>
        ///     パネルの表示名を返す。
        /// </summary>
        /// <param name="kind"> 対象のパネル。 </param>
        /// <returns> 表示名。 </returns>
        internal static string GetDisplayName(AdministratorPanelKindEnum kind) => kind switch
        {
            AdministratorPanelKindEnum.DebugHUD => "Debug HUD",
            AdministratorPanelKindEnum.AutoEnumGenerator => "Auto Enum Generator",
            AdministratorPanelKindEnum.BuildValidation => "Build Validation",
            AdministratorPanelKindEnum.AssetProtection => "Asset Protection",
            AdministratorPanelKindEnum.AssetStoreToolsPackager => "Asset Store Tools Packager",
            _ => kind.ToString(),
        };

        /// <summary>
        ///     カテゴリーの表示名を返す。
        /// </summary>
        /// <param name="category"> 対象のカテゴリー。 </param>
        /// <returns> 表示名。 </returns>
        internal static string GetDisplayName(AdministratorCategoryEnum category) => category switch
        {
            AdministratorCategoryEnum.Runtime => "ランタイム",
            _ => "エディタ",
        };

        /// <summary>
        ///     パネルが前提とするRuntimeモジュールを返す。
        /// </summary>
        /// <param name="kind"> 対象のパネル。 </param>
        /// <returns> 前提のモジュール。モジュールに属さないパネルはnull。 </returns>
        internal static FeatureKindEnum? GetRequiredFeature(AdministratorPanelKindEnum kind) => kind switch
        {
            AdministratorPanelKindEnum.Fermata => FeatureKindEnum.Fermata,
            AdministratorPanelKindEnum.Partitura => FeatureKindEnum.Partitura,
            AdministratorPanelKindEnum.Attacca => FeatureKindEnum.Attacca,
            AdministratorPanelKindEnum.Suite => FeatureKindEnum.Suite,
            AdministratorPanelKindEnum.Manuscript => FeatureKindEnum.Manuscript,
            AdministratorPanelKindEnum.Sonority => FeatureKindEnum.Sonority,
            AdministratorPanelKindEnum.DebugHUD => FeatureKindEnum.DebugHUD,
            _ => null,
        };

        /// <summary>
        ///     パネルが前提とするEditor機能を返す。
        /// </summary>
        /// <param name="kind"> 対象のパネル。 </param>
        /// <returns> 前提のEditor機能。無い場合はnull。 </returns>
        internal static EditorFeatureKindEnum? GetRequiredEditorFeature(AdministratorPanelKindEnum kind) => kind switch
        {
            AdministratorPanelKindEnum.AutoEnumGenerator => EditorFeatureKindEnum.AutoEnumGenerator,
            AdministratorPanelKindEnum.BuildValidation => EditorFeatureKindEnum.BuildValidation,
            _ => null,
        };

        /// <summary>
        ///     セットアップの選択でパネルの前提が有効かを判定する。
        /// </summary>
        /// <remarks>
        ///     Build Validationはビルド時の検証が無効でも手動検証に使えるため、無効扱いにしない。
        ///     無効扱いにするのは、Runtimeモジュールに属するパネルだけである。
        /// </remarks>
        /// <param name="kind"> 対象のパネル。 </param>
        /// <param name="selection"> セットアップの選択。 </param>
        /// <returns> 有効な場合はtrue。 </returns>
        internal static bool IsAvailable(AdministratorPanelKindEnum kind, FeatureSelection selection)
        {
            if (selection == null) { throw new ArgumentNullException(nameof(selection)); }

            FeatureKindEnum? feature = GetRequiredFeature(kind);
            return feature == null || selection.IsEnabled(feature.Value);
        }

        /// <summary>
        ///     パネルの設定を編集するProject Settingsの画面パスを返す。
        /// </summary>
        /// <remarks>
        ///     環境設定に当たる値はAdministratorでは編集せず、この画面へ移す。編集経路を1つに保つため。
        /// </remarks>
        /// <param name="kind"> 対象のパネル。 </param>
        /// <returns> 画面パス。Project Settingsに設定が無いパネルはnull。 </returns>
        internal static string GetSettingsPath(AdministratorPanelKindEnum kind) => kind switch
        {
            AdministratorPanelKindEnum.Fermata => FermataSettingProvider.SELF_PATH,
            AdministratorPanelKindEnum.Manuscript => ManuscriptSettingProvider.SELF_PATH,
            AdministratorPanelKindEnum.Partitura => SettingProvider.SELF_PATH,
            AdministratorPanelKindEnum.DebugHUD => SettingProvider.SELF_PATH,
            AdministratorPanelKindEnum.Features => SettingProvider.SELF_PATH,
            AdministratorPanelKindEnum.AssetProtection => SettingProvider.SELF_PATH,
            AdministratorPanelKindEnum.BuildValidation => BuildValidationSettingProvider.SELF_PATH,
            AdministratorPanelKindEnum.AssetStoreToolsPackager => AssetStoreToolsPackagerProvider.SELF_PATH,
            _ => null,
        };

        #endregion
    }
}
