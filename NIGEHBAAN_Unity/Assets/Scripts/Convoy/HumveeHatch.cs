using UnityEngine;

// Rear hatch of the lead Humvee. It is hinged at the bottom and folds down
// to become a ramp; an extension plate slides out so the ramp reaches the ground.
public class HumveeHatch : MonoBehaviour
{
    public Transform hatch;            // hinge pivot (rotates around local X)
    public Transform rampExtension;    // child plate of the hatch that slides out
    public float openAngle = -128f;
    public float openSeconds = 1.4f;
    public bool open;

    float t;
    Vector3 extClosed;

    void Start()
    {
        extClosed = rampExtension.localPosition;
    }

    void Update()
    {
        t = Mathf.MoveTowards(t, open ? 1f : 0f, Time.deltaTime / openSeconds);
        float swing = Mathf.SmoothStep(0, 1, Mathf.Clamp01(t * 1.4f));
        float slide = Mathf.SmoothStep(0, 1, Mathf.Clamp01(t * 1.4f - 0.4f));
        hatch.localRotation = Quaternion.Euler(openAngle * swing, 0, 0);
        rampExtension.localPosition = extClosed + Vector3.up * 0.8f * slide;
    }

    public bool FullyOpen { get { return t >= 1f; } }

    // where a robot starts (inside the bay) and where the ramp touches the ground
    public Vector3 BayPoint { get { return transform.TransformPoint(new Vector3(0, 1.3f, -1.7f)); } }
    public Vector3 RampEnd { get { return hatch.TransformPoint(new Vector3(0, 1.75f, 0)); } }
}
