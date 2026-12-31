using System.Collections.Generic;
using ReadyOrNot.Player;
using UnityEngine;

namespace ReadyOrNot.Characters
{
    [DefaultExecutionOrder(150)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Animator))]
    public sealed class DirectorJavelinRig : MonoBehaviour
    {
        private const string ActionsLayer = "Actions";
        private const string BodyLayer = "E Skill Body";
        private const float AimBlendSeconds = 0.15f;
        private static readonly int ThrowState = Animator.StringToHash("Actions.E Skill");

        [SerializeField] private AnimationClip throwClip;
        [SerializeField] private GameObject held;
        [SerializeField, Range(0f, 1f)] private float showHeldAt;
        [SerializeField, Range(0f, 1f)] private float releaseAt;

        private readonly List<AnimatorClipInfo> clips = new();
        private Animator animator;
        private Combatant combatant;
        private CharacterAnimation animationDriver;
        private Quaternion heldLocalRotation;
        private RuntimeAnimatorController controller;
        private int actions = -1;
        private int body = -1;

        private void Awake()
        {
            animator = GetComponent<Animator>();
            combatant = GetComponentInParent<Combatant>();
            animationDriver = GetComponentInParent<CharacterAnimation>();
            if (held != null)
                heldLocalRotation = held.transform.localRotation;
        }

        private void Update()
        {
            if (animator == null)
                return;

            if (controller != animator.runtimeAnimatorController)
            {
                controller = animator.runtimeAnimatorController;
                actions = controller != null ? animator.GetLayerIndex(ActionsLayer) : -1;
                body = controller != null ? animator.GetLayerIndex(BodyLayer) : -1;
            }

            if (body >= 0)
                animator.SetLayerWeight(body, TryGetThrowTime(out _) ? animator.GetLayerWeight(actions) : 0f);
        }

        private void LateUpdate()
        {
            if (held == null)
                return;

            bool visible = TryGetThrowTime(out float time) && time >= showHeldAt && time < releaseAt;
            if (visible)
                AlignHeldJavelin(time);
            SetVisible(held, visible);
        }

        private void AlignHeldJavelin(float time)
        {
            Transform prop = held.transform;
            prop.localRotation = heldLocalRotation;
            float secondsToRelease = (releaseAt - time) * throwClip.length;
            if (secondsToRelease >= AimBlendSeconds || animationDriver == null ||
                !animationDriver.TryGetAbilityAim(ThrowState, out var aim) ||
                combatant == null || combatant.GetAbility(CharacterAbility.ESkillAction) is not ProjectileAbility projectile)
                return;

            Quaternion authoredRotation = prop.rotation;
            Vector3 direction = projectile.GetLaunchDirection(combatant, aim);
            // The imported blade points along negative local Y.
            Quaternion throwRotation = Quaternion.FromToRotation(authoredRotation * Vector3.down, direction) * authoredRotation;
            float blend = Mathf.SmoothStep(1f, 0f, secondsToRelease / AimBlendSeconds);
            prop.rotation = Quaternion.Slerp(authoredRotation, throwRotation, blend);
        }

        private bool TryGetThrowTime(out float time)
        {
            time = 0f;
            if (throwClip == null || animator == null || !animator.isActiveAndEnabled || actions < 0 ||
                animator.GetLayerWeight(actions) <= 0f)
                return false;

            bool transitioning = animator.IsInTransition(actions);
            var state = transitioning ? animator.GetNextAnimatorStateInfo(actions) : animator.GetCurrentAnimatorStateInfo(actions);
            if (state.fullPathHash != ThrowState)
                return false;

            if (transitioning)
                animator.GetNextAnimatorClipInfo(actions, clips);
            else
                animator.GetCurrentAnimatorClipInfo(actions, clips);
            time = state.normalizedTime;
            foreach (AnimatorClipInfo info in clips)
            {
                if (info.clip == throwClip)
                    return true;
            }

            return false;
        }

        private void OnDisable()
        {
            if (animator != null && body >= 0 && body < animator.layerCount)
                animator.SetLayerWeight(body, 0f);

            if (held != null)
                held.transform.localRotation = heldLocalRotation;
            SetVisible(held, false);
        }

        private static void SetVisible(GameObject item, bool visible)
        {
            if (item != null && item.activeSelf != visible)
                item.SetActive(visible);
        }
    }
}
