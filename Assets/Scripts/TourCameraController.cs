using UnityEngine;

/// <summary>
/// Moves the camera smoothly along a TourPath spline (automatic fly-through).
/// Speed is expressed in metres per second so the UI slider feels natural.
/// </summary>
public class TourCameraController : MonoBehaviour
{
    public TourPath path;
    [Range(1f, 20f)] public float speed = 5f;
    [Tooltip("How far ahead (in metres) the camera looks along the path.")]
    public float lookAhead = 8f;
    public float rotationDamping = 2.5f;

    float distanceTravelled;

    public float NormalizedProgress
    {
        get { return path != null && path.Length > 0f ? Mathf.Repeat(distanceTravelled, path.Length) / path.Length : 0f; }
    }

    void OnEnable()
    {
        if (path == null) return;
        path.Refresh();
        // resume from the closest point on the path so mode switches feel seamless
        float best = float.MaxValue;
        float bestT = 0f;
        const int samples = 300;
        for (int i = 0; i <= samples; i++)
        {
            float t = i / (float)samples;
            float d = (path.Evaluate(t) - transform.position).sqrMagnitude;
            if (d < best) { best = d; bestT = t; }
        }
        distanceTravelled = bestT * path.Length;
        transform.position = path.Evaluate(bestT);
    }

    void Update()
    {
        if (path == null || path.Count < 2) return;

        distanceTravelled += speed * Time.deltaTime;
        float len = path.Length;
        float t = Mathf.Repeat(distanceTravelled, len) / len;
        float tAhead = Mathf.Repeat(distanceTravelled + lookAhead, len) / len;

        Vector3 pos = path.Evaluate(t);
        Vector3 ahead = path.Evaluate(tAhead);
        transform.position = pos;

        Vector3 dir = ahead - pos;
        if (dir.sqrMagnitude > 0.001f)
        {
            Quaternion target = Quaternion.LookRotation(dir.normalized, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, target, rotationDamping * Time.deltaTime);
        }
    }
}
