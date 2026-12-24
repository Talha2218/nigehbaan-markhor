using System.Collections.Generic;
using UnityEngine;

// The road through the valley, stored as a list of points.
// Anything that follows the road (the convoy) asks this script
// "where am I after travelling s metres?".
public class RoadPath : MonoBehaviour
{
    public List<Vector3> points = new List<Vector3>();

    float[] cumulative;   // distance from the start to each point

    public float Length
    {
        get { Prepare(); return cumulative.Length > 0 ? cumulative[cumulative.Length - 1] : 0f; }
    }

    void Prepare()
    {
        if (cumulative != null && cumulative.Length == points.Count) return;
        cumulative = new float[points.Count];
        for (int i = 1; i < points.Count; i++)
            cumulative[i] = cumulative[i - 1] + Vector3.Distance(points[i - 1], points[i]);
    }

    // Position on the road after travelling "s" metres from the start.
    public Vector3 PositionAt(float s)
    {
        Prepare();
        if (points.Count == 0) return transform.position;
        if (s <= 0) return points[0];
        for (int i = 1; i < points.Count; i++)
        {
            if (s <= cumulative[i])
            {
                float t = Mathf.InverseLerp(cumulative[i - 1], cumulative[i], s);
                return Vector3.Lerp(points[i - 1], points[i], t);
            }
        }
        return points[points.Count - 1];
    }

    // Draw the road line in the Scene view so it is easy to see.
    void OnDrawGizmos()
    {
        Gizmos.color = Color.yellow;
        for (int i = 1; i < points.Count; i++)
            Gizmos.DrawLine(points[i - 1] + Vector3.up * 0.3f, points[i] + Vector3.up * 0.3f);
    }
}
