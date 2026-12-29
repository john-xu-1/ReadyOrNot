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
        private static readonly int ThrowState = Animator.StringToHash("Actions.E Skill");

        [SerializeField] private GameObject held;
        [SerializeField] private Transform flightTrack;
        [SerializeField] private GameObject flying;
        [SerializeField, Range(0f, 1f)] private float showHeldAt;
        [SerializeField, Range(0f, 1f)] private float releaseAt;
        [SerializeField, Range(0f, 1f)] private float hideFlightAt;

        private Animator animator;
        private RuntimeAnimatorController controller;
        private int actions = -1;
        private int body = -1;
        private bool flightVisible;
        private Vector3 launchOrigin;
        private Quaternion launchRotation;

        private void Awake() => animator = GetComponent<Animator>();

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
            if (!TryGetThrowTime(out float time))
            {
                HideJavelin();
                return;
            }

            SetVisible(held, time >= showHeldAt && time < releaseAt);
            bool showFlight = time >= releaseAt && time < hideFlightAt;
            if (showFlight && flightTrack != null && flying != null)
            {
                if (!flightVisible)
                {
                    launchOrigin = transform.position;
                    launchRotation = transform.rotation;
                }

                // The animated flight track stays relative to the release, even if the actor turns.
                flying.transform.SetPositionAndRotation(
                    launchOrigin + launchRotation * flightTrack.localPosition,
                    launchRotation * flightTrack.localRotation);
            }
            flightVisible = showFlight;
            SetVisible(flying, showFlight);
        }

        private bool TryGetThrowTime(out float time)
        {
            time = 0f;
            if (animator == null || !animator.isActiveAndEnabled || actions < 0 ||
                animator.GetLayerWeight(actions) <= 0f)
                return false;

            var state = animator.GetCurrentAnimatorStateInfo(actions);
            if (animator.IsInTransition(actions))
                state = animator.GetNextAnimatorStateInfo(actions);
            time = state.normalizedTime;
            return state.fullPathHash == ThrowState;
        }

        private void OnDisable()
        {
            if (animator != null && body >= 0 && body < animator.layerCount)
                animator.SetLayerWeight(body, 0f);

            HideJavelin();
        }

        private void HideJavelin()
        {
            flightVisible = false;
            SetVisible(held, false);
            SetVisible(flying, false);
        }

        private static void SetVisible(GameObject item, bool visible)
        {
            if (item != null && item.activeSelf != visible)
                item.SetActive(visible);
        }
    }
}
