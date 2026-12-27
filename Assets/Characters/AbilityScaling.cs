using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace ReadyOrNot.Characters
{
    [Serializable]
    public struct AbilityScaling
    {
        private static readonly Dictionary<string, PropertyInfo> stats = typeof(CharacterStats)
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(property => property.IsDefined(typeof(ScalableStatAttribute)))
            .ToDictionary(property => property.Name, StringComparer.Ordinal);

        [SerializeField] private string stat;
        [SerializeField, Min(0f)] private float percent;

        public static IEnumerable<string> StatNames => stats.Keys;

        public AbilityScaling(string stat, float percent)
        {
            this.stat = stat;
            this.percent = percent;
        }

        public double Evaluate(CharacterStats values)
        {
            return percent > 0f && stats.TryGetValue(stat ?? "", out PropertyInfo property)
                ? Convert.ToDouble(property.GetValue(values)) * (percent / 100.0)
                : 0.0;
        }
    }
}
