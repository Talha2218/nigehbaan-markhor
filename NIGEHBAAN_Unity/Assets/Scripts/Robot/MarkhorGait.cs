using UnityEngine;

// Simple procedural walk for MARKHOR (no inverse kinematics).
// Each leg has a hip pivot and a knee pivot. We rotate them with sine waves.
// Trot gait: diagonal legs move together.
//   Front-Left + Rear-Right  -> phase 0
//   Front-Right + Rear-Left  -> phase 180 degrees
// The body bobs up and down twice per step cycle and dips when crouching.
public class MarkhorGait : MonoBehaviour
{
    public MarkhorController controller;
    public Transform body;                 // the visual body (moves for bob / crouch)
    // order: FL, FR, RL, RR
    public Transform[] hips = new Transform[4];
    public Transform[] knees = new Transform[4];

    public float strideAngle = 26f;        // hip swing at full speed (degrees)
    public float kneeLift = 40f;           // extra knee bend while the foot is in the air
    public float stepsPerMetre = 1.1f;     // how fast the legs cycle for a given speed
    public float bobHeight = 0.025f;
    public float crouchDrop = 0.10f;
    public float halfLength = 0.45f;       // hip spacing front-back (for slope sampling)
    public float halfWidth = 0.2f;         // hip spacing left-right

    float phase;
    float amount;                          // 0 = standing still, 1 = full stride
    float crouch;                          // 0..1
    Vector3 bodyRest;
    float slopePitch, slopeRoll;           // degrees, smoothed
    float breath;

    static readonly float[] legOffset = { 0f, Mathf.PI, Mathf.PI, 0f };   // trot
    static readonly bool[] isFront = { true, true, false, false };

    void Start()
    {
        bodyRest = body.localPosition;
    }

    void Update()
    {
        // forward speed (+ a little for turning on the spot)
        float speed = controller.Speed + Mathf.Abs(controller.turnRate) * 0.8f;
        float targetAmount = Mathf.Clamp01(speed / controller.walkSpeed);
        amount = Mathf.MoveTowards(amount, targetAmount, 3f * Time.deltaTime);
        crouch = Mathf.MoveTowards(crouch, controller.crouching ? 1f : 0f, 3f * Time.deltaTime);

        // walking backwards plays the cycle in reverse
        float dir = Vector3.Dot(controller.planarVelocity, controller.transform.forward) < -0.05f ? -1f : 1f;
        phase += dir * Mathf.Max(speed, 0.6f * amount) * stepsPerMetre * Mathf.PI * Time.deltaTime;

        // ---- slope alignment: sample the ground under the four feet and tilt the body to match.
        // The legs get the opposite tilt so they stay vertical (like a real goat on a hillside).
        float wantPitch = 0f, wantRoll = 0f;
        Terrain ter = Terrain.activeTerrain;
        if (ter != null && !controller.scripted)
        {
            Transform t = controller.transform;
            float hF = ter.SampleHeight(t.position + t.forward * halfLength);
            float hB = ter.SampleHeight(t.position - t.forward * halfLength);
            float hL = ter.SampleHeight(t.position - t.right * halfWidth);
            float hR = ter.SampleHeight(t.position + t.right * halfWidth);
            wantPitch = Mathf.Atan2(hF - hB, halfLength * 2f) * Mathf.Rad2Deg;      // + = nose up
            wantRoll = Mathf.Atan2(hR - hL, halfWidth * 2f) * Mathf.Rad2Deg;        // + = right side up
            wantPitch = Mathf.Clamp(wantPitch, -30f, 30f);
            wantRoll = Mathf.Clamp(wantRoll, -20f, 20f);
        }
        slopePitch = Mathf.Lerp(slopePitch, wantPitch, 6f * Time.deltaTime);
        slopeRoll = Mathf.Lerp(slopeRoll, wantRoll, 6f * Time.deltaTime);

        float stride = strideAngle * Mathf.Min(amount, 1.3f) * (1f - 0.4f * crouch);

        for (int i = 0; i < 4; i++)
        {
            float p = phase + legOffset[i];
            // hip swings forward and back
            float hip = Mathf.Sin(p) * stride;
            // knee bends while the leg swings forward (foot in the air)
            float lift = Mathf.Max(0f, Mathf.Cos(p)) * kneeLift * amount;
            // crouch: bend all joints so the feet stay near the ground
            float crouchBend = crouch * 70f;

            if (isFront[i])
            {
                hips[i].localRotation = Quaternion.Euler(-hip - crouchBend * 0.5f + slopePitch, 0, -slopeRoll * 0.8f);
                knees[i].localRotation = Quaternion.Euler(lift + crouchBend, 0, 0);       // front knee folds backwards
            }
            else
            {
                hips[i].localRotation = Quaternion.Euler(-hip + crouchBend * 0.5f + slopePitch, 0, -slopeRoll * 0.8f);
                knees[i].localRotation = Quaternion.Euler(-lift - crouchBend, 0, 0);      // rear hock folds forwards
            }
        }

        // body bob: two small bumps per cycle (one per diagonal pair)
        float bob = Mathf.Abs(Mathf.Sin(phase)) * bobHeight * amount;
        // slight roll while trotting looks more alive
        float roll = Mathf.Sin(phase) * 1.2f * amount;
        // lean into turns, and breathe gently when standing still
        roll -= controller.turnRate * 4f * amount;
        breath += Time.deltaTime * 1.6f;
        float idle = Mathf.Sin(breath) * 0.006f * (1f - amount);
        body.localPosition = bodyRest + Vector3.up * (bob + idle - crouch * crouchDrop);
        body.localRotation = Quaternion.Euler(-slopePitch, 0, roll + slopeRoll);
    }
}
