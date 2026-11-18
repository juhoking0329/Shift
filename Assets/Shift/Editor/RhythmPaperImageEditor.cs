using UnityEditor;
using UnityEditor.UI;
using UnityEngine;

namespace Shift
{
    [CustomEditor(typeof(RhythmPaperImage)), CanEditMultipleObjects]
    internal sealed class RhythmPaperImageEditor : RawImageEditor
    {
        public override void OnInspectorGUI()
        {
            base.OnInspectorGUI();

            serializedObject.Update();
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("종이 아트 모양", EditorStyles.boldLabel);
            SerializedProperty outline = serializedObject.FindProperty("outline");
            SerializedProperty feather = serializedObject.FindProperty("feather");
            EditorGUILayout.PropertyField(outline, new GUIContent("종이 외곽선", outline.tooltip), true);
            EditorGUILayout.PropertyField(feather, new GUIContent("사각형 가장자리 부드러움", feather.tooltip));
            serializedObject.ApplyModifiedProperties();
        }
    }
}
