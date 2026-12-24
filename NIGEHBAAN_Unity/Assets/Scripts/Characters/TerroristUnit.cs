using System.Collections;
using UnityEngine;

// A terrorist on the ridge. Hidden (kneeling behind a rock) until the ambush starts,
// then stands up and fires at the convoy. RPG gunners fire rockets when the scenario tells them.
public class TerroristUnit : MonoBehaviour
{
    public Identifiable id;
    public HumanRig rig;
    public Transform muzzle;
    public bool rpgGunner;
    public float health = 100f;

    [HideInInspector] public bool active;          // ambush started
    [HideInInspector] public bool neutralised;
    [HideInInspector] public Transform[] convoyTargets;

    float nextShot;
    float popOffset;          // so they do not all pop up at the same moment

    void Start()
    {
        rig.kneel = 1f;                            // hiding behind the rock
        popOffset = Random.Range(0f, 5f);
    }

    public void StartAmbush(Transform[] targets)
    {
        convoyTargets = targets;
        active = true;
        nextShot = Time.time + Random.Range(1f, 3f);
    }

    void Update()
    {
        if (!active || neutralised) return;

        // rifle men pop up to fire, then duck again
        if (!rpgGunner)
        {
            bool up = Mathf.Repeat(Time.time + popOffset, 5f) < 3.2f;
            rig.kneel = up ? 0f : 1f;
            if (up && Time.time > nextShot)
            {
                StartCoroutine(Burst(3 + Random.Range(0, 3)));
                nextShot = Time.time + Random.Range(1.5f, 3f);
            }
        }
        else rig.kneel = 0.0f;

        // face the convoy
        if (convoyTargets != null && convoyTargets.Length > 0)
        {
            Vector3 d = convoyTargets[0].position - transform.position;
            d.y = 0;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d), 3f * Time.deltaTime);
        }
    }

    IEnumerator Burst(int rounds)
    {
        for (int i = 0; i < rounds && !neutralised; i++)
        {
            Transform t = convoyTargets[Random.Range(0, convoyTargets.Length)];
            Vector3 aim = t.position + new Vector3(Random.Range(-3f, 3f), Random.Range(0.3f, 2f), Random.Range(-3f, 3f));
            FX.Muzzle(muzzle.position, aim - muzzle.position, new Color(1f, 0.75f, 0.35f), 1f);
            FX.Tracer(muzzle.position, aim, new Color(1f, 0.6f, 0.2f), 0.05f);
            FX.Sound("far", muzzle.position, 0.35f);
            if (Random.value < 0.4f) FX.Impact(aim, 0.6f);
            yield return new WaitForSeconds(0.11f);
        }
    }

    public void FireRPG(Vector3 target, System.Action<Vector3> onImpact)
    {
        rig.kneel = 0f;
        RPGProjectile.Launch(muzzle.position, target, onImpact);
    }

    public void Hit(float damage)
    {
        if (neutralised) return;
        health -= damage;
        if (health <= 0) StartCoroutine(Fall());
    }

    IEnumerator Fall()
    {
        neutralised = true;
        id.SetStage(Identifiable.Stage.Neutralised);
        rig.kneel = 0.6f;
        Quaternion start = transform.rotation;
        Quaternion end = start * Quaternion.Euler(-82f, 0, 0);     // topple backwards
        for (float t = 0; t < 1f; t += Time.deltaTime / 0.7f)
        {
            transform.rotation = Quaternion.Slerp(start, end, t * t);
            yield return null;
        }
        transform.rotation = end;
    }
}
