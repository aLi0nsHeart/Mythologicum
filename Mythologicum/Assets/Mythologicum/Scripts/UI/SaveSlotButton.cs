using System;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Mythologicum
{
    /// <summary>Keeps mouse activation distinct from selection caused by keyboard or pointer focus.</summary>
    public sealed class SaveSlotButton : Button
    {
        public Func<bool> IsSlotSelected { private get; set; }
        public bool RepeatedPointerClick { get; private set; }
        private bool pointerPressed, selectedBeforePress;

        public override void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left)
            {
                pointerPressed = true;
                selectedBeforePress = IsSlotSelected?.Invoke() == true;
            }
            base.OnPointerDown(eventData);
        }

        public override void OnPointerClick(PointerEventData eventData)
        {
            RepeatedPointerClick = eventData.button == PointerEventData.InputButton.Left && pointerPressed && selectedBeforePress;
            try { base.OnPointerClick(eventData); }
            finally { RepeatedPointerClick = false; pointerPressed = false; }
        }

        protected override void OnDisable()
        {
            RepeatedPointerClick = pointerPressed = false;
            base.OnDisable();
        }
    }
}
