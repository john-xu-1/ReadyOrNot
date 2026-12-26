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

        internal struct CombatSnapshot : INetworkSerializeByMemcpy
        {
            public int Attack;
            public int MaxHealth;
            public int Defense;
            public int Health;
            public bool InCombat;
            public bool ControlsLocked;
        }

        private readonly NetworkVariable<CombatSnapshot> combatSnapshot = new();
        private readonly NetworkVariable<CharacterAnimationMotion> animationMotion = new();
        private CharacterInstance character;
        private CharacterAnimation animationDriver;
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
            animationDriver = GetComponent<CharacterAnimation>();
            input = GetComponent<CharacterInput>();
            motor = GetComponent<CharacterMotor>();
            body = GetComponent<CharacterController>();
        }

        public override void OnNetworkSpawn()
        {
            body.enabled = IsServer;
            animationDriver?.SetAttackNetworkClock(NetworkManager);
            TintModel();
            if (IsServer)
                PublishState();
            else
            {
                combatSnapshot.OnValueChanged += ReceiveCombat;
                ReceiveCombat(default, combatSnapshot.Value);
                animationMotion.OnValueChanged += ReceiveMotion;
                ReceiveMotion(default, animationMotion.Value);
            }

            if (IsOwner)
            {
                playerCamera.SetActive(true);
                input.MovementSampled += SampleInput;
                input.InteractPressed += RequestDoor;
                input.NormalAttackPressed += RequestNormalAttack;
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
            combatSnapshot.OnValueChanged -= ReceiveCombat;
            animationMotion.OnValueChanged -= ReceiveMotion;
            animationDriver?.SetRemoteMotion(null);
            animationDriver?.SetAttackNetworkClock(null);
            input.MovementSampled -= SampleInput;
            input.InteractPressed -= RequestDoor;
            input.NormalAttackPressed -= RequestNormalAttack;
            input.RemoteControlsLocked = false;
            input.enabled = false;
            playerCamera.SetActive(false);
            body.enabled = false;
            character.Combat?.ExitCombat();
        }

        private void PublishState()
        {
            if (animationDriver != null)
                animationMotion.Value = animationDriver.CaptureMotion();

            var combat = character.Combat;
            if (combat == null)
                return;

            combatSnapshot.Value = new CombatSnapshot
            {
                Attack = combat.CurrentStats.Attack,
                MaxHealth = combat.CurrentStats.MaxHealth,
                Defense = combat.CurrentStats.Defense,
                Health = combat.CurrentHealth,
                InCombat = combat.IsInCombat,
                ControlsLocked = motor.ControlsLocked
            };
        }

        private void ReceiveMotion(CharacterAnimationMotion previous, CharacterAnimationMotion current) =>
            animationDriver?.SetRemoteMotion(current);

        private void ReceiveCombat(CombatSnapshot previous, CombatSnapshot current)
        {
            input.RemoteControlsLocked = current.ControlsLocked;
            if (current.MaxHealth > 0)
            {
                var stats = new CharacterStats(current.Attack, current.MaxHealth, current.Defense);
                character.Combat?.ApplyNetworkState(current.InCombat, stats, current.Health);
            }
        }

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
                bool canControl = input.enabled && !input.ControlsLocked;
                SubmitMoveRpc(++moveSequence, canControl ? localMove : Vector2.zero,
                    localYaw, canControl && localSprint);
                if (localJump && canControl)
                    JumpRpc();
                localJump = false;
            }

            if (IsServer)
            {
                bool fresh = Time.unscaledTimeAsDouble - lastMoveTime <= InputTimeout;
                motor.Simulate(fresh ? serverMove : Vector2.zero, serverYaw,
                    fresh && serverSprint, serverJump, 1f / NetworkManager.NetworkConfig.TickRate);
                serverJump = false;
                PublishState();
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
        private void JumpRpc()
        {
            if (!motor.ControlsLocked)
                serverJump = true;
        }

        private void RequestNormalAttack() => NormalAttackRpc();

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void NormalAttackRpc() => animationDriver?.QueueNormalAttack();

        private void RequestDoor()
        {
            var door = FindFirstObjectByType<MultiplayerDoor>();
            if (door != null && door.IsSpawned && door.IsInReach(transform.position))
                OpenDoorRpc(door.NetworkObject);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void OpenDoorRpc(NetworkObjectReference doorReference)
        {
            if (!motor.ControlsLocked && doorReference.TryGet(out var target) &&
                target.TryGetComponent(out MultiplayerDoor door))
                door.TryOpen(transform.position);
        }
    }
}
