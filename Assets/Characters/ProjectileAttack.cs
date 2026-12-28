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
            CombatProjectile projectile = Instantiate(projectilePrefab, source.AttackOrigin,
                Quaternion.LookRotation(context.Direction));
            projectile.Launch(CreateDamage(context), speed, lifetime, hitReaction);
            if (source.IsSpawned)
                projectile.NetworkObject.Spawn();

            return true;
        }
    }
}
