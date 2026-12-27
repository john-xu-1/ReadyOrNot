using System;

namespace ReadyOrNot.Characters
{
    /// <summary>Authored level-one stats, level-derived stats, and encounter health.</summary>
    public sealed class CharacterCombatStats
    {
        public CharacterStats BaseStats { get; }
        public CharacterStats CurrentStats { get; private set; }
        public int Level { get; private set; }
        public int CurrentHealth { get; private set; }
        public bool IsInCombat { get; private set; }

        public event Action Changed;

        public CharacterCombatStats(CharacterStats baseStats, int level = 1)
        {
            BaseStats = baseStats;
            Level = Math.Max(1, level);
            CurrentStats = BaseStats.AtLevel(Level);
            CurrentHealth = CurrentStats.MaxHealth;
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
            CurrentHealth = CurrentStats.MaxHealth;
            Changed?.Invoke();
        }

        /// <summary>Apply resolved damage and return the HP actually lost.</summary>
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

        internal void SetLevel(int level)
        {
            double healthFraction = (double)CurrentHealth / CurrentStats.MaxHealth;
            Level = level;
            CurrentStats = BaseStats.AtLevel(Level);
            if (CurrentHealth > 0)
                CurrentHealth = Math.Max(1, (int)Math.Round(healthFraction * CurrentStats.MaxHealth,
                    MidpointRounding.AwayFromZero));

            Changed?.Invoke();
        }

        internal void ApplyNetworkState(bool inCombat, int level, int health)
        {
            if (level == Level && IsInCombat == inCombat && CurrentHealth == health)
                return;

            if (level != Level)
            {
                Level = Math.Max(1, level);
                CurrentStats = BaseStats.AtLevel(Level);
            }

            IsInCombat = inCombat;
            CurrentHealth = Math.Clamp(health, 0, CurrentStats.MaxHealth);
            Changed?.Invoke();
        }
    }
}
