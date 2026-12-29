using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace ReadyOrNot.Characters
{
    [MovedFrom(true, "ReadyOrNot.Characters", "Assembly-CSharp", "BasicAttackAnimationEvents")]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Animator))]
    public sealed class AbilityAnimationEvents : MonoBehaviour
    {
        private Combatant combatant;

        private void Awake() => combatant = GetComponentInParent<Combatant>();

        /// <summary>Compatibility event for existing basic attack clips.</summary>
        public void SpawnBasicAttack(AnimationEvent animationEvent)
        {
            if (animationEvent != null && animationEvent.isFiredByAnimator)
                combatant?.ReleaseAbility(animationEvent.animatorStateInfo.fullPathHash, CharacterAbility.BasicAttackAction);
        }

        /// <summary>Add this Animation Event where a timed ability should take effect.</summary>
        public void ReleaseAbility(AnimationEvent animationEvent)
        {
            if (animationEvent != null && animationEvent.isFiredByAnimator)
                combatant?.ReleaseAbility(animationEvent.animatorStateInfo.fullPathHash);
        }
    }
}
