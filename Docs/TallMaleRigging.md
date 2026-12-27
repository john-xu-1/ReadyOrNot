# Tall Male rigging and locomotion

The dummy and Director both reference the `Tall Male` model type. It supplies the shared `Locomotion` Animator layer and the movement clip cadence. Each model brings its own Humanoid Avatar. Unity uses the Avatar's semantic bone mapping to retarget the same clips to both rigs. [Unity 6.3 humanoid retargeting](https://docs.unity.com/en-us/engine/6000.3/manual/animation-section/animation-mecanim/avatar-creationand-setup/retargeting)

## Model and export

- Author at a real-world scale where one Unity unit represents one meter. Verify the imported character stands upright in Unity with **+Y up and +Z forward**. Apply unit and axis conversion consistently at export. The imported model should look right at local position zero, identity rotation, and scale one under **Model Mount**.
- Put the model origin on the ground plane centered between the feet. In the bind pose, both shoe soles should meet local `Y = 0`. The pelvis belongs at its anatomical height on the skeleton, with the scene or model root down at the ground plane.
- Use the dummy as the proportion reference. The current player capsule is **1.90 m tall**, with a **0.35 m radius** and its center **0.95 m above the root**. Start by comparing hip height, knee height, ankle height, leg length, and shoulder width to the dummy. Hairstyles and props can extend the silhouette, while meaningful changes in body size may call for a different capsule or locomotion profile.
- Use a consistent, unit-scaled armature and an upright T-pose for the reference rig. Keep left and right limbs symmetrical in that pose and both feet pointing forward. Bake constraint-driven motion onto deform bones for exported animation clips. Consistent export axes and pivots are easier to maintain than corrective rotations or scale on the Unity prefab.

## Skeleton and skinning

- Map the anatomical chain for the pelvis, spine, and head, plus both upper arms, forearms, hands, thighs, shins, and feet. Place the mapped foot joints at the ankles, with the shoes correctly skinned to the foot bones and any toe joints. Where present, map the optional chest, neck, shoulder, and toe bones to their corresponding slots.
- Keep the knee and elbow bend directions natural and consistent across both sides. Check the sole position and knee bend on the shared walk, since a valid Avatar can still have shoe weighting or ankle placement that produces visible sliding or float.
- Make accessories follow their anatomical attachment point. For Director, the scribbled head and its projectile launch use `ScribbleHeadSocket` under the mapped Head bone. Extra sockets belong in the transform hierarchy outside the Humanoid mapping. If the FBX uses **Optimize Game Objects**, expose any sockets that gameplay finds by name.

## Unity import and hookup

1. On the model FBX **Rig** tab, set **Animation Type → Humanoid** and **Avatar Definition → Create From This Model**. Apply and open **Configure**. Verify every required slot, check the optional bones that exist, and use **Pose → Enforce T-Pose** as needed. Check the foot and leg mapping in the Avatar preview. **Copy From Other Avatar** is for exports with the matching skeleton and mapping, such as clips exported separately from the same source rig. [Unity 6.3 Avatar setup](https://docs.unity.com/en-us/engine/6000.3/manual/assets-and-media/asset-types/models/importing/configuringthe-avatar)
2. Build a model prefab with its imported Animator and Avatar. Set **Apply Root Motion** off. Assign that prefab and the **Tall Male** model type on the Character Kit. The kit selects the shared controller at runtime and enforces the same root-motion setting.
3. Add or replace shared clips in the **Locomotion** layer of `Character Animator.controller`. Use Humanoid clips authored for in-place gameplay. The Character Motor owns translation, rotation, jumping, gravity, landing, and knockback. The Animator owns the poses. Preserve the clip's body and leg motion while keeping world travel out of the rendered model root. Preview the root Y basis and transitions before changing import settings. Unity's **Feet** root Y basis can help some height-changing imported clips. The existing shared walk uses its authored root basis. [Unity 6.3 root motion](https://docs.unity.com/en-us/engine/6000.3/manual/animation-section/animation-mecanim/avatar-creationand-setup/root-motion)
4. Adjust cadence on the **Tall Male** asset for the whole group. The current `Move` clip plays at **3.4× at 8 m/s** and scales with measured ground speed. The Sprint state uses the same cycle at the higher ground speed. Jump, Fall, and Land use shared placeholder poses while dedicated clips are pending.

## Import acceptance check

- In SampleScene, use the same player rig with the dummy and then with the new kit. Check idle, several walk and sprint cycles, a stop, a turn, a jump, a fall, and a landing. Test on flat ground first, then a ramp and a low step.
- In Play Mode, inspect the spawned visual model under **Model Mount**. Its local position and rotation should stay at the authored mount while the actor and capsule move. Drift on only one model is a cue to inspect **Apply Root Motion** and the prefab mount. Director's enabled import Animator moved the visual root about **4.6 cm upward** during the measured walk while its capsule stayed grounded.
- If the model root holds steady and a foot still floats, compare the same clip phase on both Avatars. Check the sole mesh at the ground plane in the bind pose, avatar mapping, ankle-to-sole distance, and leg proportions before editing the clip. A consistent error on both models warrants checking the common clip and capsule. A mismatch on one model warrants checking that model's bind pose, import, or mount.
