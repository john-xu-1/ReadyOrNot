# Character kits

## Add a character

1. Make a model prefab with its origin at the character's feet and its forward direction along local +Z. Put any Animator, bone attachments, or model-specific scripts in that prefab. The player rig supplies the movement collider.
2. Create an asset from **Create > Characters > Character Kit**. Assign the model prefab and fill in **Attack**, **Max Health**, and **Defense**.
3. Assign the kit in **Character Instance** on the Player Rig's **Player** child or on **Multiplayer Player**. Set it on a scene instance or a prefab variant if you need different characters. The model mounts during Play Mode.

## Extend the shared rig

The Default Character Kit uses the **UnityDummy Model** prefab. Edit that wrapper to add model-specific attachments or change Animator settings. Shared components can use `CharacterInstance.Model` and `CharacterInstance.Animator` after initialization.

### Animator workflow

1. Double-click **Assets/Characters/Animations/Character Animator.controller** to open its graph in the Animator window. UnityDummy's **Animator** component uses this controller.
2. Select a state and assign your clip to **Motion** in the Inspector. Click a transition arrow to change its conditions, duration, exit time, or interruption settings.
3. To give another character different transitions, duplicate the full **Animator Controller** asset and edit the copy. Assign it to **Animator Controller** on that character's kit, or set it on the model prefab's Animator. The kit field takes precedence when assigned.

| Add in this order | State | Clip |
| --- | --- | --- |
| 1 | Idle | Relaxed standing loop. |
| 2 | Move | In-place jog or run loop for normal movement. |
| 3 | Sprint | Faster in-place run loop for sprinting. |
| 4 | Jump | Short takeoff and rise. |
| 5 | Fall | Loop with a neutral midair pose. |
| 6 | Land | Short foot contact and recovery. |
| 7 | Hit Reaction | Quick recoil that works with the knockback and stun. |

Import matching clips as Humanoid for UnityDummy. Enable **Loop Time** for Idle, Move, Sprint, and Fall. Keep Jump, Land, and Hit Reaction as one-shots. Use in-place clips so the character motor supplies world movement and turning.

**UnityDummy Rest Pose** stores the Humanoid body height and rest pose. Unfilled states use it to keep the feet at the model's origin. When creating a clip inside Unity, duplicate this reference so the clip starts with grounded body keys.

Both player rigs have a **Character Animation** component that sends these parameters to the model's Animator. Custom controllers can use whichever parameters they need. Keep **Apply Root Motion** off while Character Motor drives movement.

| Parameter | Type | Meaning |
| --- | --- | --- |
| `Speed` | Float | Horizontal speed in meters per second. |
| `MovePlaybackSpeed` | Float | Speed multiplier for the Move clip. |
| `Grounded` | Bool | The motor has ground contact. |
| `Rising` | Bool | The motor is moving upward from a jump or push. |
| `AirTime` | Float | Seconds since the last ground contact. |
| `Sprinting` | Bool | The player requested sprint movement. |
| `Stunned` | Bool | Hit stun is active. |

In the kit's **Move Animation** settings, **Move Reference Speed** and **Move Playback At Reference Speed** calibrate the gait. The default Move loop plays at 3.4× when the player moves at 8 m/s and 1.7× at 4 m/s. For a custom Animator Controller, set the Move state's base speed to 1 and select `MovePlaybackSpeed` as its speed multiplier.

The orbit camera hides the model's renderers at close range. The model hierarchy remains active for animation and attached components.

## Use stats in gameplay

- `CharacterInstance.BaseStats` is a read-only snapshot of the authored stats. Edit base values on the kit asset in the Inspector.
- Call `character.Combat.EnterCombat()` when an encounter starts. In combat, `CurrentStats` contains the effective attack, max HP, and defense. `CurrentHealth` tracks HP separately.
- Use `SetModifier("source", attack: 5, defense: -2)` for a buff or debuff. Reusing the source replaces its previous values. Use `RemoveModifier("source")` to remove just that modifier. Different sources stack.
- Use `ApplyDamage` for resolved HP loss and `Heal` to restore HP. Increasing maximum HP leaves current HP at its existing value. Lowering maximum HP clamps current HP.
- `Changed` lets animation or UI components react to combat state, stats, or HP. `ExitCombat()` clears modifiers and restores base stats and full HP. Calls that change stats or HP apply only during combat.

Combat stats belong to each character instance. The multiplayer host runs combat and syncs effective stats, HP, and hit stun to guests. Put new multiplayer combat rules on the host so each player sees the same result.
