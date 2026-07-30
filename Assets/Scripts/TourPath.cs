using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Holds an ordered set of waypoints (its children) and evaluates a smooth
/// closed Catmull-Rom spline through them for the automatic tour camera.
/// </summary>
public class TourPath : MonoBehaviour
{
    public bool loop = true;

    readonly List<Vector3> points = new List<Vector3>();
    float cachedLength = -1f;

    void Awake()
    {
        Refresh();
    }

    public void Refresh()
    {
        points.Clear();
        foreach (Transform child in transform)
            points.Add(child.position);
        cachedLength = -1f;
    }

    public int Count { get { return points.Count; } }

    public float Length
    {
        get
        {
            if (cachedLength < 0f)
            {
                cachedLength = 0f;
                const int samples = 400;
                Vector3 prev = Evaluate(0f);
                for (int i = 1; i <= samples; i++)
                {
                    Vector3 p = Evaluate(i / (float)samples);
                    cachedLength += Vector3.Distance(prev, p);
                    prev = p;
                }
            }
            return cachedLength;
        }
    }

    public Vector3 Evaluate(float t)
    {
        if (points.Count == 0) return transform.position;
        if (points.Count == 1) return points[0];

        int n = points.Count;
        float span = loop ? n : n - 1;
        float ft = Mathf.Repeat(t, 1f) * span;
        int i = Mathf.Min(Mathf.FloorToInt(ft), Mathf.CeilToInt(span) - 1);
        float u = ft - i;

        Vector3 p0 = GetPoint(i - 1);
        Vector3 p1 = GetPoint(i);
        Vector3 p2 = GetPoint(i + 1);
        Vector3 p3 = GetPoint(i + 2);
        return CatmullRom(p0, p1, p2, p3, u);
    }

    Vector3 GetPoint(int i)
    {
        int n = points.Count;
        if (loop) return points[((i % n) + n) % n];
        return points[Mathf.Clamp(i, 0, n - 1)];
    }

    static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        float t2 = t * t;
        float t3 = t2 * t;
        return 0.5f * ((2f * p1)
            + (-p0 + p2) * t
            + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2
            + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
    }

    void OnDrawGizmos()
    {
        Refresh();
        if (points.Count < 2) return;
        Gizmos.color = new Color(1f, 0.7f, 0.1f, 0.9f);
        Vector3 prev = Evaluate(0f);
        const int samples = 120;
        for (int i = 1; i <= samples; i++)
        {
            Vector3 p = Evaluate(i / (float)samples);
            Gizmos.DrawLine(prev, p);
            prev = p;
        }
        Gizmos.color = Color.red;
        foreach (var p in points)
            Gizmos.DrawSphere(p, 0.4f);
    }
}
