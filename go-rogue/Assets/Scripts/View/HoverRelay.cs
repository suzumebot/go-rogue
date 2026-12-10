using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace GoRogue.Game
{
    /// <summary>マウスが乗った・離れたことを知らせる（手札の説明に使う。タッチでは知らせない）。</summary>
    internal sealed class HoverRelay : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public Action Entered;
        public Action Exited;

        public void OnPointerEnter(PointerEventData e)
        {
            if (e.pointerId < 0 && Entered != null)
            {
                Entered();
            }
        }

        public void OnPointerExit(PointerEventData e)
        {
            if (e.pointerId < 0 && Exited != null)
            {
                Exited();
            }
        }
    }
}
