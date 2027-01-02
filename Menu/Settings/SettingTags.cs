namespace RebalancedCrests.Menu
{
    /// <summary>
    /// Tags for a setting's ConfigDescription that change how the menus treat it.
    /// </summary>
    internal static class SettingTags
    {
        /// <summary>
        /// The menus do not add the default to the description.
        /// </summary>
        internal const string HideDefault = "CustomMenu.HideDefault";

        /// <summary>
        /// Resetting the whole page leaves the setting as it is.
        /// </summary>
        internal const string SkipReset = "CustomMenu.SkipReset";
    }
}
