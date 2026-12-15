using UnityEngine;

/// The sniper brain (use it for the Hover Hippie): picks on the weakest soldier
/// and tries to stay at its Preferred Distance instead of charging in.
/// NEW: no more hidden stat overrides. Set HP, AP, range etc. in the Inspector.
public class BadMan : Alien
{
    [Tooltip("How many tiles away it likes to stay from its target. Keep it at or below Attack Range so it can still shoot.")]
    [Min(1)] public int preferredDistance = 6;

    // goes for the soldier with the least health
    protected override Unit ChooseTarget()
    {
        Unit weakest = null;
        foreach (Unit playerUnit in GameManager.Instance.PlayerUnits)
        {
            if (playerUnit == null || !playerUnit.IsAlive) continue;
            if (weakest == null || playerUnit.Health < weakest.Health) weakest = playerUnit;
        }
        return weakest;
    }

    // the best tile is the one closest to Preferred Distance from the target, ideally in cover
    protected override float GetTilePriority(Vector2Int tile, Unit target)
    {
        float priority = -Mathf.Abs(Gridman.Distance(tile, target.GridPos) - preferredDistance);
        priority += CoverScore(tile);
        return priority;
    }

    // sets sensible defaults when you first add the component
    void Reset()
    {
        coverBonus = 2f;
        attackRange = 7;
    }
}