using System.Collections.Generic;
using UnityEngine;

// ============================================================================
// UnitAnimator
// ----------------------------------------------------------------------------
// Connects a unit (Soldier or Alien) to its model's Animator.
// Put it on the SAME object as the Soldier/Alien script. It finds the
// Animator on the model underneath automatically.
//
// It drives these Animator parameters (make them in your Animator Controller;
// any you leave out are simply skipped, so you can add animations bit by bit):
//    IsMoving  (Bool)    - walking
//    Crouch    (Bool)    - standing still in half cover (behind sandbags etc.)
//    Shoot     (Trigger) - firing
//    Vault     (Trigger) - jumping a low wall
//    Hit       (Trigger) - took damage
//    Dodge     (Trigger) - someone shot at us and missed
//    Dive      (Trigger) - did a dive roll
//    Die       (Trigger) - killed
// ============================================================================
public class UnitAnimator : MonoBehaviour
{
    [Tooltip("The Animator on the model. Found automatically if left empty.")]
    public Animator animator;

    [Header("Parameter Names (must match the Animator Controller)")]
    public string movingBool = "IsMoving";
    public string crouchBool = "Crouch";
    public string shootTrigger = "Shoot";
    public string vaultTrigger = "Vault";
    public string hitTrigger = "Hit";
    public string dieTrigger = "Die";
    public string dodgeTrigger = "Dodge";
    public string diveTrigger = "Dive";

    [Header("Crouching")]
    [Tooltip("Crouch in half cover (behind low walls and sandbags).")]
    public bool crouchInHalfCover = true;

    [Tooltip("Also crouch in full cover. XCOM keeps units standing against tall walls, so this is off by default.")]
    public bool crouchInFullCover = false;

    [Header("Debugging")]
    [Tooltip("Writes to the Console whenever the unit starts/stops moving, so you can check the script is talking to the Animator.")]
    public bool logChanges = false;

    bool lastMoving;

    Unit unit;
    readonly HashSet<string> parameterNames = new HashSet<string>();

    void Awake()
    {
        unit = GetComponent<Unit>();
        if (animator == null) animator = GetComponentInChildren<Animator>();

        if (animator != null)
        {
            // the grid moves the unit, not the animation, so turn root motion off
            animator.applyRootMotion = false;
            ReadParameters();
        }
        else
        {
            Debug.LogWarning("UnitAnimator on '" + name + "': no Animator found on the model.", this);
        }
    }

    void OnEnable()
    {
        if (unit == null) unit = GetComponent<Unit>();
        if (unit == null) return;
        unit.Shot += OnShot;
        unit.Vaulted += OnVaulted;
        unit.Hurt += OnHurt;
        unit.Died += OnDied;
        unit.Dodged += OnDodged;
        unit.Dived += OnDived;
    }

    void OnDisable()
    {
        if (unit == null) return;
        unit.Shot -= OnShot;
        unit.Vaulted -= OnVaulted;
        unit.Hurt -= OnHurt;
        unit.Died -= OnDied;
        unit.Dodged -= OnDodged;
        unit.Dived -= OnDived;
    }

    void Update()
    {
        if (animator == null || unit == null) return;

        if (logChanges && unit.IsWalking != lastMoving)
            Debug.Log("UnitAnimator: " + name + (unit.IsWalking ? " started" : " stopped") + " moving. " +
                      (Has(movingBool) ? "Sent to the Animator." : "BUT the Animator has no '" + movingBool + "' parameter!"), this);
        lastMoving = unit.IsWalking;

        if (Has(movingBool)) animator.SetBool(movingBool, unit.IsWalking);
        if (Has(crouchBool)) animator.SetBool(crouchBool, ShouldCrouch());
    }

    // crouch when standing still in the right kind of cover
    bool ShouldCrouch()
    {
        if (unit.IsBusy || !unit.IsAlive || Gridman.Instance == null) return false;

        CoverLevel cover = Gridman.Instance.GetCover(unit.GridPos);
        if (cover == CoverLevel.Half) return crouchInHalfCover;
        if (cover == CoverLevel.Full) return crouchInFullCover;
        return false;
    }

    void OnShot() => Trigger(shootTrigger);
    void OnVaulted() => Trigger(vaultTrigger);
    void OnHurt() => Trigger(hitTrigger);
    void OnDied() => Trigger(dieTrigger);
    void OnDodged() => Trigger(dodgeTrigger);
    void OnDived() => Trigger(diveTrigger);

    void Trigger(string parameter)
    {
        if (animator != null && Has(parameter)) animator.SetTrigger(parameter);
    }

    // remembers which parameters the Animator Controller has
    void ReadParameters()
    {
        parameterNames.Clear();
        if (animator == null || animator.runtimeAnimatorController == null) return;
        foreach (AnimatorControllerParameter parameter in animator.parameters)
            parameterNames.Add(parameter.name);
    }

    bool Has(string parameter)
    {
        if (string.IsNullOrEmpty(parameter) || animator == null) return false;

        // the Animator sometimes isn't ready when the game starts, so try again if we found nothing
        if (parameterNames.Count == 0) ReadParameters();
        return parameterNames.Contains(parameter);
    }
}