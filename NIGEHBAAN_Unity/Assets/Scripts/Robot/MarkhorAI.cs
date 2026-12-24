using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// The autonomous behaviour of one MARKHOR unit, as a simple state machine:
//   STOWED -> DEPLOYING (walk down the Humvee ramp) -> SCAN -> CLIMB (waypoints up the slope)
//   -> IDENTIFY -> AWAITING AUTHORISATION (asks the captain) -> ENGAGE -> RETURN -> DONE
// It "drives" the robot through MarkhorController's demo inputs, exactly like a player would.
public class MarkhorAI : MonoBehaviour
{
    public enum State { Stowed, Deploying, Scan, Climb, Identify, AwaitingAuthorisation, Engage, Return, Done }

    public string unitName = "MARKHOR-1";
    public MarkhorController ctrl;
    public ThreatIdentifier eyes;
    public WeaponPod podL, podR;
    public Transform head;
    public string sector = "RIGHT";            // which side of the road this unit clears
    public Vector3[] climbPath;                // world waypoints; the last one is the observation point
    public float observeYaw;                   // which way to face at the observation point
    public Vector3 regroupPoint;               // where to wait after the sector is clear

    [HideInInspector] public State state = State.Stowed;
    [HideInInspector] public bool authorised;
    [HideInInspector] public int neutralisedCount;
    [HideInInspector] public float battery = 100f;
    [HideInInspector] public Identifiable currentTarget;

    Transform captain;
    float headYaw, headPitch, headYawTarget, headPitchTarget;
    Terrain terrain;

    public string StateName
    {
        get
        {
            switch (state)
            {
                case State.AwaitingAuthorisation: return "AWAITING AUTH";
                default: return state.ToString().ToUpper();
            }
        }
    }

    public string PodsState
    {
        get
        {
            bool l = podL.deployed, r = podR.deployed;
            if (l && r) return "DEPLOYED L+R";
            if (l) return "DEPLOYED L";
            if (r) return "DEPLOYED R";
            return "STOWED";
        }
    }

    public void Deploy(HumveeHatch hatch, Transform captainTransform)
    {
        captain = captainTransform;
        terrain = Terrain.activeTerrain;
        gameObject.SetActive(true);
        StartCoroutine(Brain(hatch));
    }

    void Update()
    {
        if (state != State.Stowed && state != State.Done)
            battery = Mathf.Max(0f, battery - Time.deltaTime * 0.22f);

        // the head turns smoothly toward where it is told to look
        headYaw = Mathf.MoveTowardsAngle(headYaw, headYawTarget, 140f * Time.deltaTime);
        headPitch = Mathf.MoveTowards(headPitch, headPitchTarget, 90f * Time.deltaTime);
        head.localRotation = Quaternion.Euler(headPitch, headYaw, 0);
    }

