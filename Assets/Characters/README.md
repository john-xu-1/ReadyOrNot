# Character assets

| Find | Folder |
| --- | --- |
| Tall Male model type and shared Animator Controller | [Shared/Tall Male](<Shared/Tall Male>) |
| Shared idle, walk, sprint, and the rest pose used by placeholder states | [Tall Male/Animation/Locomotion](<Shared/Tall Male/Animation/Locomotion>) |
| Shared upper-body mask, Basic Attack slot, and E Skill slot | [Tall Male/Animation/Actions](<Shared/Tall Male/Animation/Actions>) |
| Earlier movement clip kept for reference | [Tall Male/Animation/Reference](<Shared/Tall Male/Animation/Reference>) |
| Director kit, playable prefab, abilities, and animation overrides | [Director](Director) |
| Dummy kit, model, and sword ability | [Dummy](Dummy) |

The Humanoid Avatars live inside the imported FBXs. Expand [Director's ScribbleSuit FBX](Director/Rig/ScribbleSuit.fbx) or the [dummy's UnityDummy FBX](Dummy/Rig/UnityDummy.fbx) in Unity's Project window to find the Avatar. Select the FBX and use **Rig → Configure** to edit its mapping. The corresponding **Model** folder holds the prefab that mounts onto the player rig. See the [Tall Male rigging guide](../../Docs/TallMaleRigging.md) for the export and import checklist.

## Add a character

1. Keep the source rig in that character's **Rig** folder. Build the model prefab in **Model** with its origin at the feet and forward along local +Z. Put bone attachments and model-specific scripts on the prefab. The player rig supplies the movement collider.
2. Create a **Character Kit** under **Create → Characters → Character Kit**. Assign the model prefab, its shared **Model Type**, its base stats, and its abilities.
3. Assign the kit in **Character Instance** on the Player Rig's **Player** child or on **Multiplayer Player**. Use a scene instance or a player prefab variant to choose a kit.

For projectiles, add an empty child at the launch position on the model prefab. Parent it to a bone if it should follow a pose. Enter its path relative to the model root or its unique transform name in the kit's **Projectile Fire Point** field. Director's **Right Index Fire Point** sits at the tip of **RightIndexDistal**. Projectile abilities read the socket's animated position at release. Kits without a socket use the combatant center.

## Edit animations

Open [Tall Male Animator](<Shared/Tall Male/Animation/Tall Male Animator.controller>) to edit shared states and transitions. Select a state and assign the clip under **Motion**. Assign clips for **Idle**, **Move**, **Sprint**, **Jump**, **Fall**, **Land**, and **Hit Reaction** in **Locomotion**. Use Humanoid, in-place clips so the motor can supply movement and rotation. The **Tall Male** asset supplies the reference speed and playback multiplier for the whole group.

Create character-specific clips in that character's **Animation** folder and assign them on its Animator Override Controller. For a small change to a shared locomotion clip, duplicate the clip, edit the copy, and assign it to the matching row in that character's override controller. Director's override controller assigns **Director Head Shot** to **Basic Attack Slot** and **DirectorESkill** to **E Skill Slot**. Both characters play the shared **Basic Attack** and **E Skill** states.

Edit **Ability Animation Timings** on the kit. Use `Attack` for Basic Attack and `ESkill` for E Skill. **Chain At Frame** sets when a buffered press can take over. A value of zero uses the end of the resolved clip. **Repeat From Frame** sets where the same action restarts. The kit also controls the entry, repeat, and recovery blends. **Resolved Action Animations** shows the effective clip and normalized timing after overrides.

Director plays from frame 0 on the first press and repeats from frame 25 to frame 52 while presses keep arriving. The action layer blends across the seam, and playback slows if the repeat segment is shorter than the ability cooldown. A short grace period after the chain frame accepts slightly late clicks. With an empty buffer, the clip plays through its recovery. Another configured ability can use the same buffer and starts at its own frame 0.

Configured actions fade the **Actions** layer against the live locomotion pose at the start and during recovery. The **Finish clip** transition switches to **Ready** once the layer has faded out.

**Ready** leaves the upper-body layer empty. **Idle** is the standing locomotion animation. **UnityDummy Rest Pose** supplies the current placeholder pose for Jump, Fall, Land, and Hit Reaction.

Open [Director Model](<Director/Model/Director Model.prefab>) in Prefab Mode and select **ScribbleHead2D** to edit the [Director Head Loop](<Director/Animation/Head/Director Head Loop.anim>). Its child Animator runs continuously while the body plays locomotion and abilities. Add other character-only cosmetic loops to their own attachment Animators.

Press **E** or **Right Shoulder** for E Skill. Assign an **E Skill** ability asset on a kit to replace the Tall Male animation-only default. Keyboard Interact uses **F**.

Use **SpawnBasicAttack** in the Animation window's Events track to release a spawning basic attack, or **ReleaseAbility** for other spawning abilities. The event's payload fields are optional. The kit's ability asset selects the projectile. Place a release marker inside every playback segment that should fire. The first marker reached releases the pending cast once. Set `SpawnsEntities` to `true` in ability classes that spawn an entity so `TryExecute` runs at the marker.

| Parameter | Purpose |
| --- | --- |
| `Speed` | Horizontal speed in meters per second. |
| `MovePlaybackSpeed` | Playback multiplier derived from ground speed. |
| `Grounded`, `Rising`, `AirTime` | Motor state used for jump, fall, and land transitions. |
| `Sprinting`, `Stunned` | Movement mode and hit-stun state. |
| `Ability Playback Rate` | Playback scale for configured actions, derived from the clip segment and its cooldown. |

## Combat references

The kit defines its level-one stats and maps inputs to abilities. `Combatant.Combat` exposes current level-scaled stats and health. Ability assets choose their damage-scaling stat and percentage. The server resolves combat and publishes level, health, stun, and animation state for multiplayer actors.

On a projectile prefab, open **Combat Projectile → Visual Effects** and assign a **Spawn Effect** or **Hit Effect** prefab and its lifetime. Set **Play On Awake** on particle systems that should start when the prefab is created. The launch effect faces along the shot. The hit effect plays at contact with its local +Z pointing away from the surface. These instances live in the scene for their configured lifetimes so the particles can finish after the projectile is gone.

For scene blur, assign a material using **ReadyOrNot → VFX → Particle Scene Blur** to the Particle System Renderer. The material uses particle color and alpha, an optional mask texture, and controls for tint, blur radius, and ripple distortion. Keep **Opaque Texture** enabled on the URP asset or viewing camera. [Cyan Particle Blur](<../VFX/Materials/Cyan Particle Blur.mat>) · [Director impact example](Director/Animation/AnimationEffects/DirectorBasicAttack_Hit.prefab)
