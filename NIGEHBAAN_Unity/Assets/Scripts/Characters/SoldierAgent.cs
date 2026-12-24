using System.Collections;
using UnityEngine;

// A soldier riding in a Humvee. When the ambush starts they jump out,
// run to a cover point, kneel, and return fire at the ridge now and then.
public class SoldierAgent : MonoBehaviour
{
    public HumanRig rig;
    public Transform muzzle;
    public bool isCaptain;
    public Transform vehicle;              // the Humvee they ride in
    public Vector3 doorLocal;              // where they get out (vehicle local space)
    public Vector3 coverPoint;             // world position behind cover
    public float runSpeed = 4.2f;

    [HideInInspector] public bool inCover;
    [HideInInspector] public Vector3 returnFireTarget;
    [HideInInspector] public bool returnFire;

    Terrain terrain;
    float nextShot;

    void Awake()
    {
        terrain = Terrain.activeTerrain;
    }

    public void Dismount(float delay)
    {
        gameObject.SetActive(true);
        StartCoroutine(DismountRoutine(delay));
    }

    IEnumerator DismountRoutine(float delay)
    {
        // hide until it is our turn to get out
        SetVisible(false);
        yield return new WaitForSeconds(delay);
        Vector3 door = vehicle.TransformPoint(doorLocal);
        transform.position = Ground(door);
        SetVisible(true);
        rig.run = 1f;

        while (true)
        {
            Vector3 d = coverPoint - transform.position;
            d.y = 0;
            if (d.magnitude < 0.3f) break;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d), 10f * Time.deltaTime);
            Vector3 p = transform.position + d.normalized * Mathf.Min(runSpeed * Time.deltaTime, d.magnitude);
            transform.position = Ground(p);
            yield return null;
        }
        rig.run = 0f;
        rig.kneel = 1f;
        inCover = true;
        nextShot = Time.time + Random.Range(1f, 4f);
    }

    void Update()
    {
        if (!inCover) return;
        // face the ridge we are shooting at
        if (returnFire)
        {
            Vector3 d = returnFireTarget - transform.position;
            d.y = 0;
            if (d.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d), 4f * Time.deltaTime);
            if (Time.time > nextShot)
            {
                StartCoroutine(Burst());
                nextShot = Time.time + Random.Range(2.5f, 5f);
            }
        }
    }

    IEnumerator Burst()
    {
        rig.kneel = 0.35f;      // rise a little to shoot over cover
        for (int i = 0; i < 3; i++)
        {
            Vector3 aim = returnFireTarget + new Vector3(Random.Range(-4f, 4f), Random.Range(0f, 3f), Random.Range(-4f, 4f));
            FX.Muzzle(muzzle.position, aim - muzzle.position, new Color(1f, 0.85f, 0.5f), 0.8f);
            FX.Tracer(muzzle.position, aim, new Color(0.6f, 1f, 0.5f), 0.04f);
            FX.Sound("shot", muzzle.position, 0.3f);
            yield return new WaitForSeconds(0.14f);
        }
        yield return new WaitForSeconds(0.3f);
        rig.kneel = 1f;
    }

    public void StandDown()
    {
        returnFire = false;
        rig.kneel = 0f;
    }

    void SetVisible(bool v)
    {
        foreach (Renderer r in GetComponentsInChildren<Renderer>()) r.enabled = v;
    }

    Vector3 Ground(Vector3 p)
    {
        if (terrain != null) p.y = terrain.SampleHeight(p) + terrain.transform.position.y;
        return p;
    }
}
