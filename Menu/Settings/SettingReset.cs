using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;

namespace RebalancedCrests.Menu
{
    /// <summary>
    /// Resets several settings at once, except those with <see cref="SettingTags.SkipReset"/>. Saving is paused so the
    /// file is written once.
    /// </summary>
    internal static class SettingReset
    {
        internal const string Label = "Reset to default";

        internal static void All(IReadOnlyList<ConfigEntryBase> entries)
        {
            var config = entries[0].ConfigFile;
            var save = config.SaveOnConfigSet;
            config.SaveOnConfigSet = false;
            foreach (var entry in entries.Where(entry => !entry.Description.Tags.Contains(SettingTags.SkipReset)))
            {
                entry.BoxedValue = entry.DefaultValue;
            }

            config.SaveOnConfigSet = save;
            config.Save();
        }
    }
}
