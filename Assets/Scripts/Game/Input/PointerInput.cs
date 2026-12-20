using UnityEngine;

namespace Technomancer.Game
{
    /// <summary>Unifies touch (primary finger) and mouse into a single pointer, polled once per frame.</summary>
    public sealed class PointerInput
    {
        public bool Down { get; private set; }
        public bool Held { get; private set; }
        public bool Up { get; private set; }
        public bool Cancelled { get; private set; }
        public Vector2 Position { get; private set; }
        public Vector2 DownPosition { get; private set; }
        public bool IsTouch { get; private set; }
        public bool BackPressed { get; private set; }
        /// <summary>Whether the pointer moved far enough since going down to count as a drag.</summary>
        public bool IsDrag { get; private set; }

        public void Poll()
        {
            Down = Up = Cancelled = false;
            BackPressed = Input.GetKeyDown(KeyCode.Escape);
            if (Input.touchCount > 0)
            {
                IsTouch = true;
                Touch t = Input.GetTouch(0);
                Position = t.position;
                switch (t.phase)
                {
                    case TouchPhase.Began: Down = true; Held = true; break;
                    case TouchPhase.Moved:
                    case TouchPhase.Stationary: Held = true; break;
                    case TouchPhase.Ended: Up = true; Held = false; break;
                    case TouchPhase.Canceled: Up = true; Cancelled = true; Held = false; break;
                }
            }
            else
            {
                if (IsTouch && Held) { Up = true; Cancelled = true; }
                IsTouch = false;
                Position = Input.mousePosition;
                if (Input.GetMouseButtonDown(0)) { Down = true; Held = true; }
                else if (Input.GetMouseButtonUp(0)) { Up = true; Held = false; }
                else Held = Held && Input.GetMouseButton(0);
            }
            if (Down) { DownPosition = Position; IsDrag = false; }
            if (Held || Up)
            {
                float threshold = Mathf.Max(12f, Screen.dpi > 0 ? Screen.dpi * 0.06f : 18f);
                if ((Position - DownPosition).sqrMagnitude > threshold * threshold) IsDrag = true;
            }
        }
    }
}
