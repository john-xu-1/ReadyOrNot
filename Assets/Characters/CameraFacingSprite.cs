using UnityEngine;

namespace ReadyOrNot.Characters
{
    [DefaultExecutionOrder(20)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class CameraFacingSprite : MonoBehaviour
    {
        private void LateUpdate()
        {
            Camera camera = Camera.main;
            if (camera == null)
                return;

            Transform view = camera.transform;
            // A Unity sprite faces local -Z. Turn only the sprite, around its authored pivot.
            Vector3 forward = camera.orthographic ? view.forward : transform.position - view.position;
            transform.rotation = forward.sqrMagnitude > 0.000001f
                ? Quaternion.LookRotation(forward, view.up)
                : view.rotation;
        }
    }
}
