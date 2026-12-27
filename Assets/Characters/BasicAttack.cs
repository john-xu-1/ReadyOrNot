using System;
using UnityEngine;

namespace ReadyOrNot.Characters
{
    public readonly struct AttackContext
    {
        public Combatant Source { get; }
        public Vector3 Direction { get; }
        public Combatant Target { get; }

        internal AttackContext(Combatant source, Vector3 direction, Combatant target)
        {
            Source = source;
            Direction = direction;
            Target = target;
        }
    }

    [Serializable]
    public struct HitReaction
    {
        [SerializeField, Min(0f)] private float distance;
        [SerializeField, Min(0.01f)] private float duration;
        [SerializeField, Min(0f)] private float stun;
        [SerializeField, Min(0f)] private float lift;

        public float Distance => distance;
        public float Duration => duration;
        public float Stun => stun;
        public float Lift => lift;
        public bool HasEffect => distance > 0f || stun > 0f || lift > 0f;
    }

    public abstract class BasicAttack : ScriptableObject
    {
        [SerializeField, Min(0.01f)] private float cooldown = 0.5f;

        public float Cooldown => Mathf.Max(0.01f, cooldown);

        /// <summary>Return true when the attack fires. A fired attack consumes cooldown even if it deals no damage.</summary>
        public abstract bool TryExecute(AttackContext context);
    }
}
