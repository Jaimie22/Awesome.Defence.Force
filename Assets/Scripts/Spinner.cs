using UnityEngine;


public class Spinner : MonoBehaviour
{
    // The choices for what to spin around.
    // (Auto is last so any older settings stay the same.)
    public enum Axis { X, Y, Z, Auto }


    [Header("Axis")]

    // OPTIONAL: drag in something that sits straight behind the hub (like the
    // tail vane). If this is filled in, it overrides Spin Axis below.
    [Tooltip("Drag in an object straight behind the hub (e.g. the tail vane). The axis points from the hub towards it.")]
    public Transform pointAxisAt;

    // When pointing at something, keep the axis flat (level with the ground).
    // Leave ticked for windmills and wind pumps.
    public bool keepAxisLevel = true;

    // Used when Point Axis At is empty. AUTO works it out from the blades'
    // shape. X, Y or Z force a particular axis.
    public Axis spinAxis = Axis.Auto;

    // Spin around the middle of the blades, rather than the object's pivot
    // point. Leave ticked unless you've set up your own pivot.
    public bool spinAroundMeshCentre = true;

    [Header("Spinning")]

    // How fast it spins, in degrees per second. 360 = one full turn a second.
    // Use a negative number to spin the other way.
    public float speed = 90f;

    // Starts each one at a random angle, so a row of windmills doesn't
    // all spin in perfect sync.
    public bool randomStartAngle = true;

    [Header("Wind Gusts (optional)")]

    // Tick to make the speed gently rise and fall, like real wind.
    public bool gusts = true;

    // How much the speed changes in a gust. 0.3 = up to 30% faster or slower.
    [Range(0f, 1f)] public float gustStrength = 0.3f;

    // How quickly the gusts come and go. Lower = slower, lazier changes.
    [Min(0.01f)] public float gustSpeed = 0.2f;


    float seed;            // random number so each one gets its own gusts
    Vector3 localAxis;     // the direction to spin around (in the object's own terms)
    Vector3 localCentre;   // the middle of the blades (in the object's own terms)


    void Start()
    {
        seed = Random.Range(0f, 1000f);

        // Work out the centre of the blades and which way they face.
        // This is done ONCE, before anything moves.
        Measure();

        // Turn to a random starting angle, if ticked.
        if (randomStartAngle)
            SpinBy(Random.Range(0f, 360f));
    }


    void Update()
    {
        float currentSpeed = speed;

        if (gusts)
        {
            // PerlinNoise gives a smooth, wandering number between 0 and 1.
            // We turn that into a multiplier like 0.7 to 1.3, so the speed
            // drifts up and down naturally rather than jumping about.
            float noise = Mathf.PerlinNoise(Time.time * gustSpeed, seed);
            currentSpeed *= 1f + (noise - 0.5f) * 2f * gustStrength;
        }

        // Time.deltaTime keeps the speed the same on fast and slow computers.
        SpinBy(currentSpeed * Time.deltaTime);
    }


    void SpinBy(float degrees)
    {
        // Convert our stored centre and axis into real positions in the world.
        Vector3 worldCentre = WorldCentre();
        Vector3 worldAxis = transform.TransformDirection(localAxis);

        transform.RotateAround(worldCentre, worldAxis, degrees);
    }

    // The middle of the blades, in the world.
    Vector3 WorldCentre() =>
        spinAroundMeshCentre ? transform.TransformPoint(localCentre) : transform.position;


    void Measure()
    {
        localCentre = Vector3.zero;
        localAxis = Vector3.forward;

        // Look at the blades' 3D model to find its middle and measure its size.
        MeshFilter meshFilter = GetComponent<MeshFilter>();
        bool hasMesh = meshFilter != null && meshFilter.sharedMesh != null;

        if (hasMesh)
            localCentre = meshFilter.sharedMesh.bounds.center;

        // --- Option 1: point the axis at an object (most reliable) ---
        if (pointAxisAt != null)
        {
            Vector3 direction = pointAxisAt.position - WorldCentre();
            if (keepAxisLevel) direction.y = 0f;   // keep it flat

            if (direction.sqrMagnitude > 0.0001f)
            {
                // Store the direction in the blades' own terms, so it stays
                // correct as they spin.
                localAxis = transform.InverseTransformDirection(direction.normalized);
                return;
            }
        }

        // --- Options 2 and 3: Auto, or a chosen axis ---
        switch (spinAxis)
        {
            case Axis.X: localAxis = Vector3.right; break;
            case Axis.Y: localAxis = Vector3.up; break;
            case Axis.Z: localAxis = Vector3.forward; break;

            case Axis.Auto:
                if (hasMesh)
                {
                    // The blades' box size in each direction. The SMALLEST one
                    // is the thin direction, which points through the hub.
                    Vector3 size = meshFilter.sharedMesh.bounds.size;

                    if (size.x <= size.y && size.x <= size.z) localAxis = Vector3.right;
                    else if (size.y <= size.x && size.y <= size.z) localAxis = Vector3.up;
                    else localAxis = Vector3.forward;
                }
                break;
        }
    }


    void OnDrawGizmosSelected()
    {
        if (!Application.isPlaying) Measure();

        Vector3 worldCentre = WorldCentre();
        Vector3 worldAxis = transform.TransformDirection(localAxis);

        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(worldCentre - worldAxis * 2f, worldCentre + worldAxis * 2f);
        Gizmos.DrawWireSphere(worldCentre, 0.15f);
    }
}