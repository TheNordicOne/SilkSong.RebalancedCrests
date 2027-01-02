using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;

namespace RebalancedCrests.Core
{
    /// <summary>
    /// Resets several settings at once. The preset is skipped, because resetting it would apply the Default preset to
    /// every setting. The switch for the custom menu is skipped, because it would take away the menu being used.
    /// Saving is paused so the file is written once.
    /// </summary>
    internal static class SettingReset
    {
        internal const string SkipTag = "RebalancedCrests.SkipReset";

        internal static void All(IReadOnlyList<ConfigEntryBase> entries)
        {
            var config = entries[0].ConfigFile;
            var save = config.SaveOnConfigSet;
            config.SaveOnConfigSet = false;
            foreach (var entry in entries.Where(entry => !entry.Description.Tags.Contains(SkipTag)))
            {
                entry.BoxedValue = entry.DefaultValue;
            }

            config.SaveOnConfigSet = save;
            config.Save();
        }
    }
}
