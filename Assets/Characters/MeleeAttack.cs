using UnityEngine;

namespace ReadyOrNot.Characters
{
    [CreateAssetMenu(fileName = "Melee Ability", menuName = "Characters/Abilities/Melee")]
    public sealed class MeleeAttack : CharacterAbility
    {
        [SerializeField, Min(0.1f)] private float range = 1.45f;
        [Tooltip("Full angle in degrees for finding a target when the caster does not pass one.")]
        [SerializeField, Range(1f, 180f)] private float aimCone = 100f;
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

        public override bool TryExecute(AbilityContext context)
        {
            Combatant source = context.Source;
            if (context.Target != null)
            {
                return CanReach(source, context.Target) &&
                    context.Target.ReceiveHit(CreateDamage(context), context.Direction, hitReaction);
            }

            Combatant target = FindTarget(context);
            if (target != null)
                target.ReceiveHit(CreateDamage(context), target.HitCenter - source.HitCenter, hitReaction);

            // A swing spends the cooldown even when it misses.
            return true;
        }

        private Combatant FindTarget(AbilityContext context)
        {
            Combatant source = context.Source;
            Vector3 origin = source.HitCenter;
            Vector3 direction = context.Direction;
            if (context.AimPoint is Vector3 point)
            {
                Vector3 offset = point - origin;
                float aimDistanceSquared = offset.sqrMagnitude;
                if (float.IsFinite(aimDistanceSquared) && aimDistanceSquared > 0.0001f)
                    direction = offset.normalized;
            }

            float minimumDot = Mathf.Cos(aimCone * 0.5f * Mathf.Deg2Rad);
            Combatant closest = null;
            float closestDistanceSquared = range * range;
            foreach (Combatant candidate in Combatant.Active)
            {
                float distanceSquared = (candidate.transform.position - source.transform.position).sqrMagnitude;
                if (distanceSquared > closestDistanceSquared ||
                    Vector3.Dot(direction, (candidate.HitCenter - origin).normalized) < minimumDot ||
                    !CanReach(source, candidate))
                    continue;

                closest = candidate;
                closestDistanceSquared = distanceSquared;
            }

            return closest;
        }
    }
}
