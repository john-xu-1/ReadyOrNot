# Character kits

## Add a character

1. Make a model prefab with its origin at the character's feet and its forward direction along local +Z. Put any Animator, bone attachments, or model-specific scripts in that prefab. The player rig supplies the movement collider.
2. Create an asset from **Create > Characters > Character Kit**. Assign the model prefab and fill in **Attack**, **Max Health**, and **Defense**.
3. Assign the kit in **Character Instance** on the Player Rig's **Player** child or on **Multiplayer Player**. Set it on a scene instance or a prefab variant if you need different characters. The model mounts during Play Mode.

## Extend the shared rig

Put shared animation or gameplay components next to **Character Instance** on the rig. Model-specific additions stay on the model prefab. After initialization, shared components can use `CharacterInstance.Model` and `CharacterInstance.Animator`. For example, a locomotion component can feed `CharacterMotor.Velocity` and `CharacterMotor.IsGrounded` to the Animator without changing movement or individual kit assets. Keep Animator root motion off while Character Motor drives movement.

The orbit camera hides the model's renderers at close range. The model hierarchy remains active for animation and attached components.

## Use stats in gameplay

- `CharacterInstance.BaseStats` is a read-only snapshot of the authored stats. Edit base values on the kit asset in the Inspector.
- Call `character.Combat.EnterCombat()` when an encounter starts. In combat, `CurrentStats` contains the effective attack, max HP, and defense. `CurrentHealth` tracks HP separately.
- Use `SetModifier("source", attack: 5, defense: -2)` for a buff or debuff. Reusing the source replaces its previous values. Use `RemoveModifier("source")` to remove just that modifier. Different sources stack.
- Use `ApplyDamage` for resolved HP loss and `Heal` to restore HP. Increasing maximum HP leaves current HP at its existing value. Lowering maximum HP clamps current HP.
- `Changed` lets animation or UI components react to combat state, stats, or HP. `ExitCombat()` clears modifiers and restores base stats and full HP. Calls that change stats or HP apply only during combat.

Combat stats belong to each character instance. The multiplayer host runs combat and syncs effective stats, HP, and hit stun to guests. Put new multiplayer combat rules on the host so each player sees the same result.
