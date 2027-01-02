using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RebalancedCrests.Menu
{
    /// <summary>
    /// Something in the custom menu that can be highlighted: a crest, a setting or a button.
    /// - In the options, it is selected through the game's EventSystem by keyboard, controller or hovering.
    /// - In the panel, only the mouse is used, because keyboard and controller still steer Hornet. It is never
    ///   selected there, so the attack or jump button cannot press it.
    /// </summary>
    internal sealed class MenuItem : Selectable, ISubmitHandler, ICancelHandler, IPointerClickHandler
    {
        internal bool MouseOnly { get; set; }

        internal Action<bool> Highlighted { get; set; }

        internal Action<MoveDirection> Moved { get; set; }

        internal Action Submitted { get; set; }

        internal Action Cancelled { get; set; }

        internal Action Clicked { get; set; }

        internal Action RightClicked { get; set; }

        internal static MenuItem Add(RectTransform box, bool mouseOnly)
        {
            box.CatchMouse();
            var item = box.gameObject.AddComponent<MenuItem>();
            item.transition = Transition.None;
            item.MouseOnly = mouseOnly;
            // Unity selects what is clicked unless its navigation is off. Moving is handled in OnMove either way.
            item.navigation = new Navigation { mode = mouseOnly ? Navigation.Mode.None : Navigation.Mode.Explicit };
            return item;
        }

        public override void OnMove(AxisEventData eventData) => Moved?.Invoke(eventData.moveDir);

        public void OnSubmit(BaseEventData eventData) => Submitted?.Invoke();

        public void OnCancel(BaseEventData eventData) => Cancelled?.Invoke();

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left)
            {
                Clicked?.Invoke();
            }
            else if (eventData.button == PointerEventData.InputButton.Right)
            {
                RightClicked?.Invoke();
            }
        }

        public override void OnSelect(BaseEventData eventData)
        {
            base.OnSelect(eventData);
            if (!MouseOnly)
            {
                Highlighted?.Invoke(true);
            }
        }

        public override void OnDeselect(BaseEventData eventData)
        {
            base.OnDeselect(eventData);
            if (!MouseOnly)
            {
                Highlighted?.Invoke(false);
            }
        }

        public override void OnPointerEnter(PointerEventData eventData)
        {
            base.OnPointerEnter(eventData);
            if (MouseOnly)
            {
                Highlighted?.Invoke(true);
            }
        }

        public override void OnPointerExit(PointerEventData eventData)
        {
            base.OnPointerExit(eventData);
            if (MouseOnly)
            {
                Highlighted?.Invoke(false);
            }
        }
    }
}
