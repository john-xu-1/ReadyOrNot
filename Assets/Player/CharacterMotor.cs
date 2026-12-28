using System;
using ReadyOrNot.Characters;
using UnityEngine;

namespace ReadyOrNot.Player
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterController))]
    public sealed class CharacterMotor : MonoBehaviour
    {
        [Header("Movement")]
        [Tooltip("Top walking speed in meters per second.")]
        [SerializeField, Min(0f)] private float walkSpeed = 4f;
        [Tooltip("Top speed while sprint is held, in meters per second.")]
        [SerializeField, Min(0f)] private float sprintSpeed = 6.5f;
        [Tooltip("How quickly ground speed reaches the requested speed, in meters per second squared.")]
        [SerializeField, Min(0f)] private float groundAcceleration = 30f;
        [Tooltip("How quickly the character stops after movement input is released.")]
        [SerializeField, Min(0f)] private float groundBraking = 38f;
        [Tooltip("How fast ground movement changes direction, in degrees per second. Zero makes direction changes instant.")]
        [SerializeField, Min(0f)] private float groundSteeringSpeed = 0f;
        [Tooltip("How quickly input can change horizontal velocity in midair.")]
        [SerializeField, Min(0f)] private float airAcceleration = 8f;
        [Tooltip("How fast the character model turns to face actual travel, in degrees per second.")]
        [SerializeField, Min(0f)] private float turnSpeed = 900f;

        [Header("Aiming")]
        [Tooltip("Fraction of walk speed used while holding aim.")]
        [SerializeField, Range(0.1f, 1f)] private float aimMoveScale = 0.65f;
        [Tooltip("How long a kit that turns to aim holds its shot direction after hip-firing.")]
        [SerializeField, Min(0f)] private float hipFireFacingTime = 0.24f;
        [Tooltip("Time in seconds used to turn toward travel.")]
        [SerializeField, Min(0.01f)] private float facingBlendTime = 0.14f;
        [Tooltip("Time in seconds used to turn toward the camera heading while firing or aiming.")]
        [SerializeField, Min(0.01f)] private float aimFacingBlendTime = 0.09f;

        [Header("Ground")]
        [Tooltip("Layers that can support the character. Slope Limit and Step Offset are on the Character Controller.")]
        [SerializeField] private LayerMask groundLayers = Physics.DefaultRaycastLayers;
        [Tooltip("Maximum drop in meters the character can follow while walking downhill or down a step.")]
        [SerializeField, Min(0f)] private float groundSnapDistance = 0.25f;

        [Header("Jump and Fall")]
        [Tooltip("Jump height in meters on level ground. Set to zero to disable jumping.")]
        [SerializeField, Min(0f)] private float jumpHeight = 1.15f;
        [Tooltip("Downward acceleration in meters per second squared.")]
        [SerializeField, Min(0.01f)] private float gravity = 24f;
        [Tooltip("Maximum downward speed in meters per second.")]
        [SerializeField, Min(0.01f)] private float maxFallSpeed = 35f;
        [Tooltip("Seconds after stepping off an edge during which a jump still works.")]
        [SerializeField, Min(0f)] private float coyoteTime = 0.1f;
        [Tooltip("Seconds before landing during which a jump press is remembered.")]
        [SerializeField, Min(0f)] private float jumpBufferTime = 0.12f;

        private const float GroundHoldSpeed = 2f;
        private CharacterController body;
        private CharacterInstance character;
        private CharacterAnimation animationDriver;
        private RaycastHit[] groundHits = new RaycastHit[8];
        private Vector3 planarVelocity;
        private float verticalSpeed;
        private float coyoteRemaining;
        private float jumpRemaining;
        private Vector3 knockbackVelocity;
        private float knockbackDuration;
        private float knockbackRemaining;
        private float controlLockRemaining;
        private float shotFacingRemaining;
        private float yawVelocity;

        public bool IsGrounded { get; private set; }
        public Vector3 GroundNormal { get; private set; } = Vector3.up;
        public Vector3 Velocity { get; private set; }
        public float VerticalSpeed => verticalSpeed;
        public bool IsSprinting { get; private set; }
        public bool ControlsLocked => controlLockRemaining > 0f;

        private bool TurnToAim => character != null && character.Kit != null && character.Kit.TurnToAim;

        private void Awake()
        {
            body = GetComponent<CharacterController>();
            character = GetComponent<CharacterInstance>();
            animationDriver = GetComponent<CharacterAnimation>();
        }

        internal void ResetHitReaction()
        {
            knockbackRemaining = 0f;
            controlLockRemaining = 0f;
            shotFacingRemaining = 0f;
            yawVelocity = 0f;
        }

        internal void RequestShotFacing()
        {
            if (TurnToAim)
                shotFacingRemaining = hipFireFacingTime;
        }

        /// <summary>Push horizontally with an optional upward hop and suppress movement input during hit stun.</summary>
        public void ApplyKnockback(Vector3 direction, float distance, float duration, float stunDuration,
            float liftHeight = 0f)
        {
            direction.y = 0f;
            knockbackDuration = Mathf.Max(0.01f, duration);
            knockbackRemaining = knockbackDuration;
            knockbackVelocity = direction.normalized * (2f * Mathf.Max(0f, distance) / knockbackDuration);
            if (liftHeight > 0f)
                verticalSpeed = Mathf.Max(verticalSpeed, Mathf.Sqrt(2f * gravity * liftHeight));

            controlLockRemaining = Mathf.Max(controlLockRemaining, stunDuration);
            if (stunDuration > 0f)
                shotFacingRemaining = 0f;
            planarVelocity = Vector3.zero;
            jumpRemaining = 0f;
            coyoteRemaining = 0f;
        }

        /// <summary>Advance the motor once per frame with camera-relative movement and a one-frame jump press.</summary>
        public void Simulate(Vector2 move, float viewYaw, bool sprint, bool jumpPressed, float deltaTime,
            bool aiming = false)
        {
            if (deltaTime <= 0f || !isActiveAndEnabled || !body.enabled)
                return;

            bool controlsLocked = ControlsLocked;
            if (controlsLocked)
            {
                move = Vector2.zero;
                jumpPressed = false;
                aiming = false;
                controlLockRemaining = Mathf.Max(0f, controlLockRemaining - deltaTime);
            }

            Vector3 start = transform.position;
            // PhysX can leave the capsule a skin-width above a supporting surface.
            float slopeUpDot = Mathf.Cos(body.slopeLimit * Mathf.Deg2Rad);
            float contactDistance = body.skinWidth / Mathf.Max(slopeUpDot, 0.5f) + 0.015f;
            RaycastHit support = default;
            bool startedGrounded = verticalSpeed <= 0f &&
                TryGetGround(contactDistance, out support, out _);
            coyoteRemaining = startedGrounded ? coyoteTime : Mathf.Max(0f, coyoteRemaining - deltaTime);
            jumpRemaining = jumpPressed ? jumpBufferTime : Mathf.Max(0f, jumpRemaining - deltaTime);

            move = Vector2.ClampMagnitude(move, 1f);
            bool facingShot = !controlsLocked && TurnToAim &&
                (shotFacingRemaining > 0f || animationDriver?.IsPlayingBasicAttack == true);
            shotFacingRemaining = Mathf.Max(0f, shotFacingRemaining - deltaTime);
            IsSprinting = sprint && !aiming && move.sqrMagnitude > 0f;
            float targetSpeed = IsSprinting ? sprintSpeed : walkSpeed * (aiming ? aimMoveScale : 1f);
            Quaternion viewHeading = Quaternion.Euler(0f, viewYaw, 0f);
            Vector3 desiredVelocity = viewHeading * new Vector3(move.x, 0f, move.y) * targetSpeed;
            UpdatePlanarVelocity(desiredVelocity, startedGrounded, deltaTime);

            bool jumped = jumpHeight > 0f && (jumpPressed || jumpRemaining > 0f) &&
                (startedGrounded || coyoteRemaining > 0f);
            if (jumped)
            {
                verticalSpeed = Mathf.Sqrt(2f * gravity * jumpHeight);
                coyoteRemaining = 0f;
                jumpRemaining = 0f;
            }

            Vector3 movement = planarVelocity * deltaTime;
            if (knockbackRemaining > 0f)
            {
                // Integrate the decaying push so its distance is independent of the simulation step.
                float step = Mathf.Min(knockbackRemaining, deltaTime);
                float end = knockbackRemaining - step;
                movement += knockbackVelocity * (step * (knockbackRemaining + end) / (2f * knockbackDuration));
                knockbackRemaining = end;
            }

            float verticalDisplacement;
            if (startedGrounded && !jumped)
            {
                movement = Vector3.ProjectOnPlane(movement, support.normal).normalized * movement.magnitude;
                verticalSpeed = -GroundHoldSpeed;
                verticalDisplacement = verticalSpeed * deltaTime;
            }
            else
            {
                float initialVerticalSpeed = verticalSpeed;
                verticalSpeed = Mathf.Max(verticalSpeed - gravity * deltaTime, -maxFallSpeed);
                verticalDisplacement = (initialVerticalSpeed + verticalSpeed) * 0.5f * deltaTime;
            }

            CollisionFlags contacts = body.Move(movement + Vector3.up * verticalDisplacement);
            if ((contacts & CollisionFlags.Above) != 0 && verticalSpeed > 0f)
                verticalSpeed = 0f;

            // Snap only when walking off support. A fall or jump must land through regular movement.
            if (startedGrounded && !jumped && groundSnapDistance > contactDistance &&
                TryGetGround(groundSnapDistance, out _, out float drop) && drop > contactDistance)
            {
                body.Move(Vector3.down * (drop + 0.01f));
            }

            IsGrounded = false;
            GroundNormal = Vector3.up;
            if (!jumped && verticalSpeed <= 0f && TryGetGround(contactDistance, out RaycastHit ground, out _))
            {
                IsGrounded = true;
                GroundNormal = ground.normal;
                verticalSpeed = -GroundHoldSpeed;
                coyoteRemaining = coyoteTime;
            }

            Velocity = (transform.position - start) / deltaTime;
            Vector3 travel = new Vector3(Velocity.x, 0f, Velocity.z);
            bool moving = move.sqrMagnitude > 0.001f && travel.sqrMagnitude > 0.01f;
            if (TurnToAim)
                BlendFacing(travel, moving, viewYaw, aiming || facingShot, deltaTime);
            else if (moving)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(travel), turnSpeed * deltaTime);
        }

        private void BlendFacing(Vector3 travel, bool moving, float viewYaw, bool faceView, float deltaTime)
        {
            if (!moving && !faceView)
            {
                yawVelocity = 0f;
                return;
            }

            float targetYaw = faceView ? viewYaw : Mathf.Atan2(travel.x, travel.z) * Mathf.Rad2Deg;
            float blendTime = faceView ? aimFacingBlendTime : facingBlendTime;
            float nextYaw = Mathf.SmoothDampAngle(transform.eulerAngles.y, targetYaw, ref yawVelocity, blendTime, turnSpeed, deltaTime);
            transform.rotation = Quaternion.Euler(0f, nextYaw, 0f);
        }

        private void UpdatePlanarVelocity(Vector3 desiredVelocity, bool grounded, float deltaTime)
        {
            if (!grounded || desiredVelocity.sqrMagnitude == 0f)
            {
                float acceleration = grounded ? groundBraking : airAcceleration;
                planarVelocity = Vector3.MoveTowards(planarVelocity, desiredVelocity, acceleration * deltaTime);
                return;
            }

            // Steer the existing speed independently so an abrupt turn does not have to rebuild momentum.
            float desiredSpeed = desiredVelocity.magnitude;
            float speed = Mathf.MoveTowards(planarVelocity.magnitude, desiredSpeed, groundAcceleration * deltaTime);
            Vector3 direction = desiredVelocity / desiredSpeed;
            if (groundSteeringSpeed > 0f && planarVelocity.sqrMagnitude > 0.0001f)
            {
                float maxTurn = groundSteeringSpeed * deltaTime;
                float angle = Vector3.SignedAngle(planarVelocity, direction, Vector3.up);
                if (Mathf.Abs(angle) > maxTurn)
                {
                    direction = Quaternion.AngleAxis(Mathf.Sign(angle) * maxTurn, Vector3.up) *
                        planarVelocity.normalized;
                }
            }

            planarVelocity = direction * speed;
        }

        private bool TryGetGround(float maxGap, out RaycastHit ground, out float gap)
        {
            const float probeLift = 0.1f;
            float radius = body.radius;
            float castRadius = Mathf.Max(radius - body.skinWidth, radius * 0.5f);
            float radiusDifference = radius - castRadius;
            float minUpDot = Mathf.Max(0.05f, Mathf.Cos(body.slopeLimit * Mathf.Deg2Rad));
            Vector3 lowerCenter = transform.TransformPoint(body.center) -
                Vector3.up * Mathf.Max(0f, body.height * 0.5f - radius);
            Vector3 origin = lowerCenter + Vector3.up * probeLift;
            float reach = probeLift + maxGap + radiusDifference / minUpDot;

            int count;
            while ((count = Physics.SphereCastNonAlloc(origin, castRadius, Vector3.down, groundHits, reach,
                       groundLayers, QueryTriggerInteraction.Ignore)) == groundHits.Length)
            {
                Array.Resize(ref groundHits, groundHits.Length * 2);
            }

            ground = default;
            gap = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = groundHits[i];
                if (hit.distance <= 0f || hit.normal.y < minUpDot || hit.collider.transform.IsChildOf(transform))
                    continue;

                // A sphere can report a blended edge normal. Confirm the supporting face when possible.
                float supportGap = hit.distance - probeLift - radiusDifference / hit.normal.y;
                if (supportGap > maxGap || supportGap >= gap)
                    continue;

                Vector3 faceOrigin = hit.point + hit.normal * 0.04f + Vector3.up * 0.04f;
                if (hit.collider.Raycast(new Ray(faceOrigin, -hit.normal), out RaycastHit face, 0.12f))
                {
                    if (face.normal.y < minUpDot)
                        continue;

                    hit.normal = face.normal;
                }

                ground = hit;
                gap = supportGap;
            }

            return ground.collider != null;
        }
    }
}
