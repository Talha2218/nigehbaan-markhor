using UnityEngine;

// One camera that can watch different targets.
//   C               cycle target (MARKHOR / Convoy / Overview)
//   Right mouse     hold and drag to orbit
//   Mouse wheel     zoom
// The camera never goes under the terrain.
public class OrbitCamera : MonoBehaviour
{
    [System.Serializable]
    public class View
    {
        public string name = "View";
        public Transform target;
        public float distance = 6f;
        public float height = 1f;          // look-at point above the target's origin
        public float pitch = 18f;
        public float minDistance = 2f, maxDistance = 30f;
        public bool followYaw = true;      // swing behind the target when it turns
    }

    public View[] views;
    public int current;
    public float mouseSensitivity = 3f;
    public float smooth = 6f;

    float yaw, pitch, distance;
    float lastInputTime = -10f;
    Terrain terrain;

    public string CurrentName { get { return views[current].name; } }

    void Start()
    {
        instance = this;
        shake = 0;
        terrain = Terrain.activeTerrain;
        SetView(current, true);
    }

    public void SetView(int index, bool snap)
    {
        current = (index + views.Length) % views.Length;
        View v = views[current];
        yaw = v.target.eulerAngles.y;
        pitch = v.pitch;
        distance = v.distance;
        if (snap) Place(1f);
    }

    // Camera shake from explosions (weaker the further away the camera is).
    static float shake;
    static OrbitCamera instance;

    public static void Shake(Vector3 source, float amount)
    {
        if (instance == null) return;
        float d = Vector3.Distance(instance.transform.position, source);
        shake = Mathf.Max(shake, amount * Mathf.Clamp01(1f - d / 120f));
    }

    // Look along a world direction (yaw in degrees) at the current target.
    // Optional: aim part of the way from the target towards another point (robot in the foreground,
    // the subject it is looking at further up the frame). blend 0 = look at the target only.
    [HideInInspector] public Vector3 lookPoint;
    [HideInInspector] public float lookBlend;
    public void SetLook(Vector3 point, float blend) { lookPoint = point; lookBlend = blend; }

    public void SetWorldAngles(float worldYaw, float newPitch, float holdSeconds)
    {
        yaw = worldYaw;
        pitch = newPitch;
        lastInputTime = Time.time + holdSeconds;
    }

    // Point the camera from a fixed angle relative to the target (director / test run).
    public void SetAngles(float yawOffset, float newPitch, float holdSeconds)
    {
        yaw = views[current].target.eulerAngles.y + yawOffset;
        pitch = newPitch;
        lastInputTime = Time.time + holdSeconds;
    }

    void LateUpdate()
    {
        if (Input.GetKeyDown(KeyCode.C)) { SetView(current + 1, false); lookBlend = 0; lastInputTime = Time.time; }

        View v = views[current];

        if (Input.GetMouseButton(1))
        {
            yaw += Input.GetAxis("Mouse X") * mouseSensitivity;
            pitch -= Input.GetAxis("Mouse Y") * mouseSensitivity;
            pitch = Mathf.Clamp(pitch, -5f, 80f);
            lookBlend = 0;
            lastInputTime = Time.time;
        }
        else if (v.followYaw && Time.time - lastInputTime > 2.5f)
        {
            // after 2.5 s without mouse input, drift back behind the target
            yaw = Mathf.LerpAngle(yaw, v.target.eulerAngles.y, 1.5f * Time.deltaTime);
        }

        float wheel = Input.GetAxis("Mouse ScrollWheel");
        if (wheel != 0) distance = Mathf.Clamp(distance * (1f - wheel * 2f), v.minDistance, v.maxDistance);

        Place(smooth * Time.deltaTime);
    }

    void Place(float t)
    {
        View v = views[current];
        Vector3 focus = v.target.position + Vector3.up * v.height;
        Quaternion rot = Quaternion.Euler(pitch, yaw, 0);
        Vector3 wanted = focus - rot * Vector3.forward * distance;

        // stay above the ground
        if (terrain != null)
        {
            float ground = terrain.SampleHeight(wanted) + terrain.transform.position.y + 0.6f;
            if (wanted.y < ground) wanted.y = ground;
        }

        transform.position = Vector3.Lerp(transform.position, wanted, Mathf.Clamp01(t));
        Vector3 aim = lookBlend > 0 ? Vector3.Lerp(focus, lookPoint, lookBlend) : focus;
        transform.rotation = Quaternion.LookRotation(aim - transform.position);

        if (shake > 0.001f)
        {
            transform.position += Random.insideUnitSphere * shake * 0.35f;
            transform.rotation *= Quaternion.Euler(Random.Range(-1f, 1f) * shake * 2f, Random.Range(-1f, 1f) * shake * 2f, 0);
            shake = Mathf.MoveTowards(shake, 0, Time.deltaTime * 1.2f);
        }
    }
}
