using System;
using UnityEngine;

namespace ReadyOrNot.Characters
{
    [DisallowMultipleComponent]
    public sealed class CharacterInstance : MonoBehaviour
    {
        [Tooltip("Defines which model to spawn and the character's locked base stats.")]
        [SerializeField] private CharacterKit kit;
        [Tooltip("Child transform where the kit model is mounted. Position this at the character's feet.")]
        [SerializeField] private Transform modelMount;

        private Renderer[] modelRenderers = Array.Empty<Renderer>();
        private bool[] previousRenderingStates = Array.Empty<bool>();
        private bool modelHidden;

        public CharacterKit Kit => kit;
        public CharacterStats BaseStats => Combat?.BaseStats ?? (kit != null ? kit.BaseStats : default);
        public CharacterCombatStats Combat { get; private set; }
        public GameObject Model { get; private set; }
        public Animator Animator { get; private set; }

        private void Awake()
        {
            if (kit == null || kit.ModelPrefab == null || modelMount == null ||
                modelMount == transform || !modelMount.IsChildOf(transform))
            {
                Debug.LogError("Character Instance needs a kit with a model prefab and a child Model Mount.", this);
                enabled = false;
                return;
            }

            Combat = new CharacterCombatStats(kit.BaseStats);
            Model = Instantiate(kit.ModelPrefab, modelMount, false);
            Animator = Model.GetComponentInChildren<Animator>(true);
            if (Animator != null && kit.AnimatorController != null)
                Animator.runtimeAnimatorController = kit.AnimatorController;

            modelRenderers = Model.GetComponentsInChildren<Renderer>(true);
            previousRenderingStates = new bool[modelRenderers.Length];
        }

        internal void SetModelHidden(bool hide)
        {
            if (modelHidden == hide)
                return;

            modelHidden = hide;
            for (int i = 0; i < modelRenderers.Length; i++)
            {
                Renderer modelRenderer = modelRenderers[i];
                if (modelRenderer == null)
                    continue;

                if (hide)
                    previousRenderingStates[i] = modelRenderer.forceRenderingOff;

                modelRenderer.forceRenderingOff = hide || previousRenderingStates[i];
            }
        }
    }
}
