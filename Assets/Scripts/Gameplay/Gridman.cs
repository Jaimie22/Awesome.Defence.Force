using System.Collections.Generic;
using UnityEngine;

public enum TileType
{
    Open,      // normal ground you can walk on
    Cover,     // you can stand here and you're in cover
    Blocked,   // can't walk or stand here
    LowWall    // a wall low enough to vault. You jump over it, but can't stop on it
}

// how much protection a tile gives whoever stands on it
public enum CoverLevel { None, Half, Full }

// ============================================================================
// Gridman
// ----------------------------------------------------------------------------
// Builds the grid when the level loads, works out what every tile is
// (open, cover, low wall or blocked) and answers movement questions.
//
// NEW in this version:
//  - Play Area: drag in an empty GameObject and scale it over the fight zone,
//    and the grid sizes itself to fit.
//  - Follows the ground, so it works on Terrain and slopes.
//  - Shows the tile colours in the Scene view BEFORE you press Play.
//  - Respects the GridObject component, for props you want to force.
//  - Ignores units, the tile cubes, triggers and tiny things like kerbs.
// ============================================================================
public class Gridman : MonoBehaviour
{
    public static Gridman Instance { get; private set; }

    [Header("Grid Size")]
    [Tooltip("OPTIONAL. An empty GameObject you move and scale (X and Z) over the fight zone. If set, the grid fits itself to it and Width/Height are worked out for you.")]
    public Transform playArea;

    [Tooltip("Number of tiles across (ignored if Play Area is set).")]
    [Min(1)] public int width = 20;

    [Tooltip("Number of tiles deep (ignored if Play Area is set).")]
    [Min(1)] public int height = 20;

    [Tooltip("Size of one tile in metres.")]
    [Min(0.1f)] public float cellSize = 1f;

    [Header("What The Grid Looks For")]
    [Tooltip("Houses, walls, sandbags, containers, rocks. Low ones can be vaulted (half cover), tall ones block (full cover).")]
    public LayerMask wallMask;

    [Tooltip("Things you stand IN to get half cover (long grass, rubble).")]
    public LayerMask coverMask;

    [Tooltip("Places you can't walk, which give no cover (water, pits).")]
    public LayerMask blockedMask;

    [Tooltip("How high above the ground the grid looks for walls (metres).")]
    [Min(0.5f)] public float checkHeight = 3f;

    [Tooltip("Anything lower than this (metres) is ignored, so kerbs, pavements and floor decals don't count as walls.")]
    [Min(0f)] public float ignoreBelow = 0.25f;

    [Header("Walls & Vaulting")]
    [Tooltip("Walls this tall or shorter (in metres) can be vaulted and give half cover. Taller walls block and give full cover.")]
    [Min(0f)] public float vaultHeight = 1.2f;

    [Tooltip("Extra AP it costs to vault over a low wall.")]
    [Min(0)] public int vaultExtraCost = 1;

    [Header("Ground")]
    [Tooltip("Ticked = every tile sits on the ground under it (Terrain is found automatically). Unticked = the whole grid is flat at the Gridman's (or Play Area's) height.")]
    public bool followGround = true;

    [Tooltip("OPTIONAL. Extra layers counted as ground (floors made from meshes). Leave as Nothing if you only use Terrain or a flat level.")]
    public LayerMask groundMask;

    [Header("Tile Visuals")]
    [Tooltip("The cube spawned for every tile. Leave empty if you only want the gizmos.")]
    public GameObject tilePrefab;
    public float tileGap = 0.05f;      // small gap between tiles so you can see the lines
    public float tileHeight = 0.15f;   // how thick the tiles are, units stand on top of this

    [Header("Scene View Preview")]
    [Tooltip("Show the tile colours in the Scene view while you build the level (before pressing Play).")]
    public bool previewInEditor = true;

    // ---- the grid data ----
    Vector3 origin;              // the centre of tile (0,0), at the grid's base height
    TileType[,] tiles;
    CoverLevel[,] coverLevels;
    float[,] wallTops;           // how high the top of the wall on each tile is (for the vault jump)
    float[,] groundHeights;      // the ground height under each tile
    SquareTile3D[,] tileObjects; // the cubes you see
    readonly Dictionary<Vector2Int, Unit> occupants = new Dictionary<Vector2Int, Unit>();

