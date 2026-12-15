using System.Collections.Generic;
using UnityEngine;

// ============================================================================
// Destructible
// ----------------------------------------------------------------------------
// Put this on anything that can be broken: wooden crates, fences, barrels,
// fuel drums. It counts as cover until it breaks, then the grid updates
// straight away (the cover next to it disappears, the tile becomes walkable).
//
//  - Rockets and explosions damage it.
//  - Missed shots can chip it (set on each unit: "Miss Damages Cover Chance").
//  - Tick "Is Explosive" for barrels: it blows up when it breaks, hurting
//    everyone nearby (your squad too!) and setting off other barrels.
//  - Explosives can be clicked and shot directly. Tick "Can Be Shot" to allow
//    that on non-explosive things too.
//
// It needs a collider. If the model has none, also add a GridObject and use
// its "Add Missing Colliders".
// ============================================================================
[DisallowMultipleComponent]
public class Destructible : MonoBehaviour
{
    // every unbroken destructible in the level (so we don't have to search the scene)
    public static readonly List<Destructible> All = new List<Destructible>();

    [Header("Toughness")]
    [Tooltip("How many points of damage it takes to break.")]
    [Min(1)] public int maxHealth = 2;

    [Tooltip("Can the player click it to shoot it? Explosives can always be shot.")]
    public bool canBeShot = false;

    [Header("Breaking")]
    [Tooltip("Particle effect spawned when it breaks (splinters, dust). Optional.")]
    public GameObject breakEffect;

    [Tooltip("Sound played when it breaks. Optional.")]
    public AudioClip breakSound;

    [Header("Explosive")]
    [Tooltip("Ticked = it explodes when it breaks (barrels, fuel drums, gas tanks).")]
    public bool isExplosive = false;

    [Tooltip("Damage dealt to every unit and destructible in the blast.")]
    [Min(0)] public int explosionDamage = 3;

    [Tooltip("Blast size in tiles.")]
    [Min(0)] public int explosionRadius = 2;

    [Tooltip("Explosion effect (fireball). Optional.")]
    public GameObject explosionEffect;

    [Tooltip("Explosion sound. Optional.")]
    public AudioClip explosionSound;

    [Tooltip("How long effects stay in the scene before being cleaned up (seconds).")]
    [Min(0.1f)] public float effectLifetime = 5f;

    public int Health { get; private set; }
    public bool IsBroken { get; private set; }
    public bool IsTargetable => !IsBroken && (isExplosive || canBeShot);
    public string DisplayName => name.Replace("(Clone)", "").Trim();

    void Awake() => Health = maxHealth;
    void OnEnable() { if (!All.Contains(this)) All.Add(this); }
    void OnDisable() => All.Remove(this);

    // ---- where it is ----

    // a box around all of its colliders
    public Bounds GetBounds()
    {
        Collider[] colliders = GetComponentsInChildren<Collider>();
        if (colliders.Length == 0) return new Bounds(transform.position, Vector3.one * 0.5f);

        Bounds bounds = colliders[0].bounds;
        for (int i = 1; i < colliders.Length; i++) bounds.Encapsulate(colliders[i].bounds);
        return bounds;
    }

    // the middle of the object (what you aim at)
    public Vector3 AimPoint => GetBounds().center;

    // the tile under its middle
    public Vector2Int MainTile => Gridman.Instance.WorldToGrid(GetBounds().center);

    // does it sit on this tile? (big things can cover several tiles)
    public bool CoversTile(Vector2Int tile)
    {
        Bounds bounds = GetBounds();
        float shrink = Gridman.Instance.cellSize * 0.1f;   // so touching the edge of a tile doesn't count
        Vector2Int min = Gridman.Instance.WorldToGrid(bounds.min + new Vector3(shrink, 0f, shrink));
        Vector2Int max = Gridman.Instance.WorldToGrid(bounds.max - new Vector3(shrink, 0f, shrink));
        return tile.x >= min.x && tile.x <= max.x && tile.y >= min.y && tile.y <= max.y;
    }

    // ---- damage ----

    public void TakeDamage(int damage)
    {
        if (IsBroken || damage <= 0) return;

        Health -= damage;
        if (Health <= 0) Break();
    }

    public void Break()
    {
        if (IsBroken) return;
        IsBroken = true;

        Vector3 centre = AimPoint;

        if (breakEffect != null) Destroy(Instantiate(breakEffect, centre, Quaternion.identity), effectLifetime);
        if (breakSound != null) AudioSource.PlayClipAtPoint(breakSound, centre);

        // switch it off right now so the grid can't see it any more, then update the grid
        gameObject.SetActive(false);
        Gridman.Instance.Rescan();

        if (isExplosive)
        {
            Unit.LastCombatMessage += "  BOOM! The " + DisplayName + " explodes!";
            Explosion.Explode(centre, explosionRadius, explosionDamage, explosionEffect, explosionSound, effectLifetime);
        }
        else
        {
            Unit.LastCombatMessage += "  The " + DisplayName + " is destroyed!";
        }

        Destroy(gameObject);
    }

    // ---- helpers ----

    // finds a destructible that's protecting 'targetTile' from someone shooting from 'shooterTile'
    // (the cover on the side facing the shooter). Returns null if there isn't one.
    public static Destructible FindCoverFor(Vector2Int targetTile, Vector2Int shooterTile)
    {
        Vector2Int towardsShooter = shooterTile - targetTile;
        Vector2Int[] dirs = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };

        Destructible best = null;
        int bestScore = 0;

        foreach (Vector2Int dir in dirs)
        {
            int score = dir.x * towardsShooter.x + dir.y * towardsShooter.y;   // > 0 means this side faces the shooter
            if (score <= bestScore) continue;

            Vector2Int coverTile = targetTile + dir;
            foreach (Destructible destructible in All)
            {
                if (destructible == null || destructible.IsBroken) continue;
                if (!destructible.CoversTile(coverTile)) continue;

                best = destructible;
                bestScore = score;
                break;
            }
        }
        return best;
    }

    // shows its blast radius in the Scene view when selected
    void OnDrawGizmosSelected()
    {
        if (!isExplosive) return;
        Gizmos.color = new Color(1f, 0.4f, 0f, 0.8f);
        float cell = Gridman.Instance != null ? Gridman.Instance.cellSize : 1f;
        Gizmos.DrawWireSphere(transform.position, (explosionRadius + 0.5f) * cell);
    }
}
