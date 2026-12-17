using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum Team { Player, Alien }

/// Base for every unit (soldiers and aliens). Holds health, action points and movement.
/// NEW: every stat now comes from the Inspector, and units placed in the level by hand
/// snap themselves onto the nearest free tile when you press Play.
public abstract class Unit : MonoBehaviour
{
    [Header("Stats")]
    public Team team;
    [Min(1)] public int maxHealth = 5;
    [Tooltip("How far this unit can shoot, in tiles.")]
    [Min(1)] public int attackRange = 6;
    [Tooltip("Damage per hit.")]
    [Min(0)] public int attackDamage = 2;
    [Tooltip("Walking speed (metres per second). Only affects how fast it looks, not how far it goes.")]
    [Min(0.1f)] public float moveSpeed = 6f;

    [Header("Action Points")]
    [Tooltip("AP per turn. Each tile costs 1 AP, vaulting costs extra, shooting costs 1.")]
    [Min(1)] public int maxActionPoints = 5;

    // everything that decides whether a shot hits
    [Header("Shooting")]
    [Tooltip("Base chance to hit (out of 100), before cover and distance are counted.")]
    [Range(0, 100)] public int aim = 75;

    [Tooltip("How much harder THIS unit is to hit in half cover (beside a low wall, or among sandbags).")]
    [Range(0, 100)] public int halfCoverDefence = 20;

    [Tooltip("How much harder THIS unit is to hit in full cover (beside a high wall or building).")]
    [Range(0, 100)] public int fullCoverDefence = 40;

    [Tooltip("Targets this close or closer count as close range.")]
    [Min(0)] public int closeRange = 2;

    [Tooltip("Extra chance to hit at close range.")]
    [Min(0)] public int closeRangeBonus = 15;

    [Tooltip("Beyond this many tiles, shots start getting harder.")]
    [Min(0)] public int optimalRange = 4;

    [Tooltip("Chance to hit lost for every tile beyond the optimal range.")]
    [Min(0)] public int rangePenaltyPerTile = 5;

    [Tooltip("Shots can never be harder than this (so there's always a tiny chance).")]
    [Range(0, 100)] public int minHitChance = 5;

    [Tooltip("How high above the ground the unit sees from. Keep it above the grid's Vault Height so units can shoot over low walls.")]
    [Min(0f)] public float eyeHeight = 1.6f;

    [Tooltip("Chance (out of 100) that a missed shot hits the breakable cover the target is hiding behind instead.")]
    [Range(0, 100)] public int missDamagesCoverChance = 50;

    [Header("Vaulting")]
    [Tooltip("How far above the wall the unit's feet clear it when vaulting.")]
    [Min(0f)] public float vaultClearance = 0.1f;

    [Tooltip("How much slower a vault is than normal walking. 1 = same speed.")]
    [Min(0.1f)] public float vaultTimeMultiplier = 1.3f;

    [Header("Death")]
    [Tooltip("How long the body stays before it's removed (seconds), so a death animation can play.")]
    [Min(0f)] public float deathDelay = 2f;

    // NEW: things other scripts (like UnitAnimator) can listen for
    public event System.Action Shot;      // fired a gun
    public event System.Action Vaulted;   // started a vault
    public event System.Action Hurt;      // took damage but is still alive
    public event System.Action Died;      // just died
    public event System.Action Dodged;    // someone shot at us and missed
    public event System.Action Dived;     // did a dive roll

    // lets child classes (like Soldier) fire the Dived event
    protected void RaiseDived() => Dived?.Invoke();

    // the last thing that happened in combat. GameUI shows this on screen.
    public static string LastCombatMessage { get; set; } = "";

    public int Health { get; protected set; }
    public int CurrentActionPoints { get; protected set; }
    public Vector2Int GridPos { get; protected set; }
    public bool IsAlive => Health > 0;
    public bool HasSpawned { get; private set; }
    public bool IsWalking { get; private set; }   // true while moving along a path (for animations)

