using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

// Runs the whole mission, step by step (like DemoDirector / MissionManager in MineGuard):
//   1. convoy travels, IED sensor scans the road
//   2. IED detected -> convoy holds, marks it, continues
//   3. ambush: RPG hits the lead Humvee, soldiers dismount, terrorists fire from the ridges
//   4. situation critical -> captain presses ACTIVATE MARKHOR (M)
//   5. Humvee hatch opens, two MARKHOR units deploy and run on their own
//   6. all terrorists neutralised -> AREA SECURED -> mission summary
// It also drives an automatic "director" camera (C switches to manual, V back to auto).
public class AmbushScenario : MonoBehaviour
{
    public enum Phase { Convoy, IEDHold, Ambush, Critical, Deploying, Operation, Secured }

    public static AmbushScenario I;

    public ConvoyController convoy;
    public RouteScanner scanner;
    public VehicleDamage[] vehicleDamage;      // [0] lead
    public HumveeHatch hatch;
    public SoldierAgent[] soldiers;            // [0] = captain
    public TerroristUnit[] terrorists;
    public MarkhorAI[] markhors;
    public OrbitCamera cam;
    public float stopDistance = 175f;          // where on the road the lead Humvee comes to rest
    public float ambushDistance = 160f;        // where the first RPG is fired

    [HideInInspector] public Phase phase;
    [HideInInspector] public bool canActivate;
    [HideInInspector] public bool showSummary;
    [HideInInspector] public bool autoCamera = true;
    [HideInInspector] public float securedTime;

    void Awake() { I = this; }

    void Start()
    {
        EventLog.Clear();
        Time.timeScale = 1f;
        StartCoroutine(Timeline());
    }

    void Update()
    {
        if (canActivate && Input.GetKeyDown(KeyCode.M)) ActivateMarkhor();
        if (Input.GetKeyDown(KeyCode.F5)) SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        if (Input.GetKeyDown(KeyCode.Space)) Time.timeScale = Time.timeScale > 0f ? 0f : 1f;
        if (Input.GetKeyDown(KeyCode.C)) autoCamera = false;
        if (Input.GetKeyDown(KeyCode.V)) { autoCamera = true; lastShot = ""; }
        if (autoCamera) Director();
    }

    public int TerroristsLeft
    {
        get { int n = 0; foreach (TerroristUnit t in terrorists) if (!t.neutralised) n++; return n; }
    }

    // ------------------------------------------------------------------ timeline
    IEnumerator Timeline()
    {
        phase = Phase.Convoy;
        EventLog.Add("Convoy departed - route scan active");
        yield return new WaitForSeconds(1.5f);
        EventLog.Say("CAPTAIN", "Keep twenty metres spacing. Eyes on the ridges.");

        // ---- IED on the road
        while (scanner.level < 3) yield return null;
        phase = Phase.IEDHold;
        convoy.moving = false;
        SimulatedIED ied = scanner.nearest;
        EventLog.Add("Route scanner: IED detected " + scanner.nearestDistance.ToString("0") + " m ahead (SIMULATED)", EventLog.Level.Warn);
        EventLog.Say("CAPTAIN", "All vehicles hold! IED on the roadside.");
        yield return new WaitForSeconds(2.5f);
        ied.Mark();
        EventLog.Add("IED marked - convoy bypassing on the left", EventLog.Level.Warn);
        yield return new WaitForSeconds(1.5f);
        convoy.moving = true;
        phase = Phase.Convoy;

        // ---- ambush
        while (convoy.leadDistance < ambushDistance) yield return null;
        phase = Phase.Ambush;
        convoy.haltDistance = stopDistance;                 // brake to a stop at a known point
        Transform[] convoyTargets = convoy.vehicles;
        foreach (TerroristUnit t in terrorists) if (t.rpgGunner) t.rig.kneel = 0f;
        yield return new WaitForSeconds(0.4f);

        TerroristUnit rpg1 = FirstRPG(0);
        Transform lead = convoy.vehicles[0];
        rpg1.FireRPG(lead.TransformPoint(new Vector3(-0.6f, 0.9f, 6.5f)), p =>
        {
            vehicleDamage[0].Damage(true);
            EventLog.Add("RPG impact - lead vehicle damaged", EventLog.Level.Critical);
        });
        foreach (TerroristUnit t in terrorists) t.StartAmbush(convoyTargets);
        while (!convoy.Halted) yield return null;
        yield return new WaitForSeconds(1.2f);
        EventLog.Say("CAPTAIN", "Contact! Ambush from the ridges! Everyone out, take cover!");
        EventLog.Add("Convoy halted - under fire", EventLog.Level.Critical);

        // soldiers get out and run to cover
        for (int i = 0; i < soldiers.Length; i++) soldiers[i].Dismount(0.2f + i * 0.35f);
        yield return new WaitForSeconds(2.2f);
        EventLog.Add("Soldiers dismounted - taking cover", EventLog.Level.Warn);

        // second RPG hits the second vehicle
        TerroristUnit rpg2 = FirstRPG(1);
        Transform v2 = convoy.vehicles[1];
        rpg2.FireRPG(v2.TransformPoint(new Vector3(0.8f, 0.8f, 2.5f)), p =>
        {
            vehicleDamage[1].Damage(false);
            EventLog.Add("Second RPG impact - vehicle 2 damaged", EventLog.Level.Critical);
        });
        yield return new WaitForSeconds(3f);

        foreach (SoldierAgent s in soldiers)
        {
            s.returnFire = true;
            s.returnFireTarget = RidgeCentre(Random.value < 0.5f ? "LEFT" : "RIGHT");
        }
        EventLog.Add("Convoy on LOW GROUND - terrorists on HIGH GROUND", EventLog.Level.Critical);
        EventLog.Say("CAPTAIN", "They have the high ground. We can't get the wounded out.");
        yield return new WaitForSeconds(3.5f);

        // ---- situation critical: wait for the captain
        phase = Phase.Critical;
        canActivate = true;
        EventLog.Add("SITUATION CRITICAL - extraction blocked", EventLog.Level.Critical);
        AudioDirector.Alarm();
        while (phase == Phase.Critical) yield return null;

        // ---- MARKHOR deployment
        EventLog.Say("CAPTAIN", "MARKHOR, activate. Clear the high ground.");
        EventLog.Add("MARKHOR activated by captain", EventLog.Level.Warn);
        hatch.open = true;
        yield return new WaitForSeconds(1.5f);
        markhors[0].Deploy(hatch, soldiers[0].transform);
        yield return new WaitForSeconds(2.2f);
        markhors[1].Deploy(hatch, soldiers[0].transform);
        yield return new WaitForSeconds(2.5f);
        phase = Phase.Operation;

        // ---- wait until the ridges are clear
        while (TerroristsLeft > 0) yield return null;
        phase = Phase.Secured;
        securedTime = EventLog.MissionTime;
        foreach (SoldierAgent s in soldiers) s.StandDown();
        yield return new WaitForSeconds(1f);
        EventLog.Add("AREA SECURED - casualty extraction clear", EventLog.Level.Good);
        EventLog.Say("CAPTAIN", "Area secured. Begin casualty extraction.", 4f);
        yield return new WaitForSeconds(6f);
        showSummary = true;
    }

