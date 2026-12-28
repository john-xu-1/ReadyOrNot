using System;
using UnityEngine;
using UnityEngine.Serialization;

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

    [Serializable]
    public sealed class AbilityAnimation
    {
        [SerializeField] private string action;
        [Tooltip("Name of this character's state on the shared Actions layer. Use a unique name per kit and action.")]
        [SerializeField] private string state;
        [SerializeField] private AnimationClip clip;
        [Tooltip("Frame at which the next buffered ability can start. Zero uses the end of the clip.")]
        [SerializeField, Min(0)] private int chainAtFrame;
        [Tooltip("Start frame when the same ability repeats.")]
        [SerializeField, Min(0)] private int repeatFromFrame;

        public string Action => action;
        public string State => state;
        public AnimationClip Clip => clip;
        public int StateHash => Animator.StringToHash("Actions." + state);
        public float ChainTime => chainAtFrame == 0 ? 1f : Mathf.Clamp(FrameTime(chainAtFrame), 0.001f, 1f);
        public float RepeatOffset => Mathf.Clamp(FrameTime(repeatFromFrame), 0f, ChainTime - 0.001f);
        public bool IsConfigured => clip != null && clip.length > 0f && !string.IsNullOrWhiteSpace(state);
        private float FrameTime(int frame) => frame / (clip.length * clip.frameRate);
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
        [SerializeField] private AbilityAnimation[] abilityAnimations = Array.Empty<AbilityAnimation>();

        [Tooltip("Starting values for each encounter, authored on this asset and read-only to gameplay code.")]
        [SerializeField] private CharacterStats baseStats = new CharacterStats(10, 100, 5);

        [Header("Abilities")]
        [SerializeField] private CharacterAbility basicAttack;
        [SerializeField] private AbilityBinding[] additionalAbilities;
        [Tooltip("Optional projectile socket. Enter its path from the model prefab root or a unique transform name.")]
        [FormerlySerializedAs("attackOriginName")]
        [SerializeField] private string projectileFirePoint;
        [Tooltip("Face the camera heading while aiming and turn toward the shot when firing from the hip.")]
        [SerializeField] private bool turnToAim;

        // Preserve locomotion settings for kits authored before model types.
        [SerializeField, HideInInspector] private RuntimeAnimatorController animatorController;
        [SerializeField, HideInInspector] private float moveReferenceSpeed = 8f;
        [SerializeField, HideInInspector] private float movePlaybackAtReferenceSpeed = 3.4f;

        public GameObject ModelPrefab => modelPrefab;
        public CharacterModelType ModelType => modelType;
        public AnimatorOverrideController AnimationOverride => animationOverride;
        public ReadOnlySpan<AbilityAnimation> AbilityAnimations => abilityAnimations;
        public CharacterStats BaseStats => baseStats;
        public string ProjectileFirePoint => projectileFirePoint;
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

        public AbilityAnimation GetAbilityAnimation(string action)
        {
            foreach (var animation in AbilityAnimations)
            {
                if (animation is { IsConfigured: true } && animation.Action == action)
                    return animation;
            }

            return null;
        }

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
