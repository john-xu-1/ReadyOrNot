using System;
using UnityEngine;

namespace ReadyOrNot.Characters
{
    [Serializable]
    public struct CombatVisualEffect
    {
        [Tooltip("A self-playing visual prefab, such as a Particle System with Play On Awake.")]
        [SerializeField] private GameObject prefab;
        [Tooltip("How long the detached visual instance lives, in seconds.")]
        [SerializeField, Min(0.01f)] private float lifetime;

        public CombatVisualEffect(float lifetime)
        {
            prefab = null;
            this.lifetime = lifetime;
        }

        public bool IsConfigured => prefab != null;

        public void Play(Vector3 position, Quaternion rotation)
        {
            if (prefab != null)
                UnityEngine.Object.Destroy(UnityEngine.Object.Instantiate(prefab, position, rotation), Mathf.Max(0.01f, lifetime));
        }
    }
}
