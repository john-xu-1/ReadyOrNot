using UnityEngine;

namespace ReadyOrNot.Characters
{
    [CreateAssetMenu(fileName = "New Character Model Type", menuName = "Characters/Model Type")]
    public sealed class CharacterModelType : ScriptableObject
    {
        [Tooltip("Shared locomotion controller driven by Character Animation and the character motor.")]
        [SerializeField] private RuntimeAnimatorController locomotionController;
        [Tooltip("Ground speed in meters per second used to calibrate the movement clip.")]
        [SerializeField, Min(0.01f)] private float moveReferenceSpeed = 8f;
        [Tooltip("Movement clip playback multiplier at the reference speed.")]
        [SerializeField, Min(0f)] private float movePlaybackAtReferenceSpeed = 3.4f;

        public RuntimeAnimatorController LocomotionController => locomotionController;
        public float MoveReferenceSpeed => moveReferenceSpeed;
        public float MovePlaybackAtReferenceSpeed => movePlaybackAtReferenceSpeed;
    }
}
