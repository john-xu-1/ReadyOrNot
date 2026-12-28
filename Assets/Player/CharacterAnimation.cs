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
        public uint AbilitySequence;
        public int AbilityState;
        public float AbilityOffset;
        public float AbilityRate;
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
        internal static readonly int BasicAttackState = Animator.StringToHash("Actions.Basic Attack");
        private static readonly int ReadyState = Animator.StringToHash("Actions.Ready");
        public const string RepeatAbilityParameter = "Repeat Ability";
        public const string AbilityRateParameter = "Ability Playback Rate";
        public const float RepeatBlendDuration = 0.05f;
        private const float AbilityCrossfade = 0.12f;
        private const float ActionFadeIn = 0.18f;
        private const float ActionFadeOut = 0.24f;
        private const float MinimumActionWeight = 0.001f;
        private const double RepeatInputGrace = 0.14;
        private const float CooldownFrameAllowance = 1f / 60f;
        private static readonly int RepeatAbility = Animator.StringToHash(RepeatAbilityParameter);
        private static readonly int AbilityRate = Animator.StringToHash(AbilityRateParameter);

        private readonly Dictionary<int, AnimatorControllerParameterType> parameters = new();
        private CharacterInstance character;
        private CharacterMotor motor;
        private Combatant combatant;
        private CharacterAnimationMotion? remoteMotion;
        private RuntimeAnimatorController boundController;
        private float airTime;
        private uint abilitySequence;
        private bool basicAttackQueued;
        private int basicAttackStartFrame = -1;
        private AbilityAnimation activeAbility;
        private (AbilityContext Context, AbilityAnimation Animation)? bufferedAbility;
        private int abilityStartFrame;
        private double chainGraceUntil = double.NegativeInfinity;
        private bool repeatRequested;
        private int abilityState;
        private float abilityOffset;
        private float abilityRate = 1f;
        private bool remoteAbilityQueued;
        private int visualAbilityState;
        private int visualStartFrame;
        private float actionFadeElapsed;
        private float actionEntryWeight;
        private float originalActionWeight;
        private bool managesActionWeight;

        internal bool IsPlayingBasicAttack => activeAbility?.Action == CharacterAbility.BasicAttackAction;

        internal bool CanPlayBasicAttack
        {
            get
            {
                Animator animator = character?.Animator;
                return isActiveAndEnabled && animator != null && animator.fireEvents &&
                    GetActionLayer(animator, BasicAttackState) >= 0;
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

            basicAttackQueued = false;
            basicAttackStartFrame = -1;
            ClearAbilityPlayback(character.Animator);
            RestoreActionLayer(character.Animator);
            remoteAbilityQueued = false;
        }

        private void QueueBasicAttack(AbilityContext context)
        {
            if (character.Kit == null ||
                character.Kit.GetAbilityAnimation(context.Action) != null ||
                (character.Kit.AnimationOverride == null && combatant.Attack?.SpawnsEntities != true))
                return;

            ResetAbilityPlayback(character.Animator);
            abilityState = 0;
            abilityOffset = 0f;
            abilityRate = 1f;
            abilitySequence++;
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
                AbilitySequence = abilitySequence,
                AbilityState = abilityState,
                AbilityOffset = abilityOffset,
                AbilityRate = abilityRate
            };
        }

        internal void SetRemoteMotion(CharacterAnimationMotion? motion)
        {
            if (remoteMotion is { } previous && motion is { } current &&
                previous.AbilitySequence != current.AbilitySequence)
            {
                basicAttackQueued = current.AbilityState == 0;
                remoteAbilityQueued = !basicAttackQueued;
            }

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
            SetFloat(animator, AbilityRate, motion.AbilityRate > 0f ? motion.AbilityRate : 1f);
            SetBool(animator, Grounded, motion.Grounded);
            SetBool(animator, Rising, motion.Rising);
            SetBool(animator, Sprinting, motion.Sprinting);
            SetBool(animator, Stunned, motion.Stunned);

            if (remoteAbilityQueued && remoteMotion is { } remote)
            {
                remoteAbilityQueued = false;
                int layer = GetActionLayer(animator, remote.AbilityState);
                if (layer >= 0)
                    PlayAbility(animator, layer, remote.AbilityState, remote.AbilityOffset);
            }

            UpdateAbilityPlayback(animator);
            UpdateActionLayer(animator);

            if (basicAttackQueued)
            {
                basicAttackQueued = false;
                RestoreActionLayer(animator);
                if (combatant?.Attack?.SpawnsEntities == true)
                {
                    int layer = GetActionLayer(animator, BasicAttackState);
                    if (layer < 0)
                    {
                        combatant.CancelAbilityRelease();
                        return;
                    }

                    // A timed release always starts at frame zero, including when re-firing.
                    animator.Play(BasicAttackState, layer, 0f);
                    basicAttackStartFrame = Time.frameCount;
                    combatant.ArmAbilityRelease();
                }
                else if (parameters.TryGetValue(BasicAttack, out var type) && type == AnimatorControllerParameterType.Trigger)
                    animator.SetTrigger(BasicAttack);
            }
        }

        private void LateUpdate()
        {
            FinishAbilityPlayback(character.Animator);

            if (basicAttackQueued && combatant?.Attack?.SpawnsEntities == true && !CanPlayBasicAttack)
            {
                basicAttackQueued = false;
                combatant?.CancelAbilityRelease();
            }

            if (basicAttackStartFrame < 0 || Time.frameCount <= basicAttackStartFrame)
                return;

            Animator animator = character.Animator;
            int layer = GetActionLayer(animator, BasicAttackState);
            AnimatorStateInfo state = layer >= 0 ? animator.GetCurrentAnimatorStateInfo(layer) : default;
            if (state.fullPathHash == BasicAttackState && state.normalizedTime < 1f)
                return;

            basicAttackStartFrame = -1;
            combatant?.CancelAbilityRelease();
        }

        internal bool TryQueueAbility(AbilityContext context, AbilityAnimation animation)
        {
            Animator animator = character.Animator;
            int layer = GetActionLayer(animator, animation.StateHash);
            if (!isActiveAndEnabled || layer < 0 || !animator.fireEvents)
                return false;

            if (activeAbility != null)
            {
                if (bufferedAbility.HasValue)
                    return false;

                if (double.IsNegativeInfinity(chainGraceUntil) || Time.timeAsDouble <= chainGraceUntil)
                {
                    bufferedAbility = (context, animation);
                    return true;
                }
            }

            return StartAbility(animator, layer, context, animation);
        }

        private bool StartAbility(Animator animator, int layer, AbilityContext context, AbilityAnimation animation,
            float offset = 0f)
        {
            if (!combatant.CanStartAbility(context))
                return false;

            ClearAbilityPlayback(animator);
            if (!combatant.TryStartAbility(context, animation.StateHash))
                return false;

            basicAttackQueued = false;
            basicAttackStartFrame = -1;
            BeginAbilityPlayback(animator, animation, offset);
            PlayAbility(animator, layer, animation.StateHash, offset);
            return true;
        }

        private void PlayAbility(Animator animator, int layer, int state, float offset)
        {
            AnimatorStateInfo current = animator.GetCurrentAnimatorStateInfo(layer);
            if (!managesActionWeight)
            {
                originalActionWeight = animator.GetLayerWeight(layer);
                managesActionWeight = true;
            }

            if (current.fullPathHash == ReadyState || visualAbilityState == 0)
            {
                // Blend once against the locomotion layer. Ready has no arm pose to crossfade.
                actionFadeElapsed = 0f;
                actionEntryWeight = 0f;
                animator.SetLayerWeight(layer, MinimumActionWeight * originalActionWeight);
                animator.Play(state, layer, offset);
            }
            else if (offset > 0f)
            {
                float blend = RepeatBlendDuration / Mathf.Max(0.5f, current.length);
                animator.CrossFade(state, blend, layer, offset);
            }
            else
            {
                actionFadeElapsed = 0f;
                actionEntryWeight = animator.GetLayerWeight(layer) / Mathf.Max(MinimumActionWeight, originalActionWeight);
                animator.CrossFadeInFixedTime(state, AbilityCrossfade, layer, 0f);
            }

            visualAbilityState = state;
            visualStartFrame = Time.frameCount;
        }

        private void UpdateActionLayer(Animator animator)
        {
            if (visualAbilityState == 0)
                return;

            int layer = GetActionLayer(animator, visualAbilityState);
            if (layer < 0)
            {
                RestoreActionLayer(animator);
                return;
            }

            AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(layer);
            if (animator.IsInTransition(layer))
            {
                AnimatorStateInfo incoming = animator.GetNextAnimatorStateInfo(layer);
                if (incoming.fullPathHash == visualAbilityState)
                    state = incoming;
            }

            bool hasPose = state.fullPathHash == visualAbilityState;
            if (!hasPose && Time.frameCount > visualStartFrame + 1)
            {
                visualAbilityState = 0;
                animator.SetLayerWeight(layer, 0f);
                return;
            }

            actionFadeElapsed += Time.deltaTime;
            float fadeIn = Mathf.SmoothStep(actionEntryWeight, 1f, actionFadeElapsed / ActionFadeIn);
            float remaining = (1f - state.normalizedTime) * state.length;
            float fadeOut = hasPose ? Mathf.SmoothStep(0f, 1f, remaining / ActionFadeOut) : 1f;
            // Keep events at the last sample eligible until the state reaches Ready.
            float weight = Mathf.Max(MinimumActionWeight, fadeIn * fadeOut);
            animator.SetLayerWeight(layer, weight * originalActionWeight);
        }

        private void RestoreActionLayer(Animator animator)
        {
            visualAbilityState = 0;
            if (!managesActionWeight)
                return;

            managesActionWeight = false;
            if (animator != null)
            {
                int layer = animator.GetLayerIndex("Actions");
                if (layer >= 0)
                    animator.SetLayerWeight(layer, originalActionWeight);
            }
        }

        private void BeginAbilityPlayback(Animator animator, AbilityAnimation animation, float offset)
        {
            activeAbility = animation;
            abilityStartFrame = Time.frameCount;
            abilityState = animation.StateHash;
            abilityOffset = offset;
            float sectionDuration = (animation.ChainTime - offset) * animation.Clip.length;
            float cooldown = combatant.GetAbility(animation.Action).Cooldown;
            abilityRate = Mathf.Min(1f, sectionDuration / (cooldown + CooldownFrameAllowance));
            SetFloat(animator, AbilityRate, abilityRate);
            abilitySequence++;
            combatant.ArmAbilityRelease();
        }

        private void UpdateAbilityPlayback(Animator animator)
        {
            if (activeAbility == null)
                return;

            int layer = GetActionLayer(animator, activeAbility.StateHash);
            if (combatant.ControlsLocked || layer < 0 || !animator.fireEvents)
            {
                if (layer >= 0 && animator.HasState(layer, ReadyState))
                    animator.Play(ReadyState, layer, 0f);
                ClearAbilityPlayback(animator);
                return;
            }

            repeatRequested = double.IsNegativeInfinity(chainGraceUntil) && Time.frameCount > abilityStartFrame &&
                !animator.IsInTransition(layer) &&
                animator.GetCurrentAnimatorStateInfo(layer).fullPathHash == activeAbility.StateHash &&
                bufferedAbility is { } next && next.Animation == activeAbility &&
                combatant.CanStartAbility(next.Context);
            SetBool(animator, RepeatAbility, repeatRequested);
        }

        internal void OnAbilityStateEntered(Animator animator, int state)
        {
            if (!repeatRequested || activeAbility?.StateHash != state || bufferedAbility is not { } next)
                return;

            // Same-state transition entered the next cycle. The old cycle can no longer release.
            ClearAbilityPlayback(animator);
            if (combatant.TryStartAbility(next.Context, state))
                BeginAbilityPlayback(animator, next.Animation, next.Animation.RepeatOffset);
        }

        private void FinishAbilityPlayback(Animator animator)
        {
            if (activeAbility == null || Time.frameCount <= abilityStartFrame)
                return;

            int layer = GetActionLayer(animator, activeAbility.StateHash);
            if (layer < 0)
            {
                ClearAbilityPlayback(animator);
                return;
            }

            AnimatorStateInfo incoming = animator.GetNextAnimatorStateInfo(layer);
            if (animator.IsInTransition(layer) && incoming.fullPathHash == activeAbility.StateHash)
                return;

            AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(layer);
            bool stillPlaying = state.fullPathHash == activeAbility.StateHash;
            if (stillPlaying && state.normalizedTime < activeAbility.ChainTime)
                return;

            if (!stillPlaying && state.fullPathHash != ReadyState)
            {
                ClearAbilityPlayback(animator);
                return;
            }

            // The native exit has passed. Keep the buffer briefly so a late press or
            // a cooldown that expires on the following frame can still resume the loop.
            double now = Time.timeAsDouble;
            if (double.IsNegativeInfinity(chainGraceUntil))
                chainGraceUntil = now + RepeatInputGrace;

            if (!stillPlaying)
                combatant.CancelAbilityRelease();

            if (now <= chainGraceUntil)
            {
                if (bufferedAbility is { } next)
                {
                    float offset = next.Animation == activeAbility ? activeAbility.RepeatOffset : 0f;
                    StartAbility(animator, layer, next.Context, next.Animation, offset);
                }
            }
            else
            {
                bufferedAbility = null;
                if (!stillPlaying)
                    ClearAbilityPlayback(animator);
            }
        }

        private void ClearAbilityPlayback(Animator animator)
        {
            ResetAbilityPlayback(animator);
            combatant?.CancelAbilityRelease();
        }

        private void ResetAbilityPlayback(Animator animator)
        {
            if (repeatRequested && animator != null && animator.isActiveAndEnabled)
                SetBool(animator, RepeatAbility, false);
            activeAbility = null;
            bufferedAbility = null;
            chainGraceUntil = double.NegativeInfinity;
            repeatRequested = false;
        }

        private static int GetActionLayer(Animator animator, int state)
        {
            if (animator == null || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null)
                return -1;

            int layer = animator.GetLayerIndex("Actions");
            return layer >= 0 && animator.HasState(layer, state) ? layer : -1;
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
