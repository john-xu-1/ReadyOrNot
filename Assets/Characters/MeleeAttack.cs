using UnityEngine;

namespace ReadyOrNot.Characters
{
    [CreateAssetMenu(fileName = "Melee Attack", menuName = "Characters/Attacks/Melee")]
    public sealed class MeleeAttack : BasicAttack
    {
        [SerializeField, Min(0.1f)] private float range = 1.45f;
        [SerializeField] private LayerMask obstructions = Physics.DefaultRaycastLayers;
        [SerializeField] private HitReaction hitReaction;

        public float Range => range;

        public bool CanReach(Combatant source, Combatant target)
        {
            return target != null && target.CanBeHitBy(source.Team) &&
                (target.transform.position - source.transform.position).sqrMagnitude <= range * range &&
                (!Physics.Linecast(source.HitCenter, target.HitCenter, out RaycastHit hit, obstructions,
                     QueryTriggerInteraction.Ignore) || hit.transform.IsChildOf(target.transform));
        }

        public override bool TryExecute(AttackContext context)
        {
            Combatant source = context.Source;
            return CanReach(source, context.Target) && context.Target.ReceiveHit(source.Team,
                source.Combat.CurrentStats.Attack, context.Direction, hitReaction);
        }
    }
}
