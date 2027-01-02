using System.Linq;
using BepInEx.Configuration;
using GlobalSettings;
using RebalancedCrests.Menu;
using UnityEngine;

namespace RebalancedCrests.Crests
{
    /// <summary>
    /// What the custom menu shows for this mod: its settings, and the picture and colour of every crest.
    /// </summary>
    internal static class CrestMenu
    {
        private static readonly ToolItemType[] Kinds = { ToolItemType.Red, ToolItemType.Blue, ToolItemType.Yellow };

        internal static MenuOptions Bind(ConfigFile config, string title)
        {
            var enabled = config.Bind("General", "Mod - Custom menu", false,
                new ConfigDescription("Show this mod's own menu directly under Options instead of its entry under Mods.",
                    null, SettingTags.SkipReset));
            var key = config.Bind("General", "Mod - Custom menu key", new KeyboardShortcut(KeyCode.F4),
                    "Opens and closes the custom menu while playing. It is used with the mouse.")
                .OnlyWith(enabled);
            return new MenuOptions { Title = title, Config = config, Enabled = enabled, PanelKey = key, LookOf = LookOf };
        }

        private static PageLook LookOf(string section)
        {
            var crest = Crest.All.FirstOrDefault(other => other.Name == section);
            var toolCrest = crest == null ? null : ToolItemManager.GetCrestByName(crest.Id);
            if (!toolCrest)
            {
                return default;
            }

            return new PageLook
            {
                Icon = toolCrest.CrestSilhouette ? toolCrest.CrestSilhouette : toolCrest.CrestSprite,
                Accent = Accent(toolCrest),
            };
        }

        /// <summary>
        /// The crests themselves are white in the game, but their tool slots are not. So it is the game's colour for the
        /// kind of tool the crest has the most slots for. Red wins a tie, then blue.
        /// </summary>
        private static Color Accent(ToolCrest crest)
        {
            // OrderBy keeps the order of equal elements
            return UI.GetToolTypeColor(Kinds.OrderByDescending(kind => crest.Slots.Count(slot => slot.Type == kind)).First());
        }
    }
}
