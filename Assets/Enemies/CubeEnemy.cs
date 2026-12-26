using ReadyOrNot.Player;
using Unity.Netcode;
using UnityEngine;

namespace ReadyOrNot.Enemies
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterMotor))]
    public sealed class CubeEnemy : NetworkBehaviour
    {
        [Header("Targeting")]
        [Tooltip("Detect living players within this distance in meters. The yellow gizmo shows this range.")]
        [SerializeField, Min(0.1f)] private float aggroRange = 8f;
        [Tooltip("Place the highest-priority rule first. If the rules tie, the closest player wins.")]
        [SerializeField] private EnemyTargetRule[] targetRules;

        [Header("Attack")]
        [Tooltip("Maximum distance in meters for a hit. The red gizmo shows this range.")]
        [SerializeField, Min(0.1f)] private float attackRange = 1.45f;
        [Tooltip("HP taken by each hit.")]
        [SerializeField, Min(1)] private int damagePerHit = 12;
        [Tooltip("Minimum seconds between successful hits, even when switching targets.")]
        [SerializeField, Min(0.1f)] private float attackCooldown = 2.5f;
        [Tooltip("Solid layers that can block a hit.")]
        [SerializeField] private LayerMask attackObstructions = Physics.DefaultRaycastLayers;

        [Header("Hit Reaction")]
        [Tooltip("How far the hit pushes a player horizontally in open space, in meters.")]
        [SerializeField, Min(0f)] private float knockbackDistance = 1.6f;
        [Tooltip("How high the hit lifts a grounded player in open space, in meters. Set to zero for a horizontal push.")]
        [SerializeField, Min(0f)] private float knockbackLiftHeight = 0.22f;
        [Tooltip("How long the push lasts, in seconds.")]
        [SerializeField, Min(0.01f)] private float knockbackDuration = 0.22f;
        [Tooltip("How long movement, camera look, jump, and interaction are disabled, in seconds.")]
        [SerializeField, Min(0f)] private float stunDuration = 1f;

        private CharacterMotor motor;
        private CharacterController body;
        private double nextAttackTime;

        public PlayerCombatant Target { get; private set; }

        private void Awake()
        {
            motor = GetComponent<CharacterMotor>();
            body = GetComponent<CharacterController>();
        }

        public override void OnNetworkSpawn() => body.enabled = IsServer;

        public override void OnNetworkDespawn()
        {
            Target = null;
            nextAttackTime = 0;
            body.enabled = true;
        }

        private void Update()
        {
            if (IsSpawned ? !IsServer : Unity.Netcode.NetworkManager.Singleton != null)
                return;

            Simulate(Time.deltaTime, Time.timeAsDouble);
        }

        private void Simulate(float deltaTime, double now)
        {
            Target = SelectTarget();
            if (Target == null)
            {
                motor.Simulate(Vector2.zero, 0f, false, false, deltaTime);
                return;
            }

            Vector3 offset = Target.transform.position - transform.position;
            bool inAttackRange = offset.sqrMagnitude <= attackRange * attackRange;
            offset.y = 0f;
            float yaw = Mathf.Atan2(offset.x, offset.z) * Mathf.Rad2Deg;

            bool clearHit = inAttackRange && HasClearHit(Target);
            Vector2 move = !clearHit && offset.sqrMagnitude > 0.0001f ? Vector2.up : Vector2.zero;
            motor.Simulate(move, yaw, false, false, deltaTime);
            if (!clearHit || now < nextAttackTime ||
                (Target.transform.position - transform.position).sqrMagnitude > attackRange * attackRange)
                return;

            Vector3 pushDirection = Target.transform.position - transform.position;
            pushDirection.y = 0f;
            if (pushDirection.sqrMagnitude < 0.0001f)
                pushDirection = transform.forward;

            if (Target.TakeHit(damagePerHit, pushDirection, knockbackDistance, knockbackDuration, stunDuration,
                    knockbackLiftHeight))
                nextAttackTime = now + attackCooldown;
        }

        private PlayerCombatant SelectTarget()
        {
            PlayerCombatant best = null;
            float bestDistance = float.PositiveInfinity;
            float rangeSquared = aggroRange * aggroRange;
            foreach (PlayerCombatant candidate in PlayerCombatant.Active)
            {
                if (!candidate.CanReceiveHit)
                    continue;

                float distance = (candidate.transform.position - transform.position).sqrMagnitude;
                if (distance > rangeSquared || (best != null && !Prefers(candidate, best, distance, bestDistance)))
                    continue;

                best = candidate;
                bestDistance = distance;
            }

            return best;
        }

        private bool Prefers(PlayerCombatant candidate, PlayerCombatant current, float distance, float currentDistance)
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

        private bool HasClearHit(PlayerCombatant target)
        {
            Vector3 center = transform.TransformPoint(body.center);
            return !Physics.Linecast(center, target.HitCenter, out RaycastHit hit,
                       attackObstructions, QueryTriggerInteraction.Ignore) ||
                   hit.transform.IsChildOf(target.transform);
        }

        private void OnValidate() => attackRange = Mathf.Min(attackRange, aggroRange);

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.74f, 0.15f);
            Gizmos.DrawWireSphere(transform.position, aggroRange);
            Gizmos.color = new Color(1f, 0.25f, 0.2f);
            Gizmos.DrawWireSphere(transform.position, attackRange);
        }
    }
}
