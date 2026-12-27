using System;
using Unity.Netcode;
using UnityEngine;

namespace ReadyOrNot.Characters
{
    [RequireComponent(typeof(NetworkObject))]
    public sealed class CombatProjectile : NetworkBehaviour
    {
        [SerializeField, Min(0.01f)] private float radius = 0.095f;
        [SerializeField] private LayerMask collisionLayers = Physics.DefaultRaycastLayers;

        private RaycastHit[] hits = new RaycastHit[8];
        private Collider[] overlaps = new Collider[8];
        private CombatTeam attacker;
        private HitReaction reaction;
        private int damage;
        private float speed;
        private float remaining;

        internal void Launch(CombatTeam team, int attackDamage, float travelSpeed, float lifetime, HitReaction hitReaction)
        {
            attacker = team;
            damage = attackDamage;
            speed = travelSpeed;
            remaining = lifetime;
            reaction = hitReaction;
        }

        private void FixedUpdate()
        {
            // Only the instance launched by the authority has flight state.
            if (remaining <= 0f)
                return;

            Vector3 position = transform.position;
            Vector3 direction = transform.forward;
            float step = Mathf.Min(remaining, Time.fixedDeltaTime);
            float distance = speed * step;

            if (TryFindImpact(position, direction, distance, out Combatant target))
            {
                if (target != null)
                    target.ReceiveHit(attacker, damage, direction, reaction);

                Finish();
                return;
            }

            transform.position = position + direction * distance;
            remaining -= step;
            if (remaining <= 0f)
                Finish();
        }

        private bool TryFindImpact(Vector3 position, Vector3 direction, float distance, out Combatant target)
        {
            target = null;
            int count;
            while ((count = Physics.OverlapSphereNonAlloc(position, radius, overlaps, collisionLayers,
                       QueryTriggerInteraction.Ignore)) == overlaps.Length)
            {
                Array.Resize(ref overlaps, overlaps.Length * 2);
            }

            bool blocked = false;
            for (int i = 0; i < count; i++)
            {
                if (!IsImpact(overlaps[i], out Combatant overlapTarget))
                    continue;
                if (overlapTarget == null)
                {
                    target = null;
                    return true;
                }

                blocked = true;
                target = overlapTarget;
            }

            if (blocked)
                return true;

            while ((count = Physics.SphereCastNonAlloc(position, radius, direction, hits, distance, collisionLayers,
                       QueryTriggerInteraction.Ignore)) == hits.Length)
            {
                Array.Resize(ref hits, hits.Length * 2);
            }

            float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = hits[i];
                if (hit.distance >= nearest || !IsImpact(hit.collider, out Combatant hitTarget))
                    continue;

                nearest = hit.distance;
                target = hitTarget;
            }

            return nearest < float.PositiveInfinity;
        }

        private bool IsImpact(Collider collider, out Combatant target)
        {
            target = collider.GetComponentInParent<Combatant>();
            return target == null || target.CanBeHitBy(attacker);
        }

        private void Finish()
        {
            remaining = 0f;
            if (IsSpawned)
                NetworkObject.Despawn();
            else
                Destroy(gameObject);
        }
    }
}
