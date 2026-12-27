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
            public int Attack;
            public int MaxHealth;
            public int Defense;
            public int Health;
            public bool InCombat;
            public bool Stunned;
        }

        private static readonly List<Combatant> active = new();

        [SerializeField] private CombatTeam team;
        [Tooltip("Used by actors without a character kit.")]
        [SerializeField] private CharacterStats baseStats = new(10, 100, 0);
        [Tooltip("Used by actors without a character kit.")]
        [SerializeField] private BasicAttack basicAttack;

        private readonly NetworkVariable<CombatSnapshot> snapshot = new();
        private CharacterInstance character;
        private CharacterController body;
        private CharacterMotor motor;
        private double nextAttackTime;

        internal static IReadOnlyList<Combatant> Active => active;
        public CombatTeam Team => team;
        public CharacterCombatStats Combat { get; private set; }
        public BasicAttack Attack
        {
            get
            {
                CharacterKit kit = (Application.isPlaying ? character : GetComponent<CharacterInstance>())?.Kit;
                return kit != null ? kit.BasicAttack : basicAttack;
            }
        }
        public bool IsAlive => Combat is { CurrentHealth: > 0 };
        public bool ControlsLocked => !IsAlive || (IsSpawned && !IsServer ? snapshot.Value.Stunned : motor.ControlsLocked);
        public bool HasCombatAuthority => IsSpawned ? IsServer : Unity.Netcode.NetworkManager.Singleton?.IsListening != true;
        public Vector3 HitCenter => transform.TransformPoint(body.center);

        public event Action<AttackContext> BasicAttackPerformed;

        private void Awake()
        {
            body = GetComponent<CharacterController>();
            motor = GetComponent<CharacterMotor>();
            character = GetComponent<CharacterInstance>();
            CharacterKit kit = character?.Kit;
            Combat = new CharacterCombatStats(kit != null ? kit.BaseStats : baseStats);
        }

        private void OnEnable() => active.Add(this);

        private void OnDisable() => active.Remove(this);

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
            nextAttackTime = 0;
            motor.ResetHitReaction();
            Combat.ExitCombat();
        }

        private void LateUpdate()
        {
            if (IsSpawned && IsServer)
                PublishState();
        }

        private void PublishState()
        {
            CharacterStats stats = Combat.CurrentStats;
            snapshot.Value = new CombatSnapshot
            {
                Attack = stats.Attack,
                MaxHealth = stats.MaxHealth,
                Defense = stats.Defense,
                Health = Combat.CurrentHealth,
                InCombat = Combat.IsInCombat,
                Stunned = motor.ControlsLocked
            };
        }

        private void ReceiveState(CombatSnapshot previous, CombatSnapshot current)
        {
            if (current.MaxHealth > 0)
                Combat.ApplyNetworkState(current.InCombat,
                    new CharacterStats(current.Attack, current.MaxHealth, current.Defense), current.Health);
        }

        public bool TryBasicAttack(Vector3 direction, Combatant target = null)
        {
            double now = Time.timeAsDouble;
            BasicAttack attack = Attack;
            float lengthSquared = direction.sqrMagnitude;
            if (!HasCombatAuthority || !isActiveAndEnabled || ControlsLocked || attack == null ||
                now < nextAttackTime || !float.IsFinite(lengthSquared) || lengthSquared < 0.0001f)
                return false;

            var context = new AttackContext(this, direction.normalized, target);
            nextAttackTime = now + attack.Cooldown;
            if (!attack.TryExecute(context))
            {
                nextAttackTime = now;
                return false;
            }

            motor.ReactToBasicAttack(context.Direction);
            Combat.EnterCombat();
            BasicAttackPerformed?.Invoke(context);
            return true;
        }

        public bool CanBeHitBy(CombatTeam attacker) => team != attacker && isActiveAndEnabled && IsAlive;

        public bool ReceiveHit(CombatTeam attacker, int damage, Vector3 direction, HitReaction reaction)
        {
            if (!HasCombatAuthority || !CanBeHitBy(attacker) || !body.enabled || (damage <= 0 && !reaction.HasEffect))
                return false;

            Combat.EnterCombat();
            Combat.ApplyDamage(damage);
            if (reaction.HasEffect)
                motor.ApplyKnockback(direction, reaction.Distance, reaction.Duration, reaction.Stun, reaction.Lift);
            return true;
        }
    }
}
