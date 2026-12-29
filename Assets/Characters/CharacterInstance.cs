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
        public GameObject Model { get; private set; }
        public Animator Animator { get; private set; }
        public Transform AttackOrigin { get; private set; }

        private void Awake()
        {
            if (kit == null || kit.ModelPrefab == null || modelMount == null ||
                modelMount == transform || !modelMount.IsChildOf(transform))
            {
                Debug.LogError("Character Instance needs a kit with a model prefab and a child Model Mount.", this);
                enabled = false;
                return;
            }

            Model = Instantiate(kit.ModelPrefab, modelMount, false);
            Animator = Model.GetComponentInChildren<Animator>(true);
            if (Animator != null)
            {
                // The motor owns displacement. Shared clips only pose the model at its mount.
                if (kit.ModelType != null)
                    Animator.applyRootMotion = false;
                if (kit.AnimatorController != null)
                    Animator.runtimeAnimatorController = kit.AnimatorController;

                if ((kit.ModelType != null && kit.ModelType.ActionSlots.Length != 0) ||
                    kit.GetAbility(CharacterAbility.BasicAttackAction)?.WaitsForAnimationEvent == true)
                {
                    // Server-side release events must run even when the model is off camera.
                    Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    if (!Animator.TryGetComponent<AbilityAnimationEvents>(out _))
                        Animator.gameObject.AddComponent<AbilityAnimationEvents>();
                }
            }

            if (!string.IsNullOrWhiteSpace(kit.ProjectileFirePoint))
            {
                AttackOrigin = FindSocket(kit.ProjectileFirePoint);

                if (AttackOrigin == null)
                    Debug.LogWarning($"Projectile fire point '{kit.ProjectileFirePoint}' was not found on {kit.name}. Using the combatant center.", this);
            }

            modelRenderers = Model.GetComponentsInChildren<Renderer>(true);
            previousRenderingStates = new bool[modelRenderers.Length];
        }

        internal Transform FindSocket(string name)
        {
            if (Model == null || string.IsNullOrWhiteSpace(name))
                return null;

            string socket = name.Trim();
            Transform match = Model.transform.Find(socket);
            if (match == null && !socket.Contains('/'))
                match = Array.Find(Model.GetComponentsInChildren<Transform>(true), child => child.name == socket);
            return match;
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