    static readonly Vector2Int[] Dirs =
        { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };

    // what the grid thinks a single collider is
    enum Kind { None, Measure, LowWall, Building, StandCover, NoGo }

    void Awake()
    {
        Instance = this;
        BuildGrid();
    }

    // ------------------------------------------------------------------------
    // BUILDING THE GRID
    // ------------------------------------------------------------------------

    public void BuildGrid()
    {
        ClearTileObjects();
        Physics.SyncTransforms();   // make sure physics knows where everything is
        CalculateLayout();
        ScanTiles();

        tileObjects = new SquareTile3D[width, height];
        if (tilePrefab == null) return;

        for (int x = 0; x < width; x++)
            for (int y = 0; y < height; y++)
                SpawnTileObject(new Vector2Int(x, y));
    }

    // works out where tile (0,0) is and how many tiles there are
    void CalculateLayout()
    {
        if (playArea != null)
        {
            Vector3 size = playArea.lossyScale;
            width = Mathf.Max(1, Mathf.FloorToInt(Mathf.Abs(size.x) / cellSize));
            height = Mathf.Max(1, Mathf.FloorToInt(Mathf.Abs(size.z) / cellSize));

            Vector3 centre = playArea.position;
            origin = new Vector3(centre.x - (width - 1) * cellSize * 0.5f,
                                 centre.y,
                                 centre.z - (height - 1) * cellSize * 0.5f);
        }
        else
        {
            origin = transform.position;
        }
    }

    // looks at every tile and decides what it is
    void ScanTiles()
    {
        tiles = new TileType[width, height];
        coverLevels = new CoverLevel[width, height];
        wallTops = new float[width, height];
        groundHeights = new float[width, height];

        int[,] wallKind = new int[width, height];   // 0 = none, 1 = low wall, 2 = tall wall/building

        float boxHeight = Mathf.Max(checkHeight - ignoreBelow, 0.1f);
        Vector3 half = new Vector3(cellSize * 0.45f, boxHeight * 0.5f, cellSize * 0.45f);

        for (int x = 0; x < width; x++)
            for (int y = 0; y < height; y++)
            {
                Vector3 flat = TileCentreFlat(x, y);
                float ground = FindGroundHeight(flat.x, flat.z);
                groundHeights[x, y] = ground;

                // a box sitting on this tile, starting just above the ground
                Vector3 centre = new Vector3(flat.x, ground + ignoreBelow + boxHeight * 0.5f, flat.z);
                Collider[] hits = Physics.OverlapBox(centre, half, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);

                bool noGo = false, standCover = false;
                float top = float.MinValue;

                foreach (Collider col in hits)
                {
                    switch (Classify(col))
                    {
                        case Kind.Measure:   // let the height decide
                            top = Mathf.Max(top, col.bounds.max.y);
                            if (col.bounds.max.y - ground > vaultHeight) wallKind[x, y] = 2;
                            else wallKind[x, y] = Mathf.Max(wallKind[x, y], 1);
                            break;

                        case Kind.LowWall:
                            top = Mathf.Max(top, col.bounds.max.y);
                            wallKind[x, y] = Mathf.Max(wallKind[x, y], 1);
                            break;

                        case Kind.Building:
                            top = Mathf.Max(top, col.bounds.max.y);
                            wallKind[x, y] = 2;
                            break;

                        case Kind.NoGo: noGo = true; break;
                        case Kind.StandCover: standCover = true; break;
                    }
                }

                wallTops[x, y] = top > float.MinValue ? top : ground;

                if (wallKind[x, y] == 2 || noGo) tiles[x, y] = TileType.Blocked;
                else if (wallKind[x, y] == 1) tiles[x, y] = TileType.LowWall;
                else if (standCover)
                {
                    tiles[x, y] = TileType.Cover;
                    coverLevels[x, y] = CoverLevel.Half;
                }
                else tiles[x, y] = TileType.Open;
            }

        // tiles beside walls get cover: beside a tall wall = full, beside a low wall = half
        // (only front, back, left and right count, not diagonals)
        for (int x = 0; x < width; x++)
            for (int y = 0; y < height; y++)
            {
                if (tiles[x, y] != TileType.Open && tiles[x, y] != TileType.Cover) continue;

                CoverLevel best = coverLevels[x, y];
                foreach (Vector2Int dir in Dirs)
                {
                    Vector2Int n = new Vector2Int(x, y) + dir;
                    if (!InBounds(n)) continue;

                    if (wallKind[n.x, n.y] == 2) best = CoverLevel.Full;
                    else if (wallKind[n.x, n.y] == 1 && best == CoverLevel.None) best = CoverLevel.Half;
                }

                coverLevels[x, y] = best;
                if (best != CoverLevel.None) tiles[x, y] = TileType.Cover;
            }
    }

