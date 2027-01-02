using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Silksong.ModMenu.Elements;
using Silksong.ModMenu.Screens;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace RebalancedCrests.Menu
{
    /// <summary>
    /// A settings menu for the config of a mod, described by <see cref="MenuOptions"/>. Nothing in this folder knows
    /// the mod it is used by.
    /// - On: a button of its own under Options and a panel for while playing. The mod's entry under "Mods" is hidden.
    /// - Off: only the entry in ModMenu's "Mods" list, like every other mod.
    /// The button is added to the options page the way ModMenu adds "Mods": as a child of its "Content" and as an entry of
    /// its MenuButtonList, which sets up moving between the buttons every time the page opens. The last entry is "Back".
    /// </summary>
    [HarmonyPatch]
    internal sealed class CustomMenu
    {
        private static readonly List<CustomMenu> All = new List<CustomMenu>();

        private readonly MenuOptions _options;
        private readonly SettingResetKey _resetKey;
        private MenuElement _modsEntry;
        private TextButton _button;
        private SettingsScreen _screen;

        /// <summary>
        /// The owner is the object of the plugin, which exists as long as the game runs.
        /// </summary>
        internal CustomMenu(GameObject owner, MenuOptions options)
        {
            _options = options;
            _resetKey = owner.AddComponent<SettingResetKey>();
            SettingsPanel.Create(owner, options, _resetKey);
            options.Enabled.SettingChanged += (_, _) => Update();
            All.Add(this);
            Update();
        }

        private bool IsOn => _options.Enabled.Value;

        /// <summary>
        /// The mod's entry in the "Mods" list. ModMenu builds it anew with the list.
        /// </summary>
        internal void SetModsEntry(MenuElement entry)
        {
            _modsEntry = entry;
            Update();
        }

        private void Update()
        {
            if (_modsEntry != null)
            {
                _modsEntry.Visibility.VisibleSelf = !IsOn;
            }

            var ui = Object.FindAnyObjectByType<UIManager>();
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
            if (__instance == UIManager.instance)
            {
                All.ForEach(menu => menu.Update());
            }
        }

        private void ShowButton(MenuButtonList list)
        {
            if (IsOn && (_button == null || !_button.Container))
            {
                _button = new TextButton(_options.Title) { OnSubmit = Open };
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

        private void Open()
        {
            if (_screen == null || !_screen.Container)
            {
                _screen = new SettingsScreen(_options, _resetKey);
            }

            MenuScreenNavigation.Show(_screen);
        }
    }
}
