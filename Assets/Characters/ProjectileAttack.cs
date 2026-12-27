using UnityEngine;

namespace ReadyOrNot.Characters
{
    [CreateAssetMenu(fileName = "Projectile Attack", menuName = "Characters/Attacks/Projectile")]
    public sealed class ProjectileAttack : BasicAttack
    {
        [SerializeField] private CombatProjectile projectilePrefab;
        [SerializeField, Min(0.1f)] private float speed = 28f;
        [SerializeField, Min(0.1f)] private float lifetime = 2f;
        [SerializeField] private HitReaction hitReaction;

        public override bool TryExecute(AttackContext context)
        {
            if (projectilePrefab == null)
                return false;

            Combatant source = context.Source;
            CombatProjectile projectile = Instantiate(projectilePrefab, source.HitCenter,
                Quaternion.LookRotation(context.Direction));
            projectile.Launch(source.Team, source.Combat.CurrentStats.Attack, speed, lifetime, hitReaction);
            if (source.IsSpawned)
                projectile.NetworkObject.Spawn();

            return true;
        }
    }
}