    // decides what one collider counts as
    Kind Classify(Collider col)
    {
        if (col == null || col.isTrigger) return Kind.None;
        if (col.GetComponentInParent<Unit>() != null) return Kind.None;          // soldiers and aliens
        if (col.GetComponentInParent<SquareTile3D>() != null) return Kind.None;  // our own tile cubes
        if (col is TerrainCollider) return Kind.None;                            // the ground itself

        // a GridObject always wins, whatever layer it's on
        GridObject gridObject = col.GetComponentInParent<GridObject>();
        if (gridObject != null)
        {
            switch (gridObject.type)
            {
                case GridObjectType.Auto: return Kind.Measure;
                case GridObjectType.LowWall: return Kind.LowWall;
                case GridObjectType.Building: return Kind.Building;
                case GridObjectType.Cover: return Kind.StandCover;
                case GridObjectType.Blocked: return Kind.NoGo;
                default: return Kind.None;   // Ignore
            }
        }

        // anything breakable counts as a wall (low or tall, decided by its height) until it breaks
        if (col.GetComponentInParent<Destructible>() != null) return Kind.Measure;

        int layerBit = 1 << col.gameObject.layer;
        if ((wallMask.value & layerBit) != 0) return Kind.Measure;
        if ((blockedMask.value & layerBit) != 0) return Kind.NoGo;
        if ((coverMask.value & layerBit) != 0) return Kind.StandCover;
        return Kind.None;   // anything else (Default layer etc.) is ignored
    }

    // finds the ground height at a point: Terrain first, then the Ground layers, then flat
    float FindGroundHeight(float worldX, float worldZ)
    {
        if (!followGround) return origin.y;

        foreach (Terrain terrain in Terrain.activeTerrains)
        {
            if (terrain == null || terrain.terrainData == null) continue;
            Vector3 pos = terrain.transform.position;
            Vector3 size = terrain.terrainData.size;
            if (worldX >= pos.x && worldX <= pos.x + size.x && worldZ >= pos.z && worldZ <= pos.z + size.z)
                return terrain.SampleHeight(new Vector3(worldX, 0f, worldZ)) + pos.y;
        }

        if (groundMask.value != 0)
        {
            Vector3 rayStart = new Vector3(worldX, origin.y + 100f, worldZ);
            if (Physics.Raycast(rayStart, Vector3.down, out RaycastHit hit, 200f, groundMask, QueryTriggerInteraction.Ignore))
                return hit.point.y;
        }

        return origin.y;
    }

    // makes the visible cube for one tile and tells it what type it is
    void SpawnTileObject(Vector2Int tilePos)
    {
        GameObject tileObject = Instantiate(tilePrefab, GridToWorld(tilePos), Quaternion.identity, transform);
        tileObject.name = "Tile_" + tilePos.x + "_" + tilePos.y;
        tileObject.transform.localScale = new Vector3(cellSize - tileGap, tileHeight, cellSize - tileGap);

        SquareTile3D tile = tileObject.GetComponent<SquareTile3D>();
        if (tile == null) tile = tileObject.AddComponent<SquareTile3D>();

        tile.Setup(tilePos, tiles[tilePos.x, tilePos.y], coverLevels[tilePos.x, tilePos.y]);
        tileObjects[tilePos.x, tilePos.y] = tile;
    }

