using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// ============================================================================
// Explosion  (not a component, nothing to add to the scene)
// ----------------------------------------------------------------------------
// One shared bit of code for every explosion in the game: barrels now,
// Danger's rockets later. Call:
//     Explosion.Explode(position, radiusInTiles, damage, effect, sound);
// It hurts every unit in range (both teams, cover doesn't help) and damages
// every destructible in range, which can set off a chain reaction.
// ============================================================================
public static class Explosion
{
    // short pause before nearby barrels go off, so chain reactions look like a chain
    public const float ChainDelay = 0.2f;

    public static void Explode(Vector3 position, int radiusTiles, int damage,
                               GameObject effect = null, AudioClip sound = null, float effectLifetime = 5f)
    {
        if (effect != null) Object.Destroy(Object.Instantiate(effect, position, Quaternion.identity), effectLifetime);
        if (sound != null) AudioSource.PlayClipAtPoint(sound, position);

        Gridman grid = Gridman.Instance;
        if (grid == null) return;
        Vector2Int centreTile = grid.WorldToGrid(position);

        // ---- units (copy the lists, because units get removed as they die) ----
        List<Unit> everyone = new List<Unit>();
        everyone.AddRange(GameManager.Instance.PlayerUnits);
        foreach (Alien alien in GameManager.Instance.Aliens) everyone.Add(alien);

        foreach (Unit unit in everyone)
        {
            if (unit == null || !unit.IsAlive) continue;
            if (!InBlast(centreTile, unit.GridPos, radiusTiles)) continue;

            Unit.LastCombatMessage += "  " + unit.DisplayName + " is caught in the blast (" + damage + ")!";
            unit.TakeDamage(damage);
        }

        // ---- other destructibles (with a little delay, for a satisfying chain reaction) ----
        foreach (Destructible destructible in new List<Destructible>(Destructible.All))
        {
            if (destructible == null || destructible.IsBroken) continue;
            if (!InBlast(centreTile, destructible.MainTile, radiusTiles)) continue;

            if (GameManager.Instance != null)
                GameManager.Instance.StartCoroutine(DamageLater(destructible, damage, ChainDelay));
            else
                destructible.TakeDamage(damage);
        }
    }

    // round-ish blast: tiles within the radius (counted from tile centres)
    static bool InBlast(Vector2Int centre, Vector2Int tile, int radius)
    {
        int dx = tile.x - centre.x, dy = tile.y - centre.y;
        return dx * dx + dy * dy <= (radius + 0.5f) * (radius + 0.5f);
    }

    static IEnumerator DamageLater(Destructible destructible, int damage, float delay)
    {
        yield return new WaitForSeconds(delay);
        if (destructible != null && !destructible.IsBroken) destructible.TakeDamage(damage);
    }
}
