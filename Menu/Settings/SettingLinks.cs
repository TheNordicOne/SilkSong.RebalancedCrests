using System;
using System.Collections.Generic;
using BepInEx.Configuration;

namespace RebalancedCrests.Menu
{
    /// <summary>
    /// Says which setting belongs to which. A linked setting only does something while its parent has a certain value
    /// (e.g. 'Fury - Duration seconds' while 'Fury - Flat duration' is on). The custom menu puts it below its parent
    /// and hides it while it does nothing. Links do not change what a setting does.
    /// </summary>
    internal static class SettingLinks
    {
        private static readonly Dictionary<ConfigEntryBase, (ConfigEntryBase Parent, Func<bool> ParentUsesIt)> Links =
            new Dictionary<ConfigEntryBase, (ConfigEntryBase, Func<bool>)>();

        internal static ConfigEntry<T> OnlyWith<T>(this ConfigEntry<T> entry, ConfigEntry<bool> parent)
        {
            return entry.OnlyWith(parent, on => on);
        }

        internal static ConfigEntry<T> OnlyWith<T, TParent>(this ConfigEntry<T> entry, ConfigEntry<TParent> parent,
            Func<TParent, bool> usedFor)
        {
            Links[entry] = (parent, () => usedFor(parent.Value));
            return entry;
        }

        internal static ConfigEntryBase Parent(ConfigEntryBase entry)
        {
            return Links.TryGetValue(entry, out var link) ? link.Parent : null;
        }

        /// <summary>
        /// True if the setting does something right now, so if its parent and all of its parents use it.
        /// </summary>
        internal static bool IsUsed(ConfigEntryBase entry)
        {
            return !Links.TryGetValue(entry, out var link) || (link.ParentUsesIt() && IsUsed(link.Parent));
        }
    }
}