    // true while doing anything that moves the unit (walking, diving...). Used to stop crouching mid-move.
    public virtual bool IsBusy => IsWalking;

    // NEW: extra defence on top of cover (e.g. from a dive roll). Cleared at the start of this unit's next turn.
    public int ExtraDefence { get; protected set; }

    // a tidy name for messages ("Danger" instead of "Danger(Clone)")
    public string DisplayName => name.Replace("(Clone)", "").Trim();

    // the point the unit sees and shoots from
    public Vector3 EyePosition => Gridman.Instance.GetStandPosition(GridPos, 0f) + Vector3.up * eyeHeight;

    private float halfHeight;
    protected float HalfHeight => halfHeight;   // how far the unit's pivot sits above its feet

    protected virtual void Awake() { }

    // NEW: units placed in the level by hand put themselves on the grid
    protected virtual void Start()
    {
        if (!HasSpawned && Gridman.Instance != null)
            Spawn(Gridman.Instance.WorldToGrid(transform.position));
    }

    public void Spawn(Vector2Int startTile)
    {
        if (HasSpawned) return;
        HasSpawned = true;

        // if the tile is blocked or someone's already there, use the nearest free one
        Vector2Int tile = Gridman.Instance.FindNearestFreeTile(startTile);
        if (!Gridman.Instance.InBounds(tile))
            Debug.LogWarning(DisplayName + " is outside the grid! Move it inside the Play Area.", this);

        Health = maxHealth;
        CurrentActionPoints = maxActionPoints;
        GridPos = tile;
        halfHeight = GetHalfHeight();
        transform.position = Gridman.Instance.GetStandPosition(tile, halfHeight);
        Gridman.Instance.Register(this);
        GameManager.Instance.RegisterUnit(this);
        FaceCover();
    }

    // works out how tall the unit is so it stands on the tile instead of sinking into it
    float GetHalfHeight()
    {
        Collider unitCollider = GetComponentInChildren<Collider>();
        if (unitCollider != null) return transform.position.y - unitCollider.bounds.min.y;

        Renderer unitRenderer = GetComponentInChildren<Renderer>();
        if (unitRenderer != null) return transform.position.y - unitRenderer.bounds.min.y;

        return 0.5f;
    }

    // ---- Action points ----
    public virtual void StartTurn()
    {
        RestoreActionPoints();
        ExtraDefence = 0;   // dive bonuses etc. wear off
    }

    public bool CanSpendActionPoints(int amount) => amount >= 0 && CurrentActionPoints >= amount;

    public bool SpendActionPoints(int amount)
    {
        if (!CanSpendActionPoints(amount)) return false;
        CurrentActionPoints -= amount;
        return true;
    }

    public void RestoreActionPoints() => CurrentActionPoints = maxActionPoints;

    // ---- Health ----
    public virtual void TakeDamage(int damage)
    {
        if (!IsAlive) return;

        Health = Mathf.Max(Health - damage, 0);
        if (Health <= 0) Die();
        else Hurt?.Invoke();
    }

    protected virtual void Die()
    {
        LastCombatMessage += "  " + DisplayName + " is down!";
        Gridman.Instance.Unregister(this);
        GameManager.Instance.UnregisterUnit(this);

        // switch off the colliders so the body can't be clicked or block anything,
        // play the death animation, then remove it after a short delay
        foreach (Collider col in GetComponentsInChildren<Collider>()) col.enabled = false;
        StopAllCoroutines();
        IsWalking = false;
        Died?.Invoke();
        Destroy(gameObject, deathDelay);
    }

    // ---- Shooting ----
    public bool InAttackRange(Unit other) =>
        Gridman.Distance(GridPos, other.GridPos) <= attackRange;

    // is there a wall or building between us and the target?
    // checks from eye height, so low walls (below eye level) don't block the view
    public bool HasLineOfSight(Unit target)
    {
        if (target == null) return false;
        return Gridman.Instance.HasClearLine(EyePosition, target.EyePosition);
    }

