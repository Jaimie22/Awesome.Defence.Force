using UnityEngine;

/// Line from the selected soldier to whatever is under the mouse.
/// Tile: cyan if you can walk there, red if you can't.  Alien: orange if you can shoot it, red if you can't.
/// Barrels and other shootable objects: orange if you can shoot it, red if you can't.
/// Fills in HoverInfo (cover, move cost, hit chance) for the GameUI to show.
[RequireComponent(typeof(LineRenderer))]
public class TileTargetingLine : MonoBehaviour
{
    // what the mouse is over, in words. GameUI shows this.
    public static string HoverInfo = "";

    [Header("References")]
    [Tooltip("Leave empty to use whichever camera is tagged MainCamera.")]
    public Camera mainCamera;

    [Header("Line Settings")]
    public float lineHeight = 0.2f;
    public float lineWidth = 0.06f;

    public Color reachableColor = Color.cyan;
    public Color attackColor = new Color(1f, 0.5f, 0f);
    public Color unreachableColor = Color.red;
    public Color diveColor = new Color(0.7f, 0.3f, 1f);

    private LineRenderer lineRenderer;

    void Awake()
    {
        lineRenderer = GetComponent<LineRenderer>();
        lineRenderer.positionCount = 2;
        lineRenderer.useWorldSpace = true;
        lineRenderer.startWidth = lineWidth;
        lineRenderer.endWidth = lineWidth;
        lineRenderer.enabled = false;
        HoverInfo = "";
    }

    void Update()
    {
        Soldier soldier = Soldier.Selected;
        Camera cam = mainCamera != null ? mainCamera : Camera.main;

        if (cam == null || soldier == null || soldier.IsMoving ||
            GameManager.Instance.State != GameState.PlayerTurn)
        {
            Hide();
            return;
        }

        if (!Soldier.ClickRaycast(cam, out Soldier hoveredSoldier, out Alien hoveredAlien, out SquareTile3D hoveredTile, out Destructible hoveredObject))
        {
            Hide();
            return;
        }

        // hovering a barrel (or anything else you can shoot)
        if (hoveredObject != null)
        {
            bool canShoot = soldier.CanAttackObject(hoveredObject);
            DrawLine(soldier, hoveredObject.AimPoint, canShoot ? attackColor : unreachableColor);

            string objectInfo = hoveredObject.DisplayName + "  HP " + hoveredObject.Health + "/" + hoveredObject.maxHealth;
            if (hoveredObject.isExplosive) objectInfo += "  EXPLOSIVE!";
            objectInfo += "\n" + (canShoot ? "Click to shoot (always hits)" :
                          Gridman.Distance(soldier.GridPos, hoveredObject.MainTile) > soldier.attackRange ? "Out of range" :
                          !soldier.CanSpendActionPoints(soldier.attackActionPointCost) ? "Not enough AP" : "No line of sight");
            HoverInfo = objectInfo;
            return;
        }

        // hovering an alien: can we shoot it, and what are the odds?
        if (hoveredAlien != null)
        {
            bool canShoot = soldier.CanAttack(hoveredAlien);
            DrawLine(soldier, hoveredAlien.transform.position, canShoot ? attackColor : unreachableColor);

            string alienInfo = hoveredAlien.DisplayName + "  HP " + hoveredAlien.Health + "/" + hoveredAlien.maxHealth + "\n";
            if (!soldier.InAttackRange(hoveredAlien)) alienInfo += "Out of range";
            else if (!soldier.HasLineOfSight(hoveredAlien)) alienInfo += "No line of sight";
            else if (!soldier.CanSpendActionPoints(soldier.attackActionPointCost)) alienInfo += "Not enough AP";
            else alienInfo += "Hit chance: " + soldier.HitChance(hoveredAlien) + "%";
            HoverInfo = alienInfo;
            return;
        }

        // aiming a dive: only tiles matter
        if (soldier.IsAimingDive)
        {
            if (hoveredTile == null) { Hide(); return; }

            bool canDive = soldier.CanDiveTo(hoveredTile.gridPos);
            DrawLine(soldier, hoveredTile.transform.position, canDive ? diveColor : unreachableColor);

            string diveInfo = canDive
                ? "DIVE here: " + soldier.diveCost + " Bonus AP, +" + soldier.diveDefenceBonus + " defence"
                : "Can't dive there (straight lines only, up to " + soldier.diveRange + " tiles)";
            switch (Gridman.Instance.GetCover(hoveredTile.gridPos))
            {
                case CoverLevel.Full: diveInfo += "\nFULL COVER"; break;
                case CoverLevel.Half: diveInfo += "\nHalf cover"; break;
            }
            HoverInfo = diveInfo;
            return;
        }

        // hovering a tile: can we walk there, what does it cost, is it cover?
        if (hoveredTile != null)
        {
            int cost = soldier.MoveCost(hoveredTile.gridPos);
            DrawLine(soldier, hoveredTile.transform.position, cost >= 0 ? reachableColor : unreachableColor);

            string tileInfo = cost >= 0 ? "Move: " + cost + " AP" : "Can't reach";
            switch (Gridman.Instance.GetCover(hoveredTile.gridPos))
            {
                case CoverLevel.Full: tileInfo += "\nFULL COVER"; break;
                case CoverLevel.Half: tileInfo += "\nHalf cover"; break;
            }
            HoverInfo = tileInfo;
            return;
        }

        // hovering a soldier: show their stats
        if (hoveredSoldier != null)
        {
            lineRenderer.enabled = false;
            HoverInfo = hoveredSoldier.DisplayName + "  HP " + hoveredSoldier.Health + "/" + hoveredSoldier.maxHealth +
                        "  AP " + hoveredSoldier.CurrentActionPoints;
            return;
        }

        Hide();
    }

    void Hide()
    {
        lineRenderer.enabled = false;
        HoverInfo = "";
    }

    void DrawLine(Soldier soldier, Vector3 targetPosition, Color lineColor)
    {
        // both ends sit just above the ground under them
        Vector3 startPosition = Gridman.Instance.GridToWorld(soldier.GridPos);
        Vector3 endPosition = Gridman.Instance.GridToWorld(Gridman.Instance.WorldToGrid(targetPosition));

        float raise = Gridman.Instance.tileHeight * 0.5f + lineHeight;
        startPosition.y += raise;
        endPosition.y += raise;

        lineRenderer.SetPosition(0, startPosition);
        lineRenderer.SetPosition(1, endPosition);
        lineRenderer.startColor = lineColor;
        lineRenderer.endColor = lineColor;
        lineRenderer.enabled = true;
    }
}