    void ClearTileObjects()
    {
        if (tileObjects == null) return;
        foreach (SquareTile3D tile in tileObjects)
            if (tile != null) Destroy(tile.gameObject);
    }

    // ------------------------------------------------------------------------
    // POSITIONS
    // ------------------------------------------------------------------------

    Vector3 TileCentreFlat(int x, int y) =>
        new Vector3(origin.x + x * cellSize, origin.y, origin.z + y * cellSize);

    // the ground height under a tile
    public float GetGroundHeight(Vector2Int tilePos)
    {
        if (groundHeights != null && InBounds(tilePos)) return groundHeights[tilePos.x, tilePos.y];
        return origin.y;
    }

    // the centre of a tile, on the ground
    public Vector3 GridToWorld(Vector2Int tilePos)
    {
        Vector3 flat = TileCentreFlat(tilePos.x, tilePos.y);
        flat.y = GetGroundHeight(tilePos);
        return flat;
    }

    // which tile a world position is over
    public Vector2Int WorldToGrid(Vector3 worldPos)
    {
        Vector3 local = worldPos - origin;
        return new Vector2Int(Mathf.RoundToInt(local.x / cellSize), Mathf.RoundToInt(local.z / cellSize));
    }

    // where a unit should stand so its feet are on top of the tile
    public Vector3 GetStandPosition(Vector2Int tilePos, float unitHalfHeight) =>
        GridToWorld(tilePos) + Vector3.up * (tileHeight * 0.5f + unitHalfHeight);

    // the middle of the whole grid (the camera uses this)
    public Vector3 Centre
    {
        get
        {
            Vector3 middle = TileCentreFlat(0, 0) + new Vector3((width - 1) * cellSize * 0.5f, 0f, (height - 1) * cellSize * 0.5f);
            middle.y = GetGroundHeight(new Vector2Int(width / 2, height / 2));
            return middle;
        }
    }

    // ------------------------------------------------------------------------
    // LINE OF SIGHT
    // ------------------------------------------------------------------------

    // does this collider block sight? (buildings and walls do; units, tiles, decoration don't)
    public bool BlocksSight(Collider col)
    {
        Kind kind = Classify(col);
        return kind == Kind.Measure || kind == Kind.LowWall || kind == Kind.Building;
    }

    // is there a clear line between two points? Low walls below the line don't count,
    // because the line is drawn from eye height.
    // 'ignore' = an object to see straight through (e.g. the barrel you're aiming at).
    public bool HasClearLine(Vector3 from, Vector3 to, Transform ignore = null)
    {
        Vector3 direction = to - from;
        float distance = direction.magnitude;
        if (distance < 0.01f) return true;

        RaycastHit[] hits = Physics.RaycastAll(from, direction / distance, distance, ~0, QueryTriggerInteraction.Ignore);
        foreach (RaycastHit hit in hits)
        {
            if (ignore != null && hit.collider.transform.IsChildOf(ignore)) continue;
            if (BlocksSight(hit.collider)) return false;
        }

        return true;
    }

    // ------------------------------------------------------------------------
    // RESCAN (after something breaks)
    // ------------------------------------------------------------------------

    // looks at every tile again and updates the cubes, without rebuilding them
    public void Rescan()
    {
        Physics.SyncTransforms();
        ScanTiles();

        if (tileObjects != null)
            for (int x = 0; x < width; x++)
                for (int y = 0; y < height; y++)
                    if (tileObjects[x, y] != null)
                        tileObjects[x, y].Setup(new Vector2Int(x, y), tiles[x, y], coverLevels[x, y]);

        // the selected soldier might be able to reach new places now
        Soldier selected = Soldier.Selected;
        if (selected != null && !selected.IsMoving && GameManager.Instance != null &&
            GameManager.Instance.State == GameState.PlayerTurn)
            selected.RefreshHighlights();
    }

    // ------------------------------------------------------------------------
    // TILE HIGHLIGHTS
    // ------------------------------------------------------------------------

    public void SetHighlight(Vector2Int tilePos, TileHighlight highlight)
    {
        if (!InBounds(tilePos) || tileObjects == null) return;
        SquareTile3D tile = tileObjects[tilePos.x, tilePos.y];
        if (tile != null) tile.SetHighlight(highlight);
    }

