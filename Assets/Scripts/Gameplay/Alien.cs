using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// Base for every alien. On its turn it picks a soldier, moves to the best tile it can reach
/// (closer, and in cover if possible), then shoots whoever it has the best chance of hitting.
/// NEW: aliens now use their AP like soldiers do. They keep 1 AP back for the shot.
/// Use this for the Little Green Grunt and The Boomer (via the Grunt script).
public abstract class Alien : Unit
{
    [Header("Alien Brain")]
    [Tooltip("How much it wants to stand in cover. Keep small to just break ties, raise it to make aliens cover-hungry.")]
    public float coverBonus = 0.5f;

    [Tooltip("AP the alien keeps back so it can still shoot after moving.")]
    [Min(0)] public int shotCost = 1;

    [Tooltip("Pause (seconds) before and after an alien shoots, so the player can follow the action.")]
    public float shotDelay = 0.4f;

    protected override void Awake()
    {
        base.Awake();
        team = Team.Alien;
    }

    public IEnumerator TakeTurn()
    {
        StartTurn();

        Unit target = ChooseTarget();
        if (target == null) yield break;

        // move, keeping enough AP back for a shot
        int moveBudget = Mathf.Max(0, CurrentActionPoints - shotCost);
        Dictionary<Vector2Int, Vector2Int> parents;
        Dictionary<Vector2Int, int> reachable = Gridman.Instance.GetReachable(GridPos, moveBudget, out parents);

        Vector2Int bestTile = GridPos;
        float bestPriority = GetTilePriority(GridPos, target);

        foreach (var kvp in reachable)
        {
            float priority = GetTilePriority(kvp.Key, target);
            if (priority > bestPriority) { bestPriority = priority; bestTile = kvp.Key; }
        }

        if (bestTile != GridPos)
        {
            SpendActionPoints(reachable[bestTile]);
            List<Vector2Int> path = Gridman.Instance.BuildPath(parents, GridPos, bestTile);
            yield return StartCoroutine(MoveAlong(path));
        }

        // after moving, shoot whoever we've got the best chance of hitting (if anyone's in sight)
        Unit shotTarget = ChooseShotTarget();
        if (shotTarget != null && SpendActionPoints(shotCost))
        {
            FaceTowards(shotTarget.transform.position);
            yield return new WaitForSeconds(shotDelay);
            Shoot(shotTarget);
            yield return new WaitForSeconds(shotDelay);
        }
    }

    // who to walk towards: the nearest soldier
    protected virtual Unit ChooseTarget()
    {
        Unit best = null;
        int bestDist = int.MaxValue;
        foreach (Unit playerUnit in GameManager.Instance.PlayerUnits)
        {
            if (playerUnit == null || !playerUnit.IsAlive) continue;
            int distance = Gridman.Distance(GridPos, playerUnit.GridPos);
            if (distance < bestDist) { bestDist = distance; best = playerUnit; }
        }
        return best;
    }

    // who to shoot: the soldier we can see, in range, with the best chance to hit
    protected virtual Unit ChooseShotTarget()
    {
        Unit best = null;
        int bestChance = -1;
        foreach (Unit playerUnit in GameManager.Instance.PlayerUnits)
        {
            if (!CanShoot(playerUnit)) continue;

            int chance = HitChance(playerUnit);
            if (chance > bestChance) { bestChance = chance; best = playerUnit; }
        }
        return best;
    }

    // how good a tile is to stand on: closer to the target is better, cover is a bonus
    protected virtual float GetTilePriority(Vector2Int tile, Unit target)
    {
        float priority = -Gridman.Distance(tile, target.GridPos);
        priority += CoverScore(tile);
        return priority;
    }

    // full cover is worth twice as much as half cover
    protected float CoverScore(Vector2Int tile)
    {
        CoverLevel cover = Gridman.Instance.GetCover(tile);
        if (cover == CoverLevel.Full) return coverBonus * 2f;
        if (cover == CoverLevel.Half) return coverBonus;
        return 0f;
    }
}