using System.Collections.Generic;
using System.Linq;
using GlobalSettings;
using NordicModMenu;
using UnityEngine;

namespace RebalancedCrests.Crests
{
    /// <summary>
    /// How Nordic Mod Menu shows this mod: with its icon, and the picture and colour of every crest.
    /// </summary>
    internal static class CrestMenu
    {
        private static readonly ToolItemType[] Kinds = { ToolItemType.Red, ToolItemType.Blue, ToolItemType.Yellow };

        internal static ModPage Page => new ModPage { Icon = MenuIcon.FromResource("icon.png"), LookOf = LookOf };

        private static readonly Dictionary<string, Color> Accents = new Dictionary<string, Color>();

        /// <summary>
        /// Has to be called before the tweaks change the slots, so the colours always follow the vanilla slots.
        /// </summary>
        internal static void RememberAccents()
        {
            foreach (var crest in Crest.All)
            {
                var toolCrest = ToolItemManager.GetCrestByName(crest.Id);
                if (toolCrest)
                {
                    Accent(toolCrest);
                }
            }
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
                Icon = MenuIcon.FromGame(() => toolCrest.CrestSilhouette ? toolCrest.CrestSilhouette : toolCrest.CrestSprite),
                Accent = Accent(toolCrest),
            };
        }

        /// <summary>
        /// The crests themselves are white in the game, but their tool slots are not. So it is the game's colour for the
        /// kind of tool the crest has the most slots for. Red wins a tie, then blue.
        /// </summary>
        private static Color Accent(ToolCrest crest)
        {
            if (!Accents.TryGetValue(crest.name, out var accent))
            {
                // OrderBy keeps the order of equal elements
                accent = UI.GetToolTypeColor(Kinds.OrderByDescending(kind => crest.Slots.Count(slot => slot.Type == kind)).First());
                Accents[crest.name] = accent;
            }

            return accent;
        }
    }
}
