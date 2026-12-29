using System;
using UnityEngine;

namespace ReadyOrNot.Characters
{
    public readonly struct AbilityContext
    {
        public string Action { get; }
        public Combatant Source { get; }
        public Vector3 Direction { get; }
        public Combatant Target { get; }
        public Vector3? AimPoint { get; }

        internal AbilityContext(string action, Combatant source, Vector3 direction, Combatant target, Vector3? aimPoint)
        {
            Action = action;
            Source = source;
            Direction = direction;
            Target = target;
            AimPoint = aimPoint;
        }
    }

    [Serializable]
    public struct HitReaction
    {
        [SerializeField, Min(0f)] private float distance;
        [SerializeField, Min(0.01f)] private float duration;
        [SerializeField, Min(0f)] private float stun;
        [SerializeField, Min(0f)] private float lift;

        public float Distance => distance;
        public float Duration => duration;
        public float Stun => stun;
        public float Lift => lift;
        public bool HasEffect => distance > 0f || stun > 0f || lift > 0f;
    }

    public abstract class CharacterAbility : ScriptableObject
    {
        public const string BasicAttackAction = "Attack";
        public const string ESkillAction = "ESkill";

        [SerializeField, Min(0.01f)] private float cooldown = 0.5f;
        [Tooltip("A percentage of one of the caster's level-scaled base stats. Use zero for a non-damaging ability.")]
        [SerializeField] private AbilityScaling scaling = new(nameof(CharacterStats.Attack), 100f);
        [Tooltip("Multiplier applied to the scaled base damage before crit and mitigation.")]
        [SerializeField, Min(0f)] private float baseDamageMultiplier = 1f;

        public float Cooldown => Mathf.Max(0.01f, cooldown);
        /// <summary>Spawning basic attacks execute at their animation event.</summary>
        public virtual bool SpawnsEntities => false;

        public virtual bool CanStart(AbilityContext context) => true;

        protected AbilityDamage CreateDamage(AbilityContext context)
        {
            CharacterCombatStats stats = context.Source.Combat;
            double damage = scaling.Evaluate(stats.CurrentStats) * Mathf.Max(0f, baseDamageMultiplier);
            return new AbilityDamage(context.Source.Team, stats, damage);
        }

        /// <summary>Return true when the ability activates, even when it deals no damage.</summary>
        public abstract bool TryExecute(AbilityContext context);
    }
}
