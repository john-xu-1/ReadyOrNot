using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ReadyOrNot.Player
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterMotor))]
    public sealed class CharacterInput : MonoBehaviour
    {
        [Header("Input")]
        [Tooltip("Input Actions asset with Move (Vector2), Look (Vector2), Jump, Sprint, and optional Attack and Interact actions.")]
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
        [SerializeField] private bool invertVerticalLook;
        [Tooltip("Capture the pointer for camera movement. Escape releases it and clicking the Game view captures it again.")]
        [SerializeField] private bool lockCursor = true;

        private CharacterMotor motor;
        private CharacterAnimation animationDriver;
        private InputActionAsset localActions;
        private InputActionMap map;
        private InputAction move;
        private InputAction look;
        private InputAction jump;
        private InputAction sprint;
        private InputAction attack;
        private InputAction interact;
        private bool cursorCaptured;
        private CursorLockMode previousLockMode;
        private bool previousCursorVisibility;

        public event Action<Vector2, float, bool, bool> MovementSampled;
        public event Action InteractPressed;
        public event Action NormalAttackPressed;

        internal bool RemoteControlsLocked { get; set; }
        public bool ControlsLocked => RemoteControlsLocked || motor.ControlsLocked;

        private void Awake()
        {
            motor = GetComponent<CharacterMotor>();
            animationDriver = GetComponent<CharacterAnimation>();
            if (inputActions != null)
            {
                localActions = Instantiate(inputActions);
                map = localActions.FindActionMap(actionMap);
                move = map?.FindAction("Move");
                look = map?.FindAction("Look");
                jump = map?.FindAction("Jump");
                sprint = map?.FindAction("Sprint");
                attack = map?.FindAction("Attack");
                interact = map?.FindAction("Interact");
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
            if (lockCursor && Application.isFocused)
                CaptureCursor();
        }

        private void OnDisable()
        {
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
            if (canControl)
                UpdateLook(deltaTime, recaptured);

            Vector2 movement = canControl ? move.ReadValue<Vector2>() : Vector2.zero;
            bool sprintHeld = canControl && sprint.IsPressed();
            bool jumpPressed = canControl && jump.WasPressedThisFrame();
            if (MovementSampled != null)
                MovementSampled.Invoke(movement, orbitCamera.Yaw, sprintHeld, jumpPressed);
            else
                motor.Simulate(movement, orbitCamera.Yaw, sprintHeld, jumpPressed, deltaTime);

            if (canControl && interact?.WasPressedThisFrame() == true)
                InteractPressed?.Invoke();

            if (canControl && !recaptured && attack?.WasPressedThisFrame() == true &&
                (!lockCursor || attack.activeControl?.device is not Mouse || Cursor.lockState == CursorLockMode.Locked))
            {
                if (NormalAttackPressed != null)
                    NormalAttackPressed.Invoke();
                else
                    animationDriver?.QueueNormalAttack();
            }
        }

        private void UpdateLook(float deltaTime, bool recaptured)
        {
            bool pointerLook = look.activeControl?.device is Pointer;
            if (pointerLook && lockCursor && (Cursor.lockState != CursorLockMode.Locked || recaptured))
                return;

            Vector2 lookInput = look.ReadValue<Vector2>();
            float lookScale = pointerLook ? mouseSensitivity : stickSensitivity * deltaTime;
            lookInput.y *= invertVerticalLook ? 1f : -1f;
            orbitCamera.AddLook(lookInput * lookScale);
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
