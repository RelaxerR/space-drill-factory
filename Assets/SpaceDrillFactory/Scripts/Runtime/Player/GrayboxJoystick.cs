using UnityEngine;

namespace SpaceDrill.Runtime
{
    // All pointer coordinates are in screen pixels, from the bottom left.
    public sealed class GrayboxJoystick
    {
        public int? Pointer { get; private set; }
        public Vector2 Axis { get; private set; }
        public Vector2 Center { get; private set; }
        public float Radius { get; private set; }
        Rect area;
        Vector2 origin;

        public void SetSafeArea(Rect safe)
        {
            var next = new Rect(safe.x, safe.y, safe.width, safe.height * .38f);
            if (area == next) return;
            area = next;
            Radius = Mathf.Min(area.width * .12f, area.height * .32f);
            Reset();
        }

        public void Begin(int id, Vector2 position)
        {
            if (Pointer.HasValue || !area.Contains(position) || Radius <= 0) return;
            Pointer = id;
            origin = position;
            // Keep the graphic inside the safe area without introducing movement on tap.
            Center = new Vector2(
                Mathf.Clamp(position.x, area.xMin + Radius, area.xMax - Radius),
                Mathf.Clamp(position.y, area.yMin + Radius, area.yMax - Radius));
        }

        public void Drag(int id, Vector2 position)
        {
            if (Pointer != id) return;
            Vector2 delta = (position - origin) / Radius;
            Axis = delta.sqrMagnitude < .01f ? Vector2.zero : Vector2.ClampMagnitude(delta, 1);
        }

        public void End(int id)
        {
            if (Pointer == id) Reset();
        }

        public void Reset()
        {
            Pointer = null;
            Axis = Vector2.zero;
            Center = area.center;
        }
    }
}
