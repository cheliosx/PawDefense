using UnityEngine;
using UnityEngine.EventSystems;

namespace PawDefense
{
    sealed class BoardSlotInput : MonoBehaviour, IPointerDownHandler, IInitializePotentialDragHandler, IDragHandler, IPointerUpHandler
    {
        internal BattleHud hud;
        internal int index;

        public void OnInitializePotentialDrag(PointerEventData data) => data.useDragThreshold = false;
        public void OnPointerDown(PointerEventData data)
        {
            if (data.button == PointerEventData.InputButton.Left) hud.PressSlot(index, data.pointerId, data.position);
        }
        public void OnDrag(PointerEventData data) => hud.DragSlot(index, data.pointerId, data.position);
        public void OnPointerUp(PointerEventData data)
        {
            // A cancelled touch has no raycast hit, even if its last position was over a slot.
            var hit = data.pointerCurrentRaycast.gameObject;
            var target = hit ? hit.GetComponent<BoardSlotInput>() : null;
            hud.ReleaseSlot(index, data.pointerId, target ? target.index : -1, hit, data.position);
        }
    }
}
