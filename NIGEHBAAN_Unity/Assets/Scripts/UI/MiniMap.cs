using UnityEngine;

// Top-down tactical map (north up).
// At start a relief image of the whole terrain is generated once:
//   colour by height (valley sand -> rock -> snow) x hill shading (dot product of the
//   surface normal with a light direction), with the road drawn on top.
// Every frame a window of that image around the action is drawn, with icons on top:
//   convoy vehicles, soldiers, MARKHOR units (+ sensor range ring), terrorists once spotted,
//   the marked IED, and threat bearing lines from each robot to the people it is tracking.
public class MiniMap : MonoBehaviour
{
    public Terrain terrain;
    public RoadPath road;
    public AmbushScenario scenario;
    public float viewWidth = 170f;          // metres shown across the map
    public int resolution = 256;

    Texture2D relief;
    Vector3 centre;
    bool centreSet;
    float size;
    Vector3 origin;

    void Start()
    {
        TerrainData d = terrain.terrainData;
        size = d.size.x;
        origin = terrain.transform.position;
        relief = new Texture2D(resolution, resolution, TextureFormat.RGB24, false);
        relief.wrapMode = TextureWrapMode.Clamp;
        Vector3 light = new Vector3(-0.6f, 0.7f, 0.4f).normalized;     // light from the north-west

        for (int y = 0; y < resolution; y++)
            for (int x = 0; x < resolution; x++)
            {
                float u = (x + 0.5f) / resolution, v = (y + 0.5f) / resolution;
                float h = d.GetInterpolatedHeight(u, v);
                Vector3 n = d.GetInterpolatedNormal(u, v);
                float shade = 0.55f + 0.6f * Mathf.Max(0, Vector3.Dot(n, light));
                Color c;
                if (h < 6f) c = new Color(0.55f, 0.5f, 0.38f);                       // valley floor
                else if (h < 45f) c = Color.Lerp(new Color(0.5f, 0.47f, 0.4f), new Color(0.46f, 0.46f, 0.46f), (h - 6f) / 39f);
                else c = Color.Lerp(new Color(0.46f, 0.46f, 0.46f), new Color(0.86f, 0.88f, 0.92f), Mathf.Clamp01((h - 45f) / 25f));
                c *= shade;
                // darken and tint to match the dashboard
                c = Color.Lerp(c * 0.55f, new Color(0.05f, 0.09f, 0.14f), 0.35f);
                relief.SetPixel(x, y, c);
            }

        // road
        for (float s = 0; s < road.Length; s += 0.5f)
        {
            Vector3 p = road.PositionAt(s);
            int px = Mathf.RoundToInt((p.x - origin.x) / size * resolution);
            int py = Mathf.RoundToInt((p.z - origin.z) / size * resolution);
            for (int k = -1; k <= 1; k++)
                if (px + k >= 0 && px + k < resolution && py >= 0 && py < resolution)
                    relief.SetPixel(px + k, py, new Color(0.62f, 0.56f, 0.42f));
        }
        relief.Apply();
    }

    void Update()
    {
        // follow the convoy; after the ambush, hold on the ambush area (a bit ahead of the lead vehicle)
        Transform lead = scenario.convoy.vehicles[0];
        float ahead = scenario.phase >= AmbushScenario.Phase.Ambush ? 14f : 25f;
        Vector3 want = lead.position + lead.forward * ahead;
        if (!centreSet) { centre = want; centreSet = true; }
        centre = Vector3.Lerp(centre, want, Time.deltaTime * 2f);
    }

    // world position -> point inside the map rectangle
    Vector2 ToMap(Vector3 p, Rect r)
    {
        float viewHeight = viewWidth * r.height / r.width;
        float x = (p.x - (centre.x - viewWidth / 2)) / viewWidth;
        float y = (p.z - (centre.z - viewHeight / 2)) / viewHeight;
        return new Vector2(r.x + x * r.width, r.y + (1 - y) * r.height);
    }

