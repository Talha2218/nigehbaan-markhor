using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;

// Saves the mission result:
//  - when the MISSION SUMMARY appears: a screenshot (PNG) and a text report with the summary
//    numbers and the complete event log, in a "Reports" folder next to the game
//  - F12 at any time: a screenshot into the same folder
public class MissionReport : MonoBehaviour
{
    public static string lastSaved;          // shown on the summary panel
    public AmbushScenario scenario;

    bool reported;
    string dir;

    void Start()
    {
        dir = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Reports");
        lastSaved = null;
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.F12)) StartCoroutine(Screenshot("Screenshot_" + Stamp(), true));
        if (!reported && scenario.showSummary)
        {
            reported = true;
            StartCoroutine(SaveReport());
        }
    }

    static string Stamp() { return System.DateTime.Now.ToString("yyyyMMdd_HHmmss"); }

    IEnumerator Screenshot(string name, bool announce)
    {
        Directory.CreateDirectory(dir);
        yield return new WaitForEndOfFrame();
        string path = Path.Combine(dir, name + ".png");
        ScreenCapture.CaptureScreenshot(path);
        if (announce) EventLog.Add("Screenshot saved: Reports/" + name + ".png", EventLog.Level.Info);
    }

    IEnumerator SaveReport()
    {
        // let the summary panel draw once before taking the picture
        yield return new WaitForSeconds(0.6f);
        string name = "NIGEHBAAN_Report_" + Stamp();
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, name + ".txt"), BuildText(), Encoding.UTF8);
        lastSaved = "Reports/" + name;
        yield return Screenshot(name, false);
        EventLog.Add("Mission report saved: Reports/" + name + ".txt / .png", EventLog.Level.Good);
    }

    string BuildText()
    {
        AmbushScenario s = scenario;
        int damaged = 0;
        foreach (VehicleDamage v in s.vehicleDamage) if (v.damaged) damaged++;
        int safe = 0;
        foreach (SoldierAgent so in s.soldiers) if (so.inCover) safe++;
        int total = s.terrorists.Length;

        StringBuilder b = new StringBuilder();
        b.AppendLine("NIGEHBAAN - MISSION REPORT");
        b.AppendLine("Operation Bulandi - convoy ambush, valley road");
        b.AppendLine("Generated: " + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        b.AppendLine("All sensor data SIMULATED (EC-301 Computer Graphics project)");
        b.AppendLine(new string('-', 60));
        b.AppendLine("Mission time            : " + ((int)s.securedTime / 60) + " min " + ((int)s.securedTime % 60).ToString("00") + " s");
        b.AppendLine("Terrorists neutralised  : " + (total - s.TerroristsLeft) + " / " + total);
        foreach (MarkhorAI m in s.markhors)
            b.AppendLine("  " + m.unitName.PadRight(10) + " sector " + m.sector.PadRight(6) + ": " + m.neutralisedCount + " neutralised, battery used " + (100 - m.battery).ToString("0") + " %");
        b.AppendLine("IEDs detected and marked: " + SimulatedIED.All.Count);
        b.AppendLine("Vehicles damaged        : " + damaged + " / " + s.vehicleDamage.Length);
        b.AppendLine("Soldiers safe           : " + safe + " / " + s.soldiers.Length);
        b.AppendLine("Engagement authorised by: captain (every engagement)");
        b.AppendLine(new string('-', 60));
        b.AppendLine("EVENT LOG");
        foreach (EventLog.Entry e in EventLog.entries)
            b.AppendLine(EventLog.Clock(e.time) + "  " + e.text);
        return b.ToString();
    }
}
