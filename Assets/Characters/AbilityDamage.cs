using System;

namespace ReadyOrNot.Characters
{
    /// <summary>Offensive values at cast time. The target's mitigation is read on impact.</summary>
    public readonly struct AbilityDamage
    {
        public CombatTeam Team { get; }
        public int Level { get; }
        public double BaseDamage { get; }
        public float DamageBonus { get; }
        public float CritRate { get; }
        public float CritDamage { get; }
        internal AbilityContext? Context { get; }

        public AbilityDamage(CombatTeam team, CharacterCombatStats caster, double baseDamage)
        {
            Team = team;
            Level = caster.Level;
            BaseDamage = baseDamage;
            DamageBonus = caster.CurrentStats.DamageBonus;
            CritRate = caster.CurrentStats.CritRate;
            CritDamage = caster.CurrentStats.CritDamage;
            Context = null;
        }

        internal AbilityDamage(AbilityContext context, double baseDamage)
            : this(context.Source.Team, context.Source.Combat, baseDamage) => Context = context;
    }

    public static class DamageFormula
    {
        // At equal levels, this amount of DEF halves damage before resistance.
        public const double DefenseForHalfDamage = 25.0;

        public static int Resolve(AbilityDamage hit, CharacterStats targetStats, int targetLevel, float critRoll)
        {
            double critMultiplier = critRoll < hit.CritRate ? 1.0 + hit.CritDamage : 1.0;
            double bonusMultiplier = Math.Max(0.0, 1.0 + hit.DamageBonus - targetStats.DamageReduction);
            double damage = hit.BaseDamage * bonusMultiplier * critMultiplier
                * DefenseMultiplier(hit.Level, targetLevel, targetStats.Defense)
                * ResistanceMultiplier(targetStats.Resistance);

            if (!(damage > 0.0))
                return 0;

            return (int)Math.Min(int.MaxValue, Math.Round(damage, MidpointRounding.AwayFromZero));
        }

        public static double DefenseMultiplier(int attackerLevel, int targetLevel, int defense)
        {
            double attackerWeight = Math.Max(1, attackerLevel) + 100.0;
            double targetWeight = (Math.Max(1, targetLevel) + 100.0) * (Math.Max(0, defense) / DefenseForHalfDamage);
            return attackerWeight / (attackerWeight + targetWeight);
        }

        public static double ResistanceMultiplier(double resistance)
        {
            if (resistance < 0.0)
                return 1.0 - resistance / 2.0;

            return resistance < 0.75 ? 1.0 - resistance : 1.0 / (4.0 * resistance + 1.0);
        }
    }
}
