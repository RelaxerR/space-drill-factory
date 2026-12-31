using SpaceDrill.Core;
using UnityEngine;

namespace SpaceDrill.Runtime
{
    [DefaultExecutionOrder(-100)]
    public sealed class GrayboxMovement : MonoBehaviour
    {
        const float Speed = 4.5f;
        const float Skin = .02f;
        const int Mouse = -1;

        readonly GrayboxJoystick stick = new();
        readonly RaycastHit[] hits = new RaycastHit[16];
        Transform player;
        CapsuleCollider capsule;
        Camera local;
        Camera overview;
        float ringRadius, shoreRadius;
        bool paused;
        bool focused = true;

        public bool IsOverview
        {
            get => overview && overview.enabled;
            set
            {
                stick.Reset();
                local.enabled = !value;
                overview.enabled = value;
                UpdateCameras();
            }
        }

        public void Initialize(Transform scientist, Camera local, Camera overview, float pitch)
        {
            player = scientist;
            ringRadius = (float)BoreRing.Position(0, pitch).Z;
            shoreRadius = GrayboxLayout.ShoreRadius(pitch);
            capsule = player.GetComponent<CapsuleCollider>();
            this.local = local;
            this.overview = overview;
            stick.SetSafeArea(Screen.safeArea);
            IsOverview = false;
        }

        void OnApplicationFocus(bool hasFocus)
        {
            focused = hasFocus;
            if (!focused) stick.Reset();
        }

        void OnApplicationPause(bool isPaused)
        {
            paused = isPaused;
            if (paused) stick.Reset();
        }

        void OnDisable() => stick.Reset();

        void Update()
        {
            if (!player || paused || !focused || IsOverview) return;

            stick.SetSafeArea(Screen.safeArea);
            ReadPointer();
            var axis = stick.Pointer.HasValue ? stick.Axis : new Vector2(
                (Input.GetKey(KeyCode.D) ? 1 : 0) - (Input.GetKey(KeyCode.A) ? 1 : 0),
                (Input.GetKey(KeyCode.W) ? 1 : 0) - (Input.GetKey(KeyCode.S) ? 1 : 0));
            Move(axis, Time.deltaTime);
        }

        void ReadPointer()
        {
            int count = Input.touchCount;
            if (count > 0)
            {
                // Never process an emulated mouse press for the same touch.
                stick.End(Mouse);
                bool tracked = false;
                for (int i = 0; i < count; i++)
                {
                    Touch touch = Input.GetTouch(i);
                    int id = touch.fingerId;
                    if (touch.phase == TouchPhase.Began && (!Planning || PlanningJoystickArea(touch.position)))
                        stick.Begin(id, touch.position);
                    if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
                        stick.End(id);
                    if (stick.Pointer != id) continue;
                    tracked = true;
                    stick.Drag(id, touch.position);
                }
                if (!tracked) stick.Reset();
                return;
            }

            if (stick.Pointer != Mouse && stick.Pointer.HasValue) stick.Reset();
            if (Input.GetMouseButtonDown(0) && (!Planning || PlanningJoystickArea(Input.mousePosition)))
                stick.Begin(Mouse, Input.mousePosition);
            if (Input.GetMouseButton(0)) stick.Drag(Mouse, Input.mousePosition);
            else stick.End(Mouse);
        }

        public void Move(Vector2 axis, float deltaTime)
        {
            if (!player || paused || !focused || IsOverview || deltaTime <= 0 || axis == Vector2.zero)
                return;

            axis = Vector2.ClampMagnitude(axis, 1);
            Vector3 right = Vector3.ProjectOnPlane(local.transform.right, Vector3.up).normalized;
            Vector3 heading = right * axis.x + Vector3.Cross(right, Vector3.up) * axis.y;
            Vector3 position = Slide(player.position, heading * (Speed * deltaTime));
            player.SetPositionAndRotation(position, Quaternion.LookRotation(heading));
        }

        Vector3 Slide(Vector3 position, Vector3 remaining)
        {
            float radius = capsule.radius;
            float limit = shoreRadius - radius - Skin;
            // The scientist is upright, unit scale, feet on the flat XZ surface.
            // Lift the query slightly so the two floor meshes never block their shared seam.
            Vector3 bottom = Vector3.up * (radius + Skin);
            Vector3 top = Vector3.up * (capsule.height - radius);
            for (int pass = 0; pass < 3; pass++)
            {
                Vector3 goal = Vector3.ClampMagnitude(position + remaining, limit);
                remaining = goal - position;
                float distance = remaining.magnitude;
                if (distance < .0001f) break;

                Vector3 direction = remaining / distance;
                int count = Physics.CapsuleCastNonAlloc(position + bottom, position + top, radius,
                    direction, hits, distance + Skin, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                float nearest = distance + Skin;
                Vector3 normal = Vector3.zero;
                for (int i = 0; i < count; i++)
                {
                    RaycastHit hit = hits[i];
                    if (hit.distance >= nearest || hit.collider.transform.IsChildOf(player)) continue;
                    nearest = hit.distance;
                    normal = Vector3.ProjectOnPlane(hit.normal, Vector3.up).normalized;
                }
                if (normal == Vector3.zero) return goal;

                Vector3 step = direction * Mathf.Max(0, nearest - Skin);
                position += step;
                remaining = Vector3.ProjectOnPlane(remaining - step, normal);
            }
            return position;
        }

        void LateUpdate()
        {
            if (player) UpdateCameras();
        }

        void UpdateCameras()
        {
            // Seven metres across at spawn. On the wider shore keep both the
            // scientist (including the pack) and the nearest ring segment in view.
            var ring = Vector3.ClampMagnitude(player.position, ringRadius);
            var target = (player.position + ring) * .5f;
            float offset = Vector3.Distance(target, player.position);
            float halfWidth = Mathf.Max(3.5f, offset + 1.5f, PlanningRange + 1f);
            local.orthographicSize = Mathf.Max(halfWidth / local.aspect, Mathf.Max(5.4f, offset + 2.5f));
            local.transform.position = target - local.transform.forward * 24f;

            Rect safe = Screen.safeArea;
            float inset = Mathf.Max(safe.xMin, Screen.width - safe.xMax);
            float safeFraction = Mathf.Max(.5f, 1 - 2 * inset / Mathf.Max(1, Screen.width));
            overview.orthographicSize = (shoreRadius + 2.5f) / Mathf.Min(1, overview.aspect * safeFraction);
        }

        internal float PlanningRange { get; set; }
        public bool Planning => PlanningRange > 0f;
        internal bool PlanningJoystickArea(Vector2 screen) =>
            Vector2.Distance(screen, stick.Center) <= stick.Radius;

        public GrayboxJoystick Stick => stick;
        internal Vector2 OnMap(Vector3 point) => overview.WorldToScreenPoint(point);
        internal Vector2 MapPosition => OnMap(player.position);
        internal float MapHeading => overview.transform.eulerAngles.y - player.eulerAngles.y;
    }
}
