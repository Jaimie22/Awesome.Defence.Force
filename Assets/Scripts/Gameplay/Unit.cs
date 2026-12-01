using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum Team { Player, Alien }

/// Base for every unit (soldiers and aliens). Holds health, action points and movement.
public abstract class Unit : MonoBehaviour
{
    [Header("Stats")]
    public Team team;
    public int maxHealth = 10;
    public int moveRange = 5;
    public int attackRange = 6;
    public int attackDamage = 3;
    public float moveSpeed = 6f;

    [Header("Action Points")]
    public int maxActionPoints = 5;

    // everything that decides whether a shot hits
    [Header("Shooting")]
    [Tooltip("Base chance to hit (out of 100), before cover and distance are counted.")]
    [Range(0, 100)] public int aim = 75;

    // NEW: two levels of cover, like XCOM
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

    // NEW: where the unit "looks" from. Keep it higher than the grid's Vault Height,
    // so units can see and shoot over low walls.
    [Tooltip("How high above the ground the unit sees from. Keep it above the grid's Vault Height so units can shoot over low walls.")]
    [Min(0f)] public float eyeHeight = 1.6f;

    // NEW: vaulting animation
    [Header("Vaulting")]
    [Tooltip("How far above the wall the unit's feet clear it when vaulting.")]
    [Min(0f)] public float vaultClearance = 0.1f;

    [Tooltip("How much slower a vault is than normal walking. 1 = same speed.")]
    [Min(0.1f)] public float vaultTimeMultiplier = 1.3f;

    // the last thing that happened in combat. GameUI shows this on screen.
    public static string LastCombatMessage { get; protected set; } = "";

    public int Health { get; protected set; }
    public int CurrentActionPoints { get; protected set; }
    public Vector2Int GridPos { get; protected set; }
    public bool IsAlive => Health > 0;

    // a tidy name for messages ("BadMan" instead of "BadMan(Clone)")
    public string DisplayName => name.Replace("(Clone)", "").Trim();

    // NEW: the point the unit sees and shoots from
    public Vector3 EyePosition => Gridman.Instance.GetStandPosition(GridPos, 0f) + Vector3.up * eyeHeight;

    private float halfHeight;

    public void Spawn(Vector2Int startTile)
    {
        Health = maxHealth;
        CurrentActionPoints = maxActionPoints;
        GridPos = startTile;
        halfHeight = GetHalfHeight();
        transform.position = Gridman.Instance.GetStandPosition(startTile, halfHeight);
        Gridman.Instance.Register(this);
        GameManager.Instance.RegisterUnit(this);
    }

    // works out how tall the unit is so it stands on the tile instead of sinking into it
    float GetHalfHeight()
    {
        Collider unitCollider = GetComponent<Collider>();
        if (unitCollider != null) return unitCollider.bounds.extents.y;

        Renderer unitRenderer = GetComponent<Renderer>();
        if (unitRenderer != null) return unitRenderer.bounds.extents.y;

        return 0.5f;
    }

    // Action points this will need to be reworked to lower ap to 2 and let all movement in range cost 1 and ablitys cost 1
    public virtual void StartTurn() => RestoreActionPoints();

    public bool CanSpendActionPoints(int amount) => amount >= 0 && CurrentActionPoints >= amount;

    public bool SpendActionPoints(int amount)
    {
        if (!CanSpendActionPoints(amount)) return false;

        CurrentActionPoints -= amount;
        Debug.Log(name + " AP remaining: " + CurrentActionPoints);
        return true;
    }

    public void RestoreActionPoints() => CurrentActionPoints = maxActionPoints;

    // Health this will be reworked
    public virtual void TakeDamage(int damage)
    {
        Health = Mathf.Max(Health - damage, 0);
        Debug.Log(name + " took " + damage + " damage! Health: " + Health);

        if (Health <= 0) Die();
    }

    protected virtual void Die()
    {
        Debug.Log(name + " has died!");
        Gridman.Instance.Unregister(this);
        GameManager.Instance.UnregisterUnit(this);
        Destroy(gameObject);
    }