    void LookAt(Vector3 world)
    {
        Vector3 local = transform.InverseTransformPoint(world) - head.parent.localPosition - head.localPosition;
        headYawTarget = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -85f, 85f);
        float flat = new Vector2(local.x, local.z).magnitude;
        headPitchTarget = Mathf.Clamp(-Mathf.Atan2(local.y, flat) * Mathf.Rad2Deg, -35f, 25f);
    }

    void LookForward() { headYawTarget = 0; headPitchTarget = 0; }

    // ------------------------------------------------------------------ the brain
    IEnumerator Brain(HumveeHatch hatch)
    {
        ctrl.demoDrive = true;
        ctrl.controlled = false;

        // ---- DEPLOYING: walk down the ramp (scripted movement, legs still animate)
        state = State.Deploying;
        Vector3 back = -hatch.transform.forward; back.y = 0; back.Normalize();
        Quaternion facing = Quaternion.LookRotation(back);
        Vector3 a = hatch.BayPoint;
        Vector3 b = Ground(hatch.RampEnd + back * 0.8f);
        ctrl.SetScripted(true);
        ctrl.Teleport(a, facing, false);
        float slope = Mathf.Atan2(a.y - b.y, Vector3.Distance(new Vector3(a.x, 0, a.z), new Vector3(b.x, 0, b.z))) * Mathf.Rad2Deg;
        for (float t = 0; t < 1f; t += Time.deltaTime / 1.8f)
        {
            transform.position = Vector3.Lerp(a, b, t);
            float tilt = t < 0.15f ? slope * t / 0.15f : (t > 0.85f ? slope * (1f - t) / 0.15f : slope);
            transform.rotation = facing * Quaternion.Euler(tilt, 0, 0);
            ctrl.planarVelocity = back * 1.6f;
            yield return null;
        }
        ctrl.planarVelocity = Vector3.zero;
        ctrl.SetScripted(false);
        ctrl.Teleport(b, facing, true);
        EventLog.Add(unitName + " deployed", EventLog.Level.Good);

        // ---- SCAN: sweep the head across the ridgeline
        state = State.Scan;
        EventLog.Add(unitName + ": scanning ridgeline - sector " + sector);
        for (float t = 0; t < 2.4f; t += Time.deltaTime)
        {
            headYawTarget = Mathf.Sin(t / 2.4f * Mathf.PI * 2f) * 60f;
            headPitchTarget = -12f;
            yield return null;
        }
        LookForward();

        // ---- CLIMB: follow the waypoints up the slope
        state = State.Climb;
        EventLog.Add(unitName + ": climbing to observation point");
        foreach (Vector3 p in climbPath) yield return WalkTo(p, 1.2f, true);
        yield return TurnTo(observeYaw);

        // ---- IDENTIFY
        state = State.Identify;
        EventLog.Add(unitName + ": observation point reached - identifying subjects");
        eyes.scanning = true;
        eyes.lastDetectionTime = Time.time;
        float start = Time.time;
        while (true)
        {
            // look at whoever is being analysed, otherwise sweep the slope
            Identifiable focus = null;
            foreach (Identifiable t in eyes.tracked)
                if (t.hostile && t.stage != Identifiable.Stage.Locked && t.stage != Identifiable.Stage.Neutralised) { focus = t; break; }
            if (focus != null) LookAt(focus.head.position);
            else { headYawTarget = (sector == "RIGHT" ? 35f : -35f) + Mathf.Sin(Time.time * 1.3f) * 40f; headPitchTarget = -15f; }

            bool settled = eyes.AllHostilesLocked && Time.time - eyes.lastDetectionTime > 2.5f && Time.time - start > 4f;
            if (settled || Time.time - start > 45f) break;
            yield return null;
        }

        if (eyes.HostilesTracked > 0)
        {
            // ---- AWAITING AUTHORISATION: turn to the captain and ask
            state = State.AwaitingAuthorisation;
            if (captain != null) LookAt(captain.position + Vector3.up * 1.4f);
            CaptainAuthorisation.I.Request(this);
            while (!authorised) yield return null;
            yield return new WaitForSeconds(0.9f);
            EventLog.Say(unitName, "Engaging.", 2f);

            // ---- ENGAGE: nearest locked target first
            state = State.Engage;
            List<Identifiable> targets = new List<Identifiable>();
            foreach (Identifiable t in eyes.tracked)
                if (t.hostile && t.stage == Identifiable.Stage.Locked) targets.Add(t);
            targets.Sort((x, y) => x.distance.CompareTo(y.distance));

            foreach (Identifiable t in targets)
                yield return EngageTarget(t);

            currentTarget = null;
            podL.Stow();
            podR.Stow();
            LookForward();
            EventLog.Add(unitName + ": sector " + sector + " clear", EventLog.Level.Good);
            yield return new WaitForSeconds(1.2f);
        }

        // ---- RETURN to the convoy
        state = State.Return;
        eyes.scanning = false;
        for (int i = climbPath.Length - 2; i >= 0; i--) yield return WalkTo(climbPath[i], 1.2f, false);
        yield return WalkTo(regroupPoint, 1.0f, false);
        state = State.Done;
        EventLog.Add(unitName + ": returned to convoy", EventLog.Level.Good);
    }

    IEnumerator EngageTarget(Identifiable t)
    {
        TerroristUnit enemy = t.GetComponent<TerroristUnit>();
        if (enemy == null || enemy.neutralised) yield break;
        currentTarget = t;

        // which shoulder? dot product of the robot's right vector with the direction to the target
        Vector3 dir = t.AimPoint - transform.position;
        dir.y = 0;
        float side = Vector3.Dot(transform.right, dir.normalized);
        WeaponPod pod = side >= 0f ? podR : podL;
        WeaponPod other = side >= 0f ? podL : podR;
        other.Stow();
        pod.Deploy();
        EventLog.Add(unitName + ": target bearing " + (side >= 0 ? "right" : "left") +
                     " (dot = " + side.ToString("0.00") + ") - " + (side >= 0 ? "RIGHT" : "LEFT") + " pod deployed", EventLog.Level.Warn);
        LookAt(t.head.position);

        // wait until the pod is out and the gun is on target
        float timeout = Time.time + 3f;
        while ((!pod.Ready || !pod.OnTarget) && Time.time < timeout)
        {
            pod.Aim(t.AimPoint);
            yield return null;
        }

        // short controlled bursts until the target is down
        int bursts = 0;
        while (!enemy.neutralised && bursts < 8)
        {
            for (int i = 0; i < 4 && !enemy.neutralised; i++)
            {
                pod.Aim(t.AimPoint);
                Vector3 m = pod.muzzle.position;
                Vector3 hit = t.AimPoint + Random.insideUnitSphere * 0.25f;
                FX.Muzzle(m, hit - m, new Color(0.6f, 0.9f, 1f), 0.9f);
                FX.Tracer(m, hit, new Color(0.45f, 0.9f, 1f), 0.06f);
                FX.Sound("shot", m, 0.55f);
                FX.Impact(hit, 0.5f);
                enemy.Hit(28f);
                yield return new WaitForSeconds(0.09f);
            }
            bursts++;
            yield return new WaitForSeconds(0.45f);
        }
        if (!enemy.neutralised) enemy.Hit(999f);
        neutralisedCount++;
        EventLog.Add(unitName + ": terrorist neutralised", EventLog.Level.Good);
        yield return new WaitForSeconds(0.6f);
    }

    // ------------------------------------------------------------------ steering helpers
    IEnumerator WalkTo(Vector3 p, float stopDistance, bool fast)
    {
        float startTime = Time.time, lastCheck = Time.time;
        Vector3 lastPos = transform.position;
        while (true)
        {
            Vector3 d = p - transform.position;
            d.y = 0;
            if (d.magnitude < stopDistance) break;

            float angle = Vector3.SignedAngle(transform.forward, d, Vector3.up);
            ctrl.demoTurn = Mathf.Clamp(angle / 30f, -1f, 1f);
            ctrl.demoInput = new Vector3(0, 0, Mathf.Abs(angle) < 45f ? 1f : 0.15f);
            ctrl.demoFast = fast && d.magnitude > 5f;

            // stuck on a rock? side-step for a moment
            if (Time.time - lastCheck > 1.5f)
            {
                if ((transform.position - lastPos).magnitude < 0.4f)
                {
                    ctrl.demoInput = new Vector3(Random.value < 0.5f ? -1f : 1f, 0, 0.3f);
                    ctrl.demoTurn = 0;
                    yield return new WaitForSeconds(0.8f);
                }
                lastPos = transform.position;
                lastCheck = Time.time;
            }
            // safety net so the demo can never stall
            if (Time.time - startTime > 40f)
            {
                ctrl.Teleport(Ground(p), transform.rotation, false);
                break;
            }
            yield return null;
        }
        ctrl.demoInput = Vector3.zero;
        ctrl.demoTurn = 0;
        ctrl.demoFast = false;
    }

    IEnumerator TurnTo(float yaw)
    {
        float timeout = Time.time + 5f;
        while (Mathf.Abs(Mathf.DeltaAngle(transform.eulerAngles.y, yaw)) > 4f && Time.time < timeout)
        {
            ctrl.demoTurn = Mathf.Clamp(Mathf.DeltaAngle(transform.eulerAngles.y, yaw) / 30f, -1f, 1f);
            yield return null;
        }
        ctrl.demoTurn = 0;
    }

    Vector3 Ground(Vector3 p)
    {
        if (terrain != null) p.y = terrain.SampleHeight(p) + terrain.transform.position.y + 0.05f;
        return p;
    }
}
