using System;
using UnityEngine;

namespace ReadyOrNot.Characters
{
    public enum AbilityExecutionTiming
    {
        UseTypeDefault,
        OnActivation,
        OnAnimationEvent
    }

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

        [Header("Ability Settings")]
        [Tooltip("Seconds between activations of this ability.")]
        [SerializeField, Min(0.01f)] private float cooldown = 0.5f;
        [Tooltip("Choose when the ability takes effect. Projectiles default to an animation event. Other abilities default to activation.")]
        [SerializeField] private AbilityExecutionTiming executionTiming;
        [Tooltip("Motion value applied to the caster's selected level-scaled stat. Effects that do not scale can ignore this value.")]
        [SerializeField] private AbilityScaling scaling = new(nameof(CharacterStats.Attack), 100f);
        [Tooltip("Multiplier applied to the scaled base damage before crit and mitigation.")]
        [SerializeField, Min(0f)] private float baseDamageMultiplier = 1f;

        public float Cooldown => Mathf.Max(0.01f, cooldown);
        protected virtual AbilityExecutionTiming DefaultExecutionTiming => AbilityExecutionTiming.OnActivation;
        public AbilityExecutionTiming ExecutionTiming => executionTiming == AbilityExecutionTiming.UseTypeDefault
            ? DefaultExecutionTiming
            : executionTiming;
        internal bool WaitsForAnimationEvent => ExecutionTiming == AbilityExecutionTiming.OnAnimationEvent;

        public virtual bool CanStart(AbilityContext context) => true;

        protected double GetScaledMagnitude(AbilityContext context) => scaling.Evaluate(context.Source.Combat.CurrentStats);

        protected AbilityDamage CreateDamage(AbilityContext context)
        {
            CharacterCombatStats stats = context.Source.Combat;
            double damage = GetScaledMagnitude(context) * Mathf.Max(0f, baseDamageMultiplier);
            return new AbilityDamage(context.Source.Team, stats, damage);
        }

        /// <summary>Return true when the ability activates, even when it deals no damage.</summary>
        public abstract bool TryExecute(AbilityContext context);
    }
}