    // can we take a shot at this target right now? (alive, in range, and we can see it)
    public bool CanShoot(Unit target) =>
        target != null && target.IsAlive && InAttackRange(target) && HasLineOfSight(target);

    // works out the chance (out of 100) of hitting the target
    public int HitChance(Unit target)
    {
        int distance = Gridman.Distance(GridPos, target.GridPos);
        int chance = aim;

        // harder to hit someone in cover, and much harder in full cover
        CoverLevel cover = Gridman.Instance.GetCover(target.GridPos);
        if (cover == CoverLevel.Full) chance -= target.fullCoverDefence;
        else if (cover == CoverLevel.Half) chance -= target.halfCoverDefence;

        // any extra defence (e.g. just dived for cover)
        chance -= target.ExtraDefence;

        // easier up close, harder far away
        if (distance <= closeRange)
            chance += closeRangeBonus;
        else if (distance > optimalRange)
            chance -= (distance - optimalRange) * rangePenaltyPerTile;

        return Mathf.Clamp(chance, minHitChance, 100);
    }

    // take a shot. Rolls 0 to 99, and if it's under the hit chance, it hits. Returns true if it hit.
    public virtual bool Shoot(Unit target)
    {
        int chance = HitChance(target);
        bool hit = Random.Range(0, 100) < chance;
        Shot?.Invoke();

        if (hit)
        {
            LastCombatMessage = DisplayName + " shoots " + target.DisplayName + " (" + chance + "%) - HIT for " + attackDamage + "!";
            target.TakeDamage(attackDamage);
        }
        else
        {
            LastCombatMessage = DisplayName + " shoots " + target.DisplayName + " (" + chance + "%) - MISSED!";
            target.Dodged?.Invoke();
            ChipCover(target);
        }

        Debug.Log(LastCombatMessage);
        return hit;
    }

    // a missed shot might smash into the breakable cover the target is hiding behind
    void ChipCover(Unit target)
    {
        if (missDamagesCoverChance <= 0 || Random.Range(0, 100) >= missDamagesCoverChance) return;

        Destructible cover = Destructible.FindCoverFor(target.GridPos, GridPos);
        if (cover == null) return;

        LastCombatMessage += " The shot hits the " + cover.DisplayName + "!";
        cover.TakeDamage(1);
    }

    // shoot a barrel, crate etc. Objects don't dodge, so it always hits.
    public virtual void ShootObject(Destructible target)
    {
        LastCombatMessage = DisplayName + " shoots the " + target.DisplayName + "!";
        Debug.Log(LastCombatMessage);
        Shot?.Invoke();
        target.TakeDamage(attackDamage);
    }

    // can we shoot this object right now? (in range and we can see it)
    public bool CanShootObject(Destructible target)
    {
        if (target == null || !target.IsTargetable) return false;
        if (Gridman.Distance(GridPos, target.MainTile) > attackRange) return false;
        return Gridman.Instance.HasClearLine(EyePosition, target.AimPoint, target.transform);
    }

    // ---- Moving ----
    public IEnumerator MoveAlong(List<Vector2Int> path)
    {
        IsWalking = true;
        for (int i = 0; i < path.Count; i++)
        {
            Vector2Int step = path[i];

            // a low wall in the way, with somewhere to land beyond it? Hop over it in one go.
            if (Gridman.Instance.IsLowWall(step) && i + 1 < path.Count)
            {
                Vector2Int landing = path[i + 1];
                yield return StartCoroutine(VaultOver(step, landing));

                Gridman.Instance.MoveOccupant(this, GridPos, landing);
                GridPos = landing;
                i++;   // we've already landed on the next tile, so skip it
                continue;
            }

            // normal walking, one tile at a time
            Vector3 targetPosition = Gridman.Instance.GetStandPosition(step, halfHeight);
            FaceTowards(targetPosition);
            while ((transform.position - targetPosition).sqrMagnitude > 0.0001f)
            {
                transform.position = Vector3.MoveTowards(transform.position, targetPosition, moveSpeed * Time.deltaTime);
                yield return null;
            }
            Gridman.Instance.MoveOccupant(this, GridPos, step);
            GridPos = step;
        }
        IsWalking = false;
        FaceCover();
    }

