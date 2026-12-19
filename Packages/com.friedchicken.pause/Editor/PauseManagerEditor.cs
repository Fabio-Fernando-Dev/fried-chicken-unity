using UnityEditor;
using UnityEngine;

namespace FriedChicken.Pause.Editor
{
    /// <summary>Shows who is pausing the game, in Play mode.</summary>
    [CustomEditor(typeof(PauseManager))]
    sealed class PauseManagerEditor : UnityEditor.Editor
    {
        bool IsLive => PauseManager.IsEnabled && target == PauseManager.Instance; // not a prefab

        public override bool RequiresConstantRepaint() => IsLive;

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            if (!IsLive) return;

            var pause = (PauseManager)target;
            EditorGUILayout.Space();
            EditorGUILayout.LabelField(pause.IsPaused ? "Paused by" : "Not paused", EditorStyles.boldLabel);
            foreach (var reason in pause.Reasons)
            {
                if (reason == null) continue; // destroyed; leaves at the end of the frame
                var label = reason == pause ? "Focus" : $"{reason.name} ({reason.GetType().Name})";
                if (!GUILayout.Button(label)) continue;
                Selection.activeObject = reason is Component component ? component.gameObject : reason;
                EditorGUIUtility.PingObject(reason);
            }
        }
    }
}
