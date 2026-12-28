using System;
using System.Collections.Generic;
using System.Linq;
using ReadyOrNot.Player;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace ReadyOrNot.Characters.Editor
{
    [CustomEditor(typeof(CharacterKit))]
    public sealed class AbilityAnimationEditor : UnityEditor.Editor
    {
        private const string RepeatTransition = "Repeat buffered ability";
        private const string FinishTransition = "Finish clip";

        public override void OnInspectorGUI()
        {
            if (DrawDefaultInspector())
                Sync((CharacterKit)target);
        }

        public static void Sync(CharacterKit kit)
        {
            RuntimeAnimatorController runtime = kit.AnimatorController;
            while (runtime is AnimatorOverrideController overrides)
                runtime = overrides.runtimeAnimatorController;

            if (runtime is not AnimatorController controller)
                return;

            var machine = controller.layers.FirstOrDefault(layer => layer.name == "Actions")?.stateMachine;
            if (machine == null || machine.defaultState == null)
                return;

            string ownerGuid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(kit));
            bool changed = false;
            foreach (AbilityAnimation animation in kit.AbilityAnimations)
            {
                if (animation is not { IsConfigured: true } || kit.GetAbility(animation.Action) == null)
                    continue;

                AnimatorState state = machine.states.FirstOrDefault(child => child.state.name == animation.State).state;
                if (state == null)
                {
                    Undo.RecordObject(machine, "Add ability animation state");
                    state = machine.AddState(animation.State, new Vector3(525f, 100f + machine.states.Length * 85f));
                    state.writeDefaultValues = false;
                    var behaviour = state.AddStateMachineBehaviour<AbilityAnimationState>();
                    var owner = new SerializedObject(behaviour);
                    owner.FindProperty("ownerGuid").stringValue = ownerGuid;
                    owner.ApplyModifiedPropertiesWithoutUndo();
                    changed = true;
                }
                else if (!state.behaviours.OfType<AbilityAnimationState>().Any(behaviour => behaviour.OwnerGuid == ownerGuid))
                {
                    Debug.LogWarning($"Ability animation state '{animation.State}' is already in use. Choose a unique state name on {kit.name}.", kit);
                    continue;
                }

                if (!controller.parameters.Any(parameter => parameter.name == CharacterAnimation.RepeatAbilityParameter))
                {
                    Undo.RecordObject(controller, "Add ability repeat parameter");
                    controller.AddParameter(CharacterAnimation.RepeatAbilityParameter, AnimatorControllerParameterType.Bool);
                    changed = true;
                }

                if (!controller.parameters.Any(parameter => parameter.name == CharacterAnimation.AbilityRateParameter))
                {
                    Undo.RecordObject(controller, "Add ability playback rate");
                    controller.AddParameter(new AnimatorControllerParameter
                    {
                        name = CharacterAnimation.AbilityRateParameter,
                        type = AnimatorControllerParameterType.Float,
                        defaultFloat = 1f
                    });
                    changed = true;
                }

                if (!state.speedParameterActive || state.speedParameter != CharacterAnimation.AbilityRateParameter)
                {
                    Undo.RecordObject(state, "Link ability playback rate");
                    state.speedParameter = CharacterAnimation.AbilityRateParameter;
                    state.speedParameterActive = true;
                    EditorUtility.SetDirty(state);
                    changed = true;
                }

                if (state.motion != animation.Clip)
                {
                    Undo.RecordObject(state, "Assign ability clip");
                    state.motion = animation.Clip;
                    EditorUtility.SetDirty(state);
                    changed = true;
                }

                changed |= SyncTransition(state, state, RepeatTransition, animation.ChainTime, animation.RepeatOffset,
                    CharacterAnimation.RepeatBlendDuration);
                changed |= SyncTransition(state, machine.defaultState, FinishTransition, 1f, 0f, 0f);
            }

            if (changed)
            {
                EditorUtility.SetDirty(controller);
                AssetDatabase.SaveAssetIfDirty(controller);
            }
        }

        private static bool SyncTransition(AnimatorState source, AnimatorState destination,
            string transitionName, float exitTime, float offset, float duration)
        {
            var transition = source.transitions.FirstOrDefault(candidate => candidate.name == transitionName);
            bool repeat = source == destination;
            if (transition == null)
            {
                Undo.RecordObject(source, "Add ability animation transition");
                transition = source.AddTransition(destination);
                transition.name = transitionName;
                if (repeat)
                    transition.AddCondition(AnimatorConditionMode.If, 0f, CharacterAnimation.RepeatAbilityParameter);
            }
            else if (transition.destinationState == destination && transition.hasExitTime &&
                transition.exitTime == exitTime && transition.offset == offset && transition.duration == duration)
            {
                return false;
            }

            Undo.RecordObject(transition, "Update ability animation timing");
            transition.destinationState = destination;
            transition.hasExitTime = true;
            transition.hasFixedDuration = true;
            transition.exitTime = exitTime;
            transition.offset = offset;
            transition.duration = duration;
            transition.canTransitionToSelf = repeat;
            EditorUtility.SetDirty(transition);
            return true;
        }
    }

    internal sealed class AbilityAnimationImport : AssetPostprocessor
    {
        private static readonly HashSet<string> changedClips = new();

        private static void OnPostprocessAllAssets(string[] imported, string[] deleted,
            string[] moved, string[] movedFrom)
        {
            foreach (string path in imported.Concat(moved))
            {
                if (path.EndsWith(".anim", StringComparison.OrdinalIgnoreCase) ||
                    path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase))
                    changedClips.Add(path);
            }

            if (changedClips.Count == 0)
                return;

            EditorApplication.delayCall -= SyncImportedClips;
            EditorApplication.delayCall += SyncImportedClips;
        }

        private static void SyncImportedClips()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:CharacterKit"))
            {
                var kit = AssetDatabase.LoadAssetAtPath<CharacterKit>(AssetDatabase.GUIDToAssetPath(guid));
                if (kit == null)
                    continue;

                foreach (AbilityAnimation animation in kit.AbilityAnimations)
                {
                    if (animation?.Clip == null || !changedClips.Contains(AssetDatabase.GetAssetPath(animation.Clip)))
                        continue;

                    AbilityAnimationEditor.Sync(kit);
                    break;
                }
            }

            changedClips.Clear();
        }
    }
}
