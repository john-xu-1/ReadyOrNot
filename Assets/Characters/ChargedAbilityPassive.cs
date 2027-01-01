using UnityEngine;

namespace ReadyOrNot.Characters
{
    [CreateAssetMenu(fileName = "Charged Ability Passive", menuName = "Characters/Abilities/Passives/Charged Ability")]
    public sealed class ChargedAbilityPassive : PassiveAbility
    {
        private enum ChargeTrigger { AbilityPerformed, AbilityHit }

        [Tooltip("Name of the action that builds charge.")]
        [SerializeField] private string triggerAction = CharacterAbility.BasicAttackAction;
        [SerializeField] private ChargeTrigger chargeTrigger;
        [SerializeField, Min(1)] private int requiredUses = 4;
        [Tooltip("The next completed use of this action spends the charge.")]
        [SerializeField] private string empoweredAction = CharacterAbility.ESkillAction;
        [SerializeField, Min(0f)] private float damageScalingMultiplier = 2f;

        public override PassiveAbilityRuntime CreateRuntime(Combatant owner) =>
            new Runtime(this, owner);

        private sealed class Runtime : PassiveAbilityRuntime
        {
            private readonly ChargedAbilityPassive settings;
            private readonly Combatant owner;
            private int completedUses;

            public Runtime(ChargedAbilityPassive settings, Combatant owner)
            {
                this.settings = settings;
                this.owner = owner;
            }

            private int RequiredUses => Mathf.Max(1, settings.requiredUses);

            public override double ModifyDamageScaling(AbilityContext context, double scaledDamage) =>
                context.Action == settings.empoweredAction && completedUses >= RequiredUses
                    ? scaledDamage * settings.damageScalingMultiplier
                    : scaledDamage;

            public override void OnAbilityPerformed(AbilityContext context)
            {
                if (context.Action == settings.empoweredAction && completedUses >= RequiredUses)
                    completedUses = 0;
                else if (settings.chargeTrigger == ChargeTrigger.AbilityPerformed && context.Action == settings.triggerAction)
                    AddCharge();
            }

            public override void OnAbilityHit(AbilityContext context, Combatant target)
            {
                if (settings.chargeTrigger == ChargeTrigger.AbilityHit && context.Action == settings.triggerAction)
                    AddCharge();
            }

            private void AddCharge()
            {
                if (completedUses >= RequiredUses)
                    return;

                completedUses++;
                if (completedUses == RequiredUses)
                    settings.TriggerActivation(owner);
            }
        }
    }
}
