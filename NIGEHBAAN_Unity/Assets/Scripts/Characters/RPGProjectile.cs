using UnityEngine;

// An RPG rocket: flies from the launcher to a target point on a slight arc,
// leaves a smoke trail, and explodes on arrival.
public class RPGProjectile : MonoBehaviour
{
    Vector3 from, to;
    float flightTime, t, arc;
    System.Action<Vector3> onImpact;
    ParticleSystem trail;

    public static void Launch(Vector3 from, Vector3 to, System.Action<Vector3> onImpact)
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        g.name = "RPG";
        Destroy(g.GetComponent<Collider>());
        g.transform.localScale = new Vector3(0.12f, 0.35f, 0.12f);
        g.GetComponent<Renderer>().sharedMaterial = FX.I.rpgMat;
        RPGProjectile p = g.AddComponent<RPGProjectile>();
        p.from = from;
        p.to = to;
        p.onImpact = onImpact;
        float dist = Vector3.Distance(from, to);
        p.flightTime = dist / 38f;                 // ~38 m/s
        p.arc = dist * 0.04f;
        g.transform.position = from;
        p.trail = FX.Trail(g.transform);
        FX.Muzzle(from, to - from, new Color(1f, 0.7f, 0.3f), 2.5f);
        FX.Sound("whoosh", from, 0.8f);
    }

    void Update()
    {
        t += Time.deltaTime / flightTime;
        Vector3 p = Vector3.Lerp(from, to, t) + Vector3.up * Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI) * arc;
        Vector3 dir = p - transform.position;
        if (dir.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(dir) * Quaternion.Euler(90, 0, 0);
        transform.position = p;

        if (t >= 1f)
        {
            FX.Explosion(to, 1f);
            if (onImpact != null) onImpact(to);
            // let the smoke trail fade out on its own
            trail.transform.SetParent(null, true);
            var em = trail.emission; em.enabled = false;
            Destroy(trail.gameObject, 2.5f);
            Destroy(gameObject);
        }
    }
}
