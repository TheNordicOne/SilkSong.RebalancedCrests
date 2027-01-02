using UnityEngine.EventSystems;

namespace RebalancedCrests.Menu
{
    /// <summary>
    /// Keeps the game from reacting to menu keys and to pause while a key is being picked. Otherwise Escape would also
    /// resume the paused game, as it does on every options page.
    /// </summary>
    internal sealed class GameInput
    {
        private bool _isBlocked;
        private bool _acceptedInput;
        private bool _sentNavigation;

        internal void Block()
        {
            var input = InputHandler.UnsafeInstance;
            if (_isBlocked || !input || !EventSystem.current)
            {
                return;
            }

            _isBlocked = true;
            _acceptedInput = input.acceptingInput;
            _sentNavigation = EventSystem.current.sendNavigationEvents;
            input.acceptingInput = false;
            EventSystem.current.sendNavigationEvents = false;
        }

        internal void Allow()
        {
            if (!_isBlocked)
            {
                return;
            }

            _isBlocked = false;
            var input = InputHandler.UnsafeInstance;
            if (input)
            {
                input.acceptingInput = _acceptedInput;
            }

            if (EventSystem.current)
            {
                EventSystem.current.sendNavigationEvents = _sentNavigation;
            }
        }
    }
}
