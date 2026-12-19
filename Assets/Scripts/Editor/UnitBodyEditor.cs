using UnityEditor;
using UnityEngine;

// Adds a big "Fit To Model" button to the bottom of the UnitBody component.
// MUST live in a folder called "Editor" (e.g. Assets/Scripts/Editor).
[CustomEditor(typeof(UnitBody))]
[CanEditMultipleObjects]
public class UnitBodyEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        EditorGUILayout.Space();

        if (GUILayout.Button("Fit To Model", GUILayout.Height(30)))
            foreach (Object selected in targets)
                ((UnitBody)selected).Fit();
    }
}
