using ReadyOrNot.Player;
using UnityEngine;

namespace ReadyOrNot.Enemies
{
    [CreateAssetMenu(fileName = "Enemy Stat Target Rule", menuName = "Characters/Enemy Stat Target Rule")]
    public sealed class EnemyStatTargetRule : EnemyTargetRule
    {
        private enum Preference
        {
            LowestHealthPercent,
            HighestAttack,
            LowestDefense
        }

        [SerializeField] private Preference prefer;

        public override int Compare(PlayerCombatant candidate, PlayerCombatant current)
        {
            var candidateCombat = candidate.Combat;
            var currentCombat = current.Combat;
            return prefer switch
            {
                Preference.LowestHealthPercent =>
                    ((long)currentCombat.CurrentHealth * candidateCombat.CurrentStats.MaxHealth)
                    .CompareTo((long)candidateCombat.CurrentHealth * currentCombat.CurrentStats.MaxHealth),
                Preference.HighestAttack => candidateCombat.CurrentStats.Attack.CompareTo(currentCombat.CurrentStats.Attack),
                Preference.LowestDefense => currentCombat.CurrentStats.Defense.CompareTo(candidateCombat.CurrentStats.Defense),
                _ => 0
            };
        }
    }
}
