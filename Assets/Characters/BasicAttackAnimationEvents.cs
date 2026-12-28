using UnityEngine;

namespace ReadyOrNot.Characters
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Animator))]
    public sealed class BasicAttackAnimationEvents : MonoBehaviour
    {
        private Combatant combatant;

        private void Awake() => combatant = GetComponentInParent<Combatant>();

        /// <summary>Add this Animation Event at the release frame of a spawning basic attack.</summary>
        public void SpawnBasicAttack(AnimationEvent animationEvent)
        {
            if (animationEvent != null && animationEvent.isFiredByAnimator)
                combatant?.ReleaseAbility(animationEvent.animatorStateInfo.fullPathHash, CharacterAbility.BasicAttackAction);
        }

        /// <summary>Add this Animation Event at the release frame of a spawning ability.</summary>
        public void ReleaseAbility(AnimationEvent animationEvent)
        {
            if (animationEvent != null && animationEvent.isFiredByAnimator)
                combatant?.ReleaseAbility(animationEvent.animatorStateInfo.fullPathHash);
        }
    }
}
