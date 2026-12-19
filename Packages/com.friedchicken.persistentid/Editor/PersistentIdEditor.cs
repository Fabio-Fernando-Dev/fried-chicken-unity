using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FriedChicken.PersistentIds.Editor
{
    [CustomEditor(typeof(PersistentId))]
    sealed class PersistentIdEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var item = (PersistentId)target;
            var stage = PrefabStageUtility.GetPrefabStage(item.gameObject);
            if (stage != null || PrefabUtility.IsPartOfPrefabAsset(item))
            {
                var isRoot = stage != null ? item.gameObject == stage.prefabContentsRoot : item.transform.parent == null;
                if (!isRoot) Value("Local Key", item.localKey);
                EditorGUILayout.HelpBox("Each object created from this prefab gets its own ID.", MessageType.Info);
                return;
            }

            Value("ID", item.id);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Copy")) EditorGUIUtility.systemCopyBuffer = item.id;
                using (new EditorGUI.DisabledScope(Application.isPlaying))
                    if (GUILayout.Button("Generate New ID") && EditorUtility.DisplayDialog("Generate New ID",
                        $"Saves and references that use the current ID will no longer find '{item.name}'.", "Generate", "Cancel"))
                    {
                        serializedObject.Update();
                        serializedObject.FindProperty(nameof(PersistentId.id)).stringValue = PersistentIdGenerator.NewId();
                        serializedObject.ApplyModifiedProperties();
                        GUIUtility.ExitGUI(); // the dialog breaks the current layout
                    }
            }
        }

        static void Value(string label, string value)
        {
            var rect = EditorGUI.PrefixLabel(EditorGUILayout.GetControlRect(), new GUIContent(label));
            EditorGUI.SelectableLabel(rect, value);
        }
    }
}
