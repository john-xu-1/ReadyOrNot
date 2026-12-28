using System;
using UnityEngine;

namespace ReadyOrNot.Characters
{
    [Serializable]
    public struct AbilityBinding
    {
        [Tooltip("Name of a button action in the character's input action map.")]
        [SerializeField] private string action;
        [SerializeField] private CharacterAbility ability;

        public string Action => action;
        public CharacterAbility Ability => ability;
    }

    [CreateAssetMenu(fileName = "New Character Kit", menuName = "Characters/Character Kit")]
    public sealed class CharacterKit : ScriptableObject
    {
        [Tooltip("Model prefab mounted at the character's feet. Its hierarchy can include an Animator and attachment points.")]
        [SerializeField] private GameObject modelPrefab;
        [Tooltip("Shared locomotion settings for models with compatible rigs.")]
        [SerializeField] private CharacterModelType modelType;
        [Tooltip("Optional clip overrides for this kit's shared Animator Controller.")]
        [SerializeField] private AnimatorOverrideController animationOverride;

        [Tooltip("Starting values for each encounter, authored on this asset and read-only to gameplay code.")]
        [SerializeField] private CharacterStats baseStats = new CharacterStats(10, 100, 5);

        [Header("Abilities")]
        [SerializeField] private CharacterAbility basicAttack;
        [SerializeField] private AbilityBinding[] additionalAbilities;
        [Tooltip("Optional model transform from which aimed attacks originate.")]
        [SerializeField] private string attackOriginName;
        [Tooltip("Face the camera heading while aiming and turn toward the shot when firing from the hip.")]
        [SerializeField] private bool turnToAim;

        // Preserve locomotion settings for kits authored before model types.
        [SerializeField, HideInInspector] private RuntimeAnimatorController animatorController;
        [SerializeField, HideInInspector] private float moveReferenceSpeed = 8f;
        [SerializeField, HideInInspector] private float movePlaybackAtReferenceSpeed = 3.4f;

        public GameObject ModelPrefab => modelPrefab;
        public CharacterModelType ModelType => modelType;
        public AnimatorOverrideController AnimationOverride => animationOverride;
        public CharacterStats BaseStats => baseStats;
        public string AttackOriginName => attackOriginName;
        public bool TurnToAim => turnToAim;
        public RuntimeAnimatorController AnimatorController
        {
            get
            {
                if (animationOverride != null)
                    return animationOverride;

                return modelType != null ? modelType.LocomotionController : animatorController;
            }
        }
        public float MoveReferenceSpeed =>
            modelType != null ? modelType.MoveReferenceSpeed : moveReferenceSpeed;
        public float MovePlaybackAtReferenceSpeed =>
            modelType != null ? modelType.MovePlaybackAtReferenceSpeed : movePlaybackAtReferenceSpeed;

        public CharacterAbility GetAbility(string action)
        {
            if (action == CharacterAbility.BasicAttackAction)
                return basicAttack;

            if (additionalAbilities != null && !string.IsNullOrWhiteSpace(action))
            {
                foreach (AbilityBinding binding in additionalAbilities)
                {
                    if (binding.Action == action)
                        return binding.Ability;
                }
            }

            return null;
        }
    }
}
