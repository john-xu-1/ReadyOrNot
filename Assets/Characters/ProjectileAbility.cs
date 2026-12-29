using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace ReadyOrNot.Characters
{
    [MovedFrom(true, "ReadyOrNot.Characters", "Assembly-CSharp", "ProjectileAttack")]
    [CreateAssetMenu(fileName = "Projectile Ability", menuName = "Characters/Abilities/Projectile")]
    public sealed class ProjectileAbility : CharacterAbility
    {
        [Header("Projectile")]
        [SerializeField] private CombatProjectile projectilePrefab;
        [Tooltip("Optional model socket for this ability. Leave empty to use the kit's projectile fire point.")]
        [SerializeField] private string launchSocket;
        [SerializeField, Min(0.1f)] private float speed = 28f;
        [SerializeField, Min(0.1f)] private float lifetime = 2f;
        [SerializeField] private HitReaction hitReaction;

        protected override AbilityExecutionTiming DefaultExecutionTiming => AbilityExecutionTiming.OnAnimationEvent;

        public override bool CanStart(AbilityContext context) => projectilePrefab != null;

        public override bool TryExecute(AbilityContext context)
        {
            if (projectilePrefab == null)
                return false;

            Combatant source = context.Source;
            Vector3 origin = source.GetAbilityOrigin(launchSocket);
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
