using System.Collections.Generic;
using UnityEngine;

// A simulated roadside IED (from the MineGuard project).
// It does nothing by itself: the RouteScanner only measures the distance to it.
// When marked, a warning marker appears above it.
public class SimulatedIED : MonoBehaviour
{
    public static List<SimulatedIED> All = new List<SimulatedIED>();

    public GameObject marker;          // red marker shown after detection
    [HideInInspector] public bool marked;

    void OnEnable() { All.Add(this); }
    void OnDisable() { All.Remove(this); }

    void Start()
    {
        if (marker != null) marker.SetActive(false);
    }

    public void Mark()
    {
        marked = true;
        if (marker != null) marker.SetActive(true);
    }

    void Update()
    {
        // the marker light blinks
        if (marked && marker != null)
        {
            Transform light = marker.transform.Find("Blink");
            if (light != null) light.gameObject.SetActive(Mathf.Repeat(Time.time, 0.8f) < 0.4f);
        }
    }
}
