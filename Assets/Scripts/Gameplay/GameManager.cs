using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum GameState { Setup, PlayerTurn, EnemyTurn, Victory, Defeat }

/// Runs the turns: player turn -> alien turn -> player turn ... until one side is wiped out.
/// NEW: waits a moment for every unit to spawn before the first turn,
/// can restart the level, and won't crash if a unit dies mid-turn.
public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    public GameState State { get; private set; } = GameState.Setup;
    public int TurnNumber { get; private set; }

    readonly List<Unit> playerUnits = new List<Unit>();
    readonly List<Alien> aliens = new List<Alien>();

    // read-only views so the alien AI can look at the lists without changing them
    public IReadOnlyList<Unit> PlayerUnits => playerUnits;
    public IReadOnlyList<Alien> Aliens => aliens;

    [Tooltip("Pause (seconds) between each alien's go.")]
    public float delayBetweenEnemies = 0.5f;

    [Tooltip("Pause (seconds) before the first turn, so everything has spawned and the camera has settled.")]
    public float startDelay = 0.5f;

    void Awake()
    {
        Instance = this;
        Unit.LastCombatMessage = "";   // clear any message left over from a restart
    }

    IEnumerator Start()
    {
        // give every unit a chance to put itself on the grid first
        yield return null;
        yield return new WaitForSeconds(startDelay);

        if (playerUnits.Count == 0) Debug.LogWarning("GameManager: no soldiers in the level!");
        if (aliens.Count == 0) Debug.LogWarning("GameManager: no aliens in the level!");

        StartPlayerTurn();
    }

    public void RegisterUnit(Unit unit)
    {
        if (unit is Alien alien) { if (!aliens.Contains(alien)) aliens.Add(alien); }
        else if (!playerUnits.Contains(unit)) playerUnits.Add(unit);
    }

    public void UnregisterUnit(Unit unit)
    {
        if (unit is Alien alien) aliens.Remove(alien); else playerUnits.Remove(unit);
        CheckWinLose();
    }

    public void StartPlayerTurn()
    {
        if (State == GameState.Victory || State == GameState.Defeat) return;

        TurnNumber++;
        State = GameState.PlayerTurn;
        foreach (Unit unit in playerUnits) unit.StartTurn();   // everyone gets their AP back

        // make sure someone is selected
        if (Soldier.Selected == null) Soldier.SelectNext();
        else Soldier.Selected.RefreshHighlights();
    }

    public void EndPlayerTurn()
    {
        if (State != GameState.PlayerTurn) return;
        Gridman.Instance.ClearHighlights();
        StartCoroutine(RunEnemyTurn());
    }

    IEnumerator RunEnemyTurn()
    {
        State = GameState.EnemyTurn;

        foreach (Alien alien in new List<Alien>(aliens))
        {
            if (alien == null || !alien.IsAlive) continue;
            yield return StartCoroutine(alien.TakeTurn());
            if (State == GameState.Defeat || State == GameState.Victory) yield break;
            yield return new WaitForSeconds(delayBetweenEnemies);
        }

        StartPlayerTurn();
    }

    void CheckWinLose()
    {
        if (State == GameState.Setup || State == GameState.Victory || State == GameState.Defeat) return;

        if (aliens.Count == 0)
        {
            State = GameState.Victory;
            Gridman.Instance.ClearHighlights();
        }
        else if (playerUnits.Count == 0)
        {
            State = GameState.Defeat;
            Gridman.Instance.ClearHighlights();
        }
    }

    // reloads the level from the start (the scene must be in File > Build Profiles > Scene List)
    public void RestartLevel()
    {
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}