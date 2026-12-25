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

        public GameObject ModelPrefab => modelPrefab;
        public CharacterStats BaseStats => baseStats;
    }
}
