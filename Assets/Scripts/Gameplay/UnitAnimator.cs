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
//    Shoot     (Trigger) - firing
//    Vault     (Trigger) - jumping a low wall
//    Hit       (Trigger) - took damage
//    Die       (Trigger) - killed
// ============================================================================
public class UnitAnimator : MonoBehaviour
{
    [Tooltip("The Animator on the model. Found automatically if left empty.")]
    public Animator animator;

    [Header("Parameter Names (must match the Animator Controller)")]
    public string movingBool = "IsMoving";
    public string shootTrigger = "Shoot";
    public string vaultTrigger = "Vault";
    public string hitTrigger = "Hit";
    public string dieTrigger = "Die";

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
            foreach (AnimatorControllerParameter parameter in animator.parameters)
                parameterNames.Add(parameter.name);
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
    }

    void OnDisable()
    {
        if (unit == null) return;
        unit.Shot -= OnShot;
        unit.Vaulted -= OnVaulted;
        unit.Hurt -= OnHurt;
        unit.Died -= OnDied;
    }

    void Update()
    {
        if (animator == null || unit == null) return;
        if (Has(movingBool)) animator.SetBool(movingBool, unit.IsWalking);
    }

    void OnShot() => Trigger(shootTrigger);
    void OnVaulted() => Trigger(vaultTrigger);
    void OnHurt() => Trigger(hitTrigger);
    void OnDied() => Trigger(dieTrigger);

    void Trigger(string parameter)
    {
        if (animator != null && Has(parameter)) animator.SetTrigger(parameter);
    }

    bool Has(string parameter) => !string.IsNullOrEmpty(parameter) && parameterNames.Contains(parameter);
}
