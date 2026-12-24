using UnityEngine;

// The route-scanning IED sensor on the lead Humvee.
// Same idea as ScannerController in MineGuard: the "reading" is only the distance
// to the nearest simulated IED ahead of the vehicle. A ring pulses on the ground.
public class RouteScanner : MonoBehaviour
{
    public Transform sensorPoint;     // front of the sensor frame
    public Transform pulseRing;       // flat ring (child of the vehicle)
    public float range = 30f;
    public bool scanning = true;

    [HideInInspector] public float signal;          // 0 - 100 %
    [HideInInspector] public int level;             // 0 clear, 1 weak, 2 caution, 3 danger
    [HideInInspector] public float nearestDistance;
    [HideInInspector] public SimulatedIED nearest;

    Material ringMat;
    float pulseT;

    void Start()
    {
        ringMat = pulseRing.GetComponent<Renderer>().material;
    }

    void Update()
    {
        if (!scanning)
        {
            signal = 0; level = 0; nearest = null;
            pulseRing.gameObject.SetActive(false);
            return;
        }

        // nearest unmarked IED in front of the sensor
        nearestDistance = 999f;
        nearest = null;
        foreach (SimulatedIED h in SimulatedIED.All)
        {
            if (h.marked) continue;
            Vector3 d = h.transform.position - sensorPoint.position;
            if (Vector3.Dot(d, transform.forward) < -1f) continue;   // already behind us
            d.y = 0;
            if (d.magnitude < nearestDistance) { nearestDistance = d.magnitude; nearest = h; }
        }

        signal = Mathf.Clamp01(1f - nearestDistance / range) * 100f;
        level = nearestDistance < 13f ? 3 : nearestDistance < 21f ? 2 : nearestDistance < range ? 1 : 0;

        // pulse ring grows and fades, coloured by alert level
        pulseT += Time.deltaTime * (level == 3 ? 2f : 1f);
        if (pulseT > 1f) pulseT = 0;
        pulseRing.gameObject.SetActive(true);
        float size = Mathf.Lerp(1f, 14f, pulseT);
        pulseRing.localScale = new Vector3(size, size, 1);
        Color c = LevelColor(level);
        c.a = (1f - pulseT) * 0.85f;
        ringMat.color = c;
    }

    public static Color LevelColor(int lvl)
    {
        if (lvl == 3) return new Color(1f, 0.25f, 0.2f);
        if (lvl == 2) return new Color(1f, 0.75f, 0.15f);
        if (lvl == 1) return new Color(0.7f, 0.95f, 0.35f);
        return new Color(0.3f, 0.95f, 0.55f);
    }

    public static string LevelName(int lvl)
    {
        if (lvl == 3) return "DANGER - IED AHEAD";
        if (lvl == 2) return "CAUTION";
        if (lvl == 1) return "WEAK SIGNAL";
        return "CLEAR";
    }
}
