using UnityEngine;

// ============================================================================
// WallCheck  (a TESTING tool, remove it once the wall is working)
// ----------------------------------------------------------------------------
// Put this on a wall or barricade, press Play, and check the Console.
// It reports what the grid sees: layer, GridObject setting, and how tall
// each collider is above the ground under it.
// ============================================================================
public class WallCheck : MonoBehaviour
{
    void Start()
    {
        Gridman grid = Gridman.Instance;
        if (grid == null)
        {
            Debug.LogWarning("WallCheck: there's no Gridman in the scene.");
            return;
        }

        Collider[] colliders = GetComponentsInChildren<Collider>();
        if (colliders.Length == 0)
        {
            Debug.LogWarning("WallCheck: '" + name + "' has no collider, so the grid can't see it at all.", this);
            return;
        }

        GridObject gridObject = GetComponentInParent<GridObject>();
        string report = "WallCheck on '" + name + "'  (Vault Height is " + grid.vaultHeight.ToString("F2") + " m)";
        report += "\nGridObject: " + (gridObject != null ? gridObject.type.ToString() : "none (uses layer + height)");

        foreach (Collider c in colliders)
        {
            Vector2Int tile = grid.WorldToGrid(c.bounds.center);
            float groundY = grid.GetGroundHeight(tile);
            bool onWallLayer = (grid.wallMask.value & (1 << c.gameObject.layer)) != 0;
            float height = c.bounds.max.y - groundY;

            string verdict;
            if (c.isTrigger) verdict = "IGNORED (it's a trigger)";
            else if (gridObject != null && gridObject.type != GridObjectType.Auto) verdict = "FORCED to " + gridObject.type + " by GridObject";
            else if (!onWallLayer && gridObject == null) verdict = "IGNORED (not on the Wall layer)";
            else if (height < grid.ignoreBelow) verdict = "IGNORED (lower than Ignore Below)";
            else if (height <= grid.vaultHeight) verdict = "LOW, can be vaulted";
            else verdict = "TALL, blocks movement";

            report += "\n- Collider on '" + c.gameObject.name + "'"
                    + "\n    Layer: " + LayerMask.LayerToName(c.gameObject.layer)
                    + "\n    Tile: " + tile + "  (inside grid: " + grid.InBounds(tile) + ")"
                    + "\n    Top is " + height.ToString("F2") + " m above the ground"
                    + "\n    Verdict: " + verdict;
        }

        report += "\n\nWorld scale (including any parents): " + transform.lossyScale;
        Debug.Log(report, this);
    }
}