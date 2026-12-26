using System.Collections.Generic;
using System.Linq;
using ReadyOrNot.Characters;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace ReadyOrNot.Player
{
    internal struct CharacterAnimationMotion : INetworkSerializeByMemcpy
    {
        public float Speed;
        public bool Grounded;
        public bool Rising;
        public bool Sprinting;
        public bool Stunned;
        public NormalAttackPlayback NormalAttack;
    }

    internal struct NormalAttackPlayback : INetworkSerializeByMemcpy
    {
        public int Step; // One-based so the default snapshot is idle.
        public double StartedAt;
        public float ClipOffset;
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

        private readonly Dictionary<int, AnimatorControllerParameterType> parameters = new();
        private CharacterInstance character;
        private CharacterMotor motor;
        private CharacterAnimationMotion? remoteMotion;
        private Animator boundAnimator;
        private RuntimeAnimatorController boundController;
        private float airTime;

        private NormalAttackStep[] normalAttacks;
        private NetworkManager attackNetworkClock;
        private NormalAttackPlayback normalAttack;
        private enum BufferedAttack { None, Chain, Fresh }

        private BufferedAttack bufferedAttack;
        private SwordPresentation sword;
        private PlayableGraph graph;
        private AnimatorControllerPlayable controllerPlayable;
        private AnimationLayerMixerPlayable mixer;
        private AnimationClipPlayable attackPlayable;
        private NormalAttackPlayback displayedAttack;

        private double AttackTime => attackNetworkClock != null ? attackNetworkClock.ServerTime.Time : Time.timeAsDouble;
        private bool CanAttack => isActiveAndEnabled && character.Animator is { isActiveAndEnabled: true } &&
            !motor.ControlsLocked && character.Combat is { CurrentHealth: > 0 };

        private void Awake()
        {
            character = GetComponent<CharacterInstance>();
            motor = GetComponent<CharacterMotor>();
            normalAttacks = character.Kit?.NormalAttacks
                .Where(step => step?.Clip != null && !step.Clip.legacy && step.Clip.length > 0f)
                .ToArray() ?? System.Array.Empty<NormalAttackStep>();
        }

        private void OnDisable()
        {
            normalAttack = default;
            bufferedAttack = BufferedAttack.None;
            sword?.SetStowed();
            ReleaseGraph();
            boundAnimator = null;
            boundController = null;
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
                NormalAttack = normalAttack
            };
        }

        internal void SetRemoteMotion(CharacterAnimationMotion? motion) => remoteMotion = motion;

        internal void SetAttackNetworkClock(NetworkManager networkManager)
        {
            attackNetworkClock = networkManager;
            normalAttack = default;
            bufferedAttack = BufferedAttack.None;
            sword?.SetStowed();
        }

        internal void QueueNormalAttack()
        {
            if (normalAttacks.Length == 0 || remoteMotion.HasValue || !CanAttack ||
                bufferedAttack != BufferedAttack.None)
                return;

            if (normalAttack.Step == 0)
            {
                bufferedAttack = BufferedAttack.Fresh;
                return;
            }

            NormalAttackStep current = normalAttacks[normalAttack.Step - 1];
            double elapsed = normalAttack.ClipOffset + AttackTime - normalAttack.StartedAt;
            // Once the exit has passed, the sheathing recovery owns the rest of this clip.
            bufferedAttack = elapsed < current.Clip.length * current.ExitTime
                ? BufferedAttack.Chain : BufferedAttack.Fresh;
        }

        private void Update()
        {
            double now = AttackTime;
            if (!remoteMotion.HasValue)
                AdvanceNormalAttack(now);

            Animator animator = character.Animator;
            if (animator == null || !animator.isActiveAndEnabled)
                return;

            RuntimeAnimatorController controller = animator.runtimeAnimatorController;
            if (boundAnimator != animator || boundController != controller)
                BindAnimator(animator, controller);

            CharacterAnimationMotion motion = remoteMotion ?? CaptureMotion();
            if (graph.IsValid())
                DisplayNormalAttack(motion.NormalAttack, now);

            if (controller == null)
                return;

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
        }

        private void AdvanceNormalAttack(double now)
        {
            if (normalAttacks.Length == 0 || !CanAttack)
            {
                normalAttack = default;
                bufferedAttack = BufferedAttack.None;
                return;
            }

            int step = normalAttack.Step;
            bool chain = bufferedAttack == BufferedAttack.Chain;
            if (step != 0)
            {
                NormalAttackStep current = normalAttacks[step - 1];
                double elapsed = normalAttack.ClipOffset + now - normalAttack.StartedAt;
                if (!chain)
                {
                    if (elapsed < current.Clip.length)
                        return;
                    normalAttack = default;
                }
                else if (elapsed < current.Clip.length * current.ExitTime)
                {
                    return;
                }
            }

            if (bufferedAttack == BufferedAttack.None)
                return;

            int next = chain ? step % normalAttacks.Length + 1 : 1;
            AnimationClip clip = normalAttacks[next - 1].Clip;
            normalAttack = new NormalAttackPlayback
            {
                Step = next,
                StartedAt = now,
                ClipOffset = chain ? sword?.ChainEntrySeconds(clip) ?? 0f : 0f
            };
            bufferedAttack = BufferedAttack.None;
        }

        private void BindAnimator(Animator animator, RuntimeAnimatorController controller)
        {
            ReleaseGraph();
            sword?.SetStowed();
            sword = character.Model.GetComponentInChildren<SwordPresentation>(true);
            boundAnimator = animator;
            boundController = controller;
            parameters.Clear();
            if (controller != null)
            {
                foreach (var parameter in animator.parameters)
                    parameters[parameter.nameHash] = parameter.type;
            }

            if (normalAttacks.Length == 0)
                return;

            graph = PlayableGraph.Create("Character Animation");
            mixer = AnimationLayerMixerPlayable.Create(graph, 2);
            if (controller != null)
            {
                controllerPlayable = AnimatorControllerPlayable.Create(graph, controller);
                graph.Connect(controllerPlayable, 0, mixer, 0);
                mixer.SetInputWeight(0, 1f);
            }

            var output = AnimationPlayableOutput.Create(graph, "Character Animation", animator);
            output.SetSourcePlayable(mixer);
            graph.Play();
        }

        private void DisplayNormalAttack(NormalAttackPlayback attack, double now)
        {
            AnimationClip clip = attack.Step > 0 && attack.Step <= normalAttacks.Length
                ? normalAttacks[attack.Step - 1].Clip : null;
            double elapsed = attack.ClipOffset + System.Math.Max(0d, now - attack.StartedAt);
            if (clip == null || elapsed >= clip.length)
            {
                ClearAttackClip();
                sword?.SetStowed();
                return;
            }

            sword?.Sample(clip, elapsed);

            if (displayedAttack.Step != attack.Step || displayedAttack.StartedAt != attack.StartedAt)
            {
                ClearAttackClip();
                attackPlayable = AnimationClipPlayable.Create(graph, clip);
                attackPlayable.SetSpeed(0d);
                graph.Connect(attackPlayable, 0, mixer, 1);
                mixer.SetInputWeight(1, 1f);
                displayedAttack = attack;
            }

            // Sample from the attack clock so a network snapshot can join a clip already in progress.
            attackPlayable.SetTime(elapsed);
        }

        private void ClearAttackClip()
        {
            if (!attackPlayable.IsValid())
                return;

            mixer.SetInputWeight(1, 0f);
            graph.Disconnect(mixer, 1);
            graph.DestroyPlayable(attackPlayable);
            attackPlayable = default;
            displayedAttack = default;
        }

        private void ReleaseGraph()
        {
            if (graph.IsValid())
                graph.Destroy();

            controllerPlayable = default;
            attackPlayable = default;
            displayedAttack = default;
        }

        private void SetFloat(Animator animator, int hash, float value)
        {
            if (!parameters.TryGetValue(hash, out var type) || type != AnimatorControllerParameterType.Float)
                return;

            if (controllerPlayable.IsValid())
                controllerPlayable.SetFloat(hash, value);
            else
                animator.SetFloat(hash, value);
        }

        private void SetBool(Animator animator, int hash, bool value)
        {
            if (!parameters.TryGetValue(hash, out var type) || type != AnimatorControllerParameterType.Bool)
                return;

            if (controllerPlayable.IsValid())
                controllerPlayable.SetBool(hash, value);
            else
                animator.SetBool(hash, value);
        }
    }
}
