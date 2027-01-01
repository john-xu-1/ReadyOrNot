using UnityEngine;

namespace ReadyOrNot.Characters
{
    public abstract class PassiveAbility : ScriptableObject
    {
        [Header("Activation Visual")]
        [SerializeField] private CombatVisualEffect activationEffect = new(0.6f);
        [Tooltip("Local offset from the combatant center for the activation effect.")]
        [SerializeField] private Vector3 activationEffectOffset;

        internal bool HasActivationEffect => activationEffect.IsConfigured;

        internal void PlayActivationEffect(Combatant owner) => activationEffect.Play(
            owner.HitCenter + owner.transform.TransformVector(activationEffectOffset), owner.transform.rotation);

        protected void TriggerActivation(Combatant owner) => owner.PlayPassiveActivation(this);

        /// <summary>Create a separate runtime for each combatant equipped with this asset.</summary>
        public abstract PassiveAbilityRuntime CreateRuntime(Combatant owner);
    }

    public abstract class PassiveAbilityRuntime
    {
        public virtual float ModifyCooldown(AbilityContext context, float seconds) => seconds;
        public virtual double ModifyDamageScaling(AbilityContext context, double scaledDamage) => scaledDamage;
        public virtual void OnAbilityPerformed(AbilityContext context) { }
        /// <summary>Called for a confirmed hit after damage or a hit reaction is applied.</summary>
        public virtual void OnAbilityHit(AbilityContext context, Combatant target) { }
        public virtual void OnRemoved() { }
    }
}
