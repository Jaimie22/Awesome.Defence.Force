using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

/// Player unit. Click a soldier to select it, click a tile to move, click an alien to shoot it.
/// Tab jumps to the next soldier who still has AP.
/// NEW: stats come from the Inspector (nothing overwrites them any more),
/// and clicks go "through" buildings to the tile or unit you meant.
public class Soldier : Unit
{
    public static Soldier Selected { get; private set; }

    [Header("Attack")]
    public int attackActionPointCost = 1;

    [Tooltip("If ticked, shooting uses up all of this soldier's remaining AP (like XCOM).")]
    public bool shootingEndsTurn = true;

    private bool isMoving = false;
    public bool IsMoving => isMoving;

    // every tile we can reach with the AP we have left, and the breadcrumbs to get there
    private Dictionary<Vector2Int, int> reachableTiles;
    private Dictionary<Vector2Int, Vector2Int> reachableParents;

    protected override void Awake()
    {
        base.Awake();
        team = Team.Player;
    }

    protected override void Start()
    {
        base.Start();   // snaps onto the grid if placed by hand

        // first soldier to show up is the selected one
        if (Selected == null) Select();
    }

    void Update()
    {
        if (!Input.GetMouseButtonDown(0) || isMoving)
            return;

        if (GameManager.Instance.State != GameState.PlayerTurn)
            return;

        // don't click through UI buttons
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            return;

        // only the selected soldier handles clicks on tiles and aliens;
        // the others only care about being clicked on themselves
        Camera cam = Camera.main;
        if (cam == null) return;

        if (!ClickRaycast(cam, out Soldier clickedSoldier, out Alien clickedAlien, out SquareTile3D clickedTile, out Destructible clickedObject))
            return;

        if (Selected != this)
        {
            bool selectedIsBusy = Selected != null && Selected.isMoving;
            if (!selectedIsBusy && clickedSoldier == this)
                Select();
            return;
        }

        if (clickedAlien != null)
        {
            TryAttack(clickedAlien);
            return;
        }

        if (clickedObject != null)
        {
            TryAttackObject(clickedObject);
            return;
        }

        if (clickedTile != null)
            TryMoveTo(clickedTile.gridPos);
    }

