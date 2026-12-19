using UnityEditor;
using UnityEngine;

// Adds an "Add Missing Colliders" button to the bottom of the GridObject component.
// MUST live in a folder called "Editor" (e.g. Assets/Scripts/Editor).
[CustomEditor(typeof(GridObject))]
[CanEditMultipleObjects]
public class GridObjectEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        EditorGUILayout.Space();

        if (GUILayout.Button("Add Missing Colliders", GUILayout.Height(30)))
            foreach (Object selected in targets)
                ((GridObject)selected).AddMissingColliders();
    }
}
