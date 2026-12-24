using UnityEngine;

// Drives the convoy along the RoadPath.
// Every vehicle keeps a fixed gap behind the one in front.
// The height of each wheel comes from the terrain, so the vehicles
// tilt up and down with the road.
public class ConvoyController : MonoBehaviour
{
    public RoadPath road;
    public Transform[] vehicles;          // [0] = lead Humvee
    public float spacing = 14f;           // metres between vehicles
    public float cruiseSpeed = 7f;        // metres per second (~25 km/h)
    public float startDistance = 30f;     // where the lead vehicle starts on the road
    public float haltDistance = 190f;     // where the convoy stops (ambush point)
    public float wheelRadius = 0.48f;

    [HideInInspector] public bool moving = true;
    [HideInInspector] public float leadDistance;   // how far the lead vehicle has travelled
    [HideInInspector] public float speed;          // current speed (m/s)

    Transform[][] wheels;
    Terrain terrain;

    public bool Halted { get { return leadDistance >= haltDistance - 0.01f; } }

    void Start()
    {
        terrain = Terrain.activeTerrain;
        wheels = new Transform[vehicles.Length][];
        for (int i = 0; i < vehicles.Length; i++)
        {
            Transform w = vehicles[i].Find("Wheels");
            wheels[i] = new Transform[w != null ? w.childCount : 0];
            for (int j = 0; j < wheels[i].Length; j++) wheels[i][j] = w.GetChild(j);
        }
        ResetConvoy();
    }

    public void ResetConvoy()
    {
        leadDistance = startDistance;
        speed = 0;
        moving = true;
        SnapToRoad();
    }

    void Update()
    {
        float target = (moving && !Halted) ? cruiseSpeed : 0f;
        // slow down smoothly before the halt point
        float left = haltDistance - leadDistance;
        if (left < 25f) target = Mathf.Min(target, Mathf.Max(1.2f, left * 0.3f));
        speed = Mathf.MoveTowards(speed, target, 3f * Time.deltaTime);

        leadDistance = Mathf.Min(leadDistance + speed * Time.deltaTime, haltDistance);
        SnapToRoad();

        // spin the wheels: angle = distance / radius
        float spin = speed * Time.deltaTime / wheelRadius * Mathf.Rad2Deg;
        for (int i = 0; i < wheels.Length; i++)
            foreach (Transform w in wheels[i]) w.Rotate(spin, 0, 0, Space.Self);
    }

    // Put every vehicle at its place on the road (also used by the editor builder).
    public void SnapToRoad()
    {
        if (terrain == null) terrain = Terrain.activeTerrain;
        for (int i = 0; i < vehicles.Length; i++)
        {
            float s = leadDistance - i * spacing;
            Vector3 front = road.PositionAt(s + 1.6f);
            Vector3 back = road.PositionAt(s - 1.6f);
            front.y = GroundY(front);
            back.y = GroundY(back);
            Vector3 dir = front - back;
            if (dir.sqrMagnitude < 0.0001f) continue;
            vehicles[i].position = (front + back) * 0.5f;
            vehicles[i].rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
        }
    }

    float GroundY(Vector3 p)
    {
        if (terrain == null) return p.y;
        return terrain.SampleHeight(p) + terrain.transform.position.y;
    }
}
