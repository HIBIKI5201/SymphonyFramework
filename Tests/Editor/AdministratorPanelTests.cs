using System.Linq;

using NUnit.Framework;

using SymphonyFramework.Config;
using SymphonyFramework.Editor;

using UnityEngine;
using UnityEngine.UIElements;

using Object = UnityEngine.Object;

namespace SymphonyFramework.Tests
{
    /// <summary>
    ///     Administratorのパネルの対応表、表示設定、ウィンドウの構築を検証する。
    /// </summary>
    public sealed class AdministratorPanelTests
    {
        /// <summary> 各パネルはちょうど1つのカテゴリーに属する。 </summary>
        [Test]
        public void GetPanels_AllCategories_CoverEveryPanelOnce()
        {
            AdministratorPanelKindEnum[] listed = AdministratorPanelCatalog.AllCategories
                .SelectMany(AdministratorPanelCatalog.GetPanels)
                .ToArray();

            Assert.That(listed, Is.EquivalentTo(AdministratorPanelCatalog.AllPanels));
            Assert.That(listed.Distinct().Count(), Is.EqualTo(listed.Length));
        }

        /// <summary> ランタイムのパネルはすべてRuntimeモジュールに属し、エディタのパネルは属さない。 </summary>
        [Test]
        public void GetRequiredFeature_MatchesCategory()
        {
            foreach (AdministratorPanelKindEnum kind in AdministratorPanelCatalog.AllPanels)
            {
                bool isRuntime = AdministratorPanelCatalog.GetCategory(kind) == AdministratorCategoryEnum.Runtime;
                Assert.That(AdministratorPanelCatalog.GetRequiredFeature(kind).HasValue, Is.EqualTo(isRuntime), kind.ToString());
            }
        }

        /// <summary> すべてのRuntimeモジュールにパネルがある。 </summary>
        [Test]
        public void AllPanels_CoverEveryRuntimeModule()
        {
            FeatureKindEnum[] covered = AdministratorPanelCatalog.AllPanels
                .Select(AdministratorPanelCatalog.GetRequiredFeature)
                .Where(feature => feature.HasValue)
                .Select(feature => feature.Value)
                .ToArray();

            Assert.That(covered, Is.EquivalentTo(FeatureSelection.AllKinds));
        }

        /// <summary> 無効にしたモジュールのパネルだけが利用不可になる。 </summary>
        [Test]
        public void IsAvailable_DisabledModule_ReturnsFalseOnlyForThatPanel()
        {
            FeatureSelection selection = FeatureSelection.CreateAll();
            selection.SetEnabled(FeatureKindEnum.Sonority, false);

            foreach (AdministratorPanelKindEnum kind in AdministratorPanelCatalog.AllPanels)
            {
                bool expected = kind != AdministratorPanelKindEnum.Sonority;
                Assert.That(AdministratorPanelCatalog.IsAvailable(kind, selection), Is.EqualTo(expected), kind.ToString());
            }
        }

        /// <summary> モジュールに属するEditor設定は、そのモジュールのパネルから開く。 </summary>
        [Test]
        public void GetSettingsPath_ModuleSettings_PointToModulePage()
        {
            Assert.That(
                AdministratorPanelCatalog.GetSettingsPath(AdministratorPanelKindEnum.Fermata),
                Is.EqualTo(FermataSettingProvider.SELF_PATH));
            Assert.That(
                AdministratorPanelCatalog.GetSettingsPath(AdministratorPanelKindEnum.Manuscript),
                Is.EqualTo(ManuscriptSettingProvider.SELF_PATH));
            Assert.That(
                AdministratorPanelCatalog.GetSettingsPath(AdministratorPanelKindEnum.AssetStoreToolsPackager),
                Is.EqualTo(AssetStoreToolsPackagerProvider.SELF_PATH));
        }

        /// <summary> 表示設定は既定で表示し、隠したパネルだけを戻せる。通知は一括でも1回。 </summary>
        [Test]
        public void UserSettingConfig_PanelVisibility_SavesAndNotifies()
        {
            UserSettingConfig config = UserSettingConfig.instance;
            bool[] original = AdministratorPanelCatalog.AllPanels.Select(config.IsAdministratorPanelVisible).ToArray();
            int notified = 0;
            void OnChanged() => notified++;
            UserSettingConfig.OnAdministratorPanelVisibilityChanged += OnChanged;

            try
            {
                config.SetAdministratorPanelsVisible(AdministratorPanelCatalog.AllPanels, true);
                notified = 0;

                config.SetAdministratorPanelsVisible(
                    AdministratorPanelCatalog.GetPanels(AdministratorCategoryEnum.Editor), false);

                Assert.That(notified, Is.EqualTo(1));
                Assert.That(config.IsAdministratorPanelVisible(AdministratorPanelKindEnum.Log), Is.False);
                Assert.That(config.IsAdministratorPanelVisible(AdministratorPanelKindEnum.Fermata), Is.True);

                // 変化しない保存では通知しない。
                config.SetAdministratorPanelVisible(AdministratorPanelKindEnum.Fermata, true);
                Assert.That(notified, Is.EqualTo(1));
            }
            finally
            {
                UserSettingConfig.OnAdministratorPanelVisibilityChanged -= OnChanged;
                for (int i = 0; i < original.Length; i++)
                {
                    config.SetAdministratorPanelVisible(AdministratorPanelCatalog.AllPanels[i], original[i]);
                }
            }
        }

        /// <summary> Administratorはカテゴリーのタブと、全パネルの入れ物を持つ。 </summary>
        [Test]
        public void Administrator_OnEnable_BuildsTabsAndEveryPanelHost()
        {
            Administrator window = ScriptableObject.CreateInstance<Administrator>();
            try
            {
                VisualElement root = window.rootVisualElement;

                foreach (AdministratorCategoryEnum category in AdministratorPanelCatalog.AllCategories)
                {
                    Assert.That(root.Q<Button>(Administrator.CATEGORY_TAB_PREFIX + category), Is.Not.Null, category.ToString());
                }

                foreach (AdministratorPanelKindEnum kind in AdministratorPanelCatalog.AllPanels)
                {
                    Assert.That(root.Q(Administrator.PANEL_HOST_PREFIX + kind), Is.Not.Null, kind.ToString());
                }
            }
            finally
            {
                Object.DestroyImmediate(window);
            }
        }

        /// <summary> ルートのProject Settingsに、全パネルの表示トグルがある。 </summary>
        [Test]
        public void SettingProvider_BuildPage_HasToggleForEveryPanel()
        {
            VisualElement root = new();
            try
            {
                SettingProvider.BuildPage(root);

                foreach (AdministratorPanelKindEnum kind in AdministratorPanelCatalog.AllPanels)
                {
                    Assert.That(root.Q<Toggle>(SettingProvider.ADMINISTRATOR_TOGGLE_PREFIX + kind), Is.Not.Null, kind.ToString());
                }
            }
            finally
            {
                SettingProvider.ReleaseDebugHUDSerializedObject();
            }
        }
    }
}
