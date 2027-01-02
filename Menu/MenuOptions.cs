using System;
using BepInEx.Configuration;
using UnityEngine;

namespace RebalancedCrests.Menu
{
    /// <summary>
    /// What a <see cref="CustomMenu"/> shows. Every section of the config becomes a page, and a key that reads
    /// "&lt;Group&gt; - &lt;Name&gt;" puts the setting into a group of that page.
    /// </summary>
    internal sealed class MenuOptions
    {
        internal string Title { get; set; }

        internal ConfigFile Config { get; set; }

        /// <summary>
        /// Switches the menu on and off.
        /// </summary>
        internal ConfigEntry<bool> Enabled { get; set; }

        /// <summary>
        /// Opens and closes the panel while playing.
        /// </summary>
        internal ConfigEntry<KeyboardShortcut> PanelKey { get; set; }

        /// <summary>
        /// Picture and colour for the page of a section. Optional. Asked again every time the menu opens until there is
        /// a picture, because the game may not have loaded it yet.
        /// </summary>
        internal Func<string, PageLook> LookOf { get; set; } = _ => default;
    }

    internal struct PageLook
    {
        internal Sprite Icon;

        /// <summary>
        /// For switches, sliders and the mark of the open page. Without it, <see cref="Look.DefaultAccent"/> is used.
        /// </summary>
        internal Color? Accent;
    }
}
