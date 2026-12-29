using UnityEngine;

namespace ReadyOrNot.Characters
{
    [CreateAssetMenu(fileName = "Animation Ability", menuName = "Characters/Abilities/Animation Only")]
    public sealed class AnimationAbility : CharacterAbility
    {
        public override bool TryExecute(AbilityContext context) => true;
    }
}