    public void ClearHighlights()
    {
        if (tileObjects == null) return;
        foreach (SquareTile3D tile in tileObjects)
            if (tile != null) tile.SetHighlight(TileHighlight.None);
    }

    // redraws every tile (used when the G key turns the tile colours on/off)
    public void RefreshTileColours()
    {
        if (tileObjects == null) return;
        foreach (SquareTile3D tile in tileObjects)
            if (tile != null) tile.Refresh();
    }

    // ------------------------------------------------------------------------
    // TILE QUESTIONS
    // ------------------------------------------------------------------------

    public bool InBounds(Vector2Int tilePos) => tilePos.x >= 0 && tilePos.y >= 0 && tilePos.x < width && tilePos.y < height;
    public TileType GetTile(Vector2Int tilePos) => InBounds(tilePos) && tiles != null ? tiles[tilePos.x, tilePos.y] : TileType.Blocked; // off the map = invisible wall
    public bool IsCover(Vector2Int tilePos) => GetCover(tilePos) != CoverLevel.None;
    public bool IsUsable(Vector2Int tilePos) => InBounds(tilePos) && GetTile(tilePos) != TileType.Blocked;
    public bool IsOccupied(Vector2Int tilePos) => occupants.ContainsKey(tilePos);

    public CoverLevel GetCover(Vector2Int tilePos) => InBounds(tilePos) && coverLevels != null ? coverLevels[tilePos.x, tilePos.y] : CoverLevel.None;
    public bool IsLowWall(Vector2Int tilePos) => GetTile(tilePos) == TileType.LowWall;
    public float GetWallTop(Vector2Int tilePos) => InBounds(tilePos) && wallTops != null ? wallTops[tilePos.x, tilePos.y] : origin.y;

    // AP cost to step onto a tile (vaulting a low wall costs extra)
    public int StepCost(Vector2Int tilePos) => IsLowWall(tilePos) ? 1 + vaultExtraCost : 1;

    // can a unit step onto this tile right now? (low walls count, as you pass over them)
    public bool IsWalkable(Vector2Int tilePos) => IsUsable(tilePos) && !IsOccupied(tilePos);

    // can a unit finish its move here? (not on top of a low wall)
    public bool CanStandOn(Vector2Int tilePos) => IsWalkable(tilePos) && !IsLowWall(tilePos);

    // finds the closest free tile a unit can stand on (used when units are placed by hand)
    public Vector2Int FindNearestFreeTile(Vector2Int start, int maxSearch = 15)
    {
        if (CanStandOn(start)) return start;

        for (int ring = 1; ring <= maxSearch; ring++)
            for (int dx = -ring; dx <= ring; dx++)
                for (int dy = -ring; dy <= ring; dy++)
                {
                    if (Mathf.Abs(dx) != ring && Mathf.Abs(dy) != ring) continue;   // only the edge of the ring
                    Vector2Int tile = start + new Vector2Int(dx, dy);
                    if (CanStandOn(tile)) return tile;
                }

        return start;   // nothing free nearby, so leave it where it is
    }

    // ------------------------------------------------------------------------
    // WHO'S STANDING WHERE
    // ------------------------------------------------------------------------

    public void Register(Unit unit) => occupants[unit.GridPos] = unit;
    public void Unregister(Unit unit) { if (occupants.TryGetValue(unit.GridPos, out Unit occupant) && occupant == unit) occupants.Remove(unit.GridPos); }
    public void MoveOccupant(Unit unit, Vector2Int from, Vector2Int to) { occupants.Remove(from); occupants[to] = unit; }

