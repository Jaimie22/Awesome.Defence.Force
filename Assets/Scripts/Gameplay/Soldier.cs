using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

/// Player unit. Click a soldier to select it, click a tile to move, click an alien to shoot it.
/// Tab jumps to the next soldier who still has AP.
/// NEW: Bonus AP and the Dive Roll (press 2, then click a purple tile).
/// NEW: stats come from the Inspector (nothing overwrites them any more),
/// and clicks go "through" buildings to the tile or unit you meant.
public class Soldier : Unit
{
    public static Soldier Selected { get; private set; }

    [Header("Attack")]
    public int attackActionPointCost = 1;

    [Tooltip("If ticked, shooting uses up all of this soldier's remaining AP (like XCOM).")]
    public bool shootingEndsTurn = true;

    [Header("Bonus AP (for tactical moves like the Dive Roll)")]
    [Tooltip("Extra AP that can only be spent on tactical moves. Refills every turn.")]
    [Min(0)] public int maxBonusActionPoints = 2;

    [Header("Dive Roll")]
    [Tooltip("Can this hero dive roll? (Untick for anyone too big to roll...)")]
    public bool canDive = true;

    [Tooltip("Bonus AP a dive costs.")]
    [Min(0)] public int diveCost = 2;

    [Tooltip("How many tiles (in a straight line) the dive can cover.")]
    [Min(1)] public int diveRange = 2;

    [Tooltip("Extra defence after diving, until this hero's next turn.")]
    [Range(0, 100)] public int diveDefenceBonus = 20;

    [Tooltip("How long the dive takes (seconds). Match it roughly to the dive roll animation.")]
    [Min(0.1f)] public float diveDuration = 0.8f;

    public int BonusActionPoints { get; private set; }
    public bool IsAimingDive { get; private set; }

    private bool isMoving = false;
    private bool isDiving = false;
    public bool IsMoving => isMoving;
    public override bool IsBusy => IsWalking || isDiving;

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
        BonusActionPoints = maxBonusActionPoints;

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

        // aiming a dive: a purple tile dives there, anything else cancels
        if (IsAimingDive)
        {
            if (clickedTile != null && CanDiveTo(clickedTile.gridPos))
                StartCoroutine(DiveTo(clickedTile.gridPos));
            else
                CancelDive();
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
        BonusActionPoints = maxBonusActionPoints;
        IsAimingDive = false;
        if (Selected == this) RefreshHighlights();
    }

    public void Select()
    {
        // switching soldier cancels whatever the last one was aiming
        if (Selected != null && Selected != this) Selected.CancelDive();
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

        // aiming a dive: only show where we can dive to
        if (IsAimingDive)
        {
            foreach (Vector2Int tilePos in GetDiveTiles())
                Gridman.Instance.SetHighlight(tilePos, TileHighlight.Dive);
            Gridman.Instance.SetHighlight(GridPos, TileHighlight.Selected);
            return;
        }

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

    // ---- Dive Roll ----

    // can this hero dive right now? (allowed, enough Bonus AP, not busy, our turn)
    public bool CanDive =>
        canDive && IsAlive && !isMoving && BonusActionPoints >= diveCost &&
        GameManager.Instance.State == GameState.PlayerTurn;

    // the 2 key / Dive button: start aiming, or cancel if already aiming
    public void ToggleDiveAim()
    {
        if (IsAimingDive) { CancelDive(); return; }

        if (!canDive) { LastCombatMessage = DisplayName + " can't dive roll!"; return; }
        if (BonusActionPoints < diveCost) { LastCombatMessage = "Not enough Bonus AP to dive!"; return; }
        if (!CanDive) return;

        IsAimingDive = true;
        RefreshHighlights();
    }

    public void CancelDive()
    {
        if (!IsAimingDive) return;
        IsAimingDive = false;
        if (Selected == this) RefreshHighlights();
    }

    // tiles we can dive to: straight lines up to Dive Range, stopping at walls, low walls and people
    public List<Vector2Int> GetDiveTiles()
    {
        List<Vector2Int> result = new List<Vector2Int>();
        if (!CanDive) return result;

        Vector2Int[] dirs = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
        foreach (Vector2Int dir in dirs)
        {
            for (int step = 1; step <= diveRange; step++)
            {
                Vector2Int tile = GridPos + dir * step;
                if (!Gridman.Instance.CanStandOn(tile)) break;   // blocked, low wall, occupied or off the map
                result.Add(tile);
            }
        }
        return result;
    }

    public bool CanDiveTo(Vector2Int tile) => GetDiveTiles().Contains(tile);

    IEnumerator DiveTo(Vector2Int destination)
    {
        isMoving = true;
        isDiving = true;
        IsAimingDive = false;

        BonusActionPoints -= diveCost;
        ExtraDefence = diveDefenceBonus;

        Gridman.Instance.ClearHighlights();
        Gridman.Instance.SetHighlight(destination, TileHighlight.Selected);

        Vector3 start = transform.position;
        Vector3 end = Gridman.Instance.GetStandPosition(destination, HalfHeight);
        FaceTowards(end);
        RaiseDived();   // plays the dive roll animation

        // slide along the ground, fast at first then slowing down (like a roll)
        float t = 0f;
        while (t < 1f)
        {
            t = Mathf.Min(t + Time.deltaTime / diveDuration, 1f);
            float eased = 1f - (1f - t) * (1f - t);
            transform.position = Vector3.Lerp(start, end, eased);
            yield return null;
        }

        Gridman.Instance.MoveOccupant(this, GridPos, destination);
        GridPos = destination;
        FaceCover();

        LastCombatMessage = DisplayName + " dives for cover! (+" + diveDefenceBonus + " defence until next turn)";

        isDiving = false;
        isMoving = false;
        if (Selected == this) RefreshHighlights();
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