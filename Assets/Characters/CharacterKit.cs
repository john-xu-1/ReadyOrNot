using System;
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

    [CreateAssetMenu(fileName = "New Character Kit", menuName = "Characters/Character Kit")]
    public sealed class CharacterKit : ScriptableObject
    {
        [Tooltip("Model prefab mounted at the character's feet. Its hierarchy can include an Animator and attachment points.")]
        [SerializeField] private GameObject modelPrefab;

        [Tooltip("Starting values for each encounter, authored on this asset and read-only to gameplay code.")]
        [SerializeField] private CharacterStats baseStats = new CharacterStats(10, 100, 5);

        [SerializeField] private BasicAttack basicAttack;
        [Tooltip("Face the camera heading while aiming and turn toward the shot when firing from the hip.")]
        [SerializeField] private bool turnToAim;

        [Tooltip("Optional controller for this character kit. If empty, use the controller on the model's Animator.")]
        [SerializeField] private RuntimeAnimatorController animatorController;

        [Header("Move Animation")]
        [Tooltip("Movement speed in meters per second used to calibrate the Move clip's cadence.")]
        [SerializeField, Min(0.01f)] private float moveReferenceSpeed = 8f;
        [Tooltip("Playback multiplier at the reference speed. Playback scales proportionally with actual movement speed.")]
        [SerializeField, Min(0f)] private float movePlaybackAtReferenceSpeed = 3.4f;

        public GameObject ModelPrefab => modelPrefab;
        public CharacterStats BaseStats => baseStats;
        public BasicAttack BasicAttack => basicAttack;
        public bool TurnToAim => turnToAim;
        public RuntimeAnimatorController AnimatorController => animatorController;
        public float MoveReferenceSpeed => moveReferenceSpeed;
        public float MovePlaybackAtReferenceSpeed => movePlaybackAtReferenceSpeed;
    }
}
