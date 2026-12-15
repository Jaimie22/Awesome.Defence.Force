using UnityEngine;

// ============================================================================
// GridObject  (OPTIONAL: only add it to props the grid gets wrong)
// ----------------------------------------------------------------------------
// Normally the grid works things out on its own from the Wall layer and the
// height of each object. If a prop comes out the wrong colour, add this
// component to it and pick what it should be from the dropdown.
// It works on any layer, and on the object's children too.
// ============================================================================

public enum GridObjectType
{
    Auto,       // let the grid decide from the height (low = vault, tall = building)
    LowWall,    // always vaultable (sandbags, barricades, low walls)
    Building,   // always blocks, with full cover beside it (houses, hangars, containers)
    Cover,      // units can stand IN it and get half cover (long grass, rubble, crates you hide among)
    Blocked,    // can't walk here, but gives no cover (water, pits, holes)
    Ignore      // the grid pretends this isn't there (crops, cows, lamp posts, decoration)
}

[DisallowMultipleComponent]
public class GridObject : MonoBehaviour
{
    [Tooltip("What this prop is on the grid. Auto = decide from its height.")]
    public GridObjectType type = GridObjectType.Auto;
}
