using ReadyOrNot.Characters;
using ReadyOrNot.Player;
using Unity.Netcode;
using UnityEngine;

namespace ReadyOrNot.Enemies
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterMotor), typeof(Combatant))]
    public sealed class CubeEnemy : NetworkBehaviour
    {
        [Header("Targeting")]
        [Tooltip("Detect living players within this distance in meters. The yellow gizmo shows this range.")]
        [SerializeField, Min(0.1f)] private float aggroRange = 8f;
        [Tooltip("Place the highest-priority rule first. If the rules tie, the closest player wins.")]
        [SerializeField] private EnemyTargetRule[] targetRules;

        private CharacterMotor motor;
        private Combatant combatant;

        public Combatant Target { get; private set; }

        private void Awake()
        {
            motor = GetComponent<CharacterMotor>();
            combatant = GetComponent<Combatant>();
        }

        public override void OnNetworkDespawn() => Target = null;

        private void Update()
        {
            if (!combatant.HasCombatAuthority)
                return;

            float deltaTime = Time.deltaTime;
            Target = combatant.ControlsLocked ? null : SelectTarget();
            if (Target == null)
            {
                motor.Simulate(Vector2.zero, 0f, false, false, deltaTime);
                return;
            }

            Vector3 offset = Target.transform.position - transform.position;
            offset.y = 0f;
            float yaw = Mathf.Atan2(offset.x, offset.z) * Mathf.Rad2Deg;
            CharacterAbility attack = combatant.Attack;
            bool canReach = attack is MeleeAttack melee ? melee.CanReach(combatant, Target) : attack != null;
            Vector2 move = !canReach && offset.sqrMagnitude > 0.0001f ? Vector2.up : Vector2.zero;
            motor.Simulate(move, yaw, false, false, deltaTime);
            if (canReach)
            {
                Vector3 direction = Target.HitCenter - combatant.HitCenter;
                combatant.TryBasicAttack(direction.sqrMagnitude > 0.0001f ? direction.normalized : transform.forward, Target);
            }
        }

        private Combatant SelectTarget()
        {
            Combatant best = null;
            float bestDistance = float.PositiveInfinity;
            float rangeSquared = aggroRange * aggroRange;
            foreach (Combatant candidate in Combatant.Active)
            {
                if (!candidate.CanBeHitBy(combatant.Team))
                    continue;

                float distance = (candidate.transform.position - transform.position).sqrMagnitude;
                if (distance > rangeSquared || (best != null && !Prefers(candidate, best, distance, bestDistance)))
                    continue;

                best = candidate;
                bestDistance = distance;
            }

            return best;
        }

        private bool Prefers(Combatant candidate, Combatant current, float distance, float currentDistance)
        {
            if (targetRules != null)
            {
                foreach (EnemyTargetRule rule in targetRules)
                {
                    if (rule == null)
                        continue;

                    int comparison = rule.Compare(candidate, current);
                    if (comparison != 0)
                        return comparison > 0;
                }
            }

            return distance < currentDistance;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.74f, 0.15f);
            Gizmos.DrawWireSphere(transform.position, aggroRange);
            Combatant actor = GetComponent<Combatant>();
            if (actor != null && actor.Attack is MeleeAttack melee)
            {
                Gizmos.color = new Color(1f, 0.25f, 0.2f);
                Gizmos.DrawWireSphere(transform.position, melee.Range);
            }
        }
    }
}
