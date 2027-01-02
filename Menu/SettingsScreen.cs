using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using RebalancedCrests.Core;
using Silksong.ModMenu.Elements;
using Silksong.ModMenu.Screens;
using UnityEngine;
using UnityEngine.UI;

namespace RebalancedCrests.Menu
{
    /// <summary>
    /// The custom menu as a page of the game's options, with the game's title, back button and fading. ModMenu provides
    /// the empty page. Its canvas is 1543 units high for the whole screen, so the view (in pixels at 1080p) is scaled.
    /// </summary>
    internal sealed class SettingsScreen : AbstractMenuScreen
    {
        private const float Scale = 1543f / 1080f;
        private const float Width = 1340f;
        private const float Height = 680f;
        private const float Top = 440f;

        private readonly SettingsView _view;

        internal SettingsScreen(string title, ConfigFile config, SettingResetKey resetKey) : base(title)
        {
            // Back goes from the settings to the crests first, see GoBack
            AllowGoBack = false;
            OnGoBack += GoBack;
            var box = Look.Box("Settings", Container.transform, 0f, 0f, Width, Height);
            box.anchorMin = box.anchorMax = new Vector2(0.5f, 0.5f);
            box.pivot = new Vector2(0.5f, 1f);
            box.anchoredPosition = new Vector2(0f, Top);
            box.localScale = Vector3.one * Scale;
            _view = SettingsView.Create(box, config, resetKey, false);
            _view.Left = () => MenuScreenNavigation.GoBack();
            _view.Below = BackButton;
        }

        protected override void UpdateLayout()
        {
            var navigation = BackButton.navigation;
            navigation.selectOnUp = navigation.selectOnDown = _view.CurrentTab;
            BackButton.navigation = navigation;
        }

        protected override IEnumerable<IMenuEntity> AllEntities() => Enumerable.Empty<IMenuEntity>();

        protected override SelectableElement GetDefaultSelectableInternal() => null;

        protected override Selectable SelectOnShow(MenuScreenNavigation.NavigationType navigationType) => _view.CurrentTab;

        private void GoBack()
        {
            if (_view.IsInPage)
            {
                _view.SelectTab();
            }
            else
            {
                MenuScreenNavigation.GoBack();
            }
        }
    }
}
