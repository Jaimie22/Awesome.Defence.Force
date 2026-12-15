using UnityEngine;

// ============================================================================
// HoverBob
// ----------------------------------------------------------------------------
// Makes something float: a gentle bob up and down, with an optional wobble.
// Put it on the MODEL (the child object), not on the unit itself, so the
// grid and the scripts never notice the movement. Great for the Hover Hippie,
// UFOs, drones, floating crates...
// ============================================================================
public class HoverBob : MonoBehaviour
{
    [Tooltip("How high above its starting spot it hovers (metres).")]
    public float hoverHeight = 0.5f;

    [Tooltip("How far up and down it bobs (metres).")]
    [Min(0f)] public float bobAmount = 0.15f;

    [Tooltip("Bobs per second.")]
    [Min(0f)] public float bobSpeed = 1.2f;

    [Tooltip("How far it tilts side to side (degrees). 0 = no wobble.")]
    [Min(0f)] public float wobbleAngle = 4f;

    [Tooltip("Wobbles per second.")]
    [Min(0f)] public float wobbleSpeed = 0.8f;

    Vector3 startLocalPosition;
    Quaternion startLocalRotation;
    float offset;   // so several hoverers don't all bob in perfect sync

    void Start()
    {
        startLocalPosition = transform.localPosition;
        startLocalRotation = transform.localRotation;
        offset = Random.Range(0f, 10f);
    }

    void Update()
    {
        float time = Time.time + offset;

        float bob = Mathf.Sin(time * bobSpeed * Mathf.PI * 2f) * bobAmount;
        transform.localPosition = startLocalPosition + Vector3.up * (hoverHeight + bob);

        float tiltX = Mathf.Sin(time * wobbleSpeed * Mathf.PI * 2f) * wobbleAngle;
        float tiltZ = Mathf.Cos(time * wobbleSpeed * 1.3f * Mathf.PI * 2f) * wobbleAngle;
        transform.localRotation = startLocalRotation * Quaternion.Euler(tiltX, 0f, tiltZ);
    }
}
