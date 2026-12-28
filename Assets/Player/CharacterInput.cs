using System;
using System.Collections.Generic;
using ReadyOrNot.Characters;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ReadyOrNot.Player
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterMotor), typeof(Combatant))]
    public sealed class CharacterInput : MonoBehaviour
    {
        [Header("Input")]
        [Tooltip("Input Actions asset with Move, Look, Jump, Sprint, Aim, and Attack actions.")]
        [SerializeField] private InputActionAsset inputActions;
        [Tooltip("Action map containing the movement and look bindings.")]
        [SerializeField] private string actionMap = "Player";
        [Tooltip("Camera that supplies the direction for movement and receives look input.")]
        [SerializeField] private OrbitCamera orbitCamera;

        [Header("Look Sensitivity")]
        [Tooltip("Degrees of rotation per pixel of pointer movement.")]
        [SerializeField, Min(0f)] private float mouseSensitivity = 0.12f;
        [Tooltip("Degrees of rotation per second with the look stick fully tilted.")]
        [SerializeField, Min(0f)] private float stickSensitivity = 180f;
        [Tooltip("Fraction of normal look sensitivity used while holding aim.")]
        [SerializeField, Range(0.1f, 1f)] private float aimLookScale = 0.66f;
        [SerializeField] private bool invertVerticalLook;
        [Tooltip("Capture the pointer for camera movement. Escape releases it and clicking the Game view captures it again.")]
        [SerializeField] private bool lockCursor = true;

        private CharacterMotor motor;
        private Combatant combatant;
        private InputActionAsset localActions;
        private InputActionMap map;
        private InputAction move;
        private InputAction look;
        private InputAction jump;
        private InputAction sprint;
        private InputAction interact;
        private InputAction aim;
        private readonly List<string> queuedAbilities = new();
        private bool cursorCaptured;
        private CursorLockMode previousLockMode;
        private bool previousCursorVisibility;

        public event Action<Vector2, float, bool, bool, bool> MovementSampled;
        public event Action InteractPressed;
        public event Action<string, Vector3, Vector3> AbilityPressed;

        public bool ControlsLocked => combatant.ControlsLocked;

        private void Awake()
        {
            motor = GetComponent<CharacterMotor>();
            combatant = GetComponent<Combatant>();
            if (inputActions != null)
            {
                localActions = Instantiate(inputActions);
                map = localActions.FindActionMap(actionMap);
                move = map?.FindAction("Move");
                look = map?.FindAction("Look");
                jump = map?.FindAction("Jump");
                sprint = map?.FindAction("Sprint");
                interact = map?.FindAction("Interact");
                aim = map?.FindAction("Aim");
            }

            if (move == null || look == null || jump == null || sprint == null || orbitCamera == null)
            {
                Debug.LogError("Character Input needs a camera and an action map with Move, Look, Jump, and Sprint.", this);
                enabled = false;
            }
        }

        private void OnEnable()
        {
            map?.Enable();
            if (orbitCamera != null)
                orbitCamera.SetReticleVisible(true);
            if (lockCursor && Application.isFocused)
                CaptureCursor();
        }

        private void OnDisable()
        {
            queuedAbilities.Clear();
            if (orbitCamera != null)
            {
                orbitCamera.SetAiming(false);
                orbitCamera.SetReticleVisible(false);
            }
            map?.Disable();
            ReleaseCursor();
        }

        private void OnDestroy()
        {
            if (localActions != null)
                Destroy(localActions);
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus)
                ReleaseCursor();
        }

        private void Update()
        {
            bool recaptured = false;
            if (!lockCursor || Keyboard.current?.escapeKey.wasPressedThisFrame == true)
                ReleaseCursor();
            else if (Application.isFocused && Cursor.lockState != CursorLockMode.Locked &&
                     Mouse.current?.leftButton.wasPressedThisFrame == true)
            {
                CaptureCursor();
                recaptured = true;
            }

            float deltaTime = Time.deltaTime;
            bool canControl = !ControlsLocked;
            bool pointerCaptured = !lockCursor || (!recaptured && Cursor.lockState == CursorLockMode.Locked);
            bool aiming = canControl && aim?.IsPressed() == true &&
                (aim.activeControl?.device is not Pointer || pointerCaptured);
            orbitCamera.SetAiming(aiming);
            if (canControl)
            {
                UpdateLook(deltaTime, pointerCaptured, aiming);
                QueueAbilityPresses(pointerCaptured);
            }

            Vector2 movement = canControl ? move.ReadValue<Vector2>() : Vector2.zero;
            bool sprintHeld = canControl && sprint.IsPressed();
            bool jumpPressed = canControl && jump.WasPressedThisFrame();
            if (MovementSampled != null)
                MovementSampled.Invoke(movement, orbitCamera.Yaw, sprintHeld, jumpPressed, aiming);
            else
                motor.Simulate(movement, orbitCamera.Yaw, sprintHeld, jumpPressed, deltaTime, aiming);

            if (canControl && interact?.WasPressedThisFrame() == true)
                InteractPressed?.Invoke();
        }

        private void QueueAbilityPresses(bool pointerCaptured)
        {
            foreach (InputAction action in map.actions)
            {
                if (action.type != InputActionType.Button || !action.WasPressedThisFrame() ||
                    (action.activeControl?.device is Pointer && !pointerCaptured) ||
                    combatant.GetAbility(action.name) == null)
                    continue;

                queuedAbilities.Add(action.name);
                if (action.name == CharacterAbility.BasicAttackAction)
                    motor.RequestShotFacing();
            }
        }

        private void LateUpdate()
        {
            if (queuedAbilities.Count == 0)
                return;

            if (!ControlsLocked)
            {
                // Use the camera pose after the current frame's look input and collision sweep.
                Vector3 direction = AimAbility(out Vector3 aimPoint);
                for (int i = 0; i < queuedAbilities.Count; i++)
                {
                    string action = queuedAbilities[i];
                    if (AbilityPressed != null)
                        AbilityPressed.Invoke(action, direction, aimPoint);
                    else
                        combatant.TryUseAbility(action, direction, aimPoint: aimPoint);
                }
            }

            queuedAbilities.Clear();
        }

        private Vector3 AimAbility(out Vector3 aimPoint)
        {
            Ray ray = orbitCamera.AimRay;
            float distance = 100f;
            foreach (RaycastHit hit in Physics.RaycastAll(ray, distance, Physics.DefaultRaycastLayers,
                         QueryTriggerInteraction.Ignore))
            {
                if (hit.distance >= distance || hit.transform.IsChildOf(transform))
                    continue;

                Combatant target = hit.collider.GetComponentInParent<Combatant>();
                if (target == null || target.CanBeHitBy(combatant.Team))
                    distance = hit.distance;
            }

            Vector3 origin = combatant.AttackOrigin;
            aimPoint = ray.GetPoint(distance);
            Vector3 offset = aimPoint - origin;
            if (Vector3.Dot(offset, ray.direction) > 0.01f)
                return offset.normalized;

            aimPoint = origin + ray.direction * 100f;
            return ray.direction;
        }

        private void UpdateLook(float deltaTime, bool pointerCaptured, bool aiming)
        {
            bool pointerLook = look.activeControl?.device is Pointer;
            if (pointerLook && !pointerCaptured)
                return;

            Vector2 lookInput = look.ReadValue<Vector2>();
            float lookScale = pointerLook ? mouseSensitivity : stickSensitivity * deltaTime;
            lookInput.y *= invertVerticalLook ? 1f : -1f;
            orbitCamera.AddLook(lookInput * (aiming ? lookScale * aimLookScale : lookScale));
        }

        private void CaptureCursor()
        {
            if (!cursorCaptured)
            {
                previousLockMode = Cursor.lockState;
                previousCursorVisibility = Cursor.visible;
                cursorCaptured = true;
            }

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private void ReleaseCursor()
        {
            if (!cursorCaptured)
                return;

            Cursor.lockState = previousLockMode;
            Cursor.visible = previousCursorVisibility;
            cursorCaptured = false;
        }
    }
}
