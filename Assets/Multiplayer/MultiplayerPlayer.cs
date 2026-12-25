using ReadyOrNot.Characters;
using ReadyOrNot.Player;
using Unity.Netcode;
using UnityEngine;

namespace ReadyOrNot.Multiplayer
{
    [RequireComponent(typeof(CharacterInput), typeof(CharacterMotor), typeof(CharacterController))]
    [RequireComponent(typeof(CharacterInstance))]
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

        private CharacterInstance character;
        private CharacterInput input;
        private CharacterMotor motor;
        private CharacterController body;
        private NetworkTickSystem ticks;
        private Vector2 localMove;
        private float localYaw;
        private bool localSprint;
        private bool localJump;
        private uint moveSequence;
        private uint lastMoveSequence;
        private double lastMoveTime = double.NegativeInfinity;
        private Vector2 serverMove;
        private float serverYaw;
        private bool serverSprint;
        private bool serverJump;

        private void Awake()
        {
            character = GetComponent<CharacterInstance>();
            input = GetComponent<CharacterInput>();
            motor = GetComponent<CharacterMotor>();
            body = GetComponent<CharacterController>();
        }

        public override void OnNetworkSpawn()
        {
            body.enabled = IsServer;
            TintModel();

            if (IsOwner)
            {
                playerCamera.SetActive(true);
                input.MovementSampled += SampleInput;
                input.InteractPressed += RequestDoor;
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
            input.MovementSampled -= SampleInput;
            input.InteractPressed -= RequestDoor;
            input.enabled = false;
            playerCamera.SetActive(false);
            body.enabled = false;
            character.Combat?.ExitCombat();
        }

        private void TintModel()
        {
            if (character.Model == null)
                return;

            var properties = new MaterialPropertyBlock();
            Color tint = PlayerColors[OwnerClientId % (ulong)PlayerColors.Length];
            foreach (var modelRenderer in character.Model.GetComponentsInChildren<Renderer>(true))
            {
                modelRenderer.GetPropertyBlock(properties);
                properties.SetColor(BaseColor, tint);
                modelRenderer.SetPropertyBlock(properties);
            }
        }

        private void SampleInput(Vector2 move, float yaw, bool sprint, bool jump)
        {
            localMove = move;
            localYaw = yaw;
            localSprint = sprint;
            localJump |= jump;
        }

        private void OnNetworkTick()
        {
            if (IsOwner)
            {
                // Send the latest held input, even when it is zero. Jump presses use a reliable RPC.
                SubmitMoveRpc(++moveSequence, input.enabled ? localMove : Vector2.zero,
                    localYaw, input.enabled && localSprint);
                if (localJump && input.enabled)
                    JumpRpc();
                localJump = false;
            }

            if (IsServer)
            {
                bool fresh = Time.unscaledTimeAsDouble - lastMoveTime <= InputTimeout;
                motor.Simulate(fresh ? serverMove : Vector2.zero, serverYaw,
                    fresh && serverSprint, serverJump, 1f / NetworkManager.NetworkConfig.TickRate);
                serverJump = false;
            }
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner, Delivery = RpcDelivery.Unreliable)]
        private void SubmitMoveRpc(uint sequence, Vector2 move, float yaw, bool sprint)
        {
            if ((int)(sequence - lastMoveSequence) <= 0 ||
                !float.IsFinite(move.x) || !float.IsFinite(move.y) || !float.IsFinite(yaw))
                return;

            lastMoveSequence = sequence;
            lastMoveTime = Time.unscaledTimeAsDouble;
            serverMove = new Vector2(Mathf.Clamp(move.x, -1f, 1f), Mathf.Clamp(move.y, -1f, 1f));
            serverYaw = Mathf.Repeat(yaw, 360f);
            serverSprint = sprint;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void JumpRpc() => serverJump = true;

        private void RequestDoor()
        {
            var door = FindFirstObjectByType<MultiplayerDoor>();
            if (door != null && door.IsSpawned && door.IsInReach(transform.position))
                OpenDoorRpc(door.NetworkObject);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void OpenDoorRpc(NetworkObjectReference doorReference)
        {
            if (doorReference.TryGet(out var target) && target.TryGetComponent(out MultiplayerDoor door))
                door.TryOpen(transform.position);
        }
    }
}
