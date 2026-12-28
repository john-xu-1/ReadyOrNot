using System;
using Unity.Netcode;
using UnityEngine;

namespace ReadyOrNot.Characters
{
    [RequireComponent(typeof(NetworkObject))]
    public sealed class CombatProjectile : NetworkBehaviour
    {
        [Serializable]
        private struct ProjectileEffect
        {
            [Tooltip("A self-playing visual prefab, such as a Particle System with Play On Awake.")]
            [SerializeField] private GameObject prefab;
            [Tooltip("How long the detached visual instance lives, in seconds.")]
            [SerializeField, Min(0.01f)] private float lifetime;

            public ProjectileEffect(float lifetime)
            {
                prefab = null;
                this.lifetime = lifetime;
            }

            public bool IsConfigured => prefab != null;

            public void Play(Vector3 position, Quaternion rotation)
            {
                if (prefab != null)
                    Destroy(Instantiate(prefab, position, rotation), Mathf.Max(0.01f, lifetime));
            }
        }

        private readonly struct Impact
        {
            public readonly Combatant Target;
            public readonly Vector3 Point;
            public readonly Vector3 Normal;

            public Impact(Combatant target, Vector3 point, Vector3 normal)
            {
                Target = target;
                Point = point;
                Normal = normal;
            }
        }

        [SerializeField, Min(0.01f)] private float radius = 0.095f;
        [SerializeField] private LayerMask collisionLayers = Physics.DefaultRaycastLayers;

        [Header("Visual Effects")]
        [SerializeField] private ProjectileEffect spawnEffect = new(2f);
        [SerializeField] private ProjectileEffect hitEffect = new(2f);

        private RaycastHit[] hits = new RaycastHit[8];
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
            impact = default;
            int count;
            while ((count = Physics.OverlapSphereNonAlloc(position, radius, overlaps, collisionLayers,
                       QueryTriggerInteraction.Ignore)) == overlaps.Length)
            {
                Array.Resize(ref overlaps, overlaps.Length * 2);
            }

            bool blocked = false;
            for (int i = 0; i < count; i++)
            {
                Collider collider = overlaps[i];
                if (!IsImpact(collider, out Combatant overlapTarget))
                    continue;

                Vector3 point = collider.ClosestPoint(position);
                Vector3 separation = position - point;
                Vector3 normal = separation.sqrMagnitude > 0.000001f ? separation.normalized : -direction;
                impact = new Impact(overlapTarget, point, normal);
                if (overlapTarget == null)
                    return true;

                blocked = true;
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
                impact = new Impact(hitTarget, hit.point, hit.normal);
            }

            return nearest < float.PositiveInfinity;
        }

        private bool IsImpact(Collider collider, out Combatant target)
        {
            target = collider.GetComponentInParent<Combatant>();
            return target == null || target.CanBeHitBy(damage.Team);
        }

        private void PlayEffect(bool impact, Vector3 position, Quaternion rotation)
        {
            ProjectileEffect effect = impact ? hitEffect : spawnEffect;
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
