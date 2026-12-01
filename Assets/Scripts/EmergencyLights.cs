using UnityEngine;


public class EmergencyLights : MonoBehaviour
{
    // The flashing styles you can pick from in the Inspector.
    public enum FlashPattern
    {
        Alternate,      // A, B, A, B...
        DoubleFlash,    // A-A, B-B (the classic emergency look)
        Together        // both groups flash on and off at the same time
    }

    [Header("Group A")]

    // The lights in group A. Click + to add more slots.
    public Light[] groupALights;

    // Objects that glow along with group A (can be left empty).
    public Renderer[] groupALenses;

    // The glow colour for group A's lenses.
    public Color groupAColour = Color.red;

    [Header("Group B")]

    // The lights in group B.
    public Light[] groupBLights;

    // Objects that glow along with group B (can be left empty).
    public Renderer[] groupBLenses;

    // The glow colour for group B's lenses.
    public Color groupBColour = Color.blue;

    [Header("Flashing")]

    // Pick the flash style from the dropdown.
    public FlashPattern pattern = FlashPattern.DoubleFlash;

    // How long one full round of the pattern takes, in seconds.
    // Smaller = faster flashing.
    [Min(0.05f)] public float cycleTime = 0.8f;

    // Untick to switch the lights off.
    public bool lightsOn = true;

    // Starts each vehicle at a random point in its pattern, so several
    // vehicles don't flash in perfect sync.
    public bool randomStart = true;

    [Header("Lens Glow")]

    // How brightly the lenses glow. Higher = brighter.
    [Min(0f)] public float lensGlow = 4f;

    // The name of the glow setting in the material.
    // URP = "_EmissionColor". HDRP = "_EmissiveColor".
    public string emissionProperty = "_EmissionColor";


    // Each pattern is a list of "slots". 1 = on, 0 = off.
    // The slots play in order, then loop round, over one Cycle Time.
    static readonly int[] alternateA = { 1, 0 };
    static readonly int[] alternateB = { 0, 1 };

    static readonly int[] doubleA = { 1, 0, 1, 0, 0, 0, 0, 0 };
    static readonly int[] doubleB = { 0, 0, 0, 0, 1, 0, 1, 0 };

    static readonly int[] togetherA = { 1, 0 };
    static readonly int[] togetherB = { 1, 0 };

    float timer;                     // keeps track of where we are in the pattern
    MaterialPropertyBlock block;     // lets us change one lens's glow only
    bool groupAIsOn, groupBIsOn;     // remembers the current state
    bool firstUpdate = true;         // makes sure everything gets set once at the start


    void Start()
    {
        block = new MaterialPropertyBlock();

        // Jump to a random point in the pattern, if ticked.
        if (randomStart) timer = Random.Range(0f, cycleTime);
    }

    void Update()
    {
        // Lights switched off? Make sure everything's dark and stop here.
        if (!lightsOn)
        {
            SetGroups(false, false);
            return;
        }

        // Pick the right pair of slot lists for the chosen pattern.
        int[] a, b;
        switch (pattern)
        {
            case FlashPattern.Alternate: a = alternateA; b = alternateB; break;
            case FlashPattern.Together: a = togetherA; b = togetherB; break;
            default: a = doubleA; b = doubleB; break;
        }

        // Move the timer on, looping it back round after each cycle.
        timer = (timer + Time.deltaTime) % cycleTime;

        // Work out which slot we're in right now.
        int slot = Mathf.FloorToInt(timer / cycleTime * a.Length) % a.Length;

        SetGroups(a[slot] == 1, b[slot] == 1);
    }

    //sets the two groups of lights and lenses on or off, if they need changing.
    void SetGroups(bool aOn, bool bOn)
    {
        if (firstUpdate || aOn != groupAIsOn)
        {
            SetGroup(groupALights, groupALenses, groupAColour, aOn);
            groupAIsOn = aOn;
        }

        if (firstUpdate || bOn != groupBIsOn)
        {
            SetGroup(groupBLights, groupBLenses, groupBColour, bOn);
            groupBIsOn = bOn;
        }

        firstUpdate = false;
    }

    // Switches a single group of lights and lenses on or off.
    void SetGroup(Light[] lights, Renderer[] lenses, Color colour, bool on)
    {
        // The lights themselves.
        if (lights != null)
            foreach (Light light in lights)
                if (light != null) light.enabled = on;

        // The glowing lenses.
        if (lenses != null)
        {
            Color glow = on ? colour * lensGlow : Color.black;
            foreach (Renderer lens in lenses)
            {
                if (lens == null) continue;
                lens.GetPropertyBlock(block);
                block.SetColor(emissionProperty, glow);
                lens.SetPropertyBlock(block);
            }
        }
    }

    //other scripts can call this to switch the lights on or off.
    public void SetLightsOn(bool on)
    {
        lightsOn = on;
    }
}
