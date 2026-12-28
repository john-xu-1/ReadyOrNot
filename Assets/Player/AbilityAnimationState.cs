using UnityEngine;

namespace ReadyOrNot.Player
{
    public sealed class AbilityAnimationState : StateMachineBehaviour
    {
        [SerializeField, HideInInspector] private string ownerGuid;

        public string OwnerGuid => ownerGuid;

        public override void OnStateEnter(Animator animator, AnimatorStateInfo stateInfo, int layerIndex) =>
            animator.GetComponentInParent<CharacterAnimation>()?.OnAbilityStateEntered(animator, stateInfo.fullPathHash);
    }
}
