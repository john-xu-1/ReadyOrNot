using System.Collections.Generic;
using ReadyOrNot.Characters;
using Unity.Netcode;
using UnityEngine;

namespace ReadyOrNot.Player
{
    internal struct CharacterAnimationMotion : INetworkSerializeByMemcpy
    {
        public float Speed;
        public bool Grounded;
        public bool Rising;
        public bool Sprinting;
        public bool Stunned;
        public uint BasicAttackSequence;
    }

    [DefaultExecutionOrder(100)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterInstance), typeof(CharacterMotor))]
    public sealed class CharacterAnimation : MonoBehaviour
    {
        private static readonly int Speed = Animator.StringToHash("Speed");
        private static readonly int Grounded = Animator.StringToHash("Grounded");
        private static readonly int Rising = Animator.StringToHash("Rising");
        private static readonly int Sprinting = Animator.StringToHash("Sprinting");
        private static readonly int Stunned = Animator.StringToHash("Stunned");
        private static readonly int AirTime = Animator.StringToHash("AirTime");
        private static readonly int MovePlaybackSpeed = Animator.StringToHash("MovePlaybackSpeed");
        private static readonly int BasicAttack = Animator.StringToHash("BasicAttack");

        private readonly Dictionary<int, AnimatorControllerParameterType> parameters = new();
        private CharacterInstance character;
        private CharacterMotor motor;
        private Combatant combatant;
        private CharacterAnimationMotion? remoteMotion;
        private RuntimeAnimatorController boundController;
        private float airTime;
        private uint basicAttackSequence;
        private bool basicAttackQueued;

        private void Awake()
        {
            character = GetComponent<CharacterInstance>();
            motor = GetComponent<CharacterMotor>();
            combatant = GetComponent<Combatant>();
        }

        private void OnEnable()
        {
            if (combatant != null)
                combatant.BasicAttackPerformed += QueueBasicAttack;
        }

        private void OnDisable()
        {
            if (combatant != null)
                combatant.BasicAttackPerformed -= QueueBasicAttack;

            basicAttackQueued = false;
        }

        private void QueueBasicAttack(AbilityContext context)
        {
            if (character.Kit == null || character.Kit.AnimationOverride == null)
                return;

            basicAttackSequence++;
            basicAttackQueued = true;
        }

        internal CharacterAnimationMotion CaptureMotion()
        {
            Vector3 velocity = motor.Velocity;
            velocity.y = 0f;
            return new CharacterAnimationMotion
            {
                Speed = Mathf.Round(velocity.magnitude * 100f) * 0.01f,
                Grounded = motor.IsGrounded,
                Rising = motor.VerticalSpeed > 0.1f,
                Sprinting = motor.IsSprinting,
                Stunned = motor.ControlsLocked,
                BasicAttackSequence = basicAttackSequence
            };
        }

        internal void SetRemoteMotion(CharacterAnimationMotion? motion)
        {
            if (remoteMotion is { } previous && motion is { } current &&
                previous.BasicAttackSequence != current.BasicAttackSequence)
                basicAttackQueued = true;

            remoteMotion = motion;
        }

        private void Update()
        {
            Animator animator = character.Animator;
            if (animator == null || !animator.isActiveAndEnabled)
                return;

            RuntimeAnimatorController controller = animator.runtimeAnimatorController;
            if (boundController != controller)
            {
                boundController = controller;
                parameters.Clear();
                if (controller != null)
                {
                    foreach (var parameter in animator.parameters)
                        parameters[parameter.nameHash] = parameter.type;
                }
            }

            if (controller == null)
                return;

            CharacterAnimationMotion motion = remoteMotion ?? CaptureMotion();
            airTime = motion.Grounded ? 0f : airTime + Time.deltaTime;
            CharacterKit kit = character.Kit;
            float movePlayback = motion.Speed / Mathf.Max(0.01f, kit.MoveReferenceSpeed) *
                kit.MovePlaybackAtReferenceSpeed;
            SetFloat(animator, Speed, motion.Speed);
            SetFloat(animator, MovePlaybackSpeed, movePlayback);
            SetFloat(animator, AirTime, airTime);
            SetBool(animator, Grounded, motion.Grounded);
            SetBool(animator, Rising, motion.Rising);
            SetBool(animator, Sprinting, motion.Sprinting);
            SetBool(animator, Stunned, motion.Stunned);

            if (basicAttackQueued)
            {
                basicAttackQueued = false;
                if (parameters.TryGetValue(BasicAttack, out var type) && type == AnimatorControllerParameterType.Trigger)
                    animator.SetTrigger(BasicAttack);
            }
        }

        private void SetFloat(Animator animator, int hash, float value)
        {
            if (parameters.TryGetValue(hash, out var type) && type == AnimatorControllerParameterType.Float)
                animator.SetFloat(hash, value);
        }

        private void SetBool(Animator animator, int hash, bool value)
        {
            if (parameters.TryGetValue(hash, out var type) && type == AnimatorControllerParameterType.Bool)
                animator.SetBool(hash, value);
        }
    }
}
