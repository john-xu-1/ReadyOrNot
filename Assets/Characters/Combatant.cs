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

        private readonly NetworkVariable<CombatSnapshot> snapshot = new();
        private readonly Dictionary<CharacterAbility, double> readyTimes = new();
        private readonly Queue<(CharacterAbility Ability, AbilityContext Context)> releasesAfterPose = new();
        private CharacterInstance character;
        private CharacterAnimation animationDriver;
        private CharacterController body;
        private CharacterMotor motor;
        private (CharacterAbility Ability, AbilityContext Context, int State)? pendingRelease;
        private bool releaseArmed;

        internal static IReadOnlyList<Combatant> Active => active;
        internal bool HasPendingAbilityRelease => pendingRelease.HasValue;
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

        private void OnEnable() => active.Add(this);

        private void OnDisable()
        {
            CancelAbilityRelease();
            releasesAfterPose.Clear();
            active.Remove(this);
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer)
                PublishState();
            else
            {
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
            motor.ResetHitReaction();
            Combat.ExitCombat();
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
                return TryStartAbility(context);

            return action == CharacterAbility.BasicAttackAction && animationDriver?.CanPlayBasicAttack == true &&
                TryStartAbility(context, CharacterAnimation.BasicAttackState);
        }

        internal bool CanStartAbility(AbilityContext context)
        {
            CharacterAbility ability = GetAbility(context.Action);
            return HasCombatAuthority && isActiveAndEnabled && !ControlsLocked && ability != null &&
                (!readyTimes.TryGetValue(ability, out double readyTime) || Time.timeAsDouble >= readyTime) &&
                ability.CanStart(context);
        }

        internal bool TryStartAbility(AbilityContext context, int releaseState = 0)
        {
            if (!CanStartAbility(context))
                return false;

            CharacterAbility ability = GetAbility(context.Action);
            bool waitsForEvent = ability.WaitsForAnimationEvent;
            if (waitsForEvent && (releaseState == 0 || pendingRelease.HasValue))
                return false;

            readyTimes[ability] = Time.timeAsDouble + ability.Cooldown;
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
            if (context.Action == CharacterAbility.BasicAttackAction)
                BasicAttackPerformed?.Invoke(context);
            AbilityPerformed?.Invoke(context);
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
            return true;
        }
    }
}
