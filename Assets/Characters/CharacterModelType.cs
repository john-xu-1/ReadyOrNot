using System;
using UnityEngine;

namespace ReadyOrNot.Characters
{
    [Serializable]
    public struct AbilityAnimationSlot
    {
        [SerializeField] private string action;
        [SerializeField] private string state;
        [SerializeField] private AnimationClip clip;

        public string Action => action;
        public string State => state;
        public AnimationClip Clip => clip;
    }

    [CreateAssetMenu(fileName = "New Character Model Type", menuName = "Characters/Model Type")]
    public sealed class CharacterModelType : ScriptableObject
    {
        [Tooltip("Shared locomotion controller driven by Character Animation and the character motor.")]
        [SerializeField] private RuntimeAnimatorController locomotionController;
        [SerializeField] private AbilityAnimationSlot[] actionSlots = Array.Empty<AbilityAnimationSlot>();
        [SerializeField] private CharacterAbility defaultESkill;
        [Tooltip("Ground speed in meters per second used to calibrate the movement clip.")]
        [SerializeField, Min(0.01f)] private float moveReferenceSpeed = 8f;
        [Tooltip("Movement clip playback multiplier at the reference speed.")]
        [SerializeField, Min(0f)] private float movePlaybackAtReferenceSpeed = 3.4f;

        public RuntimeAnimatorController LocomotionController => locomotionController;
        public ReadOnlySpan<AbilityAnimationSlot> ActionSlots => actionSlots;
        public CharacterAbility DefaultESkill => defaultESkill;
        public float MoveReferenceSpeed => moveReferenceSpeed;
        public float MovePlaybackAtReferenceSpeed => movePlaybackAtReferenceSpeed;
    }
}
