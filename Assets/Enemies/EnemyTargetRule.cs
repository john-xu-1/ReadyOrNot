using ReadyOrNot.Characters;
using UnityEngine;

namespace ReadyOrNot.Enemies
{
    public abstract class EnemyTargetRule : ScriptableObject
    {
        /// <summary>Return a positive value to prefer candidate, negative to prefer current, or zero to defer.</summary>
        public abstract int Compare(Combatant candidate, Combatant current);
    }
}
