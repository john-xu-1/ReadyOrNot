using Unity.Netcode;
using UnityEngine;

namespace ReadyOrNot.Multiplayer
{
    [RequireComponent(typeof(NetworkObject))]
    public sealed class MultiplayerDoor : NetworkBehaviour
    {
        [SerializeField] private Transform panel;
        [SerializeField, Min(0.1f)] private float interactionRange = 2.7f;
        [SerializeField, Min(0.1f)] private float slideDistance = 3.1f;
        [SerializeField, Min(0.1f)] private float slideSpeed = 6.5f;

        private readonly NetworkVariable<bool> opened = new();
        private Vector3 closedPosition;

        public bool IsOpen => opened.Value;

        private void Awake() => closedPosition = panel.localPosition;

        public override void OnNetworkSpawn()
        {
            if (IsServer)
                opened.Value = false;

            // A late joiner starts with the current panel position.
            panel.localPosition = TargetPosition;
        }

        public override void OnNetworkDespawn() => panel.localPosition = closedPosition;

        private void Update()
        {
            if (IsSpawned)
                panel.localPosition = Vector3.MoveTowards(panel.localPosition, TargetPosition, slideSpeed * Time.deltaTime);
        }

        public bool IsInReach(Vector3 playerPosition) =>
            (playerPosition - transform.position).sqrMagnitude <= interactionRange * interactionRange;

        public void TryOpen(Vector3 playerPosition)
        {
            if (IsServer && !IsOpen && IsInReach(playerPosition))
                opened.Value = true;
        }

        private Vector3 TargetPosition => closedPosition + (IsOpen ? Vector3.right * slideDistance : Vector3.zero);
    }
}
