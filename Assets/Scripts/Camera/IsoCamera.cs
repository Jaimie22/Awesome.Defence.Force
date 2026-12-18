using UnityEngine;

// ============================================================================
// IsoCamera  (the gameplay camera rig)
// ----------------------------------------------------------------------------
// Fixed angle, no zoom.
//  - W A S D (or arrow keys) : move around the map. Hold Shift to go faster.
//  - Q / E                   : rotate in steps
//  - Hold right mouse + drag : orbit
//  - F                       : jump back to the selected soldier
//  - The radar map can also move it (FocusOn)
// Movement follows the way the camera is facing, so W is always "up the screen".
// ============================================================================
public class IsoCamera : MonoBehaviour
{
    [Header("Parts")]
    // The camera (a child of this rig). Found automatically if left empty.
    public Camera cam;

    [Header("Position")]
    [Tooltip("Move the rig to the middle of the grid when the level starts.")]
    public bool centreOnGrid = true;

    [Header("Angle")]
    // How steeply the camera looks down. This never changes during play.
    [Range(10f, 89f)] public float pitch = 45f;

    // Which way the camera faces around the board when the game starts. 45 = diagonal iso view.
    public float startYaw = 45f;

    // Ticked = orthographic (flat, classic iso look). Unticked = perspective.
    public bool orthographic = true;

    [Header("Framing")]
    // Orthographic: how much of the board fits on screen (bigger = see more).
    // Perspective: how far the camera is from the rig (bigger = see more).
    [Min(0.1f)] public float viewSize = 12f;

    // In orthographic mode, how far back the camera sits. Just needs to be big
    // enough that nothing gets cut off; it doesn't change the framing.
    [Min(1f)] public float orthoDistance = 40f;

    [Header("Move: W A S D")]
    public bool allowMove = true;

    [Tooltip("How fast the camera moves (metres per second).")]
    [Min(0.1f)] public float moveSpeed = 12f;

    [Tooltip("Speed multiplier while holding Shift.")]
    [Min(1f)] public float fastMultiplier = 2.5f;

    [Tooltip("How smoothly the camera glides to a stop (higher = snappier).")]
    [Min(0.1f)] public float moveSmoothing = 10f;

    [Tooltip("Stop the camera wandering off the edge of the grid.")]
    public bool keepInsideGrid = true;

    [Tooltip("How far past the grid's edge the camera may go (metres).")]
    [Min(0f)] public float edgePadding = 3f;

    [Tooltip("Key that jumps the camera back to the selected soldier.")]
    public KeyCode focusKey = KeyCode.F;

    [Header("Orbit: Q / E Steps")]
    public bool allowStepRotate = true;
    [Range(5f, 180f)] public float rotateStep = 90f;

    [Header("Orbit: Right Mouse Drag")]
    public bool allowDragOrbit = true;
    [Min(0.01f)] public float dragSensitivity = 3f;

    [Header("Smoothing")]
    [Min(0.1f)] public float rotateSmoothing = 8f;

    float targetYaw, currentYaw;
    Vector3 targetPosition;   // where the rig is gliding to

    void Start()
    {
        if (cam == null) cam = GetComponentInChildren<Camera>();

        if (centreOnGrid && Gridman.Instance != null)
            transform.position = Gridman.Instance.Centre;

        targetPosition = transform.position;

        // make sure the far clipping plane is far enough that nothing gets cut off
        if (cam != null && cam.farClipPlane < orthoDistance * 3f)
            cam.farClipPlane = orthoDistance * 3f;

        targetYaw = currentYaw = startYaw;
        Apply();
    }

    void Update()
    {
        // ---- rotate ----
        if (allowStepRotate)
        {
            if (Input.GetKeyDown(KeyCode.Q)) targetYaw += rotateStep;
            if (Input.GetKeyDown(KeyCode.E)) targetYaw -= rotateStep;
        }

        if (allowDragOrbit && Input.GetMouseButton(1))
            targetYaw += Input.GetAxis("Mouse X") * dragSensitivity;

        currentYaw = Mathf.LerpAngle(currentYaw, targetYaw, rotateSmoothing * Time.deltaTime);

        // ---- move ----
        if (allowMove)
        {
            // which keys are held (-1, 0 or 1 on each axis)
            float right = 0f, forward = 0f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) right += 1f;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) right -= 1f;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) forward += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) forward -= 1f;

            if (right != 0f || forward != 0f)
            {
                // "forward" and "right" as the camera sees them, flat on the ground
                Quaternion facing = Quaternion.Euler(0f, currentYaw, 0f);
                Vector3 direction = facing * new Vector3(right, 0f, forward);
                if (direction.sqrMagnitude > 1f) direction.Normalize();   // diagonals aren't faster

                float speed = moveSpeed;
                if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) speed *= fastMultiplier;

                targetPosition += direction * speed * Time.deltaTime;
            }

            // F: jump to the selected soldier
            if (Input.GetKeyDown(focusKey) && Soldier.Selected != null)
                targetPosition = Soldier.Selected.transform.position;

            if (keepInsideGrid) targetPosition = ClampToGrid(targetPosition);

            transform.position = Vector3.Lerp(transform.position, targetPosition, moveSmoothing * Time.deltaTime);
        }

        Apply();
    }

    // NEW: glide the camera to look at a spot (used by the radar map)
    public void FocusOn(Vector3 worldPoint)
    {
        targetPosition = keepInsideGrid ? ClampToGrid(worldPoint) : worldPoint;
    }

    // keeps a point inside the grid (plus a little padding)
    Vector3 ClampToGrid(Vector3 point)
    {
        Gridman grid = Gridman.Instance;
        if (grid == null) return point;

        Vector3 centre = grid.Centre;
        float halfWidth = grid.width * grid.cellSize * 0.5f + edgePadding;
        float halfDepth = grid.height * grid.cellSize * 0.5f + edgePadding;

        point.x = Mathf.Clamp(point.x, centre.x - halfWidth, centre.x + halfWidth);
        point.z = Mathf.Clamp(point.z, centre.z - halfDepth, centre.z + halfDepth);
        point.y = centre.y;   // stay at ground level so the framing never changes
        return point;
    }

    void Apply()
    {
        if (cam == null) return;

        transform.rotation = Quaternion.Euler(0f, currentYaw, 0f);
        Quaternion tilt = Quaternion.Euler(pitch, 0f, 0f);
        cam.orthographic = orthographic;

        if (orthographic)
        {
            cam.orthographicSize = viewSize;
            cam.transform.localPosition = tilt * new Vector3(0f, 0f, -orthoDistance);
        }
        else
        {
            cam.transform.localPosition = tilt * new Vector3(0f, 0f, -viewSize);
        }

        cam.transform.localRotation = tilt;
    }

    void OnValidate()
    {
        if (cam == null) cam = GetComponentInChildren<Camera>();
        if (Application.isPlaying) return;

        targetYaw = currentYaw = startYaw;
        Apply();
    }
}