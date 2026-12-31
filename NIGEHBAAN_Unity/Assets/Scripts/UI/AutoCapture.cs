using System.Collections;
using System.IO;
using UnityEngine;

// Automatic test run of the whole mission. Does nothing in normal play.
// Start the built game with:  NIGEHBAAN.exe -autoshot
// It plays the mission by itself (presses M and Y like the captain would),
// saves screenshots into "Shots" next to the exe, writes test_log.txt, and quits.
public class AutoCapture : MonoBehaviour
{
    public AmbushScenario scenario;

    StreamWriter log;
    string dir;
    bool done;

    void Start()
    {
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-autoshot") < 0) { enabled = false; return; }
        dir = Path.Combine(Path.GetDirectoryName(Application.dataPath), DayNight.Night ? "Shots_Night" : "Shots");
        Directory.CreateDirectory(dir);
        log = new StreamWriter(Path.Combine(dir, "test_log.txt"));
        StartCoroutine(Run());
    }

    void Update()
    {
        // hard limit so a stuck test can never hang
        if (log != null && !done && Time.time > 300f) Finish("GLOBAL TIMEOUT");
    }

    void Log(string s) { if (log == null) return; log.WriteLine("[" + Time.time.ToString("0.0") + "] " + s); log.Flush(); }

    IEnumerator Shot(string name)
    {
        yield return new WaitForEndOfFrame();
        ScreenCapture.CaptureScreenshot(Path.Combine(dir, name + ".png"));
        Log("shot " + name + "  phase=" + scenario.phase + "  M1=" + scenario.markhors[0].state + "  M2=" + scenario.markhors[1].state);
        yield return null;
    }

    // how much the robot bodies are tilted (slope alignment)
    void LogTilt()
    {
        foreach (MarkhorAI m in scenario.markhors)
        {
            Transform b = m.GetComponent<MarkhorGait>().body;
            Vector3 e = b.localEulerAngles;
            Log(m.unitName + " body pitch=" + Mathf.DeltaAngle(0, e.x).ToString("0.0") + " roll=" + Mathf.DeltaAngle(0, e.z).ToString("0.0") + "  state=" + m.state);
        }
    }

    // Night: switch the main view to a vision mode, take a picture, back to optical.
    // Day: press T once and check that the view stays OPTICAL (vision modes are night-only).
    IEnumerator VisionShot(string name, VisionModes.Mode mode)
    {
        if (VisionModes.I == null) { Log("no VisionModes"); yield break; }
        if (!DayNight.Night)
        {
            VisionModes.I.Cycle();
            yield return null;
            Log("day: T pressed -> main view " + VisionModes.Main + (VisionModes.Main == VisionModes.Mode.Optical ? "  (correct, night only)" : "  WRONG"));
            yield break;
        }
        VisionModes.I.SetMain(mode);
        yield return new WaitForSeconds(0.5f);
        yield return Shot(name);
        Log("vision main=" + VisionModes.Main + "  feed1=" + VisionModes.I.FeedMode(0) + "  feed2=" + VisionModes.I.FeedMode(1));
        if (DemoRecorder.Active) yield return new WaitForSeconds(2.5f);   // let viewers see the mode
        VisionModes.I.SetMain(VisionModes.Mode.Optical);
    }

    IEnumerator WaitFor(System.Func<bool> condition, float timeout, string what)
    {
        float end = Time.time + timeout;
        while (!condition() && Time.time < end) yield return null;
        if (!condition()) Log("TIMEOUT waiting for: " + what);
    }

    bool AnyStage(Identifiable.Stage s)
    {
        foreach (Identifiable t in Identifiable.All) if (t.hostile && t.stage == s) return true;
        return false;
    }

    bool AnyEngaging()
    {
        foreach (MarkhorAI m in scenario.markhors)
            if (m.state == MarkhorAI.State.Engage && (m.podL.Ready || m.podR.Ready)) return true;
        return false;
    }

