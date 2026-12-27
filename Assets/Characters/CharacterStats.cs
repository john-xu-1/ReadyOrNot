using System;
using UnityEngine;

namespace ReadyOrNot.Characters
{
    [AttributeUsage(AttributeTargets.Property)]
    public sealed class ScalableStatAttribute : Attribute { }

    [Serializable]
    public struct CharacterStats
    {
        public const double AttackGrowthPerLevel = 0.05;
        public const double HealthGrowthPerLevel = 0.04;
        public const double DefenseGrowthPerLevel = 0.05;

        [SerializeField, Min(0)] private int attack;
        [SerializeField, Min(1)] private int maxHealth;
        [SerializeField, Min(0)] private int defense;
        [SerializeField, Range(-100f, 100f)] private float resistancePercent;
        [SerializeField, Range(0f, 100f)] private float damageReductionPercent;
        [SerializeField, Min(0f)] private float damageBonusPercent;

        [ScalableStat] public int Attack => Math.Max(0, attack);
        [ScalableStat] public int MaxHealth => Math.Max(1, maxHealth);
        [ScalableStat] public int Defense => Math.Max(0, defense);
        public float Resistance => Mathf.Clamp(resistancePercent, -100f, 100f) * 0.01f;
        public float DamageReduction => Mathf.Clamp(damageReductionPercent, 0f, 100f) * 0.01f;
        public float DamageBonus => Mathf.Max(0f, damageBonusPercent) * 0.01f;
        public float CritRate => 0.05f;
        public float CritDamage => 0.50f;

        public CharacterStats(int attack, int maxHealth, int defense, float resistancePercent = 10f)
        {
            this.attack = attack;
            this.maxHealth = maxHealth;
            this.defense = defense;
            this.resistancePercent = resistancePercent;
            damageReductionPercent = 0f;
            damageBonusPercent = 0f;
        }

        public CharacterStats AtLevel(int level)
        {
            double levelsGained = Math.Max(1, level) - 1.0;
            CharacterStats result = this;
            result.attack = Grow(Attack, AttackGrowthPerLevel, levelsGained);
            result.maxHealth = Grow(MaxHealth, HealthGrowthPerLevel, levelsGained);
            result.defense = Grow(Defense, DefenseGrowthPerLevel, levelsGained);
            return result;
        }

        private static int Grow(int baseline, double growth, double levelsGained) =>
            (int)Math.Min(int.MaxValue, Math.Round(baseline * (1.0 + growth * levelsGained),
                MidpointRounding.AwayFromZero));
    }
}