    public void ActivateMarkhor()
    {
        if (!canActivate) return;
        canActivate = false;
        phase = Phase.Deploying;
    }

    TerroristUnit FirstRPG(int index)
    {
        int n = 0;
        foreach (TerroristUnit t in terrorists)
            if (t.rpgGunner) { if (n == index) return t; n++; }
        return terrorists[0];
    }

    Vector3 RidgeCentre(string sector)
    {
        Vector3 sum = Vector3.zero;
        int n = 0;
        foreach (TerroristUnit t in terrorists)
            if (t.id.sector == sector) { sum += t.transform.position; n++; }
        return n > 0 ? sum / n : convoy.vehicles[0].position;
    }

    // ------------------------------------------------------------------ automatic camera
    // views: 0 MARKHOR-1, 1 MARKHOR-2, 2 Convoy, 3 Overview
    string lastShot = "";

    void Shot(string id, int view, float yawOffset, float pitch, float distance)
    {
        if (lastShot == id) return;
        lastShot = id;
        cam.views[view].distance = distance;
        cam.SetLook(Vector3.zero, 0f);
        cam.SetView(view, false);
        cam.SetAngles(yawOffset, pitch, 9999f);
    }

    void ShotTowards(string id, int view, Vector3 lookTarget, float extraYaw, float pitch, float distance)
    {
        if (lastShot == id) return;
        lastShot = id;
        cam.views[view].distance = distance;
        cam.SetView(view, false);
        Vector3 d = lookTarget - cam.views[view].target.position;
        cam.SetWorldAngles(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg + extraYaw, pitch, 9999f);
        cam.SetLook(lookTarget, 0.1f);
    }

    void Director()
    {
        switch (phase)
        {
            case Phase.Convoy:
            case Phase.IEDHold:
                Shot("convoy", 2, 18f, 12f, 16f);
                break;
            case Phase.Ambush:
                Shot("ambush", 2, 140f, 10f, 22f);
                break;
            case Phase.Critical:
                Shot("critical", 2, -150f, 14f, 18f);
                break;
            case Phase.Deploying:
                Shot("deploy", 2, 28f, 12f, 10f);
                break;
            case Phase.Operation:
            case Phase.Secured:
                // follow whichever robot is doing the most interesting thing
                MarkhorAI best = markhors[0];
                foreach (MarkhorAI m in markhors) if (Interest(m) > Interest(best)) best = m;
                int view = best == markhors[0] ? 0 : 1;
                if (best.state == MarkhorAI.State.Engage && best.currentTarget != null)
                    ShotTowards("engage" + view + best.currentTarget.name, view, best.currentTarget.head.position, best.sector == "RIGHT" ? -10f : 10f, 7f, 5f);
                else if (best.state == MarkhorAI.State.Identify || best.state == MarkhorAI.State.AwaitingAuthorisation)
                    ShotTowards("identify" + view, view, RidgeCentre(best.sector), best.sector == "RIGHT" ? -10f : 10f, 9f, 5.5f);
                else
                    Shot("follow" + view + best.state, view, 0f, 16f, 5f);
                break;
        }
    }

    static int Interest(MarkhorAI m)
    {
        switch (m.state)
        {
            case MarkhorAI.State.Engage: return 6;
            case MarkhorAI.State.AwaitingAuthorisation: return 5;
            case MarkhorAI.State.Identify: return 4;
            case MarkhorAI.State.Climb: return 3;
            case MarkhorAI.State.Deploying: return 2;
            case MarkhorAI.State.Scan: return 2;
            default: return 0;
        }
    }
}
