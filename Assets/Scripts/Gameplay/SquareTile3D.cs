using UnityEngine;

public enum TileHighlight { None, Reachable, Selected, Attackable, Dive }

/// The cube you see for each tile. Gridman spawns these and tells each one what type it is.
public class SquareTile3D : MonoBehaviour
{
    // NEW: the G key turns this on and off. Off = only highlighted tiles are shown,
    // so you see your level instead of a green chessboard.
    public static bool ShowTypeColours = true;

    public Vector2Int gridPos;
    public TileType type { get; private set; }
    public CoverLevel cover { get; private set; }

    private Renderer tileRenderer;
    private TileHighlight highlight = TileHighlight.None;

    // base colours match the gizmo colours in Gridman
    private Color openColor = Color.green;
    private Color halfCoverColor = new Color(0.45f, 0.7f, 1f);   // light blue = half cover
    private Color fullCoverColor = new Color(0.15f, 0.3f, 0.9f); // dark blue = full cover
    private Color blockedColor = new Color(0.9f, 0.2f, 0.2f);    // red = can't go here
    private Color lowWallColor = new Color(0.8f, 0.6f, 0.3f);    // tan = low wall you can vault

    private Color reachableColor = Color.cyan;
    private Color selectedColor = Color.yellow;
    private Color attackableColor = new Color(1f, 0.5f, 0f);     // orange = you can shoot whoever's here
    private Color diveColor = new Color(0.7f, 0.3f, 1f);         // purple = you can dive here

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

    // redraw (used when the colours are switched on/off)
    public void Refresh() => ApplyColor();

    void ApplyColor()
    {
        if (tileRenderer == null)
            return;

        // pick the base colour from the tile type and cover level
        Color baseColor = openColor;
        if (type == TileType.Blocked) baseColor = blockedColor;
        else if (type == TileType.LowWall) baseColor = lowWallColor;
        else if (cover == CoverLevel.Full) baseColor = fullCoverColor;
        else if (cover == CoverLevel.Half) baseColor = halfCoverColor;

        // with the colours switched off, plain tiles are hidden (they can still be clicked)
        tileRenderer.enabled = ShowTypeColours || highlight != TileHighlight.None;

        if (highlight == TileHighlight.Reachable)
            tileRenderer.material.color = Color.Lerp(baseColor, reachableColor, 0.6f);
        else if (highlight == TileHighlight.Selected)
            tileRenderer.material.color = selectedColor;
        else if (highlight == TileHighlight.Attackable)
            tileRenderer.material.color = attackableColor;
        else if (highlight == TileHighlight.Dive)
            tileRenderer.material.color = diveColor;
        else
            tileRenderer.material.color = baseColor;
    }
}