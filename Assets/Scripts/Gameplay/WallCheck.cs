using UnityEngine;

// ============================================================================
// WallCheck  (a TESTING tool, remove it once the wall is working)
// ----------------------------------------------------------------------------
// Put this on a wall or barricade, press Play, and check the Console.
// It reports exactly what the grid sees: the wall's layer, how tall its
// colliders are above the ground, and whether that counts as LOW
// (vaultable) or TALL (blocks movement).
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

        // Find every collider on this object AND its children.
        Collider[] colliders = GetComponentsInChildren<Collider>();
        if (colliders.Length == 0)
        {
            Debug.LogWarning("WallCheck: '" + name + "' has no collider, so the grid can't see it at all.", this);
            return;
        }

        float groundY = grid.transform.position.y;
        string report = "WallCheck on '" + name + "'  (grid ground is at " + groundY.ToString("F2") + " m, Vault Height is " + grid.vaultHeight.ToString("F2") + " m)\n";

        // Report on each collider separately.
        foreach (Collider c in colliders)
        {
            bool onWallLayer = (grid.wallMask.value & (1 << c.gameObject.layer)) != 0;
            float height = c.bounds.max.y - groundY;
            float gapUnder = c.bounds.min.y - groundY;

            string verdict;
            if (!onWallLayer) verdict = "IGNORED (not on a layer in Gridman's Wall Mask)";
            else if (height <= grid.vaultHeight) verdict = "LOW, can be vaulted";
            else verdict = "TALL, blocks movement";

            report += "\n- Collider on '" + c.gameObject.name + "'"
                    + "\n    Layer: " + LayerMask.LayerToName(c.gameObject.layer)
                    + "\n    Top is " + height.ToString("F2") + " m above the ground"
                    + "\n    Bottom is " + gapUnder.ToString("F2") + " m above the ground"
                    + "\n    Verdict: " + verdict;
        }

        report += "\n\nWorld scale (including any parents): " + transform.lossyScale;

        Debug.Log(report, this);
    }
}
