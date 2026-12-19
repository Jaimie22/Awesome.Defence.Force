using UnityEngine;

// ============================================================================
// UnitBody
// ----------------------------------------------------------------------------
// Fits a character model onto a unit automatically, so you don't have to
// line things up by hand. Put it on the unit (the object with the Soldier /
// Grunt / BadMan script), with the model as a CHILD underneath.
//
// It will:
//  - scale the model to a set height (optional)
//  - put the model's feet exactly at the unit's base, centred
//  - size the Capsule Collider to wrap the model (that's what you click on)
//  - hide the old capsule mesh
//  - set the unit's Eye Height to match the model
//
// It runs when you press Play. To see the result while editing, right-click
// the component header and choose "Fit To Model".
// ============================================================================
[DisallowMultipleComponent]
public class UnitBody : MonoBehaviour
{
    [Tooltip("The character model (a child object). Found automatically if left empty.")]
    public Transform model;

    [Header("Size")]
    [Tooltip("How tall the model should be in metres. 0 = keep its imported size. About 1.8 for heroes.")]
    [Min(0f)] public float targetHeight = 1.8f;

    [Header("Feet")]
    [Tooltip("Fine-tune: moves the model up (+) or down (-) after fitting, in metres. Use small steps like -0.02.")]
    public float feetOffset = 0f;

    [Header("Facing")]
    [Tooltip("Turns the model around its vertical axis. Use 180 if it walks backwards.")]
    public float modelYRotation = 0f;

    [Header("What To Fit")]
    public bool fitCollider = true;
    public bool hideOwnMesh = true;
    public bool setEyeHeight = true;

    [Tooltip("Eye Height as a share of the model's height (0.9 = 90%, about eye level).")]
    [Range(0.5f, 1f)] public float eyeHeightShare = 0.9f;

    [Tooltip("Fit everything automatically when you press Play.")]
    public bool fitOnPlay = true;

    void Awake()
    {
        if (fitOnPlay) Fit();
    }

    // right-click the component header > Fit To Model
    [ContextMenu("Fit To Model")]
    public void Fit()
    {
        if (model == null) model = FindModel();
        if (model == null)
        {
            Debug.LogWarning("UnitBody on '" + name + "': no model found. Drag the character in as a child of this object.", this);
            return;
        }

        if (transform.lossyScale != Vector3.one)
            Debug.LogWarning("UnitBody on '" + name + "': this object is scaled " + transform.lossyScale +
                             ". Set its Scale to 1,1,1 and use Target Height instead.", this);

        CapsuleCollider capsule = GetComponent<CapsuleCollider>();
        Unit unit = GetComponent<Unit>();

#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            UnityEditor.Undo.RecordObject(model, "Fit To Model");
            if (capsule != null) UnityEditor.Undo.RecordObject(capsule, "Fit To Model");
            if (unit != null) UnityEditor.Undo.RecordObject(unit, "Fit To Model");
        }
#endif

        // ---- hide the old capsule ----
        MeshRenderer ownMesh = GetComponent<MeshRenderer>();
        if (hideOwnMesh && ownMesh != null) ownMesh.enabled = false;

        // ---- facing ----
        Vector3 euler = model.localEulerAngles;
        model.localRotation = Quaternion.Euler(euler.x, modelYRotation, euler.z);

        // ---- size ----
        if (!TryGetModelBounds(out Bounds bounds)) return;
        if (targetHeight > 0f && bounds.size.y > 0.001f)
        {
            model.localScale *= targetHeight / bounds.size.y;
            TryGetModelBounds(out bounds);
        }

        // ---- feet on the base, centred ----
        Vector3 offset = new Vector3(bounds.center.x - transform.position.x,
                                     bounds.min.y - transform.position.y,
                                     bounds.center.z - transform.position.z);
        model.position -= offset;
        model.position += Vector3.up * feetOffset;   // your manual nudge
        TryGetModelBounds(out bounds);

        float height = bounds.size.y;

        // ---- collider ----
        if (fitCollider)
        {
            if (capsule == null)
            {
#if UNITY_EDITOR
                if (!Application.isPlaying) capsule = UnityEditor.Undo.AddComponent<CapsuleCollider>(gameObject);
                else
#endif
                capsule = gameObject.AddComponent<CapsuleCollider>();
            }

            float radius = Mathf.Clamp(Mathf.Max(bounds.extents.x, bounds.extents.z) * 0.8f, 0.2f, 0.5f);
            capsule.direction = 1;   // standing up (Y axis)
            capsule.height = Mathf.Max(height, radius * 2f);
            capsule.radius = radius;
            capsule.center = new Vector3(0f, capsule.height * 0.5f, 0f);
        }

        // ---- eye height (must stay above vault height so they can shoot over low walls) ----
        if (setEyeHeight && unit != null)
        {
            float vaultHeight = Gridman.Instance != null ? Gridman.Instance.vaultHeight : 1.2f;
            unit.eyeHeight = Mathf.Max(height * eyeHeightShare, vaultHeight + 0.15f);
        }

        Debug.Log("UnitBody: fitted '" + name + "' (height " + height.ToString("F2") + " m).", this);
    }

    // bakes the character's current pose into a mesh and measures exactly where its vertices are
    static bool TryMeasureSkinnedMesh(SkinnedMeshRenderer skinned, out Bounds bounds)
    {
        bounds = new Bounds();
        if (skinned.sharedMesh == null) return false;

        Mesh baked = new Mesh();
        skinned.BakeMesh(baked);
        Vector3[] vertices = baked.vertices;
        bool found = false;

        foreach (Vector3 vertex in vertices)
        {
            Vector3 world = skinned.transform.TransformPoint(vertex);
            if (!found) { bounds = new Bounds(world, Vector3.zero); found = true; }
            else bounds.Encapsulate(world);
        }

        if (Application.isPlaying) Destroy(baked); else DestroyImmediate(baked);
        return found;
    }

    // the first child that has something visible on it
    Transform FindModel()
    {
        foreach (Transform child in transform)
            if (child.GetComponentInChildren<Renderer>() != null) return child;
        return null;
    }

    // a box around every visible mesh on the model (ignores particles, lines, trails)
    bool TryGetModelBounds(out Bounds bounds)
    {
        bounds = new Bounds();
        bool found = false;

        foreach (Renderer meshRenderer in model.GetComponentsInChildren<Renderer>())
        {
            Bounds piece;

            if (meshRenderer is SkinnedMeshRenderer skinned)
            {
                // a rigged character's own box is often too big (it allows room for animation),
                // which makes the model float. So measure the actual mesh, vertex by vertex.
                if (!TryMeasureSkinnedMesh(skinned, out piece)) piece = skinned.bounds;
            }
            else if (meshRenderer is MeshRenderer)
            {
                piece = meshRenderer.bounds;
            }
            else continue;

            if (!found) { bounds = piece; found = true; }
            else bounds.Encapsulate(piece);
        }

        if (!found) Debug.LogWarning("UnitBody on '" + name + "': the model has no visible mesh.", this);
        return found;
    }
}