    // looks along the mouse ray and finds the nearest soldier, alien, shootable object or tile,
    // skipping over buildings, props and anything else in the way
    public static bool ClickRaycast(Camera cam, out Soldier soldier, out Alien alien, out SquareTile3D tile, out Destructible shootable)
    {
        soldier = null; alien = null; tile = null; shootable = null;

        Ray ray = cam.ScreenPointToRay(Input.mousePosition);
        RaycastHit[] hits = Physics.RaycastAll(ray, 500f, ~0, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        foreach (RaycastHit hit in hits)
        {
            Unit unit = hit.collider.GetComponentInParent<Unit>();
            if (unit != null)
            {
                soldier = unit as Soldier;
                alien = unit as Alien;
                return true;
            }

            // barrels etc. you can shoot (ordinary crates are clicked straight through)
            Destructible destructible = hit.collider.GetComponentInParent<Destructible>();
            if (destructible != null && destructible.IsTargetable)
            {
                shootable = destructible;
                return true;
            }

            SquareTile3D hitTile = hit.collider.GetComponent<SquareTile3D>();
            if (hitTile != null)
            {
                tile = hitTile;
                return true;
            }
        }
        return false;
    }

    public override void StartTurn()
    {
        base.StartTurn();
        if (Selected == this) RefreshHighlights();
    }

    public void Select()
    {
        Selected = this;

        // only show the blue tiles on our turn
        if (GameManager.Instance.State == GameState.PlayerTurn)
            RefreshHighlights();
    }

    // Tab: jump to the next living soldier who still has AP
    public static void SelectNext()
    {
        if (Selected != null && Selected.isMoving) return;

        var squad = GameManager.Instance.PlayerUnits;
        if (squad.Count == 0) return;

        int startIndex = 0;
        for (int i = 0; i < squad.Count; i++)
            if (squad[i] == Selected) startIndex = i;

        for (int step = 1; step <= squad.Count; step++)
        {
            Soldier next = squad[(startIndex + step) % squad.Count] as Soldier;
            if (next != null && next.IsAlive && next.CurrentActionPoints > 0)
            {
                next.Select();
                return;
            }
        }
    }

    // ---- Moving ----
    void TryMoveTo(Vector2Int destination)
    {
        if (destination == GridPos)
            return;

        if (reachableTiles == null || !reachableTiles.ContainsKey(destination))
        {
            LastCombatMessage = "Can't reach that tile!";
            return;
        }

        List<Vector2Int> path = Gridman.Instance.BuildPath(reachableParents, GridPos, destination);
        if (path.Count == 0)
            return;

        // the real AP cost of this move (vaulting costs extra)
        int moveCost = reachableTiles[destination];
        StartCoroutine(MoveAlongPath(path, moveCost));
    }

    IEnumerator MoveAlongPath(List<Vector2Int> path, int moveCost)
    {
        isMoving = true;
        SpendActionPoints(moveCost);

        Gridman.Instance.ClearHighlights();
        foreach (Vector2Int step in path)
            Gridman.Instance.SetHighlight(step, TileHighlight.Reachable);
        Gridman.Instance.SetHighlight(path[path.Count - 1], TileHighlight.Selected);

        yield return StartCoroutine(MoveAlong(path));

        isMoving = false;
        if (Selected == this) RefreshHighlights();
    }

    // used by the targeting line
    public bool CanReach(Vector2Int tilePos) =>
        reachableTiles != null && reachableTiles.ContainsKey(tilePos);

    // AP cost to reach a tile, or -1 if we can't get there
    public int MoveCost(Vector2Int tilePos) =>
        reachableTiles != null && reachableTiles.TryGetValue(tilePos, out int cost) ? cost : -1;

    public void RefreshHighlights()
    {
        Gridman.Instance.ClearHighlights();

        reachableTiles = Gridman.Instance.GetReachable(GridPos, CurrentActionPoints, out reachableParents);
        foreach (Vector2Int tilePos in reachableTiles.Keys)
            Gridman.Instance.SetHighlight(tilePos, TileHighlight.Reachable);

        Gridman.Instance.SetHighlight(GridPos, TileHighlight.Selected);

        // orange tile under every alien we could shoot right now
        foreach (Alien alien in GameManager.Instance.Aliens)
        {
            if (alien != null && CanAttack(alien))
                Gridman.Instance.SetHighlight(alien.GridPos, TileHighlight.Attackable);
        }

        // ...and under every barrel (or other shootable object) we could hit
        foreach (Destructible destructible in Destructible.All)
        {
            if (destructible != null && CanAttackObject(destructible))
                Gridman.Instance.SetHighlight(destructible.MainTile, TileHighlight.Attackable);
        }
    }

    // ---- Attacking ----
    // in range AND enough AP left AND we can see it
    public bool CanAttack(Alien target) =>
        CanShoot(target) && CanSpendActionPoints(attackActionPointCost);

    void TryAttack(Alien target)
    {
        if (!InAttackRange(target))
        {
            LastCombatMessage = "Out of range!";
            return;
        }

        if (!HasLineOfSight(target))
        {
            LastCombatMessage = "No line of sight - something's in the way!";
            return;
        }

        if (!SpendActionPoints(attackActionPointCost))
        {
            LastCombatMessage = "Not enough AP!";
            return;
        }

        FaceTowards(target.transform.position);
        Shoot(target);
        if (!IsAlive) return;   // in case something blew up in our face

        // firing ends this soldier's turn (if ticked)
        if (shootingEndsTurn)
            SpendActionPoints(CurrentActionPoints);

        RefreshHighlights();
    }

    // ---- Shooting objects (barrels etc.) ----
    public bool CanAttackObject(Destructible target) =>
        CanShootObject(target) && CanSpendActionPoints(attackActionPointCost);

    void TryAttackObject(Destructible target)
    {
        if (Gridman.Distance(GridPos, target.MainTile) > attackRange)
        {
            LastCombatMessage = "Out of range!";
            return;
        }

        if (!CanShootObject(target))
        {
            LastCombatMessage = "No line of sight - something's in the way!";
            return;
        }

        if (!SpendActionPoints(attackActionPointCost))
        {
            LastCombatMessage = "Not enough AP!";
            return;
        }

        FaceTowards(target.AimPoint);
        ShootObject(target);
        if (!IsAlive) return;   // stood too close to the barrel...

        if (shootingEndsTurn)
            SpendActionPoints(CurrentActionPoints);

        RefreshHighlights();
    }

    protected override void Die()
    {
        bool wasSelected = Selected == this;
        base.Die();
        if (wasSelected)
        {
            Selected = null;
            // pick someone else so the player isn't left with nobody selected
            foreach (Unit unit in GameManager.Instance.PlayerUnits)
                if (unit is Soldier other && other != this && other.IsAlive) { other.Select(); break; }
        }
    }
}