    public static int Distance(Vector2Int a, Vector2Int b) => Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y);

    // ------------------------------------------------------------------------
    // PATHFINDING
    // ------------------------------------------------------------------------

    /// Flood fill. Returns tile -> AP cost. 'parents' lets you rebuild the path.
    /// Counts vault costs, only lets you vault straight across a low wall,
    /// and never offers a low wall as somewhere to stop.
    public Dictionary<Vector2Int, int> GetReachable(Vector2Int start, int range,
                                                    out Dictionary<Vector2Int, Vector2Int> parents)
    {
        var cost = new Dictionary<Vector2Int, int> { [start] = 0 };
        parents = new Dictionary<Vector2Int, Vector2Int>();
        var frontier = new List<Vector2Int> { start };

        while (frontier.Count > 0)
        {
            // always carry on from the cheapest tile first
            int bestIndex = 0;
            for (int i = 1; i < frontier.Count; i++)
                if (cost[frontier[i]] < cost[frontier[bestIndex]]) bestIndex = i;

            Vector2Int current = frontier[bestIndex];
            frontier.RemoveAt(bestIndex);

            bool onLowWall = IsLowWall(current) && parents.ContainsKey(current);

            foreach (Vector2Int dir in Dirs)
            {
                // mid-vault, you can only keep going the same way (straight over the wall)
                if (onLowWall && dir != current - parents[current]) continue;

                Vector2Int next = current + dir;
                if (!IsWalkable(next)) continue;

                // no vaulting from one low wall straight onto another
                if (onLowWall && IsLowWall(next)) continue;

                int newCost = cost[current] + StepCost(next);
                if (newCost > range) continue;
                if (cost.TryGetValue(next, out int oldCost) && oldCost <= newCost) continue;

                cost[next] = newCost;
                parents[next] = current;
                frontier.Add(next);
            }
        }

        // hand back only the tiles you can actually finish on
        var destinations = new Dictionary<Vector2Int, int>();
        foreach (var kvp in cost)
            if (kvp.Key == start || CanStandOn(kvp.Key))
                destinations[kvp.Key] = kvp.Value;

        return destinations;
    }

    public List<Vector2Int> BuildPath(Dictionary<Vector2Int, Vector2Int> parents, Vector2Int start, Vector2Int end)
    {
        var path = new List<Vector2Int>();
        Vector2Int current = end;
        while (current != start)
        {
            path.Add(current);
            if (!parents.TryGetValue(current, out current)) return new List<Vector2Int>(); // unreachable
        }
        path.Reverse();
        return path;
    }

    // ------------------------------------------------------------------------
    // SCENE VIEW DRAWING
    // ------------------------------------------------------------------------

    void OnDrawGizmos()
    {
        // in edit mode, work the grid out live so you can see it while building
        if (!Application.isPlaying)
        {
            CalculateLayout();
            if (previewInEditor && width * height <= 6400)
            {
                Physics.SyncTransforms();
                ScanTiles();
            }
            else
            {
                tiles = null;
                groundHeights = null;
            }
        }

        // outline of the play area
        if (playArea != null)
        {
            Gizmos.color = Color.yellow;
            Vector3 size = new Vector3(width * cellSize, 0.05f, height * cellSize);
            Gizmos.DrawWireCube(TileCentreFlat(0, 0) + new Vector3((width - 1) * cellSize * 0.5f, 0f, (height - 1) * cellSize * 0.5f), size);
        }

        Vector3 tileSize = new Vector3(cellSize, 0.02f, cellSize);

        for (int x = 0; x < width; x++)
            for (int y = 0; y < height; y++)
            {
                Vector2Int tilePos = new Vector2Int(x, y);
                Vector3 centre = GridToWorld(tilePos) + Vector3.up * 0.05f;

                if (tiles != null && coverLevels != null)
                {
                    TileType type = tiles[x, y];
                    if (type == TileType.Blocked) Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.6f);          // red
                    else if (type == TileType.LowWall) Gizmos.color = new Color(0.8f, 0.6f, 0.3f, 0.7f);   // tan
                    else if (coverLevels[x, y] == CoverLevel.Full) Gizmos.color = new Color(0.15f, 0.3f, 0.9f, 0.6f); // dark blue
                    else if (coverLevels[x, y] == CoverLevel.Half) Gizmos.color = new Color(0.45f, 0.7f, 1f, 0.6f);   // light blue
                    else Gizmos.color = new Color(0.2f, 1f, 0.2f, 0.25f);                                   // green

                    Gizmos.DrawCube(centre, tileSize * 0.92f);
                }
                else
                {
                    Gizmos.color = new Color(1f, 1f, 1f, 0.3f);
                    Gizmos.DrawWireCube(centre, tileSize);
                }
            }
    }
}