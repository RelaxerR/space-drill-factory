using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace SpaceDrill.Runtime
{
    // Captures clicks in the world only while a placement or route is being edited.
    public sealed class RelayGroundInput : MonoBehaviour, IPointerClickHandler, IDragHandler
    {
        internal Action<Vector2> Select;

        public void OnPointerClick(PointerEventData data)
        {
            if (data.button == PointerEventData.InputButton.Left)
                Select?.Invoke(data.position);
        }

        public void OnDrag(PointerEventData data) => data.eligibleForClick = false;
    }

}
