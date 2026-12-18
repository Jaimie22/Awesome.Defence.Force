using UnityEngine;

// ============================================================================
// HeroProfile
// ----------------------------------------------------------------------------
// The "who is this guy" info the HUD shows for a hero: role, portrait and
// special ability name. Put it on each hero (next to the Soldier script).
// Pure info - it doesn't change how the hero plays.
// ============================================================================
public class HeroProfile : MonoBehaviour
{
    [Tooltip("Shown under the name, e.g. COMMANDO, DEMOLITION, GUNNER, COMMS.")]
    public string role = "COMMANDO";

    [Tooltip("OPTIONAL. Portrait for the vitals card.")]
    public Sprite portrait;

    [Tooltip("The hero's special, e.g. ONE PUNCH, ROCKET LAUNCHER, NAGGING SUE.")]
    public string specialName = "ONE PUNCH";

    [Tooltip("OPTIONAL. A small icon for the special.")]
    public Sprite specialIcon;
}
