using UnityEngine;

// Live camera feeds from each MARKHOR (shown on the dashboard).
// Each robot has a small camera in its head (CameraLens). At start we give every feed camera a
// RenderTexture, so it draws into an image instead of the screen; the dashboard then draws that
// image in a panel, with an overlay: unit name, OPTICAL / THERMAL, REC, crosshair and boxes
// around the people that robot is tracking.
public class CameraFeeds : MonoBehaviour
{
    public MarkhorAI[] markhors;
    public Camera[] feedCams;              // same order as markhors
    public int width = 384, height = 216;

    RenderTexture[] textures;

    void Start()
    {
        textures = new RenderTexture[feedCams.Length];
        for (int i = 0; i < feedCams.Length; i++)
        {
            textures[i] = new RenderTexture(width, height, 24);
            textures[i].name = "Feed_" + markhors[i].unitName;
            feedCams[i].targetTexture = textures[i];
            feedCams[i].depth = -5;            // render before the main camera
        }
    }

    bool Live(int i)
    {
        return markhors[i].state != MarkhorAI.State.Stowed && markhors[i].gameObject.activeInHierarchy;
    }

    // called from MissionHUD.OnGUI (GUI matrix already scaled to 720 p)
    public void Draw(int i, Rect r)
    {
        MarkhorAI m = markhors[i];
        VisionModes.Mode fm = VisionModes.I != null ? VisionModes.I.FeedMode(i) : VisionModes.Mode.Optical;
        HudStyle.PanelHeader(r, m.unitName + "  CAM", fm == VisionModes.Mode.NightVision ? "NIGHT VIS" : VisionModes.Name(fm),
            fm == VisionModes.Mode.Thermal ? HudStyle.Amber : fm == VisionModes.Mode.NightVision ? HudStyle.Green : HudStyle.Cyan);
        Rect img = new Rect(r.x + 6, r.y + 30, r.width - 12, r.height - 36);

        if (!Live(i))
        {
            // no signal: moving static
            float o = Random.value;
            GUI.DrawTextureWithTexCoords(img, HudStyle.noise, new Rect(o, Random.value, 1.5f, 1f));
            HudStyle.Text(img, "<b>NO SIGNAL</b>\n<size=10>unit stowed in vehicle</size>", HudStyle.center, HudStyle.Dim);
            return;
        }

        GUI.DrawTexture(img, textures[i], ScaleMode.ScaleAndCrop, false);

        // crosshair
        Vector2 c = img.center;
        Color ch = new Color(HudStyle.Cyan.r, HudStyle.Cyan.g, HudStyle.Cyan.b, 0.7f);
        HudStyle.Rect(new Rect(c.x - 14, c.y, 9, 1), ch);
        HudStyle.Rect(new Rect(c.x + 5, c.y, 9, 1), ch);
        HudStyle.Rect(new Rect(c.x, c.y - 14, 1, 9), ch);
        HudStyle.Rect(new Rect(c.x, c.y + 5, 1, 9), ch);

        // boxes around the people this robot is tracking
        Camera cam = feedCams[i];
        foreach (Identifiable t in Identifiable.All)
        {
            if (t.trackedBy != m || t.stage == Identifiable.Stage.Unseen) continue;
            if (t.stage == Identifiable.Stage.Friendly && t.StageAge > 4f) continue;
            Vector3 top = cam.WorldToViewportPoint(t.head.position + Vector3.up * 0.2f);
            Vector3 feet = cam.WorldToViewportPoint(t.transform.position);
            if (top.z < 0.3f) continue;
            Vector2 a = new Vector2(img.x + top.x * img.width, img.y + (1 - top.y) * img.height);
            Vector2 b = new Vector2(img.x + feet.x * img.width, img.y + (1 - feet.y) * img.height);
            if (!img.Contains(a)) continue;
            float h = Mathf.Clamp(b.y - a.y, 8f, 60f);
            float w = Mathf.Max(7f, h * 0.55f);
            Rect box = new Rect(a.x - w / 2, a.y - 2, w, h + 2);
            Color col = HudStyle.StageColor(t.stage);
            HudStyle.Rect(new Rect(box.x, box.y, box.width, 1), col);
            HudStyle.Rect(new Rect(box.x, box.yMax, box.width, 1), col);
            HudStyle.Rect(new Rect(box.x, box.y, 1, box.height), col);
            HudStyle.Rect(new Rect(box.xMax, box.y, 1, box.height), col);
            HudStyle.Text(new Rect(box.x - 30, box.yMax + 1, box.width + 60, 12), HudStyle.StageShort(t.stage),
                new GUIStyle(HudStyle.tiny) { fontSize = 8, alignment = TextAnchor.UpperCenter }, col);
        }

        // overlay text
        bool rec = Mathf.Repeat(Time.time, 1f) < 0.6f;
        HudStyle.Text(new Rect(img.x + 5, img.y + 3, 120, 14), (rec ? "<color=#ff4444>●</color> " : "   ") + "REC  " + EventLog.Clock(EventLog.MissionTime),
            new GUIStyle(HudStyle.tiny) { fontSize = 9 }, HudStyle.Ink);
        HudStyle.Text(new Rect(img.x + 5, img.yMax - 15, img.width - 10, 14), m.StateName + "   BAT " + m.battery.ToString("0") + "%",
            new GUIStyle(HudStyle.tiny) { fontSize = 9 }, HudStyle.Ink);
        HudStyle.Text(new Rect(img.x + 5, img.yMax - 15, img.width - 10, 14), "HDG " + Mathf.Repeat(m.head.eulerAngles.y, 360f).ToString("000") + "°",
            new GUIStyle(HudStyle.tiny) { fontSize = 9, alignment = TextAnchor.UpperRight }, HudStyle.Ink);
    }
}
