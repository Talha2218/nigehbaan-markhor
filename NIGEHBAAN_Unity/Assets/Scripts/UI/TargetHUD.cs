using UnityEngine;

// Draws a marker over every person MARKHOR has detected, showing the identification stage:
//   UNIDENTIFIED PERSON (white, scan line) -> ANALYSING (cyan, progress bar) -> WEAPON DETECTED (amber)
//   -> TERRORIST (red) -> RISK LEVEL: CRITICAL (pulsing red) -> TARGET LOCKED (brackets close in)
//   FRIENDLY (green) for our soldiers, NEUTRALISED (grey) when down.
public class TargetHUD : MonoBehaviour
{
    public Camera cam;
    public float stageSeconds = 1.25f;      // same as ThreatIdentifier (for the progress bar)

    void OnGUI()
    {
        HudStyle.Init();
        float s = HudStyle.Scale;
        GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1));

        foreach (Identifiable t in Identifiable.All)
        {
            if (t.trackedBy == null || t.stage == Identifiable.Stage.Unseen) continue;
            if (t.stage == Identifiable.Stage.Friendly && t.StageAge > 4f) continue;
            if (t.stage == Identifiable.Stage.Neutralised && t.StageAge > 3f) continue;

            Vector3 top = cam.WorldToScreenPoint(t.head.position + Vector3.up * 0.22f);
            Vector3 feet = cam.WorldToScreenPoint(t.transform.position);
            if (top.z < 0.5f) continue;

            // screen pixels -> GUI units (y is flipped)
            Vector2 a = new Vector2(top.x / s, (Screen.height - top.y) / s);
            Vector2 b = new Vector2(feet.x / s, (Screen.height - feet.y) / s);
            float h = Mathf.Clamp(Mathf.Abs(b.y - a.y), 22f, 140f);
            float w = Mathf.Max(18f, h * 0.55f);
            Rect box = new Rect(a.x - w / 2, a.y - 4, w, h + 4);

            Color c;
            string label;
            switch (t.stage)
            {
                case Identifiable.Stage.Detected: c = Color.white; label = "UNIDENTIFIED PERSON"; break;
                case Identifiable.Stage.Analysing: c = HudStyle.Cyan; label = "ANALYSING..."; break;
                case Identifiable.Stage.WeaponSeen: c = HudStyle.Amber; label = "WEAPON DETECTED"; break;
                case Identifiable.Stage.Identified: c = HudStyle.Red; label = "TERRORIST\nHOSTILE - ARMED"; break;
                case Identifiable.Stage.RiskCritical: c = HudStyle.Red; label = "RISK LEVEL: CRITICAL"; break;
                case Identifiable.Stage.Locked: c = HudStyle.Red; label = "TARGET LOCKED"; break;
                case Identifiable.Stage.Friendly: c = HudStyle.Green; label = "FRIENDLY"; break;
                default: c = HudStyle.Dim; label = "NEUTRALISED"; break;
            }
            float pulse = 0.65f + 0.35f * Mathf.Sin(Time.time * 12f);
            if (t.stage == Identifiable.Stage.RiskCritical) c.a = pulse;

            // brackets close in when locking
            if (t.stage == Identifiable.Stage.Locked)
            {
                float k = Mathf.Clamp01(t.StageAge / 0.35f);
                float grow = Mathf.Lerp(18f, 0f, k);
                box = new Rect(box.x - grow, box.y - grow, box.width + grow * 2, box.height + grow * 2);
                // crosshair through the chest
                Vector2 mid = box.center;
                HudStyle.Rect(new Rect(mid.x - box.width * 0.7f, mid.y, box.width * 0.4f, 1.5f), c);
                HudStyle.Rect(new Rect(mid.x + box.width * 0.3f, mid.y, box.width * 0.4f, 1.5f), c);
            }
            Brackets(box, c);

            // scanning line sweeping over a new detection
            if (t.stage == Identifiable.Stage.Detected || t.stage == Identifiable.Stage.Analysing)
            {
                float y = box.y + Mathf.PingPong(Time.time * box.height * 2.2f, box.height);
                HudStyle.Rect(new Rect(box.x + 2, y, box.width - 4, 1.5f), new Color(c.r, c.g, c.b, 0.8f));
            }

            // icon above the box
            Rect icon = new Rect(box.center.x - 11, box.y - 26, 22, 22);
            Color old = GUI.color;
            GUI.color = c;
            if (t.stage == Identifiable.Stage.WeaponSeen)
                GUI.DrawTexture(new Rect(box.center.x - 16, box.y - 20, 32, 16), HudStyle.rifle);
            else
                GUI.DrawTexture(icon, HudStyle.person);
            GUI.color = old;
            if (t.stage == Identifiable.Stage.Detected || t.stage == Identifiable.Stage.Analysing)
                HudStyle.Text(new Rect(icon.xMax - 2, icon.y - 4, 20, 20), "<b>?</b>", HudStyle.label, c);
            if (t.stage == Identifiable.Stage.Identified || t.stage == Identifiable.Stage.RiskCritical || t.stage == Identifiable.Stage.Locked)
                HudStyle.Text(new Rect(icon.xMax - 1, icon.y - 4, 20, 20), "<b>!</b>", HudStyle.label, c);

            // text under the box
            Rect lr = new Rect(box.center.x - 80, box.yMax + 3, 160, 34);
            GUIStyle st = new GUIStyle(HudStyle.small) { alignment = TextAnchor.UpperCenter, fontStyle = FontStyle.Bold };
            HudStyle.Text(lr, label, st, c);
            if (t.stage == Identifiable.Stage.Analysing)
                HudStyle.Bar(new Rect(box.center.x - 30, box.yMax + 20, 60, 3), t.StageAge / stageSeconds, c);
            else if (t.stage != Identifiable.Stage.Neutralised)
            {
                GUIStyle ts = new GUIStyle(HudStyle.tiny) { alignment = TextAnchor.UpperCenter };
                float yOff = t.stage == Identifiable.Stage.Identified ? 32 : 18;
                HudStyle.Text(new Rect(box.center.x - 60, box.yMax + yOff, 120, 16),
                              t.trackedBy.unitName + "  " + t.distance.ToString("0") + " m  " + t.bearing.ToUpper(), ts, HudStyle.Dim);
            }
        }
    }

    static void Brackets(Rect r, Color c)
    {
        float l = Mathf.Max(6f, Mathf.Min(r.width, r.height) * 0.28f), th = 2f;
        HudStyle.Rect(new Rect(r.x, r.y, l, th), c); HudStyle.Rect(new Rect(r.x, r.y, th, l), c);
        HudStyle.Rect(new Rect(r.xMax - l, r.y, l, th), c); HudStyle.Rect(new Rect(r.xMax - th, r.y, th, l), c);
        HudStyle.Rect(new Rect(r.x, r.yMax - th, l, th), c); HudStyle.Rect(new Rect(r.x, r.yMax - l, th, l), c);
        HudStyle.Rect(new Rect(r.xMax - l, r.yMax - th, l, th), c); HudStyle.Rect(new Rect(r.xMax - th, r.yMax - l, th, l), c);
    }
}
