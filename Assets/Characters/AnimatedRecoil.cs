using UnityEngine;

namespace ReadyOrNot.Characters
{
    [DefaultExecutionOrder(-20)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Animator))]
    public sealed class AnimatedRecoil : MonoBehaviour
    {
        [Tooltip("Rearward visual travel in meters, keyed in the action clip.")]
        [SerializeField, Min(0f)] private float backwardDistance;

        private Animator animator;
        private Vector3 restingPosition;
        private float appliedDistance;

        private void Awake()
        {
            animator = GetComponent<Animator>();
            restingPosition = transform.localPosition;
        }

        private void LateUpdate()
        {
            int layer = animator.GetLayerIndex("Actions");
            float distance = animator.isActiveAndEnabled && layer >= 0 && animator.GetLayerWeight(layer) > 0f
                ? Mathf.Max(0f, backwardDistance)
                : 0f;
            if (distance == appliedDistance)
                return;

            transform.localPosition = restingPosition - transform.localRotation * Vector3.forward * distance;
            appliedDistance = distance;
        }

        private void OnDisable()
        {
            if (appliedDistance == 0f)
                return;

            transform.localPosition = restingPosition;
            appliedDistance = 0f;
        }
    }
}