    public void Draw(Rect panel)
    {
        if (relief == null) return;
        HudStyle.PanelHeader(panel, "TACTICAL MAP", "N ↑", HudStyle.Dim);
        Rect r = new Rect(panel.x + 6, panel.y + 30, panel.width - 12, panel.height - 36);
        float metresPerPixel = viewWidth / r.width;

        // relief image window
        float viewHeight = viewWidth * r.height / r.width;
        Rect uv = new Rect((centre.x - viewWidth / 2 - origin.x) / size, (centre.z - viewHeight / 2 - origin.z) / size, viewWidth / size, viewHeight / size);
        GUI.DrawTextureWithTexCoords(r, relief, uv);

        GUI.BeginGroup(r);
        Rect local = new Rect(0, 0, r.width, r.height);

        // grid every 25 m
        Color grid = new Color(HudStyle.Cyan.r, HudStyle.Cyan.g, HudStyle.Cyan.b, 0.07f);
        for (float gx = Mathf.Ceil((centre.x - viewWidth / 2) / 25f) * 25f; gx < centre.x + viewWidth / 2; gx += 25f)
            HudStyle.Rect(new Rect(ToMap(new Vector3(gx, 0, centre.z), local).x, 0, 1, local.height), grid);
        for (float gz = Mathf.Ceil((centre.z - viewHeight / 2) / 25f) * 25f; gz < centre.z + viewHeight / 2; gz += 25f)
            HudStyle.Rect(new Rect(0, ToMap(new Vector3(centre.x, 0, gz), local).y, local.width, 1), grid);

        // marked IED
        foreach (SimulatedIED ied in SimulatedIED.All)
            if (ied.marked)
            {
                Vector2 p = ToMap(ied.transform.position, local);
                HudStyle.Icon(HudStyle.white, p, 5f, 45f, HudStyle.Amber);
                HudStyle.Text(new Rect(p.x + 4, p.y - 7, 40, 12), "IED", new GUIStyle(HudStyle.tiny) { fontSize = 8 }, HudStyle.Amber);
            }

        // convoy vehicles (rectangles turned to the vehicle heading)
        foreach (VehicleDamage v in scenario.vehicleDamage)
        {
            Vector2 p = ToMap(v.transform.position, local);
            Matrix4x4 m = GUI.matrix;
            GUIUtility.RotateAroundPivot(v.transform.eulerAngles.y, p);
            float w = 2.3f / metresPerPixel, h = 5f / metresPerPixel;
            HudStyle.Rect(new Rect(p.x - w / 2, p.y - h / 2, w, h), v.damaged ? new Color(0.9f, 0.3f, 0.2f) : new Color(0.75f, 0.8f, 0.7f));
            GUI.matrix = m;
        }

        // soldiers
        foreach (SoldierAgent so in scenario.soldiers)
        {
            if (!so.gameObject.activeInHierarchy) continue;
            Vector2 p = ToMap(so.transform.position, local);
            HudStyle.Rect(new Rect(p.x - 2, p.y - 2, 4, 4), so.isCaptain ? HudStyle.Amber : HudStyle.Green);
        }

        // terrorists: only once a MARKHOR has seen them
        foreach (Identifiable t in Identifiable.All)
        {
            if (!t.hostile || t.stage == Identifiable.Stage.Unseen) continue;
            Vector2 p = ToMap(t.transform.position, local);
            Color c = HudStyle.StageColor(t.stage);
            if (t.stage == Identifiable.Stage.Neutralised)
            {
                HudStyle.Line(p + new Vector2(-3, -3), p + new Vector2(3, 3), c, 1.5f);
                HudStyle.Line(p + new Vector2(-3, 3), p + new Vector2(3, -3), c, 1.5f);
            }
            else HudStyle.Icon(HudStyle.white, p, 6f, 45f, c);
        }

        // MARKHOR units: sensor range ring, bearing lines, arrow
        foreach (MarkhorAI m in scenario.markhors)
        {
            if (!m.gameObject.activeInHierarchy || m.state == MarkhorAI.State.Stowed) continue;
            Vector2 p = ToMap(m.transform.position, local);
            if (m.state == MarkhorAI.State.Scan || m.state == MarkhorAI.State.Identify || m.state == MarkhorAI.State.AwaitingAuthorisation)
            {
                float rr = m.eyes.range / metresPerPixel * 2f;
                Color ringC = new Color(HudStyle.Cyan.r, HudStyle.Cyan.g, HudStyle.Cyan.b, 0.35f);
                Color old = GUI.color; GUI.color = ringC;
                GUI.DrawTexture(new Rect(p.x - rr / 2, p.y - rr / 2, rr, rr), HudStyle.ring);
                GUI.color = old;
            }
            foreach (Identifiable t in Identifiable.All)
            {
                if (t.trackedBy != m || !t.hostile) continue;
                if (t.stage == Identifiable.Stage.Unseen || t.stage == Identifiable.Stage.Neutralised) continue;
                Color c = HudStyle.StageColor(t.stage);
                c.a = t == m.currentTarget ? 1f : 0.6f;
                HudStyle.Line(p, ToMap(t.transform.position, local), c, t == m.currentTarget ? 1.6f : 1f);
            }
            HudStyle.Icon(HudStyle.triangle, p, 12f, m.transform.eulerAngles.y, HudStyle.Cyan);
            HudStyle.Text(new Rect(p.x + 6, p.y - 12, 30, 12), m.unitName.Replace("MARKHOR-", "M"), new GUIStyle(HudStyle.tiny) { fontSize = 8 }, HudStyle.Cyan);
        }
        GUI.EndGroup();

        // scale bar: 25 m
        float bar = 25f / metresPerPixel;
        HudStyle.Rect(new Rect(r.x + 6, r.yMax - 8, bar, 2), HudStyle.Ink);
        HudStyle.Text(new Rect(r.x + 10 + bar, r.yMax - 15, 50, 12), "25 m", new GUIStyle(HudStyle.tiny) { fontSize = 8 }, HudStyle.Ink);
    }
}
