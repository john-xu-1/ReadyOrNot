using System;
using Unity.Netcode;
using UnityEngine;

namespace ReadyOrNot.Characters
{
    [RequireComponent(typeof(NetworkObject))]
    public sealed class CombatProjectile : NetworkBehaviour
    {
        private readonly struct Impact
        {
            public readonly Combatant Target;
            public readonly Vector3 Point;
            public readonly Vector3 Normal;
            public readonly float Distance;

            public Impact(Combatant target, Vector3 point, Vector3 normal, float distance)
            {
                Target = target;
                Point = point;
                Normal = normal;
                Distance = distance;
            }
        }

        [SerializeField, Min(0.01f)] private float radius = 0.095f;
        [Tooltip("Optional larger sweep radius against combatants. Zero uses Radius for all collisions.")]
        [SerializeField, Min(0f)] private float combatantHitRadius;
        [SerializeField] private LayerMask collisionLayers = Physics.DefaultRaycastLayers;

        [Header("Visual Effects")]
        [SerializeField] private CombatVisualEffect spawnEffect = new(2f);
        [SerializeField] private CombatVisualEffect hitEffect = new(2f);

        private RaycastHit[] hits = new RaycastHit[8];
        private RaycastHit[] coverHits;
        private Collider[] overlaps = new Collider[8];
        private AbilityDamage damage;
        private HitReaction reaction;
        private float speed;
        private float remaining;

        internal void Launch(AbilityDamage attackDamage, float travelSpeed, float lifetime, HitReaction hitReaction)
        {
            damage = attackDamage;
            speed = travelSpeed;
            remaining = lifetime;
            reaction = hitReaction;
        }

        internal void PlaySpawnEffect() =>
            PlayEffect(false, transform.position, transform.rotation);

        private void FixedUpdate()
        {
            // Only the instance launched by the authority has flight state.
            if (remaining <= 0f)
                return;

            Vector3 position = transform.position;
            Vector3 direction = transform.forward;
            float step = Mathf.Min(remaining, Time.fixedDeltaTime);
            float distance = speed * step;

            if (TryFindImpact(position, direction, distance, out Impact impact))
            {
                if (impact.Target != null)
                    impact.Target.ReceiveHit(damage, direction, reaction);

                PlayEffect(true, impact.Point, Quaternion.FromToRotation(Vector3.forward, impact.Normal));
                Finish();
                return;
            }

            transform.position = position + direction * distance;
            remaining -= step;
            if (remaining <= 0f)
                Finish();
        }

        private bool TryFindImpact(Vector3 position, Vector3 direction, float distance, out Impact impact)
        {
            bool hasImpact = TrySweep(position, direction, distance, radius, false, out impact);
            if (combatantHitRadius <= radius || (hasImpact && impact.Distance == 0f))
                return hasImpact;

            float limit = hasImpact ? impact.Distance : distance;
            if (!TrySweep(position, direction, limit, combatantHitRadius, true, out Impact widerImpact) ||
                (hasImpact && widerImpact.Distance >= limit))
                return hasImpact;

            impact = widerImpact;
            return true;
        }

        private bool TrySweep(Vector3 position, Vector3 direction, float distance, float sweepRadius,
            bool combatantsOnly, out Impact impact)
        {
            impact = default;
            int count;
            while ((count = Physics.OverlapSphereNonAlloc(position, sweepRadius, overlaps, collisionLayers,
                       QueryTriggerInteraction.Ignore)) == overlaps.Length)
            {
                Array.Resize(ref overlaps, overlaps.Length * 2);
            }

            bool blocked = false;
            for (int i = 0; i < count; i++)
            {
                Collider collider = overlaps[i];
                if (!IsImpact(collider, combatantsOnly, out Combatant overlapTarget))
                    continue;

                Vector3 point = collider.ClosestPoint(position);
                if (combatantsOnly && IsBehindCover(position, point))
                    continue;

                Vector3 separation = position - point;
                Vector3 normal = separation.sqrMagnitude > 0.000001f ? separation.normalized : -direction;
                impact = new Impact(overlapTarget, point, normal, 0f);
                if (overlapTarget == null)
                    return true;

                blocked = true;
            }

            if (blocked)
                return true;

            while ((count = Physics.SphereCastNonAlloc(position, sweepRadius, direction, hits, distance, collisionLayers,
                       QueryTriggerInteraction.Ignore)) == hits.Length)
            {
                Array.Resize(ref hits, hits.Length * 2);
            }

            float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = hits[i];
                if (hit.distance >= nearest || !IsImpact(hit.collider, combatantsOnly, out Combatant hitTarget) ||
                    (combatantsOnly && IsBehindCover(position + direction * hit.distance, hit.point)))
                    continue;

                nearest = hit.distance;
                impact = new Impact(hitTarget, hit.point, hit.normal, hit.distance);
            }

            return nearest < float.PositiveInfinity;
        }

        private bool IsImpact(Collider collider, bool combatantsOnly, out Combatant target)
        {
            target = collider.GetComponentInParent<Combatant>();
            return target != null ? target.CanBeHitBy(damage.Team) : !combatantsOnly;
        }

        private bool IsBehindCover(Vector3 origin, Vector3 point)
        {
            Vector3 offset = point - origin;
            float distance = offset.magnitude;
            if (distance <= 0.0001f)
                return false;

            // The widened sweep can reach around the flight path, but its contact must be exposed.
            coverHits ??= new RaycastHit[4];
            int count;
            while ((count = Physics.RaycastNonAlloc(origin, offset / distance, coverHits, distance,
                       collisionLayers, QueryTriggerInteraction.Ignore)) == coverHits.Length)
            {
                Array.Resize(ref coverHits, coverHits.Length * 2);
            }

            for (int i = 0; i < count; i++)
            {
                if (coverHits[i].collider.GetComponentInParent<Combatant>() == null)
                    return true;
            }

            return false;
        }

        private void PlayEffect(bool impact, Vector3 position, Quaternion rotation)
        {
            CombatVisualEffect effect = impact ? hitEffect : spawnEffect;
            if (!effect.IsConfigured)
                return;

            if (IsSpawned)
                PlayEffectRpc(impact, position, rotation);
            else
                effect.Play(position, rotation);
        }

        [Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
        private void PlayEffectRpc(bool impact, Vector3 position, Quaternion rotation) =>
            (impact ? hitEffect : spawnEffect).Play(position, rotation);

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
