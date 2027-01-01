using System;
using System.Collections.Generic;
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
    public sealed class AbilityAnimationTiming
    {
        [SerializeField] private string action;
        [Tooltip("Frame at which the next buffered ability can start. Zero uses the end of the clip.")]
        [SerializeField, Min(0)] private int chainAtFrame;
        [Tooltip("Start frame when the same ability repeats.")]
        [SerializeField, Min(0)] private int repeatFromFrame;
        [SerializeField, Min(0f)] private float fadeIn = 0.18f;
        [SerializeField, Min(0f)] private float repeatBlend = 0.05f;
        [SerializeField, Min(0f)] private float fadeOut = 0.24f;

        public string Action => action;
        public int ChainAtFrame => chainAtFrame;
        public int RepeatFromFrame => repeatFromFrame;
        public float FadeIn => fadeIn;
        public float RepeatBlend => repeatBlend;
        public float FadeOut => fadeOut;
    }

    public sealed class AbilityAnimation
    {
        public string Action { get; }
        public string State { get; }
        public AnimationClip Clip { get; }
        public int StateHash { get; }
        public float ChainTime { get; }
        public float RepeatOffset { get; }
        public float FadeIn { get; }
        public float RepeatBlend { get; }
        public float FadeOut { get; }

        internal AbilityAnimation(AbilityAnimationSlot slot, AnimationClip clip, AbilityAnimationTiming timing)
        {
            Action = slot.Action;
            State = slot.State;
            Clip = clip;
            StateHash = Animator.StringToHash("Actions." + State);
            float frames = Mathf.Max(1f, clip.length * clip.frameRate);
            int exit = timing?.ChainAtFrame ?? 0;
            ChainTime = exit == 0 ? 1f : Mathf.Clamp(exit / frames, 0.001f, 1f);
            RepeatOffset = Mathf.Clamp((timing?.RepeatFromFrame ?? 0) / frames, 0f, ChainTime - 0.001f);
            FadeIn = timing?.FadeIn ?? 0.18f;
            RepeatBlend = timing?.RepeatBlend ?? 0.05f;
            FadeOut = timing?.FadeOut ?? 0.24f;
        }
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
        [Tooltip("Per-kit transition timing. Choose the animation clips on the Animator Override Controller.")]
        [SerializeField] private AbilityAnimationTiming[] abilityAnimationTimings = Array.Empty<AbilityAnimationTiming>();

        [Tooltip("Starting values for each encounter, authored on this asset and read-only to gameplay code.")]
        [SerializeField] private CharacterStats baseStats = new CharacterStats(10, 100, 5);

        [Header("Abilities")]
        [SerializeField] private CharacterAbility basicAttack;
        [Tooltip("Optional override for this model type's E skill.")]
        [SerializeField] private CharacterAbility eSkill;
        [SerializeField] private AbilityBinding[] additionalAbilities;
        [Tooltip("Effects that apply automatically, without an input binding.")]
        [SerializeField] private PassiveAbility[] passives = Array.Empty<PassiveAbility>();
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
        public CharacterStats BaseStats => baseStats;
        public IReadOnlyList<PassiveAbility> Passives => passives;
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
            if (modelType == null)
                return null;

            foreach (var slot in modelType.ActionSlots)
            {
                if (slot.Action != action || slot.Clip == null || string.IsNullOrWhiteSpace(slot.State))
                    continue;

                var clip = animationOverride != null ? animationOverride[slot.Clip] : null;
                if (clip == null)
                    clip = slot.Clip;

                AbilityAnimationTiming timing = Array.Find(abilityAnimationTimings ?? Array.Empty<AbilityAnimationTiming>(),
                    entry => entry?.Action == action);
                return new AbilityAnimation(slot, clip, timing);
            }

            return null;
        }

        internal AbilityAnimation GetAbilityAnimation(int stateHash)
        {
            if (modelType != null)
            {
                foreach (var slot in modelType.ActionSlots)
                {
                    if (Animator.StringToHash("Actions." + slot.State) == stateHash)
                        return GetAbilityAnimation(slot.Action);
                }
            }

            return null;
        }

        public CharacterAbility GetAbility(string action)
        {
            if (action == CharacterAbility.BasicAttackAction)
                return basicAttack;

            if (action == CharacterAbility.ESkillAction && eSkill != null)
                return eSkill;

            if (additionalAbilities != null && !string.IsNullOrWhiteSpace(action))
            {
                foreach (AbilityBinding binding in additionalAbilities)
                {
                    if (binding.Action == action)
                        return binding.Ability;
                }
            }

            return action == CharacterAbility.ESkillAction && modelType != null ? modelType.DefaultESkill : null;
        }
    }
}
