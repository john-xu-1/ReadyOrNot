using System;
using ReadyOrNot.Characters;
using UnityEngine;

namespace ReadyOrNot.Player
{
    [DefaultExecutionOrder(-10)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    public sealed class OrbitCamera : MonoBehaviour
    {
        private const float HipFireReticleAlpha = 0.8f;

        [Header("Follow")]
        [Tooltip("Character root. The orbit pivot is measured up from its world position.")]
        [SerializeField] private Transform target;
        [Tooltip("Height of the orbit pivot above the target, in meters.")]
        [SerializeField, Min(0f)] private float pivotHeight = 1.5f;
        [Tooltip("Preferred distance behind the orbit pivot, in meters.")]
        [SerializeField, Min(0.1f)] private float followDistance = 3.1f;
        [Tooltip("Sideways offset in meters. Positive values place the camera over the right shoulder.")]
        [SerializeField] private float shoulderOffset = 0.7f;
        [Tooltip("Starting vertical angle. Positive angles look down.")]
        [SerializeField, Range(-85f, 85f)] private float startingPitch = 6f;

        [Header("Aim")]
        [SerializeField, Min(0.1f)] private float aimDistance = 2.45f;
        [SerializeField, Range(0.25f, 1f)] private float aimFovScale = 0.78f;
        [SerializeField, Min(0.01f)] private float aimBlendTime = 0.16f;
        [SerializeField] private CanvasGroup aimReticle;

        [Header("Look Limits")]
        [SerializeField, Range(-85f, 85f)] private float minimumPitch = -60f;
        [SerializeField, Range(-85f, 85f)] private float maximumPitch = 65f;

        [Header("Obstructions")]
        [Tooltip("Layers that can move the camera closer. Trigger colliders and the target hierarchy are ignored.")]
        [SerializeField] private LayerMask obstructionLayers = Physics.DefaultRaycastLayers;
        [Tooltip("Minimum radius of the camera collision probe in meters. It grows if the near clip plane needs more room.")]
        [SerializeField, Min(0.01f)] private float collisionRadius = 0.22f;
        [Tooltip("Extra distance to leave between the probe and an obstruction.")]
        [SerializeField, Min(0f)] private float wallPadding = 0.05f;
        [Tooltip("How fast the camera moves back out after clearing a wall, in meters per second.")]
        [SerializeField, Min(0.01f)] private float returnSpeed = 6f;
        [Tooltip("Optional close-range visual for targets that do not use Character Instance.")]
        [SerializeField] private GameObject closeRangeVisual;
        [Tooltip("Hide the target model below this distance from the orbit pivot. Set to zero to always show it.")]
        [SerializeField, Min(0f)] private float hideVisualDistance = 0.7f;

        private Camera view;
        private CharacterInstance character;
        private RaycastHit[] hits = new RaycastHit[8];
        private Collider[] overlaps = new Collider[8];
        private float pitch;
        private float currentDistance;
        private float normalFov;
        private float aimBlend;
        private bool aiming;
        private bool reticleVisible;
        private bool placed;
        private bool visualHidden;

        public float Yaw { get; private set; }
        public float CurrentDistance => currentDistance;
        public Ray AimRay => view.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));

        private void Awake()
        {
            view = GetComponent<Camera>();
            normalFov = view.fieldOfView;
            if (target != null)
                character = target.GetComponent<CharacterInstance>();
            Yaw = target != null ? target.eulerAngles.y : transform.eulerAngles.y;
            pitch = Mathf.Clamp(startingPitch, minimumPitch, maximumPitch);
        }

        private void OnValidate() => maximumPitch = Mathf.Max(minimumPitch, maximumPitch);

        private void OnDisable()
        {
            placed = false;
            aiming = false;
            aimBlend = 0f;
            view.fieldOfView = normalFov;
            if (aimReticle != null)
                aimReticle.alpha = 0f;
            UpdateVisual(false);
        }

        public void SetAiming(bool value) => aiming = value;

        public void SetReticleVisible(bool value)
        {
            reticleVisible = value;
            if (aimReticle != null && !value)
                aimReticle.alpha = 0f;
        }

        /// <summary>Apply yaw and pitch deltas in degrees. The input source owns sensitivity and inversion.</summary>
        public void AddLook(Vector2 degrees)
        {
            Yaw = Mathf.Repeat(Yaw + degrees.x, 360f);
            pitch = Mathf.Clamp(pitch + degrees.y, minimumPitch, maximumPitch);
        }