    // Attacking  moving 
    public bool InAttackRange(Unit other) =>
        Gridman.Distance(GridPos, other.GridPos) <= attackRange;

    // the old guaranteed hit, kept in case anything still needs it
    public virtual void Attack(Unit target) => target.TakeDamage(attackDamage);

    // is there a wall or house between us and the target?
    // NEW: checks from eye height, so low walls (below eye level) don't block the view
    public bool HasLineOfSight(Unit target)
    {
        if (target == null) return false;
        return !Physics.Linecast(EyePosition, target.EyePosition,
                                 Gridman.Instance.wallMask, QueryTriggerInteraction.Ignore);
    }

    // can we take a shot at this target right now? (alive, in range, and we can see it)
    public bool CanShoot(Unit target) =>
        target != null && target.IsAlive && InAttackRange(target) && HasLineOfSight(target);

    // works out the chance (out of 100) of hitting the target
    public int HitChance(Unit target)
    {
        int distance = Gridman.Distance(GridPos, target.GridPos);
        int chance = aim;

        // NEW: harder to hit someone in cover, and much harder in full cover
        CoverLevel cover = Gridman.Instance.GetCover(target.GridPos);
        if (cover == CoverLevel.Full) chance -= target.fullCoverDefence;
        else if (cover == CoverLevel.Half) chance -= target.halfCoverDefence;

        // easier up close, harder far away
        if (distance <= closeRange)
            chance += closeRangeBonus;
        else if (distance > optimalRange)
            chance -= (distance - optimalRange) * rangePenaltyPerTile;

        return Mathf.Clamp(chance, minHitChance, 100);
    }

    // take a shot. Rolls a number from 0 to 99, and if it's under the hit chance, it hits.
    // Returns true if it hit.
    public virtual bool Shoot(Unit target)
    {
        int chance = HitChance(target);
        bool hit = Random.Range(0, 100) < chance;

        if (hit)
        {
            LastCombatMessage = DisplayName + " shoots " + target.DisplayName + " (" + chance + "%) - HIT for " + attackDamage + "!";
            Debug.Log(LastCombatMessage);
            target.TakeDamage(attackDamage);
        }
        else
        {
            LastCombatMessage = DisplayName + " shoots " + target.DisplayName + " (" + chance + "%) - MISSED!";
            Debug.Log(LastCombatMessage);
        }

        return hit;
    }

    public IEnumerator MoveAlong(List<Vector2Int> path)
    {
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
            while ((transform.position - targetPosition).sqrMagnitude > 0.0001f)
            {
                transform.position = Vector3.MoveTowards(transform.position, targetPosition, moveSpeed * Time.deltaTime);
                yield return null;
            }
            Gridman.Instance.MoveOccupant(this, GridPos, step);
            GridPos = step;
        }
    }

    // NEW: jumps in an arc from where we are, over the wall, onto the landing tile
    IEnumerator VaultOver(Vector2Int wallTile, Vector2Int landing)
    {
        Vector3 start = transform.position;
        Vector3 end = Gridman.Instance.GetStandPosition(landing, halfHeight);

        // the highest point of the jump: high enough for our feet to clear the wall
        float apex = Gridman.Instance.GetWallTop(wallTile) + halfHeight + vaultClearance;
        float middleHeight = (start.y + end.y) * 0.5f;
        float lift = Mathf.Max(apex - middleHeight, 0.2f);

        // how long the jump takes
        float duration = Vector3.Distance(start, end) / moveSpeed * vaultTimeMultiplier;
        float t = 0f;

        while (t < 1f)
        {
            t = Mathf.Min(t + Time.deltaTime / Mathf.Max(duration, 0.01f), 1f);

            // slide along in a straight line...
            Vector3 position = Vector3.Lerp(start, end, t);

            // ...and add a curved bump on top (0 at the start and end, highest in the middle)
            position.y += lift * 4f * t * (1f - t);

            transform.position = position;
            yield return null;
        }
    }
}