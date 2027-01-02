using System.Linq;
using GlobalSettings;
using RebalancedCrests.Crests;
using UnityEngine;

namespace RebalancedCrests.Menu
{
    /// <summary>
    /// The colour of a crest in the custom menu. The crests themselves are white in the game, but their tool slots are
    /// not. So it is the game's colour for the kind of tool the crest has the most slots for. Red wins a tie, then blue.
    /// </summary>
    internal static class CrestColor
    {
        private static readonly ToolItemType[] Kinds = { ToolItemType.Red, ToolItemType.Blue, ToolItemType.Yellow };

        internal static Color Default => UI.GetToolTypeColor(ToolItemType.Red);

        internal static Color Of(Crest crest)
        {
            var toolCrest = crest == null ? null : ToolItemManager.GetCrestByName(crest.Id);
            if (!toolCrest)
            {
                return Default;
            }

            // OrderBy keeps the order of equal elements
            return UI.GetToolTypeColor(Kinds.OrderByDescending(kind => toolCrest.Slots.Count(slot => slot.Type == kind)).First());
        }
    }
}
