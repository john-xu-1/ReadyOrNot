# Character assets

| Find | Folder |
| --- | --- |
| Tall Male model type and shared Animator Controller | [Shared/Tall Male](<Shared/Tall Male>) |
| Shared idle, walk, sprint, and the rest pose used by placeholder states | [Tall Male/Animation/Locomotion](<Shared/Tall Male/Animation/Locomotion>) |
| Shared upper-body mask and basic attack clip slot | [Tall Male/Animation/Actions](<Shared/Tall Male/Animation/Actions>) |
| Earlier movement clip kept for reference | [Tall Male/Animation/Reference](<Shared/Tall Male/Animation/Reference>) |
| Director kit, playable prefab, abilities, and animation overrides | [Director](Director) |
| Dummy kit, model, and sword ability | [Dummy](Dummy) |

The Humanoid Avatars live inside the imported FBXs. Expand [Director's ScribbleSuit FBX](Director/Rig/ScribbleSuit.fbx) or the [dummy's UnityDummy FBX](Dummy/Rig/UnityDummy.fbx) in Unity's Project window to find the Avatar. Select the FBX and use **Rig → Configure** to edit its mapping. The corresponding **Model** folder holds the prefab that mounts onto the player rig. See the [Tall Male rigging guide](../../Docs/TallMaleRigging.md) for the export and import checklist.

## Add a character

1. Keep the source rig in that character's **Rig** folder. Build the model prefab in **Model** with its origin at the feet and forward along local +Z. Put bone attachments and model-specific scripts on the prefab. The player rig supplies the movement collider.
2. Create a **Character Kit** under **Create → Characters → Character Kit**. Assign the model prefab, its shared **Model Type**, its base stats, and its abilities.
3. Assign the kit in **Character Instance** on the Player Rig's **Player** child or on **Multiplayer Player**. Use a scene instance or a player prefab variant to choose a kit.

## Edit animations

Open [Tall Male Animator](<Shared/Tall Male/Animation/Tall Male Animator.controller>) to edit shared states and transitions. Select a state and assign the clip under **Motion**. Assign clips for **Idle**, **Move**, **Sprint**, **Jump**, **Fall**, **Land**, and **Hit Reaction** in **Locomotion**. Use Humanoid, in-place clips so the motor can supply movement and rotation. The **Tall Male** asset supplies the reference speed and playback multiplier for the whole group.

Create character-specific clips in that character's **Animation** folder. Director's [Head Shot clip](<Director/Animation/Director Head Shot.anim>) is assigned through [Director Animator](<Director/Animation/Director Animator.overrideController>) to the **Actions → Basic Attack** state. Open [Director Model](<Director/Model/Director Model.prefab>) in Prefab Mode and select **Director Head Shot** in the Animation window to key it.

| Parameter | Purpose |
| --- | --- |
| `Speed` | Horizontal speed in meters per second. |
| `MovePlaybackSpeed` | Playback multiplier derived from ground speed. |
| `Grounded`, `Rising`, `AirTime` | Motor state used for jump, fall, and land transitions. |
| `Sprinting`, `Stunned` | Movement mode and hit-stun state. |
| `BasicAttack` | Animation trigger for an accepted basic attack on a kit with an animation override. |

## Combat references

The kit defines its level-one stats and maps inputs to abilities. `Combatant.Combat` exposes current level-scaled stats and health. Ability assets choose their damage-scaling stat and percentage. The server resolves combat and publishes level, health, stun, and animation state for multiplayer actors.