    // jumps in an arc from where we are, over the wall, onto the landing tile
    IEnumerator VaultOver(Vector2Int wallTile, Vector2Int landing)
    {
        Vector3 start = transform.position;
        Vector3 end = Gridman.Instance.GetStandPosition(landing, halfHeight);
        FaceTowards(end);
        Vaulted?.Invoke();

        // the highest point of the jump: high enough for our feet to clear the wall
        float apex = Gridman.Instance.GetWallTop(wallTile) + halfHeight + vaultClearance;
        float middleHeight = (start.y + end.y) * 0.5f;
        float lift = Mathf.Max(apex - middleHeight, 0.2f);

        float duration = Vector3.Distance(start, end) / moveSpeed * vaultTimeMultiplier;
        float t = 0f;

        while (t < 1f)
        {
            t = Mathf.Min(t + Time.deltaTime / Mathf.Max(duration, 0.01f), 1f);
            Vector3 position = Vector3.Lerp(start, end, t);   // slide along in a straight line...
            position.y += lift * 4f * t * (1f - t);            // ...with a curved hop on top
            transform.position = position;
            yield return null;
        }
    }

    // NEW: when standing next to cover, turn to face it (the side closest to the enemy),
    // like ducking behind it. Does nothing out in the open.
    public void FaceCover()
    {
        Gridman grid = Gridman.Instance;
        if (grid == null || !grid.IsCover(GridPos)) return;

        Vector2Int enemyDirection = DirectionToNearestEnemy();
        Vector2Int[] dirs = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };

        Vector2Int bestDir = Vector2Int.zero;
        int bestScore = int.MinValue;
        foreach (Vector2Int dir in dirs)
        {
            TileType next = grid.GetTile(GridPos + dir);
            if (next != TileType.LowWall && next != TileType.Blocked) continue;   // no wall on this side

            int score = dir.x * enemyDirection.x + dir.y * enemyDirection.y;   // higher = more towards the enemy
            if (score > bestScore) { bestScore = score; bestDir = dir; }
        }

        if (bestDir != Vector2Int.zero)
            FaceTowards(grid.GridToWorld(GridPos + bestDir));
    }

    // roughly which way the nearest enemy is, as a grid direction
    Vector2Int DirectionToNearestEnemy()
    {
        Unit nearest = null;
        int bestDistance = int.MaxValue;

        if (GameManager.Instance != null)
        {
            if (team == Team.Player)
            {
                foreach (Alien alien in GameManager.Instance.Aliens)
                {
                    if (alien == null || !alien.IsAlive) continue;
                    int distance = Gridman.Distance(GridPos, alien.GridPos);
                    if (distance < bestDistance) { bestDistance = distance; nearest = alien; }
                }
            }
            else
            {
                foreach (Unit soldier in GameManager.Instance.PlayerUnits)
                {
                    if (soldier == null || !soldier.IsAlive) continue;
                    int distance = Gridman.Distance(GridPos, soldier.GridPos);
                    if (distance < bestDistance) { bestDistance = distance; nearest = soldier; }
                }
            }
        }

        return nearest != null ? nearest.GridPos - GridPos : Vector2Int.zero;
    }

    // turns the unit to face where it's going (only around the vertical axis)
    protected void FaceTowards(Vector3 worldPoint)
    {
        Vector3 flat = worldPoint - transform.position;
        flat.y = 0f;
        if (flat.sqrMagnitude > 0.0001f)
            transform.rotation = Quaternion.LookRotation(flat);
    }
}