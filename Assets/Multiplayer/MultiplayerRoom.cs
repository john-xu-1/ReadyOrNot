using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ReadyOrNot.Player;
using Unity.Netcode;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ReadyOrNot.Multiplayer
{
    [DefaultExecutionOrder(100)]
    public sealed class MultiplayerRoom : MonoBehaviour
    {
        private const int RoomCapacity = 4;
        private static readonly Vector3[] SpawnPositions =
        {
            new(-1.65f, 0.04f, -5f),
            new(1.65f, 0.04f, -5f),
            new(-1.65f, 0.04f, -7.5f),
            new(1.65f, 0.04f, -7.5f)
        };

        [SerializeField] private NetworkManager network;
        [SerializeField] private GameObject lobbyCamera;
        [SerializeField] private GameObject lobbyPanel;
        [SerializeField] private InputField codeInput;
        [SerializeField] private Button hostButton;
        [SerializeField] private Button joinButton;
        [SerializeField] private Text lobbyStatus;
        [SerializeField] private GameObject roomPanel;
        [SerializeField] private GameObject hud;
        [SerializeField] private Text roomSummary;
        [SerializeField] private Text hudSummary;
        [SerializeField] private Button copyButton;
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button leaveButton;

        private readonly Dictionary<ulong, int> spawnSlots = new();
        private ISession session;
        private bool busy;
        private bool closing;

        public string RoomCode => session?.Code;

        private void Awake()
        {
            Application.runInBackground = true;
            hostButton.onClick.AddListener(() => _ = HostAsync());
            joinButton.onClick.AddListener(() => _ = JoinAsync(codeInput.text));
            codeInput.onValueChanged.AddListener(_ => RefreshLobbyButtons());
            copyButton.onClick.AddListener(CopyCode);
            resumeButton.onClick.AddListener(() => SetRoomMenu(false));
            leaveButton.onClick.AddListener(() => _ = LeaveAsync("You left the room."));
            network.ConnectionApprovalCallback += ApproveConnection;
            network.OnClientDisconnectCallback += ReleaseSpawnSlot;
            network.OnClientStopped += OnClientStopped;
            RefreshLobbyButtons();
        }

        private void Update()
        {
            if (session != null && !busy && Keyboard.current?.escapeKey.wasPressedThisFrame == true)
                SetRoomMenu(!roomPanel.activeSelf);
        }

        private void OnDestroy()
        {
            closing = true;
            Unsubscribe(session);
            if (network != null)
            {
                network.ConnectionApprovalCallback -= ApproveConnection;
                network.OnClientDisconnectCallback -= ReleaseSpawnSlot;
                network.OnClientStopped -= OnClientStopped;
            }
        }

        public Task HostAsync() => ConnectAsync(true, null);

        public Task JoinAsync(string code) => ConnectAsync(false, code?.Trim().ToUpperInvariant());

        private async Task ConnectAsync(bool host, string code)
        {
            if (busy || session != null || (!host && string.IsNullOrEmpty(code)))
                return;
            if (network.IsListening || network.ShutdownInProgress)
            {
                lobbyStatus.text = "The previous connection is closing. Try again in a moment.";
                return;
            }

            busy = true;
            if (host)
                spawnSlots.Clear();
            RefreshLobbyButtons();
            lobbyStatus.text = host ? "Creating room…" : "Joining room…";

            try
            {
                await UnityServices.InitializeAsync();
                if (!AuthenticationService.Instance.IsSignedIn)
                    await AuthenticationService.Instance.SignInAnonymouslyAsync();

                // Multiplayer Services configures Unity Transport and starts NGO.
                ISession connected = host
                    ? await MultiplayerService.Instance.CreateSessionAsync(new SessionOptions
                    {
                        MaxPlayers = RoomCapacity,
                        IsPrivate = true
                    }.WithRelayNetwork())
                    : await MultiplayerService.Instance.JoinSessionByCodeAsync(code);

                if (closing)
                {
                    await CloseSessionAsync(connected);
                    return;
                }

                session = connected;
                session.Changed += RefreshRoomSummary;
                session.Deleted += OnRoomClosed;
                session.RemovedFromSession += OnRoomClosed;
                lobbyCamera.SetActive(false);
                lobbyPanel.SetActive(false);
                hud.SetActive(true);
                RefreshRoomSummary();
            }
            catch (Exception ex)
            {
                if (!closing)
                {
                    if (network.IsListening)
                        network.Shutdown();
                    lobbyStatus.text = ex is SessionException { Error: SessionError.SessionNotFound }
                        ? "Room not found. Check the code and ask the host if the room is open."
                        : $"Could not {(host ? "host" : "join")} the room. {ex.Message}";
                }
            }
            finally
            {
                busy = false;
                if (!closing)
                    RefreshLobbyButtons();
            }
        }

        public async Task LeaveAsync(string status, bool sessionEnded = false)
        {
            if (busy || session == null)
                return;

            busy = true;
            leaveButton.interactable = false;
            resumeButton.interactable = false;
            ISession previousSession = session;
            session = null;
            Unsubscribe(previousSession);

            try
            {
                if (!sessionEnded)
                    await CloseSessionAsync(previousSession);
            }
            catch (SessionException ex) when (ex.Error is SessionError.SessionNotFound or
                SessionError.SessionDeleted or SessionError.NotInLobby or SessionError.InvalidOperation)
            {
                // The Lobby can finish removing this player before NGO reports the disconnect.
            }
            catch (Exception)
            {
                status = "Disconnected. Unity could not confirm the room closed.";
            }
            finally
            {
                busy = false;
                if (!closing)
                {
                    if (network.IsListening && !network.ShutdownInProgress)
                        network.Shutdown();
                    roomPanel.SetActive(false);
                    hud.SetActive(false);
                    lobbyCamera.SetActive(true);
                    lobbyPanel.SetActive(true);
                    leaveButton.interactable = true;
                    resumeButton.interactable = true;
                    lobbyStatus.text = status;
                    RefreshLobbyButtons();
                }
            }
        }

        private static Task CloseSessionAsync(ISession previousSession)
        {
            if (previousSession.IsHost)
                return previousSession.AsHost().DeleteAsync();
            return previousSession.LeaveAsync();
        }

        private void Unsubscribe(ISession previousSession)
        {
            if (previousSession == null)
                return;

            previousSession.Changed -= RefreshRoomSummary;
            previousSession.Deleted -= OnRoomClosed;
            previousSession.RemovedFromSession -= OnRoomClosed;
        }

        private void OnRoomClosed() => _ = LeaveAsync("The room closed.", sessionEnded: true);

        private void OnClientStopped(bool wasHost) =>
            _ = LeaveAsync(wasHost ? "The room ended." : "Lost connection to the host.");

        private void RefreshLobbyButtons()
        {
            hostButton.interactable = !busy;
            joinButton.interactable = hostButton.interactable && !string.IsNullOrWhiteSpace(codeInput.text);
            codeInput.interactable = !busy;
        }

        private void RefreshRoomSummary()
        {
            if (session == null)
                return;

            string role = session.IsHost ? "Host" : "Guest";
            string summary = $"{role}   /   Code {session.Code}   /   {session.PlayerCount}/{RoomCapacity}";
            roomSummary.text = summary;
            hudSummary.text = summary;
            copyButton.interactable = session.IsHost;
        }

        private void CopyCode()
        {
            if (session?.IsHost == true)
                GUIUtility.systemCopyBuffer = session.Code;
        }

        private void SetRoomMenu(bool open)
        {
            roomPanel.SetActive(open);
            hud.SetActive(!open);
            var player = network.LocalClient?.PlayerObject;
            if (player != null && player.TryGetComponent(out CharacterInput input))
                input.enabled = !open;
        }

        private void ApproveConnection(NetworkManager.ConnectionApprovalRequest request,
            NetworkManager.ConnectionApprovalResponse response)
        {
            int slot = 0;
            while (slot < SpawnPositions.Length && spawnSlots.ContainsValue(slot))
                slot++;

            response.Approved = slot < SpawnPositions.Length;
            response.CreatePlayerObject = response.Approved;
            if (!response.Approved)
            {
                response.Reason = "The room is full.";
                return;
            }

            spawnSlots[request.ClientNetworkId] = slot;
            response.Position = SpawnPositions[slot];
            response.Rotation = Quaternion.identity;
        }

        private void ReleaseSpawnSlot(ulong clientId) => spawnSlots.Remove(clientId);
    }
}
