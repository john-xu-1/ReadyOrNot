using System;
using System.Collections.Generic;

namespace ReadyOrNot.Characters
{
    /// <summary>Per-character health and additive stat modifiers for a single encounter.</summary>
    public sealed class CharacterCombatStats
    {
        private readonly Dictionary<string, (int Attack, int MaxHealth, int Defense)> modifiers =
            new(StringComparer.Ordinal);

        public CharacterStats BaseStats { get; }
        public CharacterStats CurrentStats { get; private set; }
        public int CurrentHealth { get; private set; }
        public bool IsInCombat { get; private set; }

        public event Action Changed;

        public CharacterCombatStats(CharacterStats baseStats)
        {
            BaseStats = baseStats;
            CurrentStats = baseStats;
            CurrentHealth = baseStats.MaxHealth;
        }

        public void EnterCombat()
        {
            if (IsInCombat)
                return;

            IsInCombat = true;
            Changed?.Invoke();
        }

        public void ExitCombat()
        {
            if (!IsInCombat)
                return;

            IsInCombat = false;
            modifiers.Clear();
            CurrentStats = BaseStats;
            CurrentHealth = BaseStats.MaxHealth;
            Changed?.Invoke();
        }

        /// <summary>Add a modifier, or replace the modifier from the same source. Negative values debuff.</summary>
        public bool SetModifier(string source, int attack = 0, int maxHealth = 0, int defense = 0)
        {
            if (!IsInCombat || string.IsNullOrWhiteSpace(source))
                return false;

            var modifier = (attack, maxHealth, defense);
            if (modifiers.TryGetValue(source, out var existing) && existing == modifier)
                return true;

            modifiers[source] = modifier;
            RefreshStats();
            return true;
        }

        public bool RemoveModifier(string source)
        {
            if (!IsInCombat || string.IsNullOrWhiteSpace(source) || !modifiers.Remove(source))
                return false;

            RefreshStats();
            return true;
        }

        /// <summary>Apply an already resolved damage amount and return the HP actually lost.</summary>
        public int ApplyDamage(int amount)
        {
            if (!IsInCombat || amount <= 0 || CurrentHealth == 0)
                return 0;

            int applied = Math.Min(amount, CurrentHealth);
            CurrentHealth -= applied;
            Changed?.Invoke();
            return applied;
        }

        public int Heal(int amount)
        {
            if (!IsInCombat || amount <= 0 || CurrentHealth >= CurrentStats.MaxHealth)
                return 0;

            int applied = Math.Min(amount, CurrentStats.MaxHealth - CurrentHealth);
            CurrentHealth += applied;
            Changed?.Invoke();
            return applied;
        }

        internal void ApplyNetworkState(bool inCombat, CharacterStats stats, int health)
        {
            if (IsInCombat == inCombat && CurrentHealth == health &&
                CurrentStats.Attack == stats.Attack && CurrentStats.MaxHealth == stats.MaxHealth &&
                CurrentStats.Defense == stats.Defense)
                return;

            IsInCombat = inCombat;
            CurrentStats = stats;
            CurrentHealth = Math.Clamp(health, 0, stats.MaxHealth);
            Changed?.Invoke();
        }

        private void RefreshStats()
        {
            long attack = BaseStats.Attack;
            long maxHealth = BaseStats.MaxHealth;
            long defense = BaseStats.Defense;
            foreach (var modifier in modifiers.Values)
            {
                attack += modifier.Attack;
                maxHealth += modifier.MaxHealth;
                defense += modifier.Defense;
            }

            CurrentStats = new CharacterStats(
                (int)Math.Clamp(attack, 0, int.MaxValue),
                (int)Math.Clamp(maxHealth, 1, int.MaxValue),
                (int)Math.Clamp(defense, 0, int.MaxValue));
            CurrentHealth = Math.Min(CurrentHealth, CurrentStats.MaxHealth);
            Changed?.Invoke();
        }
    }
}
