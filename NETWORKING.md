# Multiplayer demo

## Run two players

1. Open [MultiplayerDemo](Assets/Scenes/MultiplayerDemo.unity) in Unity.
2. Choose **Two Player Demo** from the scenario dropdown beside Play, then click **Play**. Unity opens a second Editor instance. Each window has its own anonymous player identity.
3. Click **Host room** in one window. Enter the displayed code in the other window and click **Join**. Press **Esc** for **Copy room code** or **Leave room**.
4. Use **WASD**, mouse, **Shift**, and **Space** to move, look, sprint, and jump. Approach the orange door and press **E**. Both windows should show it open. Leave and rejoin as the guest to see the door stay open.

Both players need internet access for Unity Relay. For playtests on separate machines, open this scene in the same project revision on each machine and use regular Play. For a standalone playtest build, put MultiplayerDemo first in that build's scene list. One player hosts the simulation, so the room ends when the host leaves.

## Add shared features

[MultiplayerRoom](Assets/Multiplayer/MultiplayerRoom.cs) owns room setup and cleanup. Each room holds up to four players. Multiplayer Services configures Relay and starts Netcode for GameObjects.

[MultiplayerPlayer](Assets/Multiplayer/MultiplayerPlayer.cs) forwards the latest held movement with a sequence number. The host runs the existing motor at the configured 30 Hz tick rate and replicates position and yaw. Jump presses use a reliable RPC. Each player runs their own input and camera. Movement is host-authoritative with interpolation, so guests will feel network latency.

[MultiplayerDoor](Assets/Multiplayer/MultiplayerDoor.cs) is the pattern for an interactable. The guest requests the change, the host checks range, and a `NetworkVariable<bool>` carries the current state to everyone, including late joiners. Use the same pattern for shared pickups or objectives. Features that only affect the local camera or UI can stay local.

See live rooms in **Unity Dashboard → Development → Lobby → Sessions** and metered usage in **Manage organization → Service Usage**. Multiplayer Tools provides network profiling and simulation in the Editor.

## Versions and verification

- [ProjectVersion.txt](ProjectSettings/ProjectVersion.txt) reports `m_EditorVersion: 6000.3.13f1`.
- [manifest.json](Packages/manifest.json) lists `"com.unity.netcode.gameobjects": "2.14.0"` and `"com.unity.services.multiplayer": "2.6.0"`.
- [packages-lock.json](Packages/packages-lock.json) resolves `"com.unity.transport"` at `"version": "2.7.4"`.
- The prefab probe registered one NetworkManager with Unity Transport. Both Editor processes reported `IsConnectedClient: true`, two spawned players, replicated `Value: 42`, and `Transport: RelayUnityTransport`. The host measured 67 ms RTT. NGO 2.14 did not expose the CLI audit command, so the checks read Unity objects directly.
- With the demo scene, Host and Join connected client IDs 0 and 1. Both peers reported `TickRate: 30`, one active camera, and one active input controller. Both observed movement to within 0.01 Unity units after input stopped. The guest still moved, jumped, and opened the door with 50 ms packet delay, 10 ms jitter, and 2% packet loss on its transport. Both peers reported `DoorOpen: true` and `PanelX: 3.1`. The guest rejoined as client 2 and received the open state.
- Both players returned to the room-code menu when the host closed the room. During cleanup, Multiplayer Services logged a duplicate Lobby event and a 404 while fetching the deleted Lobby. The room closed successfully. The temporary probe prefab was removed from the registry. Verification used two Unity Editor processes on one machine.
