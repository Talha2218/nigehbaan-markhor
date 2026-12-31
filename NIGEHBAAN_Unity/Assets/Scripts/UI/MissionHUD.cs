using UnityEngine;

// On-screen mission display (IMGUI): status panels, event feed, radio subtitles,
// the ACTIVATE MARKHOR and AUTHORISE ENGAGEMENT buttons, banners and the mission summary.
// Priority 3 will restyle this into the full NIGEHBAAN dashboard.
public class MissionHUD : MonoBehaviour
{
    public AmbushScenario scenario;
    public ConvoyController convoy;
    public RouteScanner scanner;
    public MarkhorAI[] markhors;
    public OrbitCamera cam;
    public MiniMap map;
    public CameraFeeds feeds;
    public bool showControls = false;
    const string AgentPage = "http://127.0.0.1:8765/";   // mission agents, started with start_agents.bat

    float fps, fpsTimer;
    int frames;

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.H)) showControls = !showControls;
        if (scenario.showSummary && Input.GetKeyDown(KeyCode.Q)) Application.OpenURL(AgentPage);
        frames++;
        fpsTimer += Time.unscaledDeltaTime;
        if (fpsTimer >= 0.5f) { fps = frames / fpsTimer; frames = 0; fpsTimer = 0; }
    }

    void OnGUI()
    {
        HudStyle.Init();
        float s = HudStyle.Scale;
        GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1));
        float w = HudStyle.Width;
        float pulse = 0.6f + 0.4f * Mathf.Sin(Time.unscaledTime * 6f);

        // ---------------- top bar
        GUI.DrawTexture(new Rect(0, 0, w, 34), HudStyle.glass);
        HudStyle.Rect(new Rect(0, 34, w, 1), new Color(HudStyle.Cyan.r, HudStyle.Cyan.g, HudStyle.Cyan.b, 0.35f));
        HudStyle.Rect(new Rect(14, 9, 3, 16), HudStyle.Cyan);
        HudStyle.Text(new Rect(22, 7, 200, 22), "NIGEHBAAN", HudStyle.title, HudStyle.Cyan);
        HudStyle.Text(new Rect(122, 10, 200, 20), "COMMAND DASHBOARD", HudStyle.tiny, HudStyle.Dim);
        HudStyle.Text(new Rect(w / 2 - 200, 9, 400, 22), "OPERATION BULANDI  ·  CONVOY AMBUSH", new GUIStyle(HudStyle.label) { alignment = TextAnchor.UpperCenter }, HudStyle.Ink);
        HudStyle.Text(new Rect(w - 556, 9, 360, 22),
            "<color=#66dd77>●</color> SIMULATION   " + EventLog.Clock(EventLog.MissionTime) + (SettingsMenu.ShowFPS ? "   " + fps.ToString("0") + " FPS" : ""),
            new GUIStyle(HudStyle.label) { alignment = TextAnchor.UpperRight }, HudStyle.Ink);
        // day / night switch (also N)
        Rect dnB = new Rect(w - 190, 6, 72, 22);
        bool night = DayNight.Night;
        HudStyle.Rect(dnB, night ? new Color(0.06f, 0.08f, 0.2f, 0.95f) : new Color(0.3f, 0.24f, 0.08f, 0.9f));
        HudStyle.Rect(new Rect(dnB.x, dnB.yMax - 1, dnB.width, 1), night ? new Color(0.55f, 0.66f, 0.95f) : HudStyle.Amber);
        HudStyle.Text(dnB, "<b>" + (night ? "NIGHT" : "DAY") + "</b> <size=9>[N]</size>", new GUIStyle(HudStyle.small) { alignment = TextAnchor.MiddleCenter }, night ? new Color(0.7f, 0.8f, 1f) : HudStyle.Amber);
        if (GUI.Button(dnB, GUIContent.none, GUIStyle.none) && DayNight.I != null) DayNight.I.Set(!night);
        // settings button (also Esc)
        Rect setB = new Rect(w - 112, 6, 98, 22);
        HudStyle.Rect(setB, new Color(0.08f, 0.14f, 0.2f, 0.9f));
        HudStyle.Rect(new Rect(setB.x, setB.yMax - 1, setB.width, 1), HudStyle.Cyan);
        HudStyle.Text(setB, "<b>SETTINGS</b> <size=9>[Esc]</size>", new GUIStyle(HudStyle.small) { alignment = TextAnchor.MiddleCenter }, HudStyle.Cyan);
        if (GUI.Button(setB, GUIContent.none, GUIStyle.none) && SettingsMenu.I != null) SettingsMenu.I.Toggle();

        // ---------------- convoy panel
        Rect cp = new Rect(14, 44, 250, 108);
        string status;
        Color sc = HudStyle.Ink;
        if (scenario.phase >= AmbushScenario.Phase.Ambush && scenario.phase < AmbushScenario.Phase.Secured) { status = "HALTED - UNDER FIRE"; sc = HudStyle.Red; }
        else if (scenario.phase == AmbushScenario.Phase.Secured) { status = "HALTED - SECURE"; sc = HudStyle.Green; }
        else if (scenario.phase == AmbushScenario.Phase.IEDHold) { status = "HOLD - IED"; sc = HudStyle.Amber; }
        else status = "MOVING  " + (convoy.speed * 3.6f).ToString("0") + " km/h";
        bool lowGround = scenario.phase >= AmbushScenario.Phase.Ambush && scenario.phase < AmbushScenario.Phase.Secured;
        HudStyle.PanelHeader(cp, "CONVOY", lowGround ? "LOW GROUND" : "", HudStyle.Red);
        Line(cp, 0, "Status", status, sc);
        Color lc = RouteScanner.LevelColor(scanner.level);
        Line(cp, 1, "IED scan", scanner.scanning ? RouteScanner.LevelName(scanner.level) : "OFF", lc);
        HudStyle.Bar(new Rect(cp.x + 150, cp.y + 58, 86, 4), scanner.signal / 100f, lc);
        int damaged = 0;
        foreach (VehicleDamage v in scenario.vehicleDamage) if (v.damaged) damaged++;
        // one small block per vehicle
        for (int i = 0; i < scenario.vehicleDamage.Length; i++)
            HudStyle.Rect(new Rect(cp.x + 86 + i * 18, cp.y + 74, 14, 8), scenario.vehicleDamage[i].damaged ? HudStyle.Red : HudStyle.Green);
        Line(cp, 2, "Vehicles", "", HudStyle.Ink);
        HudStyle.Text(new Rect(cp.x + 146, cp.y + 70, 100, 20), damaged == 0 ? "ALL OK" : damaged + " DAMAGED", HudStyle.small, damaged > 0 ? HudStyle.Amber : HudStyle.Green);
        int inCover = 0;
        foreach (SoldierAgent so in scenario.soldiers) if (so.inCover) inCover++;
        Line(cp, 3, "Soldiers", inCover == 0 ? "MOUNTED (6)" : "IN COVER (" + inCover + ")", HudStyle.Ink);

        // ---------------- MARKHOR panels
        for (int i = 0; i < markhors.Length; i++)
        {
            MarkhorAI m = markhors[i];
            Rect r = new Rect(14, 160 + i * 116, 250, 108);
            Color stc = m.state == MarkhorAI.State.Engage ? HudStyle.Red
                      : m.state == MarkhorAI.State.AwaitingAuthorisation ? HudStyle.Amber
                      : m.state == MarkhorAI.State.Stowed ? HudStyle.Dim : HudStyle.Green;
            HudStyle.PanelHeader(r, m.unitName + "  <size=10><color=#8899aa>" + m.sector + "</color></size>", m.StateName, stc);
            Line(r, 0, "Battery", m.battery.ToString("0") + " %", HudStyle.Ink);
            HudStyle.Bar(new Rect(r.x + 150, r.y + 38, 86, 4), m.battery / 100f, m.battery > 30 ? HudStyle.Green : HudStyle.Amber);
            string sig = "-";
            Color sigc = HudStyle.Dim;
            int bars = 0;
            if (m.state != MarkhorAI.State.Stowed)
            {
                float d = Vector3.Distance(m.transform.position, convoy.vehicles[0].position);
                sig = d < 35 ? "STRONG" : d < 70 ? "GOOD" : "WEAK";
                sigc = d < 70 ? HudStyle.Green : HudStyle.Amber;
                bars = d < 35 ? 4 : d < 70 ? 3 : 1;
            }
            Line(r, 1, "Signal", sig, sigc);
            for (int k = 0; k < 4; k++)
                HudStyle.Rect(new Rect(r.x + 150 + k * 6, r.y + 62 - k * 2, 4, 4 + k * 2), k < bars ? sigc : new Color(1, 1, 1, 0.12f));
            Line(r, 2, "Pods", m.PodsState, m.PodsState == "STOWED" ? HudStyle.Green : HudStyle.Red);
            Line(r, 3, "Targets", m.eyes.HostilesTracked + " found  ·  " + m.eyes.LockedCount + " locked  ·  " + m.neutralisedCount + " down", HudStyle.Ink);
        }

        // ---------------- command panel (the captain's two buttons)
        Rect cmd = new Rect(14, 392, 250, 86);
        HudStyle.PanelHeader(cmd, "COMMAND", "CAPTAIN", HudStyle.Dim);
        Rect b1 = new Rect(cmd.x + 10, cmd.y + 34, 112, 42);
        Rect b2 = new Rect(cmd.x + 128, cmd.y + 34, 112, 42);
        if (scenario.phase < AmbushScenario.Phase.Critical) Button(b1, "ACTIVATE MARKHOR\n<size=9>[M]  locked</size>", HudStyle.Dim, 0, 10, false);
        else if (scenario.phase == AmbushScenario.Phase.Critical)
        {
            if (Button(b1, "ACTIVATE MARKHOR\n<size=9>[M]</size>", HudStyle.Amber, pulse, 10, true)) scenario.ActivateMarkhor();
        }
        else Button(b1, "MARKHOR\n<size=9>ACTIVE</size>", HudStyle.Green, 0, 11, false);
        bool waiting = CaptainAuthorisation.I != null && CaptainAuthorisation.I.Waiting;
        if (waiting)
        {
            if (Button(b2, "AUTHORISE (" + CaptainAuthorisation.I.LockedWaiting + ")\n<size=9>[Y]  engage</size>", HudStyle.Red, pulse, 10, true))
                CaptainAuthorisation.I.Authorise();
        }
        else Button(b2, "AUTHORISE\n<size=9>[Y]  no request</size>", HudStyle.Dim, 0, 10, false);

        // ---------------- right column: map, camera feeds, sensors
        float rx = w - 254;
        if (map != null) map.Draw(new Rect(rx, 44, 240, 200));
        if (feeds != null)
        {
            feeds.Draw(0, new Rect(rx, 252, 240, 164));
            feeds.Draw(1, new Rect(rx, 424, 240, 164));
        }
        Rect sen = new Rect(rx, 596, 240, 90);
        HudStyle.PanelHeader(sen, "SENSORS", "SIMULATED", HudStyle.Dim);
        VisionModes.Mode vm = VisionModes.Main;
        Line(sen, 0, "View", VisionModes.Name(vm) + (DayNight.Night ? "   [T]" : "   (day)"), vm == VisionModes.Mode.Thermal ? HudStyle.Amber : vm == VisionModes.Mode.NightVision ? HudStyle.Green : HudStyle.Ink);
        Line(sen, 1, "Camera", cam.CurrentName + (scenario.autoCamera ? "  (auto)" : "  (manual)") + "   [C]", HudStyle.Ink);
        Line(sen, 2, "Route", scanner.scanning ? "IED scan active" : "IED scan off", HudStyle.Ink);

        // vision-mode badge (night) or the "night only" hint (day)
        Rect tb = new Rect(274, 44, 200, 20);
        if (vm == VisionModes.Mode.Thermal)
        {
            HudStyle.Rect(tb, new Color(0.3f, 0.15f, 0.02f, 0.85f));
            HudStyle.Text(tb, "<b>THERMAL  ·  WHITE HOT</b>", new GUIStyle(HudStyle.small) { alignment = TextAnchor.MiddleCenter }, HudStyle.Amber);
        }
        else if (vm == VisionModes.Mode.NightVision)
        {
            HudStyle.Rect(tb, new Color(0.03f, 0.22f, 0.06f, 0.85f));
            HudStyle.Text(tb, "<b>NIGHT VISION  ·  GEN 3</b>", new GUIStyle(HudStyle.small) { alignment = TextAnchor.MiddleCenter }, HudStyle.Green);
        }
        if (VisionModes.I != null && Time.time < VisionModes.I.hintUntil)
        {
            Rect hb = new Rect(274, 44, 380, 20);
            HudStyle.Rect(hb, new Color(0.05f, 0.1f, 0.16f, 0.9f));
            HudStyle.Text(hb, "Night vision / thermal are night-time tools  -  press <b>N</b> for night", new GUIStyle(HudStyle.small) { alignment = TextAnchor.MiddleCenter }, HudStyle.Cyan);
        }

        // ---------------- controls (H)
        if (showControls)
        {
            Rect r = new Rect((264 + rx) / 2 - 170, 180, 340, 312);
            HudStyle.PanelHeader(r, "CONTROLS", "H to close", HudStyle.Dim);
            string[] keys =
            {
                "M          activate MARKHOR",
                "Y          authorise engagement",
                "N          day / night",
                "T          vision: optical / NV / thermal (night)",
                "F12        save screenshot",
                "Esc        settings",
                "C          camera: <b>" + cam.CurrentName + "</b>",
                "V          auto camera " + (scenario.autoCamera ? "<color=#66dd77>ON</color>" : "OFF"),
                "RMB drag   orbit  ·  wheel  zoom",
                "Space      pause",
                "F5         restart mission",
                "H          show / hide this panel",
            };
            for (int i = 0; i < keys.Length; i++)
                HudStyle.Text(new Rect(r.x + 14, r.y + 34 + i * 22, 280, 20), keys[i], HudStyle.small, HudStyle.Ink);
        }

        // ---------------- event feed
        Rect ef = new Rect(14, 486, 470, 200);
        HudStyle.PanelHeader(ef, "EVENT FEED", EventLog.entries.Count + " events", HudStyle.Dim);
        int count = Mathf.Min(9, EventLog.entries.Count);
        for (int i = 0; i < count; i++)
        {
            EventLog.Entry e = EventLog.entries[EventLog.entries.Count - count + i];
            float a = 0.55f + 0.45f * (i + 1f) / count;
            Color c = EventLog.LevelColor(e.level);
            c.a = a;
            HudStyle.Text(new Rect(ef.x + 10, ef.y + 33 + i * 18, 60, 18), EventLog.Clock(e.time), HudStyle.tiny, new Color(0.6f, 0.68f, 0.76f, a));
            HudStyle.Text(new Rect(ef.x + 66, ef.y + 31 + i * 18, ef.width - 72, 18), e.text, HudStyle.small, c);
        }

        // ---------------- radio subtitle
        if (EventLog.line != null && Time.time < EventLog.lineUntil)
        {
            string txt = "<b><color=#" + (EventLog.speaker == "CAPTAIN" ? "ffcc66" : "66ddee") + ">" + EventLog.speaker + ":</color></b>  " + EventLog.line;
            float subX = (484 + (w - 254)) / 2;
            Rect sr = new Rect(subX - 260, 720 - 30 - 46, 520, 34);
            HudStyle.Panel(sr);
            HudStyle.Text(sr, txt, new GUIStyle(HudStyle.label) { fontSize = 15, alignment = TextAnchor.MiddleCenter }, HudStyle.Ink);
        }

        // ---------------- centre banners and buttons
        float cx = (264 + rx) / 2;
        if (scenario.phase == AmbushScenario.Phase.Critical)
        {
            Rect b = new Rect(cx - 230, 52, 460, 40);
            HudStyle.Rect(b, new Color(0.45f, 0.05f, 0.04f, 0.75f * pulse + 0.2f));
            HudStyle.Text(b, "SITUATION CRITICAL - EXTRACTION BLOCKED", HudStyle.big, Color.white);
            if (Button(new Rect(cx - 140, 102, 280, 46), "ACTIVATE MARKHOR   [M]", HudStyle.Amber, pulse, 16, true))
                scenario.ActivateMarkhor();
        }
        if (CaptainAuthorisation.I != null && CaptainAuthorisation.I.Waiting)
        {
            Rect b = new Rect(cx - 230, 52, 460, 40);
            HudStyle.Rect(b, new Color(0.35f, 0.2f, 0.02f, 0.85f));
            HudStyle.Text(b, CaptainAuthorisation.I.LockedWaiting + " TARGET(S) LOCKED - REQUEST TO ENGAGE", HudStyle.big, HudStyle.Amber);
            if (Button(new Rect(cx - 150, 102, 300, 46), "AUTHORISE ENGAGEMENT   [Y]", HudStyle.Red, pulse, 16, true))
                CaptainAuthorisation.I.Authorise();
        }
        if (scenario.phase == AmbushScenario.Phase.Secured && !scenario.showSummary)
        {
            Rect b = new Rect(cx - 260, 52, 520, 40);
            HudStyle.Rect(b, new Color(0.04f, 0.3f, 0.12f, 0.85f));
            HudStyle.Text(b, "AREA SECURED - CASUALTY EXTRACTION CLEAR", HudStyle.big, Color.white);
        }

        // ---------------- mission summary
        if (scenario.showSummary)
        {
            Rect r = new Rect(cx - 210, 150, 420, 270);
            if (Button(new Rect(cx - 150, r.yMax + 8, 300, 34), "ASK THE MISSION AGENTS   [Q]", HudStyle.Cyan, 0, 13, true))
                Application.OpenURL(AgentPage);
            HudStyle.Panel(r);
            HudStyle.Text(new Rect(r.x, r.y + 12, r.width, 26), "MISSION SUMMARY", new GUIStyle(HudStyle.big) { fontSize = 18 }, HudStyle.Green);
            int total = scenario.terrorists.Length;
            int down = 0;
            foreach (MarkhorAI m in markhors) down += m.neutralisedCount;
            string[] rows =
            {
                "Mission time|" + ((int)scenario.securedTime / 60).ToString("0") + " min " + ((int)scenario.securedTime % 60).ToString("00") + " s",
                "Terrorists neutralised|" + (total - scenario.TerroristsLeft) + " / " + total,
                "MARKHOR-1 / MARKHOR-2|" + markhors[0].neutralisedCount + " / " + markhors[1].neutralisedCount,
                "IEDs detected and marked|1",
                "Vehicles damaged|" + damaged + " / 3",
                "Soldiers safe|" + inCover + " / " + scenario.soldiers.Length,
                "MARKHOR battery used|" + (100 - markhors[0].battery).ToString("0") + " % / " + (100 - markhors[1].battery).ToString("0") + " %",
            };
            for (int i = 0; i < rows.Length; i++)
            {
                string[] p = rows[i].Split('|');
                HudStyle.Text(new Rect(r.x + 30, r.y + 52 + i * 24, 220, 22), p[0], HudStyle.label, HudStyle.Dim);
                HudStyle.Text(new Rect(r.x + 230, r.y + 52 + i * 24, 170, 22), "<b>" + p[1] + "</b>", new GUIStyle(HudStyle.label) { alignment = TextAnchor.UpperRight }, HudStyle.Ink);
            }
            if (MissionReport.lastSaved != null)
                HudStyle.Text(new Rect(r.x, r.yMax - 48, r.width, 20), "Report saved: " + MissionReport.lastSaved + " (.txt / .png)", new GUIStyle(HudStyle.small) { alignment = TextAnchor.UpperCenter }, HudStyle.Cyan);
            HudStyle.Text(new Rect(r.x, r.yMax - 30, r.width, 20), "All sensor data SIMULATED  ·  F5 to restart  ·  F12 screenshot", new GUIStyle(HudStyle.small) { alignment = TextAnchor.UpperCenter }, HudStyle.Dim);
        }

        // ---------------- bottom strip
        GUI.DrawTexture(new Rect(0, 720 - 26, w, 26), HudStyle.glass);
        HudStyle.Rect(new Rect(0, 720 - 26, w, 1), new Color(HudStyle.Cyan.r, HudStyle.Cyan.g, HudStyle.Cyan.b, 0.25f));
        HudStyle.Text(new Rect(14, 720 - 22, w - 28, 20),
            "SIMULATED DATA  ·  Camera: " + cam.CurrentName + (scenario.autoCamera ? " (auto)" : " (manual)") +
            "  ·  Phase: " + scenario.phase.ToString().ToUpper() + "  ·  Zone: Valley road, ambush sector  ·  M activate  ·  Y authorise  ·  N day/night  ·  T vision  ·  C camera  ·  H help",
            HudStyle.small, HudStyle.Dim);
        if (Time.timeScale == 0f)
            HudStyle.Text(new Rect(0, 300, w, 40), "PAUSED", HudStyle.big, HudStyle.Amber);
    }

    void Line(Rect panel, int row, string name, string value, Color c)
    {
        HudStyle.Text(new Rect(panel.x + 10, panel.y + 30 + row * 20, 80, 20), name, HudStyle.small, HudStyle.Dim);
        HudStyle.Text(new Rect(panel.x + 86, panel.y + 30 + row * 20, panel.width - 92, 20), value, HudStyle.small, c);
    }

    // framed button; when not enabled it is drawn dimmed and cannot be clicked
    bool Button(Rect r, string text, Color c, float pulse, int fontSize, bool enabled)
    {
        float fill = enabled ? 0.25f + 0.12f * pulse : 0.12f;
        HudStyle.Rect(r, new Color(c.r * fill, c.g * fill, c.b * fill, 0.92f));
        Color edge = enabled ? c : new Color(c.r, c.g, c.b, 0.45f);
        HudStyle.Rect(new Rect(r.x, r.y, r.width, 2), edge);
        HudStyle.Rect(new Rect(r.x, r.yMax - 2, r.width, 2), edge);
        HudStyle.Rect(new Rect(r.x, r.y, 2, r.height), edge);
        HudStyle.Rect(new Rect(r.xMax - 2, r.y, 2, r.height), edge);
        Color tc = enabled ? Color.Lerp(c, Color.white, pulse * 0.6f) : new Color(c.r, c.g, c.b, 0.8f);
        HudStyle.Text(r, "<b>" + text + "</b>", new GUIStyle(HudStyle.label) { fontSize = fontSize, alignment = TextAnchor.MiddleCenter }, tc);
        return enabled && GUI.Button(r, GUIContent.none, GUIStyle.none);
    }
}
