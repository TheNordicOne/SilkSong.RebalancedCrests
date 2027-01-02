namespace RebalancedCrests.Menu
{
    /// <summary>
    /// The game's own menu sounds.
    /// </summary>
    internal static class Sounds
    {
        private static MenuAudioController Player => UIManager.instance ? UIManager.instance.uiAudioPlayer : null;

        internal static void Select()
        {
            if (Player)
            {
                Player.PlaySelect();
            }
        }

        internal static void Change()
        {
            if (Player)
            {
                Player.PlaySubmit();
            }
        }

        internal static void Slide()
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
