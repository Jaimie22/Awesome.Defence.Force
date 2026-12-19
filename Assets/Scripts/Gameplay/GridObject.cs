using UnityEngine;

// ============================================================================
// GridObject
// ----------------------------------------------------------------------------
// Add this to any prop the grid should know about: buildings, sandbags,
// containers, barricades. It works on ANY layer, and covers all the
// object's children too, so one GridObject on the parent of a building is enough.
//
//  - Type: Auto = the grid decides from the height (low = vault, tall = building).
//    Or force it with the dropdown.
//  - Add Missing Colliders: asset-pack models often have no collider, so the
//    grid can't see them. Ticked = any child mesh without a collider gets a
//    Box Collider when you press Play. To see it in the Scene view preview too,
//    press the "Add Missing Colliders" button at the bottom of this component.
// ============================================================================

public enum GridObjectType
{
    Auto,       // let the grid decide from the height (low = vault, tall = building)
    LowWall,    // always vaultable (sandbags, barricades, low walls)
    Building,   // always blocks, with full cover beside it (houses, hangars, containers)
    Cover,      // units can stand IN it and get half cover (long grass, rubble)
    Blocked,    // can't walk here, but gives no cover (water, pits, holes)
    Ignore      // the grid pretends this isn't there (crops, cows, lamp posts, decoration)
}

[DefaultExecutionOrder(-100)]   // runs before Gridman, so the colliders exist when the grid is built
[DisallowMultipleComponent]
public class GridObject : MonoBehaviour
{
    [Tooltip("What this prop is on the grid. Auto = decide from its height.")]
    public GridObjectType type = GridObjectType.Auto;

    [Tooltip("Give any child mesh without a collider a Box Collider when you press Play, so the grid can see it.")]
    public bool addMissingColliders = true;

    void Awake()
    {
        if (addMissingColliders && type != GridObjectType.Ignore)
            AddMissingColliders();
    }

    // also available as a button at the bottom of the component (GridObjectEditor)
    [ContextMenu("Add Missing Colliders")]
    public void AddMissingColliders()
    {
        int added = 0;
        foreach (MeshRenderer meshRenderer in GetComponentsInChildren<MeshRenderer>(true))
        {
            if (meshRenderer.GetComponent<Collider>() != null) continue;

#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                // in the editor this can be undone with Ctrl+Z, and gets saved with the scene
                UnityEditor.Undo.AddComponent<BoxCollider>(meshRenderer.gameObject);
                added++;
                continue;
            }
#endif
            meshRenderer.gameObject.AddComponent<BoxCollider>();
            added++;
        }

        if (added > 0)
            Debug.Log("GridObject: added " + added + " Box Collider(s) to '" + name + "'.", this);
    }
}
