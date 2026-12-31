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
        public AbilityAim Aim;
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
        public const string AbilityRateParameter = "Ability Playback Rate";
        private const float MinimumActionWeight = 0.001f;
        private const double RepeatInputGrace = 0.14;
        private const float CooldownFrameAllowance = 1f / 60f;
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
        private int abilityState;
        private float abilityOffset;
        private float abilityRate = 1f;
        private AbilityAim abilityAim;
        private bool remoteAbilityQueued;
        private AbilityAnimation visualAbility;
        private int visualStartFrame;
        private float actionFadeElapsed;
        private float actionEntryWeight;
        private float originalActionWeight;
        private bool managesActionWeight;

        // A layer that starts muted still needs full weight when an action plays.
        private float FullActionWeight => originalActionWeight > 0f ? originalActionWeight : 1f;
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
            ClearAbilityPlayback();
            RestoreActionLayer(character.Animator);
            remoteAbilityQueued = false;
        }

        private void QueueBasicAttack(AbilityContext context)
        {
            if (character.Kit == null ||
                character.Kit.GetAbilityAnimation(context.Action) != null ||
                (character.Kit.AnimationOverride == null && combatant.Attack?.WaitsForAnimationEvent != true))
                return;

            ResetAbilityPlayback();
            abilityState = 0;
            abilityOffset = 0f;
            abilityRate = 1f;
            abilityAim = default;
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
                AbilityRate = abilityRate,
                Aim = abilityAim
            };
        }

        internal bool TryGetAbilityAim(int state, out AbilityAim aim)
        {
            aim = remoteMotion?.Aim ?? abilityAim;
            return (remoteMotion?.AbilityState ?? abilityState) == state && aim.Direction.sqrMagnitude > 0f;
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
                var animation = kit.GetAbilityAnimation(remote.AbilityState);
                if (layer >= 0 && animation != null)
                    PlayAbility(animator, layer, animation, remote.AbilityOffset);
            }

            UpdateAbilityPlayback(animator);
            UpdateActionLayer(animator);

            if (basicAttackQueued)
            {
                basicAttackQueued = false;
                RestoreActionLayer(animator);
                if (combatant?.Attack?.WaitsForAnimationEvent == true)
                {
                    int layer = GetActionLayer(animator, BasicAttackState);
                    if (layer < 0)
                    {
                        combatant.CancelAbilityRelease();
                        return;
                    }

                    // A timed release always starts at frame zero, including when re-firing.
                    EnableLegacyActionLayer(animator, layer);
                    animator.Play(BasicAttackState, layer, 0f);
                    basicAttackStartFrame = Time.frameCount;
                    combatant.ArmAbilityRelease();
                }
                else if (parameters.TryGetValue(BasicAttack, out var type) && type == AnimatorControllerParameterType.Trigger)
                {
                    EnableLegacyActionLayer(animator, animator.GetLayerIndex("Actions"));
                    animator.SetTrigger(BasicAttack);
                }
            }
        }

        private void LateUpdate()
        {
            FinishAbilityPlayback(character.Animator);

            if (basicAttackQueued && combatant?.Attack?.WaitsForAnimationEvent == true && !CanPlayBasicAttack)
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
            if (!isActiveAndEnabled || layer < 0 ||
                (!animator.fireEvents && combatant.GetAbility(context.Action)?.WaitsForAnimationEvent == true))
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
            if ((!animator.fireEvents && combatant.GetAbility(context.Action)?.WaitsForAnimationEvent == true) ||
                !combatant.CanStartAbility(context))
                return false;

            ClearAbilityPlayback();
            if (!combatant.TryStartAbility(context, animation.StateHash))
                return false;

            basicAttackQueued = false;
            basicAttackStartFrame = -1;
            abilityAim = context.Aim;
            BeginAbilityPlayback(animator, animation, offset);
            PlayAbility(animator, layer, animation, offset);
            return true;
        }

        private void CaptureActionLayerWeight(Animator animator, int layer)
        {
            if (!managesActionWeight)
            {
                originalActionWeight = animator.GetLayerWeight(layer);
                managesActionWeight = true;
            }
        }

        private void EnableLegacyActionLayer(Animator animator, int layer)
        {
            if (layer < 0 || animator.GetLayerWeight(layer) > 0f)
                return;

            CaptureActionLayerWeight(animator, layer);
            animator.SetLayerWeight(layer, FullActionWeight);
        }

        private void PlayAbility(Animator animator, int layer, AbilityAnimation animation, float offset)
        {
            int state = animation.StateHash;
            AnimatorStateInfo current = animator.GetCurrentAnimatorStateInfo(layer);
            CaptureActionLayerWeight(animator, layer);

            if (current.fullPathHash == ReadyState || visualAbility == null)
            {
                // Blend once against the locomotion layer. Ready has no arm pose to crossfade.
                actionFadeElapsed = 0f;
                actionEntryWeight = 0f;
                animator.SetLayerWeight(layer, MinimumActionWeight * FullActionWeight);
                animator.Play(state, layer, offset);
            }
            else if (offset > 0f)
            {
                if (animation.RepeatBlend > 0f)
                    animator.CrossFade(state, animation.RepeatBlend / Mathf.Max(0.5f, current.length), layer, offset);
                else
                    animator.Play(state, layer, offset);
            }
            else
            {
                actionFadeElapsed = 0f;
                actionEntryWeight = animator.GetLayerWeight(layer) / FullActionWeight;
                if (animation.FadeIn > 0f)
                    animator.CrossFadeInFixedTime(state, animation.FadeIn, layer, 0f);
                else
                    animator.Play(state, layer, 0f);
            }

            visualAbility = animation;
            visualStartFrame = Time.frameCount;
        }

        private void UpdateActionLayer(Animator animator)
        {
            if (visualAbility == null)
            {
                if (managesActionWeight && originalActionWeight == 0f)
                {
                    int idleLayer = GetActionLayer(animator, ReadyState);
                    if (idleLayer >= 0 && animator.GetLayerWeight(idleLayer) > 0f && !animator.IsInTransition(idleLayer) &&
                        animator.GetCurrentAnimatorStateInfo(idleLayer).fullPathHash == ReadyState)
                        animator.SetLayerWeight(idleLayer, 0f);
                }
                return;
            }

            int stateHash = visualAbility.StateHash;
            int layer = GetActionLayer(animator, stateHash);
            if (layer < 0)
            {
                RestoreActionLayer(animator);
                return;
            }

            AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(layer);
            if (animator.IsInTransition(layer))
            {
                AnimatorStateInfo incoming = animator.GetNextAnimatorStateInfo(layer);
                if (incoming.fullPathHash == stateHash)
                    state = incoming;
            }

            bool hasPose = state.fullPathHash == stateHash;
            if (!hasPose && Time.frameCount > visualStartFrame + 1)
            {
                visualAbility = null;
                animator.SetLayerWeight(layer, 0f);
                return;
            }

            actionFadeElapsed += Time.deltaTime;
            float fadeIn = Mathf.SmoothStep(actionEntryWeight, 1f, actionFadeElapsed / Mathf.Max(0.001f, visualAbility.FadeIn));
            float remaining = (1f - state.normalizedTime) * state.length;
            float fadeOut = hasPose && visualAbility.FadeOut > 0f
                ? Mathf.SmoothStep(0f, 1f, remaining / visualAbility.FadeOut)
                : 1f;
            // Keep events at the last sample eligible until the state reaches Ready.
            float weight = Mathf.Max(MinimumActionWeight, fadeIn * fadeOut);
            animator.SetLayerWeight(layer, weight * FullActionWeight);
        }

        private void RestoreActionLayer(Animator animator)
        {
            visualAbility = null;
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
            abilityRate = 1f;
            if (animation.ChainTime < 1f || animation.RepeatOffset > 0f)
            {
                float sectionDuration = (animation.ChainTime - offset) * animation.Clip.length;
                float cooldown = combatant.GetAbility(animation.Action).Cooldown;
                abilityRate = Mathf.Min(1f, sectionDuration / (cooldown + CooldownFrameAllowance));
            }
            SetFloat(animator, AbilityRate, abilityRate);
            abilitySequence++;
            combatant.ArmAbilityRelease();
        }

        private void UpdateAbilityPlayback(Animator animator)
        {
            if (activeAbility == null)
                return;

            int layer = GetActionLayer(animator, activeAbility.StateHash);
            if (combatant.ControlsLocked || layer < 0 || (!animator.fireEvents && combatant.HasPendingAbilityRelease))
            {
                if (layer >= 0 && animator.HasState(layer, ReadyState))
                    animator.Play(ReadyState, layer, 0f);
                ClearAbilityPlayback();
                return;
            }

        }

        private void FinishAbilityPlayback(Animator animator)
        {
            if (activeAbility == null || Time.frameCount <= abilityStartFrame)
                return;

            int layer = GetActionLayer(animator, activeAbility.StateHash);
            if (layer < 0)
            {
                ClearAbilityPlayback();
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
                ClearAbilityPlayback();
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
                    float offset = next.Animation.Action == activeAbility.Action ? next.Animation.RepeatOffset : 0f;
                    StartAbility(animator, layer, next.Context, next.Animation, offset);
                }
            }
            else
            {
                bufferedAbility = null;
                if (!stillPlaying)
                    ClearAbilityPlayback();
            }
        }

        private void ClearAbilityPlayback()
        {
            ResetAbilityPlayback();
            combatant?.CancelAbilityRelease();
        }

        private void ResetAbilityPlayback()
        {
            activeAbility = null;
            bufferedAbility = null;
            chainGraceUntil = double.NegativeInfinity;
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
