using UnityEngine;

/// <summary>
/// Slowly turns an object around the Y axis to face a target (e.g. an apparition that keeps watching the player).
/// </summary>
public class FaceTarget : MonoBehaviour
{
    [SerializeField] private Transform target;
    [SerializeField] private float turnSpeed = 90f;
    [Tooltip("Snap instantly when the object is enabled.")]
    [SerializeField] private bool snapOnEnable = true;

    private void OnEnable()
    {
        if (snapOnEnable) Turn(float.MaxValue);
    }

    private void Update() => Turn(turnSpeed * Time.deltaTime);

    private void Turn(float maxDegrees)
    {
        if (target == null) return;
        Vector3 dir = target.position - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) return;
        Quaternion goal = Quaternion.LookRotation(dir.normalized, Vector3.up);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, goal, maxDegrees);
    }
}
