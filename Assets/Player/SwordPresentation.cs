using System;
using UnityEngine;

namespace ReadyOrNot.Player
{
    [DefaultExecutionOrder(200)]
    [DisallowMultipleComponent]
    public sealed class SwordPresentation : MonoBehaviour
    {
        [Serializable]
        private struct AttackTiming
        {
            public AnimationClip clip;
            [Range(0f, 1f)] public float chainEntry;
            [Range(0f, 1f)] public float draw;
            [Range(0f, 1f)] public float sheath;
        }

        [SerializeField] private GameObject swordInHand;
        [SerializeField] private GameObject swordInScabbard;
        [SerializeField] private AttackTiming[] attacks = Array.Empty<AttackTiming>();

        private Transform model;
        private Transform forearm;
        private Transform hand;
        private float forearmRollWeight;

        private void Awake()
        {
            var animator = GetComponentInChildren<Animator>(true);
            if (animator == null || !animator.isHuman)
                return;

            model = animator.transform;
            forearm = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
        }

        private void LateUpdate()
        {
            if (forearmRollWeight <= 0f || forearm == null || hand == null ||
                hand.localPosition.sqrMagnitude < 0.000001f)
                return;

            Vector3 localAxis = hand.localPosition.normalized;
            Vector3 axis = forearm.TransformDirection(localAxis);
            // A model-space roll reference keeps the forearm from crossing the Humanoid twist seam.
            // Keep the hand's world rotation so the grip and scabbard contacts stay on the clip.
            Vector3 reference = model.TransformDirection(new Vector3(-0.131f, 0.455f, -0.881f));
            Vector3 projected = Vector3.ProjectOnPlane(reference, axis);
            if (projected.sqrMagnitude < 0.001f)
                return;

            Quaternion handRotation = hand.rotation;
            Quaternion stableRoll = Quaternion.LookRotation(axis, projected) *
                Quaternion.Inverse(Quaternion.LookRotation(localAxis, Vector3.forward));
            forearm.rotation = Quaternion.Slerp(forearm.rotation, stableRoll, forearmRollWeight);
            hand.rotation = handRotation;
        }

        private void OnDisable() => SetStowed();

        internal float ChainEntrySeconds(AnimationClip clip)
        {
            foreach (var attack in attacks)
            {
                if (attack.clip == clip)
                    return attack.chainEntry * clip.length;
            }

            return 0f;
        }

        internal void Sample(AnimationClip clip, double elapsed)
        {
            foreach (var attack in attacks)
            {
                if (attack.clip == clip)
                {
                    double normalizedTime = elapsed / clip.length;
                    float entryWeight = attack.draw > 0f ? Mathf.Clamp01((float)elapsed / 0.1f) : 1f;
                    float exitWeight = Mathf.Clamp01((clip.length - (float)elapsed) / 0.08f);
                    forearmRollWeight = Mathf.Min(entryWeight, exitWeight);
                    SetDrawn(normalizedTime >= attack.draw && normalizedTime < attack.sheath);
                    return;
                }
            }

            SetStowed();
        }

        internal void SetStowed()
        {
            forearmRollWeight = 0f;
            SetDrawn(false);
        }

        private void SetDrawn(bool drawn)
        {
            if (swordInHand != null && swordInHand.activeSelf != drawn)
                swordInHand.SetActive(drawn);
            if (swordInScabbard != null && swordInScabbard.activeSelf == drawn)
                swordInScabbard.SetActive(!drawn);
        }
    }
}
