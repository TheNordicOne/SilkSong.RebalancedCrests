using System;
using System.Linq;
using BepInEx.Configuration;
using HarmonyLib;
using RebalancedCrests.Core;
using Silksong.ModMenu.Elements;
using Silksong.ModMenu.Screens;
using UnityEngine;
using UnityEngine.UI;

namespace RebalancedCrests.Menu
{
    /// <summary>
    /// Switches between the two menus of this mod.
    /// - Off: an entry in ModMenu's "Mods" list, like every other mod (<see cref="ModMenuConfigFactory"/>).
    /// - On: a button of its own under Options and a panel for while playing. The entry under "Mods" is hidden.
    /// The button is added to the options page the way ModMenu adds "Mods": as a child of its "Content" and as an entry of
    /// its MenuButtonList, which sets up moving between the buttons every time the page opens. The last entry is "Back".
    /// </summary>
    [HarmonyPatch]
    internal static class CustomMenu
    {
        private static ConfigEntry<bool> _enabled;
        private static ConfigFile _config;
        private static SettingResetKey _resetKey;
        private static string _title;
        private static MenuElement _modsEntry;
        private static TextButton _button;
        private static SettingsScreen _screen;

        internal static bool IsOn => _enabled.Value;

        internal static ConfigEntry<KeyboardShortcut> Key { get; private set; }

        internal static void Bind(ConfigFile config)
        {
            _enabled = config.Bind("General", "Mod - Custom menu", false,
                new ConfigDescription("Show this mod's own menu directly under Options instead of its entry under Mods.",
                    null, SettingReset.SkipTag));
            Key = config.Bind("General", "Mod - Custom menu key", new KeyboardShortcut(KeyCode.F4),
                    "Opens and closes the custom menu while playing. It is used with the mouse.")
                .OnlyWith(_enabled);
        }

        internal static void Init(GameObject plugin, ConfigFile config, SettingResetKey resetKey, string title)
        {
            _config = config;
            _resetKey = resetKey;
            _title = title;
            _enabled.SettingChanged += (_, _) => Update();
            SettingsPanel.Init(plugin, config, resetKey);
        }

        /// <summary>
        /// The mod's entry in the "Mods" list. ModMenu builds it anew with the list.
        /// </summary>
        internal static void SetModsEntry(MenuElement entry)
        {
            _modsEntry = entry;
            Update();
        }

        private static void Update()
        {
            if (_modsEntry != null)
            {
                _modsEntry.Visibility.VisibleSelf = !IsOn;
            }

            var ui = UIManager.instance;
            if (ui && ui.optionsMenuScreen)
            {
                ShowButton(ui.optionsMenuScreen.GetComponent<MenuButtonList>());
            }
        }

        /// <summary>
        /// The UIManager is destroyed and created again when returning to the title, together with everything in it.
        /// </summary>
        [HarmonyPatch(typeof(UIManager), "Start")]
        [HarmonyPostfix]
        private static void OnMenusCreated(UIManager __instance)
        {
            if (_config != null && __instance == UIManager.instance)
            {
                Update();
            }
        }

        private static void ShowButton(MenuButtonList list)
        {
            if (IsOn && (_button == null || !_button.Container))
            {
                _button = new TextButton(_title) { OnSubmit = Open };
                _button.SetGameObjectParent(list.transform.Find("Content").gameObject);
            }

            if (_button == null || !_button.Container)
            {
                return;
            }

            _button.Container.SetActive(IsOn);
            var entryType = AccessTools.Inner(typeof(MenuButtonList), "Entry");
            var selectable = AccessTools.Field(entryType, "selectable");
            var field = AccessTools.Field(typeof(MenuButtonList), "entries");
            var entries = ((Array)field.GetValue(list)).Cast<object>()
                .Where(entry => (Selectable)selectable.GetValue(entry) != _button.MenuButton).ToList();
            if (IsOn)
            {
                var own = Activator.CreateInstance(entryType, true);
                selectable.SetValue(own, _button.MenuButton);
                entries.Insert(entries.Count - 1, own);
            }

            var array = Array.CreateInstance(entryType, entries.Count);
            for (var i = 0; i < entries.Count; i++)
            {
                array.SetValue(entries[i], i);
            }

            field.SetValue(list, array);
        }

        private static void Open()
        {
            if (_screen == null || !_screen.Container)
            {
                _screen = new SettingsScreen(_title, _config, _resetKey);
            }

            MenuScreenNavigation.Show(_screen);
        }
    }
}
