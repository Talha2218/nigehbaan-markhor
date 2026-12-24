using UnityEngine;

// One shoulder weapon pod on MARKHOR.
// STOWED: lid closed, gun hidden inside the housing.
// DEPLOYED: lid swings up and outwards on its hinge, the gun rises out of the pod,
// then turns (yaw) and tilts (pitch) toward the target, within limits so it
// never points through the robot's own body.
public class WeaponPod : MonoBehaviour
{
    public int side = 1;               // -1 = left shoulder, +1 = right shoulder
    public Transform lid;              // hinge pivot of the lid (rotates around local Z)
    public Transform gunMount;         // rises out, rotates around Y (yaw)
    public Transform gunPitch;         // child of gunMount, rotates around X (pitch)
    public Transform muzzle;           // end of the barrel
    public float deploySeconds = 0.8f;

    [HideInInspector] public bool deployed;

    float t;                           // 0 stowed .. 1 deployed
    float yaw, pitch, aimYaw, aimPitch;
    Vector3 mountStowed, mountOut;

    public bool Ready { get { return deployed && t >= 1f; } }

    void Start()
    {
        mountStowed = gunMount.localPosition;
        mountOut = mountStowed + new Vector3(side * 0.04f, 0.15f, 0.02f);
        Apply();
    }

    public void Deploy() { if (!deployed) AudioDirector.Servo(transform.position); deployed = true; }
    public void Stow() { deployed = false; aimYaw = 0; aimPitch = 0; }

    // point at a world position (yaw clamped to this pod's side of the body)
    public void Aim(Vector3 world)
    {
        Vector3 local = transform.InverseTransformPoint(world);
        float y = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
        aimYaw = side > 0 ? Mathf.Clamp(y, -25f, 150f) : Mathf.Clamp(y, -150f, 25f);
        float flat = new Vector2(local.x, local.z).magnitude;
        aimPitch = Mathf.Clamp(-Mathf.Atan2(local.y, flat) * Mathf.Rad2Deg, -60f, 20f);
    }

    public bool OnTarget { get { return Ready && Mathf.Abs(yaw - aimYaw) < 3f && Mathf.Abs(pitch - aimPitch) < 3f; } }

    void Update()
    {
        t = Mathf.MoveTowards(t, deployed ? 1f : 0f, Time.deltaTime / deploySeconds);
        float turn = 160f * Time.deltaTime;            // degrees per second
        yaw = Mathf.MoveTowards(yaw, Ready ? aimYaw : 0f, turn);
        pitch = Mathf.MoveTowards(pitch, Ready ? aimPitch : 0f, turn);
        Apply();
    }

    void Apply()
    {
        float e = Mathf.SmoothStep(0, 1, t);
        float lidOpen = Mathf.Clamp01(e * 1.7f);                 // lid first...
        float rise = Mathf.Clamp01(e * 1.7f - 0.7f);             // ...then the gun
        lid.localRotation = Quaternion.Euler(0, 0, -side * 115f * lidOpen);
        gunMount.localPosition = Vector3.Lerp(mountStowed, mountOut, rise);
        gunMount.localScale = Vector3.one * Mathf.Max(0.001f, rise);
        gunMount.localRotation = Quaternion.Euler(0, yaw, 0);
        gunPitch.localRotation = Quaternion.Euler(pitch, 0, 0);
    }

    public string StateName { get { return t <= 0f ? "STOWED" : (Ready ? "DEPLOYED" : "DEPLOYING"); } }
}