        private void LateUpdate()
        {
            if (target == null)
                return;

            aimBlend = Mathf.MoveTowards(aimBlend, aiming ? 1f : 0f, Time.deltaTime / aimBlendTime);
            float zoom = Mathf.SmoothStep(0f, 1f, aimBlend);
            view.fieldOfView = Mathf.Lerp(normalFov, normalFov * aimFovScale, zoom);
            if (aimReticle != null)
                aimReticle.alpha = reticleVisible ? Mathf.Lerp(HipFireReticleAlpha, 1f, zoom) : 0f;

            Quaternion rotation = Quaternion.Euler(pitch, Yaw, 0f);
            Vector3 pivot = target.position + Vector3.up * pivotHeight;
            float distance = Mathf.Lerp(followDistance, aimDistance, zoom);
            Vector3 offset = rotation * new Vector3(shoulderOffset, 0f, -distance);
            float preferredDistance = offset.magnitude;
            Vector3 boomDirection = offset / preferredDistance;
            float nearHeight = view.nearClipPlane * Mathf.Tan(view.fieldOfView * Mathf.Deg2Rad * 0.5f);
            float nearWidth = nearHeight * view.aspect;
            float radius = Mathf.Max(collisionRadius,
                new Vector3(nearWidth, nearHeight, view.nearClipPlane).magnitude);

            // Sweep the full shoulder offset so walls bring the camera inward and toward the center together.
            float clearDistance = FindClearDistance(pivot, boomDirection, radius, preferredDistance, out float sweepStart);
            // Retract immediately to avoid clipping. Ease out when an obstruction clears.
            currentDistance = placed
                ? Mathf.Clamp(Mathf.MoveTowards(currentDistance, clearDistance, returnSpeed * Time.deltaTime),
                    sweepStart, clearDistance)
                : clearDistance;
            transform.SetPositionAndRotation(pivot + boomDirection * currentDistance, rotation);
            placed = true;
            UpdateVisual(currentDistance < hideVisualDistance);
        }

        private float FindClearDistance(Vector3 pivot, Vector3 direction, float radius, float limit, out float sweepStart)
        {
            sweepStart = 0f;
            if (OverlapsWorld(pivot, radius))
            {
                if (OverlapsWorld(pivot, 0.01f))
                    return 0f;

                // Sweeps skip initial overlaps. Find a clear start without crossing a wall along the sight line.
                limit = CastDistance(pivot, direction, 0f, limit);
                float step = radius * 0.5f;
                int samples = Mathf.CeilToInt(limit / step);
                for (int i = 1; i <= samples; i++)
                {
                    float distance = Mathf.Min(i * step, limit);
                    Vector3 start = pivot + direction * distance;
                    if (OverlapsWorld(start, radius))
                        continue;

                    sweepStart = distance;
                    return distance + CastDistance(start, direction, radius, limit - distance);
                }

                return 0f;
            }

            return CastDistance(pivot, direction, radius, limit);
        }

        private float CastDistance(Vector3 origin, Vector3 direction, float radius, float distance)
        {
            if (distance <= 0f)
                return 0f;

            int count;
            while ((count = radius > 0f
                       ? Physics.SphereCastNonAlloc(origin, radius, direction, hits, distance,
                           obstructionLayers, QueryTriggerInteraction.Ignore)
                       : Physics.RaycastNonAlloc(origin, direction, hits, distance,
                           obstructionLayers, QueryTriggerInteraction.Ignore)) == hits.Length)
            {
                Array.Resize(ref hits, hits.Length * 2);
            }

            for (int i = 0; i < count; i++)
            {
                if (!hits[i].collider.transform.IsChildOf(target))
                    distance = Mathf.Min(distance, Mathf.Max(0f, hits[i].distance - wallPadding));
            }

            return distance;
        }

        private bool OverlapsWorld(Vector3 position, float radius)
        {
            int count;
            while ((count = Physics.OverlapSphereNonAlloc(position, radius, overlaps, obstructionLayers,
                       QueryTriggerInteraction.Ignore)) == overlaps.Length)
            {
                Array.Resize(ref overlaps, overlaps.Length * 2);
            }

            for (int i = 0; i < count; i++)
            {
                if (!overlaps[i].transform.IsChildOf(target))
                    return true;
            }

            return false;
        }

        private void UpdateVisual(bool hide)
        {
            if (character != null)
            {
                character.SetModelHidden(hide);
                return;
            }

            if (closeRangeVisual == null || target == null || closeRangeVisual == target.gameObject ||
                !closeRangeVisual.transform.IsChildOf(target))
                return;

            if (hide && !visualHidden && closeRangeVisual.activeSelf)
            {
                closeRangeVisual.SetActive(false);
                visualHidden = true;
            }
            else if (!hide && visualHidden)
            {
                closeRangeVisual.SetActive(true);
                visualHidden = false;
            }
        }
    }
}