    IEnumerator Run()
    {
        Log("test start  mode=" + (DayNight.Night ? "NIGHT" : "DAY") + "  clock=" + EventLog.Clock(0) + "  quality=" + QualitySettings.names[QualitySettings.GetQualityLevel()]);
        yield return WaitFor(() => scenario.phase == AmbushScenario.Phase.IEDHold, 60f, "IED hold");
        yield return new WaitForSeconds(2.8f);
        yield return Shot("01_ied_detected");

        yield return WaitFor(() => scenario.phase == AmbushScenario.Phase.Ambush, 60f, "ambush");
        yield return new WaitForSeconds(1.35f);
        yield return Shot("02_rpg_impact");
        yield return new WaitForSeconds(4f);
        yield return Shot("03_soldiers_dismount");
        yield return VisionShot("03b_nightvision_ambush", VisionModes.Mode.NightVision);
        if (DayNight.Night) yield return VisionShot("03c_thermal_ambush", VisionModes.Mode.Thermal);

        yield return WaitFor(() => scenario.phase == AmbushScenario.Phase.Critical, 40f, "critical");
        yield return new WaitForSeconds(1.2f);
        yield return Shot("04_situation_critical");
        Log("captain presses M (activate MARKHOR)");
        scenario.ActivateMarkhor();

        yield return new WaitForSeconds(2.4f);
        yield return Shot("05_markhor_deploy");
        yield return new WaitForSeconds(2.2f);
        yield return Shot("06_markhor_deploy2");

        yield return WaitFor(() => scenario.markhors[0].state == MarkhorAI.State.Climb, 20f, "climb");
        yield return new WaitForSeconds(3f);
        yield return Shot("07_markhor_climb");
        LogTilt();
        yield return new WaitForSeconds(1.5f);
        LogTilt();
        // side close-up of MARKHOR-1 on the slope (horns, tilted body)
        scenario.cam.views[0].distance = 2.4f;
        scenario.cam.SetView(0, false);
        scenario.cam.SetAngles(115f, 8f, 3f);
        yield return new WaitForSeconds(1.3f);
        yield return Shot("07b_markhor_closeup");

        yield return WaitFor(() => AnyStage(Identifiable.Stage.Detected), 60f, "unidentified person");
        yield return new WaitForSeconds(0.4f);
        yield return Shot("08_unidentified_person");
        yield return WaitFor(() => AnyStage(Identifiable.Stage.WeaponSeen), 20f, "weapon detected");
        yield return new WaitForSeconds(0.3f);
        yield return Shot("09_weapon_detected");
        yield return WaitFor(() => AnyStage(Identifiable.Stage.Identified) || AnyStage(Identifiable.Stage.RiskCritical), 20f, "terrorist identified");
        yield return new WaitForSeconds(0.3f);
        yield return Shot("10_terrorist_identified");
        yield return WaitFor(() => AnyStage(Identifiable.Stage.Locked), 20f, "target locked");
        yield return new WaitForSeconds(0.5f);
        yield return Shot("11_target_locked");
        yield return VisionShot("11b_thermal_locked", VisionModes.Mode.Thermal);
        if (DayNight.Night) yield return VisionShot("11c_nightvision_locked", VisionModes.Mode.NightVision);

        yield return WaitFor(() => CaptainAuthorisation.I.Waiting, 60f, "authorisation request");
        yield return new WaitForSeconds(1.5f);
        yield return Shot("12_request_to_engage");
        Log("captain presses Y (authorise engagement)");
        CaptainAuthorisation.I.Authorise();
        StartCoroutine(AutoAuthorise());

        yield return WaitFor(AnyEngaging, 20f, "engage");
        yield return new WaitForSeconds(0.5f);
        yield return Shot("13_engage");
        yield return new WaitForSeconds(1.6f);
        yield return Shot("14_engage2");

        yield return WaitFor(() => scenario.phase == AmbushScenario.Phase.Secured, 120f, "area secured");
        yield return new WaitForSeconds(1.6f);
        yield return Shot("15_area_secured");
        yield return WaitFor(() => scenario.showSummary, 20f, "summary");
        yield return new WaitForSeconds(0.5f);
        yield return Shot("16_summary");
        yield return new WaitForSeconds(1.5f);
        if (DemoRecorder.Active) yield return new WaitForSeconds(3f);
        string rp = MissionReport.lastSaved == null ? null : Path.Combine(Path.GetDirectoryName(Application.dataPath), MissionReport.lastSaved);
        Log("report saved=" + MissionReport.lastSaved + "  txt exists=" + (rp != null && File.Exists(rp + ".txt")) + "  png exists=" + (rp != null && File.Exists(rp + ".png")));
        SettingsMenu.I.Toggle();
        yield return new WaitForSeconds(0.3f);
        yield return Shot("17_settings");
        if (DemoRecorder.Active) yield return new WaitForSeconds(2.5f);
        SettingsMenu.I.Toggle();
        Finish("DONE");
    }

    // the second unit asks later: authorise it too
    IEnumerator AutoAuthorise()
    {
        while (!done)
        {
            if (CaptainAuthorisation.I.Waiting)
            {
                yield return new WaitForSeconds(1.2f);
                Log("captain presses Y (second request)");
                CaptainAuthorisation.I.Authorise();
            }
            yield return null;
        }
    }

    void Finish(string why)
    {
        if (done) return;
        done = true;
        Log("---- event feed ----");
        foreach (EventLog.Entry e in EventLog.entries) log.WriteLine(EventLog.Clock(e.time) + "  " + e.text);
        foreach (MarkhorAI m in scenario.markhors)
            Log(m.unitName + " state=" + m.state + " neutralised=" + m.neutralisedCount + " battery=" + m.battery.ToString("0") + " pos=" + m.transform.position);
        Log("terrorists left=" + scenario.TerroristsLeft);
        Log(why);
        log.Close();
        log = null;
        Application.Quit();
    }
}
