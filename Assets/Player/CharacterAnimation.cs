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
        private static readonly int BasicAttackState = Animator.StringToHash("Actions.Basic Attack");

        private readonly Dictionary<int, AnimatorControllerParameterType> parameters = new();
        private CharacterInstance character;
        private CharacterMotor motor;
        private Combatant combatant;
        private CharacterAnimationMotion? remoteMotion;
        private RuntimeAnimatorController boundController;
        private float airTime;
        private uint basicAttackSequence;
        private bool basicAttackQueued;
        private int basicAttackStartFrame = -1;

        internal bool CanPlayBasicAttack
        {
            get
            {
                Animator animator = character?.Animator;
                return isActiveAndEnabled && animator != null && animator.fireEvents && GetBasicAttackLayer(animator) >= 0;
            }
        }

        private void Awake()
        {
            character = GetComponent<CharacterInstance>();
            motor = GetComponent<CharacterMotor>();
            combatant = GetComponent<Combatant>();
        }

        private void OnEnable()
        {
            if (combatant != null)
                combatant.BasicAttackStarted += QueueBasicAttack;
        }

        private void OnDisable()
        {
            if (combatant != null)
                combatant.BasicAttackStarted -= QueueBasicAttack;

            combatant?.CancelBasicAttack();
            basicAttackQueued = false;
            basicAttackStartFrame = -1;
        }

        private void QueueBasicAttack(AbilityContext context)
        {
            if (character.Kit == null ||
                (character.Kit.AnimationOverride == null && combatant.Attack?.SpawnsEntities != true))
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
                if (combatant?.Attack?.SpawnsEntities == true)
                {
                    int layer = GetBasicAttackLayer(animator);
                    if (layer < 0)
                    {
                        combatant.CancelBasicAttack();
                        return;
                    }

                    // A timed release always starts at frame zero, including when re-firing.
                    animator.Play(BasicAttackState, layer, 0f);
                    basicAttackStartFrame = Time.frameCount;
                    combatant.ArmBasicAttack();
                }
                else if (parameters.TryGetValue(BasicAttack, out var type) && type == AnimatorControllerParameterType.Trigger)
                    animator.SetTrigger(BasicAttack);
            }
        }

        private void LateUpdate()
        {
            if (basicAttackQueued && combatant?.Attack?.SpawnsEntities == true && !CanPlayBasicAttack)
            {
                basicAttackQueued = false;
                combatant?.CancelBasicAttack();
            }

            if (basicAttackStartFrame < 0 || Time.frameCount <= basicAttackStartFrame)
                return;

            Animator animator = character.Animator;
            int layer = GetBasicAttackLayer(animator);
            AnimatorStateInfo state = layer >= 0 ? animator.GetCurrentAnimatorStateInfo(layer) : default;
            if (state.fullPathHash == BasicAttackState && state.normalizedTime < 1f)
                return;

            basicAttackStartFrame = -1;
            combatant?.CancelBasicAttack();
        }

        private static int GetBasicAttackLayer(Animator animator)
        {
            if (animator == null || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null)
                return -1;

            int layer = animator.GetLayerIndex("Actions");
            return layer >= 0 && animator.HasState(layer, BasicAttackState) ? layer : -1;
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
