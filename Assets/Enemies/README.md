# Cube enemy

Select **Cube Enemy** in SampleScene or MultiplayerDemo. The yellow wire sphere shows **Aggro Range**, and the red sphere shows **Attack Range**. Both use world meters measured from the enemy's feet to the player's feet. Use the Cube Enemy component to tune the ranges, damage, cooldown, push distance, and stun. Adjust **Walk Speed** on its Character Motor to change chase speed.

The cube walks directly toward its target using the same collision motor as players. It can step and climb slopes within its Character Controller settings. A solid object between the cube and player can block a hit.

## Target priority

Leave **Target Rules** empty for nearest-player targeting. To add preferences, create assets with **Create > Characters > Enemy Stat Target Rule** and choose lowest HP percentage, highest ATK, or lowest DEF. Place the highest-priority rule at the top of the enemy's list. Each following rule breaks ties, and distance breaks any remaining tie. To add a new rule, subclass `EnemyTargetRule` and implement `Compare`.

A successful hit starts combat for that player, deducts HP, and pushes them away with a small upward hop while gameplay controls are locked. **Knockback Lift Height** controls the hop height in meters. Walking outside the aggro radius leaves the player's current HP at its new value. An encounter controller can call `ExitCombat()` when the encounter ends.

In MultiplayerDemo, the host runs the cube and applies hits. The server-owned NetworkTransform syncs the cube and player positions. The player prefab's CombatSnapshot syncs health, effective stats, and stun to guests.
