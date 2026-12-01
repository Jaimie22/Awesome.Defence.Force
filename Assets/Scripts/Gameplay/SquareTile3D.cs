using UnityEngine;

public enum TileHighlight { None, Reachable, Selected, Attackable }

/// The cube you see for each tile. Gridman spawns these and tells each one what type it is.
public class SquareTile3D : MonoBehaviour
{
    public Vector2Int gridPos;
    public TileType type { get; private set; }

    // NEW: how much cover this tile gives (shown as light or dark blue)
    public CoverLevel cover { get; private set; }

    private Renderer tileRenderer;
    private TileHighlight highlight = TileHighlight.None;

    // base colours match the gizmo colours in Gridman
    private Color openColor = Color.green;
    private Color halfCoverColor = new Color(0.45f, 0.7f, 1f);   // NEW: light blue = half cover
    private Color fullCoverColor = new Color(0.15f, 0.3f, 0.9f); // NEW: dark blue = full cover
    private Color blockedColor = new Color(0.9f, 0.2f, 0.2f);
    private Color lowWallColor = new Color(0.8f, 0.6f, 0.3f);    // NEW: tan = low wall you can vault

    private Color reachableColor = Color.cyan;
    private Color selectedColor = Color.yellow;
    private Color attackableColor = new Color(1f, 0.5f, 0f);//you can shoot 

    public void Setup(Vector2Int newGridPos, TileType newType, CoverLevel newCover)
    {
        tileRenderer = GetComponent<Renderer>();
        gridPos = newGridPos;
        type = newType;
        cover = newCover;

        ApplyColor();
    }

    public void SetHighlight(TileHighlight newHighlight)
    {
        highlight = newHighlight;
        ApplyColor();
    }

    void ApplyColor()
    {
        if (tileRenderer == null)
            return;

        // NEW: pick the base colour from the tile type and cover level
        Color baseColor = openColor;
        if (type == TileType.Blocked) baseColor = blockedColor;
        else if (type == TileType.LowWall) baseColor = lowWallColor;
        else if (cover == CoverLevel.Full) baseColor = fullCoverColor;
        else if (cover == CoverLevel.Half) baseColor = halfCoverColor;


        if (highlight == TileHighlight.Reachable)
            tileRenderer.material.color = Color.Lerp(baseColor, reachableColor, 0.6f);
        else if (highlight == TileHighlight.Selected)
            tileRenderer.material.color = selectedColor;
        else if (highlight == TileHighlight.Attackable)
            tileRenderer.material.color = attackableColor;
        else
            tileRenderer.material.color = baseColor;
    }
}