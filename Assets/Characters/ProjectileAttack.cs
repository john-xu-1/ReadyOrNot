using UnityEngine;

namespace ReadyOrNot.Characters
{
    [CreateAssetMenu(fileName = "Projectile Attack", menuName = "Characters/Attacks/Projectile")]
    public sealed class ProjectileAttack : CharacterAbility
    {
        [SerializeField] private CombatProjectile projectilePrefab;
        [SerializeField, Min(0.1f)] private float speed = 28f;
        [SerializeField, Min(0.1f)] private float lifetime = 2f;
        [SerializeField] private HitReaction hitReaction;

        public override bool SpawnsEntities => true;

        public override bool CanStart(AbilityContext context) => projectilePrefab != null;

        public override bool TryExecute(AbilityContext context)
        {
            if (projectilePrefab == null)
                return false;

            Combatant source = context.Source;
            Vector3 origin = source.AttackOrigin;
            Vector3 direction = context.Direction;
            if (context.AimPoint is Vector3 aimPoint)
            {
                Vector3 offset = aimPoint - origin;
                if (float.IsFinite(offset.sqrMagnitude) && Vector3.Dot(offset, direction) > 0.01f)
                    direction = offset;
            }

            CombatProjectile projectile = Instantiate(projectilePrefab, origin, Quaternion.LookRotation(direction));
            projectile.Launch(CreateDamage(context), speed, lifetime, hitReaction);
            if (source.IsSpawned)
                projectile.NetworkObject.Spawn();

            projectile.PlaySpawnEffect();
            return true;
        }
    }
}
