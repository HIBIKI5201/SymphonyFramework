using System.Collections.Generic;

using SymphonyFramework.Config;

using UnityEditor;
using UnityEngine.UIElements;

namespace SymphonyFramework.Editor
{
    /// <summary>
    ///     FermataのProject Settings画面を提供する。ポーズカテゴリーの定義と生成を含む。
    /// </summary>
    /// <remarks>
    ///     **`internal` にしている。** 公開型にすると、テスト未実装の公開型の一覧を増やすことになる。
    ///     生成のロジックは <see cref="PauseCategoryGenerator" /> 側にあり、そちらは検証している。
    /// </remarks>
    internal sealed class FermataSettingProvider
    {
        #region 外部向けAPI

        /// <summary> Project Settingsに表示する設定項目名。 </summary>
        internal const string LABEL = "Fermata";

        /// <summary> SettingsProviderの完全な設定パス。 </summary>
        internal const string SELF_PATH = SettingProvider.PROVIDER_PATH + LABEL;

        /// <summary>
        ///     Fermata設定用のSettingsProviderを生成する。
        /// </summary>
        /// <returns> Project Settingsへ登録する設定画面。 </returns>
        [SettingsProvider]
        internal static SettingsProvider CreateCustomSettingsProvider()
        {
            SettingsProvider provider = new(SELF_PATH, SettingsScope.Project)
            {
                label = LABEL,
                activateHandler = (_, root) => BuildPage(root),
                keywords = new HashSet<string>(new[]
                {
                    "fermata", "pause", "category", "pausable", "generate", "interface",
                }),
            };

            return provider;
        }

        /// <summary>
        ///     ページを構築する。画面を開くたびに設定から編集中の値を読み直す。
        /// </summary>
        /// <param name="root"> SettingsProviderから渡されるルート要素。 </param>
        internal static void BuildPage(VisualElement root)
        {
            VisualElement page = SettingsPageUtility.CreatePage(root, LABEL, DocumentPageEnum.Fermata);

            // セットアップで無効にしている間も定義は編集できるが、Runtimeでは使われないことを知らせる。
            FeatureSelection selection = FeatureSelection.FromConfig(FeatureSetupInitializer.LoadConfig());
            if (!selection.IsEnabled(FeatureKindEnum.Fermata))
            {
                VisualElement disabledNotice = SymphonyTheme.CreateHelp(
                    "Fermata はセットアップで無効になっています。Window > SymphonyFramework > Setup で有効にすると、"
                    + "Play開始時に初期化されます。",
                    true);
                disabledNotice.name = DISABLED_NOTICE_NAME;
                page.Add(disabledNotice);
            }

            page.Add(CreatePauseCategorySection());
        }

        #endregion

        #region 内部処理

        /// <summary> Fermataが無効なときの注意の要素名。テストから参照する。 </summary>
        internal const string DISABLED_NOTICE_NAME = "fermata-disabled-notice";

        /// <summary>
        ///     ポーズカテゴリーの一覧と生成ボタンを作る。
        /// </summary>
        /// <remarks>
        ///     編集中の値は保存するまでConfigへ書き戻さない。
        ///     **生成される名前をその場で見せる。** 入力した名前がそのまま
        ///     <c>I</c> と <c>Pausable</c> で挟まれるため、結果を見ないと想定と違う名前になりやすい。
        /// </remarks>
        private static VisualElement CreatePauseCategorySection()
        {
            VisualElement card = SymphonyTheme.CreateCard("Pause Category");
            card.Add(SymphonyTheme.CreateHelp(
                "カテゴリーごとにポーズ状態を分けられます。"
                + $" 設定した名前から、{PauseCategoryGenerator.GeneratePath} へ"
                + " IPausable を継承した空のinterfaceを生成します。"));

            List<string> categoryNames = new(PauseCategoryConfig.instance.CategoryNames);
            StringListElement list = new(
                categoryNames,
                "＋ カテゴリーを追加",
                "カテゴリーがまだ登録されていません。",
                name => PauseCategoryGenerator.ResolveInterfaceName(name) ?? "（識別子として使えません）",
                index => (index + 1).ToString("00"));
            card.Add(list);

            // 設定から消したカテゴリーのファイルは削除しない。実装しているコードがある場合、黙って消すとコンパイルが壊れるためである。
            Button generateButton = SymphonyTheme.CreateButton(
                "設定を保存してinterfaceを生成",
                () =>
                {
                    PauseCategoryConfig.instance.SetCategoryNames(categoryNames);
                    PauseCategoryGenerator.Generate();
                },
                true);
            card.Add(SettingsPageUtility.CreateButtonRow(generateButton));
            return card;
        }

        #endregion
    }
}
