using UnityEngine;

// Simple procedural poses for the low-poly people (soldiers and terrorists).
// Each leg = thigh pivot -> knee pivot. We blend between three poses:
//   standing, running (legs swing), kneeling (one knee on the ground).
public class HumanRig : MonoBehaviour
{
    public Transform hips;                 // upper body pivot (moves down when kneeling)
    public Transform thighL, thighR, kneeL, kneeR;
    public Transform head;
    public float hipHeight = 0.92f;

    [HideInInspector] public float kneel;  // 0 = standing, 1 = kneeling   (set by other scripts)
    [HideInInspector] public float run;    // 0 = still, 1 = running

    float kneelNow, runNow, phase;

    void LateUpdate()
    {
        kneelNow = Mathf.MoveTowards(kneelNow, kneel, Time.deltaTime * 3f);
        runNow = Mathf.MoveTowards(runNow, run, Time.deltaTime * 4f);
        phase += runNow * Time.deltaTime * 10f;

        float swing = Mathf.Sin(phase) * 38f * runNow;
        float kneeL_ = Mathf.Max(0f, -Mathf.Cos(phase)) * 65f * runNow;
        float kneeR_ = Mathf.Max(0f, Mathf.Cos(phase)) * 65f * runNow;

        // running pose
        Quaternion tL = Quaternion.Euler(-swing, 0, 0), tR = Quaternion.Euler(swing, 0, 0);
        Quaternion nL = Quaternion.Euler(kneeL_, 0, 0), nR = Quaternion.Euler(kneeR_, 0, 0);
        // blend to kneeling: left thigh forward, left shin down, right knee on the ground
        thighL.localRotation = Quaternion.Slerp(tL, Quaternion.Euler(-88f, 0, 0), kneelNow);
        kneeL.localRotation = Quaternion.Slerp(nL, Quaternion.Euler(88f, 0, 0), kneelNow);
        thighR.localRotation = Quaternion.Slerp(tR, Quaternion.Euler(8f, 0, 0), kneelNow);
        kneeR.localRotation = Quaternion.Slerp(nR, Quaternion.Euler(82f, 0, 0), kneelNow);

        float bob = Mathf.Abs(Mathf.Sin(phase)) * 0.05f * runNow;
        hips.localPosition = new Vector3(0, Mathf.Lerp(hipHeight, 0.52f, kneelNow) + bob, 0);
        hips.localRotation = Quaternion.Euler(10f * runNow, 0, 0);
    }
}
