using UnityEngine;
using UnityEngine.EventSystems;

namespace Overcharge
{
    /// <summary>Shared state written by the on-screen touch buttons and read by PlayerController.</summary>
    public static class TouchState
    {
        /// <summary>True on phones/tablets, or after a first real touch. While true the kart auto-accelerates.</summary>
        public static bool Visible;
        public static bool Left, Right, Drift, Brake;
        public static bool ItemTapped, OverdriveTapped;   // one-shot taps, cleared when read
        public static float Steer => (Right ? 1f : 0f) - (Left ? 1f : 0f);
    }

    /// <summary>A button that is "down" for as long as a finger (or the mouse) holds it. Supports multi-touch.</summary>
    public class HoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public System.Action<bool> onChange;
        bool down;
        void Set(bool v) { if (down == v) return; down = v; onChange?.Invoke(v); }
        public void OnPointerDown(PointerEventData e) => Set(true);
        public void OnPointerUp(PointerEventData e) => Set(false);
        public void OnPointerExit(PointerEventData e) => Set(false);
        void OnDisable() => Set(false);
    }
}
