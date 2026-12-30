using UnityEngine;
using UnityEngine.EventSystems;

namespace PawDefense
{
    sealed class WorldMapInput : MonoBehaviour, IPointerDownHandler, IInitializePotentialDragHandler,
        IDragHandler, IPointerUpHandler, IScrollHandler
    {
        internal BattleHud hud;
        const int None = int.MinValue;
        int first = None, second = None;
        Vector2 start, a, b;
        bool moved;

        public void ResetTouches() { first = second = None; }
        void OnDisable() => ResetTouches();
        void OnApplicationFocus(bool focused) { if (!focused) ResetTouches(); }
        public void OnInitializePotentialDrag(PointerEventData e) => e.useDragThreshold = false;

        public void OnPointerDown(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left) return;
            if (first == None)
            {
                moved = false;
                first = e.pointerId;
                start = a = e.position;
            }
            else if (second == None && first != e.pointerId)
            {
                second = e.pointerId;
                b = e.position;
                moved = true;
            }
        }

        public void OnDrag(PointerEventData e)
        {
            if (e.pointerId != first && e.pointerId != second) return;
            if (second == None)
            {
                if (!moved && Vector2.Distance(start, e.position) < Screen.width * .014f) return;
                moved = true;
                hud.MoveMap(a, e.position, 1);
                a = e.position;
                return;
            }
            Vector2 center = (a + b) / 2;
            float previous = Vector2.Distance(a, b);
            if (e.pointerId == first) a = e.position; else b = e.position;
            float current = Vector2.Distance(a, b);
            if (current > 10 && previous > 10) hud.MoveMap(center, (a + b) / 2, current / previous);
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (e.pointerId == second) { second = None; return; }
            if (e.pointerId != first) return;
            first = second;
            a = b;
            second = None;
            if (!moved && e.pointerCurrentRaycast.gameObject == gameObject && Vector2.Distance(start, e.position) < Screen.width * .014f)
                hud.TapMap(e.position);
        }

        public void OnScroll(PointerEventData e) => hud.MoveMap(e.position, e.position, Mathf.Pow(1.22f, e.scrollDelta.y));
    }
}
