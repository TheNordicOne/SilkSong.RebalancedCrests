namespace RebalancedCrests.Menu
{
    /// <summary>
    /// The game's own menu sounds. Moving between settings is silent, because there are so many of them.
    /// </summary>
    internal static class Sounds
    {
        private static MenuAudioController Player => UIManager.instance ? UIManager.instance.uiAudioPlayer : null;

        /// <summary>
        /// Opening a crest or pressing a button.
        /// </summary>
        internal static void Submit()
        {
            if (Player)
            {
                Player.PlaySubmit();
            }
        }

        /// <summary>
        /// Changing a value. The game's own options use the same quiet sound.
        /// </summary>
        internal static void Change()
        {
            if (Player)
            {
                Player.PlaySlider();
            }
        }

        internal static void Cancel()
        {
            if (Player)
            {
                Player.PlayCancel();
            }
        }
    }
}
