using ReadyOrNot.Player;
using UnityEngine;

namespace ReadyOrNot.Enemies
{
    public abstract class EnemyTargetRule : ScriptableObject
    {
        /// <summary>Return a positive value to prefer candidate, negative to prefer current, or zero to defer.</summary>
        public abstract int Compare(PlayerCombatant candidate, PlayerCombatant current);
    }
}
