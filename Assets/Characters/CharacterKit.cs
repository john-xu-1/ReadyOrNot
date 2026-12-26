using System;
using System.Collections.Generic;
using UnityEngine;

namespace ReadyOrNot.Characters
{
    [Serializable]
    public struct CharacterStats
    {
        [SerializeField, Min(0)] private int attack;
        [SerializeField, Min(1)] private int maxHealth;
        [SerializeField, Min(0)] private int defense;

        public int Attack => Math.Max(0, attack);
        public int MaxHealth => Math.Max(1, maxHealth);
        public int Defense => Math.Max(0, defense);

        public CharacterStats(int attack, int maxHealth, int defense)
        {
            this.attack = attack;
            this.maxHealth = maxHealth;
            this.defense = defense;
        }
    }

    [Serializable]
    public sealed class NormalAttackStep
    {
        [SerializeField] private AnimationClip clip;
        [Tooltip("Fraction of the clip that must play before a queued attack can start. 1 plays the full clip.")]
        [SerializeField, Range(0f, 1f)] private float exitTime = 0.65f;

        public AnimationClip Clip => clip;
        public float ExitTime => Mathf.Clamp01(exitTime);
    }

    [CreateAssetMenu(fileName = "New Character Kit", menuName = "Characters/Character Kit")]
    public sealed class CharacterKit : ScriptableObject
    {
        [Tooltip("Model prefab mounted at the character's feet. Its hierarchy can include an Animator and attachment points.")]
        [SerializeField] private GameObject modelPrefab;

        [Tooltip("Starting values for each encounter, authored on this asset and read-only to gameplay code.")]
        [SerializeField] private CharacterStats baseStats = new CharacterStats(10, 100, 5);

        [Tooltip("Optional controller for this character kit. If empty, use the controller on the model's Animator.")]
        [SerializeField] private RuntimeAnimatorController animatorController;

        [Header("Move Animation")]
        [Tooltip("Movement speed in meters per second used to calibrate the Move clip's cadence.")]
        [SerializeField, Min(0.01f)] private float moveReferenceSpeed = 8f;
        [Tooltip("Playback multiplier at the reference speed. Playback scales proportionally with actual movement speed.")]
        [SerializeField, Min(0f)] private float movePlaybackAtReferenceSpeed = 3.4f;

        [Header("Normal Attacks")]
        [Tooltip("Clips play in list order and wrap to the first clip. Empty slots are skipped.")]
        [SerializeField] private NormalAttackStep[] normalAttacks = { new(), new(), new() };

        public GameObject ModelPrefab => modelPrefab;
        public CharacterStats BaseStats => baseStats;
        public RuntimeAnimatorController AnimatorController => animatorController;
        public float MoveReferenceSpeed => moveReferenceSpeed;
        public float MovePlaybackAtReferenceSpeed => movePlaybackAtReferenceSpeed;
        public IReadOnlyList<NormalAttackStep> NormalAttacks => normalAttacks;
    }
}
