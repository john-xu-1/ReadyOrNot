using System.Collections.Generic;
using ReadyOrNot.Characters;
using UnityEngine;

namespace ReadyOrNot.Player
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterInstance), typeof(CharacterMotor))]
    public sealed class PlayerCombatant : MonoBehaviour
    {
        private static readonly List<PlayerCombatant> active = new();
        private CharacterInstance character;
        private CharacterController body;
        private CharacterMotor motor;

        internal static IReadOnlyList<PlayerCombatant> Active => active;
        public CharacterCombatStats Combat => character.Combat;
        internal bool CanReceiveHit => body.enabled && Combat is { CurrentHealth: > 0 };
        internal Vector3 HitCenter => transform.TransformPoint(body.center);

        private void Awake()
        {
            character = GetComponent<CharacterInstance>();
            body = GetComponent<CharacterController>();
            motor = GetComponent<CharacterMotor>();
        }

        private void OnEnable() => active.Add(this);

        private void OnDisable() => active.Remove(this);

        internal bool TakeHit(int damage, Vector3 direction, float pushDistance, float pushDuration, float stunDuration,
            float liftHeight)
        {
            if (!isActiveAndEnabled || !CanReceiveHit || damage <= 0)
                return false;

            Combat.EnterCombat();
            if (Combat.ApplyDamage(damage) == 0)
                return false;

            motor.ApplyKnockback(direction, pushDistance, pushDuration, stunDuration, liftHeight);
            return true;
        }
    }
}
