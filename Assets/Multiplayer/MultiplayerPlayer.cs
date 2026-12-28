using ReadyOrNot.Characters;
using ReadyOrNot.Player;
using Unity.Netcode;
using UnityEngine;

namespace ReadyOrNot.Multiplayer
{
    [RequireComponent(typeof(CharacterInput), typeof(CharacterMotor), typeof(CharacterController))]
    [RequireComponent(typeof(CharacterInstance), typeof(Combatant))]
    public sealed class MultiplayerPlayer : NetworkBehaviour
    {
        private const double InputTimeout = 0.35;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly Color[] PlayerColors =
        {
            new(0.47f, 0.80f, 0.95f),
            new(0.98f, 0.72f, 0.38f),
            new(0.59f, 0.90f, 0.68f),
            new(0.86f, 0.66f, 0.95f)
        };

        [SerializeField] private GameObject playerCamera;

        private readonly NetworkVariable<CharacterAnimationMotion> animationMotion = new();
        private CharacterInstance character;
        private Combatant combatant;
        private CharacterAnimation animationDriver;
        private CharacterInput input;
        private CharacterMotor motor;
        private CharacterController body;
        private NetworkTickSystem ticks;
        private Vector2 localMove;
        private float localYaw;
        private bool localSprint;
        private bool localJump;
        private bool localAim;
        private uint moveSequence;
        private uint lastMoveSequence;
        private double lastMoveTime = double.NegativeInfinity;
        private Vector2 serverMove;
        private float serverYaw;
        private bool serverSprint;
        private bool serverJump;
        private bool serverAim;

        private void Awake()
        {
            character = GetComponent<CharacterInstance>();
            combatant = GetComponent<Combatant>();
            animationDriver = GetComponent<CharacterAnimation>();
            input = GetComponent<CharacterInput>();
            motor = GetComponent<CharacterMotor>();
            body = GetComponent<CharacterController>();
        }

        public override void OnNetworkSpawn()
        {
            body.enabled = IsServer;
            TintModel();
            if (IsServer)
                PublishMotion();
            else
            {
                animationMotion.OnValueChanged += ReceiveMotion;
                ReceiveMotion(default, animationMotion.Value);
            }

            if (IsOwner)
            {
                playerCamera.SetActive(true);
                input.MovementSampled += SampleInput;
                input.InteractPressed += RequestDoor;
                input.AbilityPressed += RequestAbility;
                input.enabled = true;
            }

            if (IsServer || IsOwner)
            {
                ticks = NetworkManager.NetworkTickSystem;
                ticks.Tick += OnNetworkTick;
            }
        }

        public override void OnNetworkDespawn()
        {
            if (ticks != null)
                ticks.Tick -= OnNetworkTick;
            animationMotion.OnValueChanged -= ReceiveMotion;
            animationDriver?.SetRemoteMotion(null);
            input.MovementSampled -= SampleInput;
            input.InteractPressed -= RequestDoor;
            input.AbilityPressed -= RequestAbility;
            input.enabled = false;
            playerCamera.SetActive(false);
            body.enabled = false;
        }

        private void PublishMotion()
        {
            if (animationDriver != null)
                animationMotion.Value = animationDriver.CaptureMotion();
        }

        private void ReceiveMotion(CharacterAnimationMotion previous, CharacterAnimationMotion current) =>
            animationDriver?.SetRemoteMotion(current);

        private void TintModel()
        {
            if (character.Model == null)
                return;

            var properties = new MaterialPropertyBlock();
            Color tint = PlayerColors[OwnerClientId % (ulong)PlayerColors.Length];
            foreach (var modelRenderer in character.Model.GetComponentsInChildren<Renderer>(true))
            {
                var materials = modelRenderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    var material = materials[i];
                    if (material == null || !material.HasProperty(BaseColor))
                        continue;

                    modelRenderer.GetPropertyBlock(properties, i);
                    if (properties.isEmpty)
                        modelRenderer.GetPropertyBlock(properties);
                    properties.SetColor(BaseColor, material.GetColor(BaseColor) * tint);
                    modelRenderer.SetPropertyBlock(properties, i);
                }
            }
        }

        private void SampleInput(Vector2 move, float yaw, bool sprint, bool jump, bool aiming)
        {
            localMove = move;
            localYaw = yaw;
            localSprint = sprint;
            localJump |= jump;
            localAim = aiming;
        }

        private void OnNetworkTick()
        {
            if (IsOwner)
            {
                // Send the latest held input, even when it is zero. Jump presses use a reliable RPC.
                bool canControl = input.enabled && !input.ControlsLocked;
                SubmitMoveRpc(++moveSequence, canControl ? localMove : Vector2.zero,
                    localYaw, canControl && localSprint, canControl && localAim);
                if (localJump && canControl)
                    JumpRpc();
                localJump = false;
            }

            if (IsServer)
            {
                bool fresh = Time.unscaledTimeAsDouble - lastMoveTime <= InputTimeout;
                bool canMove = fresh && !combatant.ControlsLocked;
                motor.Simulate(canMove ? serverMove : Vector2.zero, serverYaw,
                    canMove && serverSprint, !combatant.ControlsLocked && serverJump,
                    1f / NetworkManager.NetworkConfig.TickRate, canMove && serverAim);
                serverJump = false;
                PublishMotion();
            }
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner, Delivery = RpcDelivery.Unreliable)]
        private void SubmitMoveRpc(uint sequence, Vector2 move, float yaw, bool sprint, bool aiming)
        {
            if ((int)(sequence - lastMoveSequence) <= 0 ||
                !float.IsFinite(move.x) || !float.IsFinite(move.y) || !float.IsFinite(yaw))
                return;

            lastMoveSequence = sequence;
            lastMoveTime = Time.unscaledTimeAsDouble;
            serverMove = new Vector2(Mathf.Clamp(move.x, -1f, 1f), Mathf.Clamp(move.y, -1f, 1f));
            serverYaw = Mathf.Repeat(yaw, 360f);
            serverSprint = sprint;
            serverAim = aiming;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void JumpRpc()
        {
            if (!combatant.ControlsLocked)
                serverJump = true;
        }

        private void RequestAbility(string action, Vector3 direction, Vector3 aimPoint) =>
            UseAbilityRpc(action, direction, aimPoint);

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void UseAbilityRpc(string action, Vector3 direction, Vector3 aimPoint) =>
            combatant.TryUseAbility(action, direction, aimPoint: aimPoint);

        private void RequestDoor()
        {
            var door = FindFirstObjectByType<MultiplayerDoor>();
            if (door != null && door.IsSpawned && door.IsInReach(transform.position))
                OpenDoorRpc(door.NetworkObject);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void OpenDoorRpc(NetworkObjectReference doorReference)
        {
            if (!combatant.ControlsLocked && doorReference.TryGet(out var target) &&
                target.TryGetComponent(out MultiplayerDoor door))
                door.TryOpen(transform.position);
        }
    }
}
