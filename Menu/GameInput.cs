using UnityEngine.EventSystems;

namespace RebalancedCrests.Menu
{
    /// <summary>
    /// Keeps the game from reacting to keys while one is being picked or a text is typed. Otherwise the keys would also
    /// steer Hornet, and Escape would resume the paused game.
    /// </summary>
    internal static class GameInput
    {
        private static bool _acceptedInput;
        private static bool _sentNavigation;

        internal static bool IsBlocked { get; private set; }

        internal static void Block()
        {
            var input = InputHandler.UnsafeInstance;
            if (IsBlocked || !input || input.inputActions == null || !EventSystem.current)
            {
                return;
            }

            IsBlocked = true;
            _acceptedInput = input.acceptingInput;
            _sentNavigation = EventSystem.current.sendNavigationEvents;
            input.acceptingInput = false;
            input.inputActions.Enabled = false;
            EventSystem.current.sendNavigationEvents = false;
        }

        internal static void Allow()
        {
            if (!IsBlocked)
            {
                return;
            }

            IsBlocked = false;
            var input = InputHandler.UnsafeInstance;
            if (input)
            {
                input.acceptingInput = _acceptedInput;
                input.inputActions.Enabled = true;
            }

            if (EventSystem.current)
            {
                EventSystem.current.sendNavigationEvents = _sentNavigation;
            }
        }
    }
}
