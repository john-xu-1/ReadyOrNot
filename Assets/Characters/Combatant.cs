using System;
using System.Collections.Generic;
using ReadyOrNot.Player;
using Unity.Netcode;
using UnityEngine;

namespace ReadyOrNot.Characters
{
    public enum CombatTeam
    {
        Player,
        Enemy
    }

    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterMotor))]
    public sealed class Combatant : NetworkBehaviour
    {
        private struct CombatSnapshot : INetworkSerializeByMemcpy
        {
            public int Level;
            public int Health;
            public bool InCombat;
            public bool Stunned;
        }

        private static readonly List<Combatant> active = new();

        [SerializeField] private CombatTeam team;
        [Tooltip("Character level used to derive stats from the level-one values.")]
        [SerializeField, Min(1)] private int level = 1;
        [Tooltip("Used by actors without a character kit.")]
        [SerializeField] private CharacterStats baseStats = new(10, 100, 0);
        [Tooltip("Used by actors without a character kit.")]
        [SerializeField] private CharacterAbility basicAttack;
        [Tooltip("Used by actors without a character kit.")]
        [SerializeField] private PassiveAbility[] passives = Array.Empty<PassiveAbility>();

        private readonly NetworkVariable<CombatSnapshot> snapshot = new();
        private readonly Dictionary<CharacterAbility, double> readyTimes = new();
        private readonly Queue<(CharacterAbility Ability, AbilityContext Context)> releasesAfterPose = new();
        private PassiveAbilityRuntime[] passiveRuntimes = Array.Empty<PassiveAbilityRuntime>();
        private CharacterInstance character;
        private CharacterAnimation animationDriver;
        private CharacterController body;
        private CharacterMotor motor;
        private (CharacterAbility Ability, AbilityContext Context, int State)? pendingRelease;
        private bool releaseArmed;
        private bool started;
        private bool passivesEquipped;

        internal static IReadOnlyList<Combatant> Active => active;
        internal bool HasPendingAbilityRelease => pendingRelease.HasValue;
        private IReadOnlyList<PassiveAbility> EquippedPassives => character?.Kit?.Passives ?? passives;
        public CombatTeam Team => team;
        public CharacterCombatStats Combat { get; private set; }
        public CharacterAbility Attack => GetAbility(CharacterAbility.BasicAttackAction);

        public CharacterAbility GetAbility(string action)
        {
            CharacterKit kit = (Application.isPlaying ? character : GetComponent<CharacterInstance>())?.Kit;
            if (kit != null)
                return kit.GetAbility(action);

            return action == CharacterAbility.BasicAttackAction ? basicAttack : null;
        }
        public bool IsAlive => Combat is { CurrentHealth: > 0 };
        public bool ControlsLocked => !IsAlive || (IsSpawned && !IsServer ? snapshot.Value.Stunned : motor.ControlsLocked);
        public bool HasCombatAuthority => IsSpawned ? IsServer : Unity.Netcode.NetworkManager.Singleton?.IsListening != true;
        public Vector3 HitCenter => transform.TransformPoint(body.center);
        public Vector3 AttackOrigin => character != null && character.AttackOrigin != null
            ? character.AttackOrigin.position
            : HitCenter;

        internal Vector3 GetAbilityOrigin(string socket) => character?.FindSocket(socket)?.position ?? AttackOrigin;

        public event Action<AbilityContext> BasicAttackStarted;
        public event Action<AbilityContext> BasicAttackPerformed;
        public event Action<AbilityContext> AbilityPerformed;

        private void Awake()
        {
            body = GetComponent<CharacterController>();
            motor = GetComponent<CharacterMotor>();
            character = GetComponent<CharacterInstance>();
            animationDriver = GetComponent<CharacterAnimation>();
            CharacterKit kit = character?.Kit;
            Combat = new CharacterCombatStats(kit != null ? kit.BaseStats : baseStats, level);
        }

        private void Start()
        {
            started = true;
            EquipPassives();
        }

        private void OnEnable()
        {
            active.Add(this);
            if (started)
                EquipPassives();
        }

        private void OnDisable()
        {
            CancelAbilityRelease();
            releasesAfterPose.Clear();
            active.Remove(this);
            RemovePassives();
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                if (started)
                    EquipPassives();
                PublishState();
            }
            else
            {
                RemovePassives();
                snapshot.OnValueChanged += ReceiveState;
                ReceiveState(default, snapshot.Value);
            }
        }

        public override void OnNetworkDespawn()
        {
            snapshot.OnValueChanged -= ReceiveState;
            CancelAbilityRelease();
            releasesAfterPose.Clear();
            readyTimes.Clear();
            RemovePassives();
            motor.ResetHitReaction();
            Combat.ExitCombat();
        }

        private void EquipPassives()
        {
            if (passivesEquipped || !isActiveAndEnabled || !HasCombatAuthority)
                return;

            passivesEquipped = true;
            IReadOnlyList<PassiveAbility> equipped = EquippedPassives;
            if (equipped.Count == 0)
                return;

            var runtimes = new List<PassiveAbilityRuntime>(equipped.Count);
            foreach (PassiveAbility passive in equipped)
            {
                if (passive != null && passive.CreateRuntime(this) is { } runtime)
                    runtimes.Add(runtime);
            }

            passiveRuntimes = runtimes.ToArray();
        }

        private void RemovePassives()
        {
            PassiveAbilityRuntime[] removed = passiveRuntimes;
            passiveRuntimes = Array.Empty<PassiveAbilityRuntime>();
            passivesEquipped = false;

            foreach (PassiveAbilityRuntime passive in removed)
                passive.OnRemoved();
        }

        private void LateUpdate()
        {
            // The Animator can dispatch events before writing the current frame's bone transforms.
            while (releasesAfterPose.TryDequeue(out var release))
            {
                if (HasCombatAuthority && !ControlsLocked && release.Ability.TryExecute(release.Context))
                    ReportAbilityPerformed(release.Context);
            }

            if (IsSpawned && IsServer)
                PublishState();
        }

        private void PublishState()
        {
            snapshot.Value = new CombatSnapshot
            {
                Level = Combat.Level,
                Health = Combat.CurrentHealth,
                InCombat = Combat.IsInCombat,
                Stunned = motor.ControlsLocked
            };
        }

        private void ReceiveState(CombatSnapshot previous, CombatSnapshot current)
        {
            if (current.Level > 0)
                Combat.ApplyNetworkState(current.InCombat, current.Level, current.Health);
        }

        public bool TryBasicAttack(Vector3 direction, Combatant target = null) =>
            TryUseAbility(CharacterAbility.BasicAttackAction, direction, target);

        public bool TrySetLevel(int newLevel)
        {
            if (!HasCombatAuthority || newLevel < 1 || Combat == null || Combat.Level == newLevel)
                return false;

            Combat.SetLevel(newLevel);
            return true;
        }

        public bool TryUseAbility(string action, Vector3 direction, Combatant target = null, Vector3? aimPoint = null)
        {
            float lengthSquared = direction.sqrMagnitude;
            if (!HasCombatAuthority || !isActiveAndEnabled || ControlsLocked ||
                !float.IsFinite(lengthSquared) || lengthSquared < 0.0001f)
                return false;

            var context = new AbilityContext(action, this, direction.normalized, target, aimPoint);
            CharacterAbility ability = GetAbility(action);
            if (ability == null)
                return false;

            if (action == CharacterAbility.BasicAttackAction)
                motor.RequestShotFacing();

            AbilityAnimation animation = character?.Kit?.GetAbilityAnimation(action);
            if (animation != null)
                return animationDriver != null && animationDriver.TryQueueAbility(context, animation);

            if (!ability.WaitsForAnimationEvent)
                return TryStartAbility(context, 0, out _);

            return action == CharacterAbility.BasicAttackAction && animationDriver?.CanPlayBasicAttack == true &&
                TryStartAbility(context, CharacterAnimation.BasicAttackState, out _);
        }

        internal bool CanStartAbility(AbilityContext context)
        {
            CharacterAbility ability = GetAbility(context.Action);
            return HasCombatAuthority && isActiveAndEnabled && !ControlsLocked && ability != null &&
                (!readyTimes.TryGetValue(ability, out double readyTime) || Time.timeAsDouble >= readyTime) &&
                ability.CanStart(context);
        }

        internal bool TryStartAbility(AbilityContext context, int releaseState, out float cooldown)
        {
            cooldown = 0f;
            if (!CanStartAbility(context))
                return false;

            CharacterAbility ability = GetAbility(context.Action);
            bool waitsForEvent = ability.WaitsForAnimationEvent;
            if (waitsForEvent && (releaseState == 0 || pendingRelease.HasValue))
                return false;

            EquipPassives();
            cooldown = ability.Cooldown;
            foreach (PassiveAbilityRuntime passive in passiveRuntimes)
                cooldown = passive.ModifyCooldown(context, cooldown);

            cooldown = float.IsFinite(cooldown) ? Mathf.Max(0.01f, cooldown) : ability.Cooldown;
            readyTimes[ability] = Time.timeAsDouble + cooldown;
            if (waitsForEvent)
                pendingRelease = (ability, context, releaseState);
            else if (!ability.TryExecute(context))
            {
                readyTimes.Remove(ability);
                return false;
            }

            Combat.EnterCombat();
            if (context.Action == CharacterAbility.BasicAttackAction)
                StartBasicAttack(context);
            if (!waitsForEvent)
                ReportAbilityPerformed(context);
            return true;
        }

        private void StartBasicAttack(AbilityContext context)
        {
            motor.RequestShotFacing();
            BasicAttackStarted?.Invoke(context);
        }

        internal void ArmAbilityRelease() => releaseArmed = pendingRelease.HasValue;

        internal void CancelAbilityRelease()
        {
            pendingRelease = null;
            releaseArmed = false;
        }

        internal void ReleaseAbility(int state, string action = null)
        {
            if (!releaseArmed || pendingRelease is not { } release || release.State != state ||
                (action != null && release.Context.Action != action))
                return;

            // Consume the event now so duplicate markers cannot queue another release.
            CancelAbilityRelease();
            releasesAfterPose.Enqueue((release.Ability, release.Context));
        }

        private void ReportAbilityPerformed(AbilityContext context)
        {
            foreach (PassiveAbilityRuntime passive in passiveRuntimes)
                passive.OnAbilityPerformed(context);

            if (context.Action == CharacterAbility.BasicAttackAction)
                BasicAttackPerformed?.Invoke(context);
            AbilityPerformed?.Invoke(context);
        }

        private void ReportAbilityHit(AbilityContext context, Combatant target)
        {
            if (!HasCombatAuthority || !isActiveAndEnabled || !IsAlive)
                return;

            foreach (PassiveAbilityRuntime passive in passiveRuntimes)
                passive.OnAbilityHit(context, target);
        }

        internal void PlayPassiveActivation(PassiveAbility passive)
        {
            if (!HasCombatAuthority || !passive.HasActivationEffect)
                return;

            if (!IsSpawned)
            {
                passive.PlayActivationEffect(this);
                return;
            }

            IReadOnlyList<PassiveAbility> equipped = EquippedPassives;
            for (int i = 0; i < equipped.Count; i++)
            {
                if (equipped[i] != passive)
                    continue;

                PlayPassiveActivationRpc(i);
                return;
            }
        }

        [Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
        private void PlayPassiveActivationRpc(int index)
        {
            IReadOnlyList<PassiveAbility> equipped = EquippedPassives;
            if (index < 0 || index >= equipped.Count)
                return;

            PassiveAbility passive = equipped[index];
            if (passive != null)
                passive.PlayActivationEffect(this);
        }

        internal double ApplyPassiveDamageScaling(AbilityContext context, double scaledDamage)
        {
            foreach (PassiveAbilityRuntime passive in passiveRuntimes)
                scaledDamage = passive.ModifyDamageScaling(context, scaledDamage);

            return Math.Max(0.0, scaledDamage);
        }

        public bool CanBeHitBy(CombatTeam attacker) => team != attacker && isActiveAndEnabled && IsAlive;

        public bool ReceiveHit(AbilityDamage hit, Vector3 direction, HitReaction reaction)
        {
            if (!HasCombatAuthority || !CanBeHitBy(hit.Team) || !body.enabled)
                return false;

            int damage = hit.BaseDamage > 0.0
                ? DamageFormula.Resolve(hit, Combat.CurrentStats, Combat.Level, UnityEngine.Random.value)
                : 0;
            if (damage == 0 && !reaction.HasEffect)
                return true;

            Combat.EnterCombat();
            Combat.ApplyDamage(damage);
            if (reaction.HasEffect)
                motor.ApplyKnockback(direction, reaction.Distance, reaction.Duration, reaction.Stun, reaction.Lift);
            if (ControlsLocked)
                CancelAbilityRelease();
            if (hit.Context is { } context && context.Source != null)
                context.Source.ReportAbilityHit(context, this);
            return true;
        }
    }
}
