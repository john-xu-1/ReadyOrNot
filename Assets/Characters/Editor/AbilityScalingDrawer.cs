using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ReadyOrNot.Characters
{
    [CustomPropertyDrawer(typeof(AbilityScaling))]
    public sealed class AbilityScalingDrawer : PropertyDrawer
    {
        private static readonly string[] StatNames = AbilityScaling.StatNames.OrderBy(name => name).ToArray();
        private static readonly string[] Labels = StatNames.Select(ObjectNames.NicifyVariableName).ToArray();
        private static float LineHeight => EditorGUIUtility.singleLineHeight;

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label) =>
            3f * LineHeight + 2f * EditorGUIUtility.standardVerticalSpacing;

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            var line = new Rect(position.x, position.y, position.width, LineHeight);
            var stat = property.FindPropertyRelative("stat");
            var percent = property.FindPropertyRelative("percent");

            EditorGUI.BeginProperty(position, label, property);
            EditorGUI.LabelField(line, label);
            EditorGUI.indentLevel++;
            line.y += LineHeight + EditorGUIUtility.standardVerticalSpacing;

            int index = Array.IndexOf(StatNames, stat.stringValue);
            EditorGUI.showMixedValue = stat.hasMultipleDifferentValues;
            EditorGUI.BeginChangeCheck();
            int selected = EditorGUI.Popup(line, "Base Stat", index, Labels);
            if (EditorGUI.EndChangeCheck() && selected >= 0)
                stat.stringValue = StatNames[selected];
            EditorGUI.showMixedValue = false;

            line.y += LineHeight + EditorGUIUtility.standardVerticalSpacing;
            EditorGUI.PropertyField(line, percent, new GUIContent("Motion Value (%)"));
            EditorGUI.indentLevel--;
            EditorGUI.EndProperty();
        }
    }
}
