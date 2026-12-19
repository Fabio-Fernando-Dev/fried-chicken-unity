using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FriedChicken.Pause.Editor
{
    /// <summary>One checkbox per action map.</summary>
    [CustomEditor(typeof(PauseInput))]
    sealed class PauseInputEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            var actions = serializedObject.FindProperty(nameof(PauseInput.actions));
            if (((PauseInput)target).TryGetComponent<PlayerInput>(out var player))
            {
                // Not player.actions: reading it initializes the PlayerInput.
                actions = new SerializedObject(player).FindProperty("m_Actions");
                using (new EditorGUI.DisabledScope(true))
                    EditorGUILayout.PropertyField(actions, new GUIContent("Actions (Player Input)"));
            }
            else EditorGUILayout.PropertyField(actions);

            var asset = actions.objectReferenceValue as InputActionAsset;
            if (asset == null) EditorGUILayout.HelpBox("Choose the actions to see their action maps.", MessageType.Info);
            else
            {
                EditorGUILayout.LabelField("Turn off during the pause", EditorStyles.boldLabel);
                var ids = serializedObject.FindProperty(nameof(PauseInput.mapIds));
                foreach (var map in asset.actionMaps) DrawMap(ids, map);
                EditorGUILayout.HelpBox("Leave out the maps used by the UI and by the key that closes the pause.", MessageType.None);
            }

            serializedObject.ApplyModifiedProperties();
        }

        static void DrawMap(SerializedProperty ids, InputActionMap map)
        {
            var id = map.id.ToString();
            var index = ids.arraySize - 1;
            while (index >= 0 && ids.GetArrayElementAtIndex(index).stringValue != id) index--;

            var chosen = EditorGUILayout.ToggleLeft(map.name, index >= 0);
            if (chosen == index >= 0) return;
            if (!chosen) ids.DeleteArrayElementAtIndex(index);
            else
            {
                ids.arraySize++;
                ids.GetArrayElementAtIndex(ids.arraySize - 1).stringValue = id;
            }
        }
    }
}
