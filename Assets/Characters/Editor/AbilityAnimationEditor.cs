using UnityEditor;
using UnityEngine;

namespace ReadyOrNot.Characters.Editor
{
    [CustomEditor(typeof(CharacterKit))]
    public sealed class AbilityAnimationEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var kit = (CharacterKit)target;
            if (kit.ModelType == null || kit.ModelType.ActionSlots.Length == 0)
                return;

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Resolved Action Animations", EditorStyles.boldLabel);
            foreach (var slot in kit.ModelType.ActionSlots)
            {
                var animation = kit.GetAbilityAnimation(slot.Action);
                if (animation == null)
                    continue;

                using (new EditorGUI.DisabledScope(true))
                    EditorGUILayout.ObjectField(animation.State, animation.Clip, typeof(AnimationClip), false);

                EditorGUILayout.LabelField("Exit / Repeat Offset", $"{animation.ChainTime:0.###} / {animation.RepeatOffset:0.###}");
            }
        }
    }
}
