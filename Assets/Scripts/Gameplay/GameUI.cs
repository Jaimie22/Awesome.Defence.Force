using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// The on-screen HUD. Every slot is optional: leave one empty and it's simply skipped.
/// Keys: Space = end turn, Tab = next soldier, G = tile colours on/off,
///       2 = dive roll (then click a purple tile), Escape = cancel.
public class GameUI : MonoBehaviour
{
    [Header("HUD Text")]
    [Tooltip("Shows the selected soldier's name, HP and AP.")]
    public TMP_Text actionPointsText;

    [Tooltip("Shows 'YOUR TURN' / 'ALIEN TURN' and the turn number.")]
    public TMP_Text statusText;

    [Tooltip("Shows what just happened, e.g. 'Grunt shoots Danger (40%) - MISSED!'")]
    public TMP_Text combatText;

    [Tooltip("Shows info about whatever the mouse is over: cover, move cost, hit chance.")]
    public TMP_Text hoverText;

    [Header("Buttons")]
    public Button endTurnButton;

    [Tooltip("Starts aiming a dive roll for the selected soldier.")]
    public Button diveButton;

    [Header("End Screens")]
    [Tooltip("A panel that appears when every alien is dead.")]
    public GameObject victoryPanel;

    [Tooltip("A panel that appears when the whole squad is dead.")]
    public GameObject defeatPanel;

    [Tooltip("Restart buttons (e.g. one on each end screen).")]
    public Button[] restartButtons;

    [Header("Keys")]
    public KeyCode endTurnKey = KeyCode.Space;
    public KeyCode nextSoldierKey = KeyCode.Tab;
    public KeyCode toggleTileColoursKey = KeyCode.G;
    public KeyCode diveKey = KeyCode.Alpha2;
    public KeyCode cancelKey = KeyCode.Escape;

    void Start()
    {
        if (endTurnButton != null)
            endTurnButton.onClick.AddListener(EndTurn);

        if (diveButton != null)
            diveButton.onClick.AddListener(ToggleDive);

        if (restartButtons != null)
            foreach (Button button in restartButtons)
                if (button != null) button.onClick.AddListener(() => GameManager.Instance.RestartLevel());

        if (victoryPanel != null) victoryPanel.SetActive(false);
        if (defeatPanel != null) defeatPanel.SetActive(false);
    }

    void Update()
    {
        GameManager game = GameManager.Instance;
        if (game == null) return;

        // ---- selected soldier ----
        Soldier soldier = Soldier.Selected;
        if (actionPointsText != null)
        {
            actionPointsText.text = soldier != null
                ? soldier.DisplayName + "   HP: " + soldier.Health + " / " + soldier.maxHealth +
                  "   AP: " + soldier.CurrentActionPoints + " / " + soldier.maxActionPoints +
                  "   Bonus AP: " + soldier.BonusActionPoints + " / " + soldier.maxBonusActionPoints +
                  (soldier.IsAimingDive ? "   [AIMING DIVE]" : "")
                : "No soldier selected";
        }

        // ---- whose turn ----
        if (statusText != null)
        {
            switch (game.State)
            {
                case GameState.Setup: statusText.text = "Get ready..."; break;
                case GameState.PlayerTurn: statusText.text = "YOUR TURN  (turn " + game.TurnNumber + ")"; break;
                case GameState.EnemyTurn: statusText.text = "ALIEN TURN"; break;
                case GameState.Victory: statusText.text = "VICTORY!"; break;
                case GameState.Defeat: statusText.text = "DEFEAT"; break;
            }
        }

        if (combatText != null)
            combatText.text = Unit.LastCombatMessage;

        if (hoverText != null)
            hoverText.text = game.State == GameState.PlayerTurn ? TileTargetingLine.HoverInfo : "";

        // the End Turn button only works on our turn
        if (endTurnButton != null)
            endTurnButton.interactable = game.State == GameState.PlayerTurn;

        // the Dive button only works if the selected soldier can dive right now
        if (diveButton != null)
            diveButton.interactable = soldier != null && (soldier.CanDive || soldier.IsAimingDive);

        // ---- end screens ----
        if (victoryPanel != null && game.State == GameState.Victory && !victoryPanel.activeSelf)
            victoryPanel.SetActive(true);
        if (defeatPanel != null && game.State == GameState.Defeat && !defeatPanel.activeSelf)
            defeatPanel.SetActive(true);

        // ---- keys ----
        if (Input.GetKeyDown(endTurnKey)) EndTurn();
        if (Input.GetKeyDown(nextSoldierKey) && game.State == GameState.PlayerTurn) Soldier.SelectNext();
        if (Input.GetKeyDown(diveKey)) ToggleDive();
        if (Input.GetKeyDown(cancelKey) && soldier != null) soldier.CancelDive();
        if (Input.GetKeyDown(toggleTileColoursKey))
        {
            SquareTile3D.ShowTypeColours = !SquareTile3D.ShowTypeColours;
            Gridman.Instance.RefreshTileColours();
        }
    }

    void ToggleDive()
    {
        if (GameManager.Instance.State != GameState.PlayerTurn) return;
        if (Soldier.Selected != null) Soldier.Selected.ToggleDiveAim();
    }

    void EndTurn()
    {
        if (GameManager.Instance.State != GameState.PlayerTurn) return;

        // the turn can't end while someone is still walking
        if (Soldier.Selected != null && Soldier.Selected.IsMoving)
            return;

        GameManager.Instance.EndPlayerTurn();
    }
}