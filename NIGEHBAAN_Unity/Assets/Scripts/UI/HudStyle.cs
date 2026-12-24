using UnityEngine;

// Shared colours, textures and text styles for the on-screen HUD (IMGUI).
// All layout is done on a 720-pixel-high virtual screen and scaled to the real resolution.
public static class HudStyle
{
    public static readonly Color Cyan = new Color(0.35f, 0.85f, 0.95f);
    public static readonly Color Amber = new Color(1f, 0.72f, 0.2f);
    public static readonly Color Red = new Color(1f, 0.28f, 0.24f);
    public static readonly Color Green = new Color(0.4f, 0.92f, 0.5f);
    public static readonly Color Ink = new Color(0.86f, 0.91f, 0.96f);
    public static readonly Color Dim = new Color(0.55f, 0.62f, 0.7f);

    public static Texture2D white, panel, person, rifle, glass, triangle, ring, noise;
    public static GUIStyle title, header, label, small, tiny, center, big;

    public static float Scale { get { return Screen.height / 720f; } }
    public static float Width { get { return Screen.width / Scale; } }

    public static void Init()
    {
        if (white != null) return;
        white = Solid(Color.white);
        panel = Solid(new Color(0.03f, 0.06f, 0.1f, 0.8f));
        person = MakePerson();
        rifle = MakeRifle();
        glass = MakeGlass();
        triangle = MakeTriangle();
        ring = MakeRing();
        noise = MakeNoise();

        label = new GUIStyle { fontSize = 13, richText = true, normal = { textColor = Ink } };
        small = new GUIStyle(label) { fontSize = 12 };
        tiny = new GUIStyle(label) { fontSize = 10 };
        title = new GUIStyle(label) { fontSize = 15, fontStyle = FontStyle.Bold, normal = { textColor = Cyan } };
        header = new GUIStyle(label) { fontSize = 12, fontStyle = FontStyle.Bold, normal = { textColor = Cyan } };
        center = new GUIStyle(label) { alignment = TextAnchor.MiddleCenter };
        big = new GUIStyle(label) { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
    }

    static Texture2D Solid(Color c)
    {
        Texture2D t = new Texture2D(1, 1);
        t.SetPixel(0, 0, c);
        t.Apply();
        return t;
    }

    // 32x32 person silhouette (head + shoulders + body), white on transparent
    static Texture2D MakePerson()
    {
        Texture2D t = new Texture2D(32, 32, TextureFormat.RGBA32, false);
        for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
            {
                float dx = x - 15.5f;
                bool head = new Vector2(dx, y - 24f).magnitude < 5.2f;
                bool body = y < 17 && y > 1 && Mathf.Abs(dx) < 4f + (17 - y) * 0.45f && Mathf.Abs(dx) < 10f;
                t.SetPixel(x, y, head || body ? Color.white : Color.clear);
            }
        t.Apply();
        return t;
    }

    // 32x16 rifle silhouette
    static Texture2D MakeRifle()
    {
        Texture2D t = new Texture2D(32, 16, TextureFormat.RGBA32, false);
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 32; x++)
            {
                bool barrel = y >= 9 && y <= 10 && x > 18;
                bool body = y >= 7 && y <= 11 && x > 6 && x <= 20;
                bool stock = y >= 5 && y <= 10 && x <= 7;
                bool mag = y >= 2 && y < 7 && x >= 13 && x <= 15;
                bool grip = y >= 3 && y < 7 && x >= 9 && x <= 10;
                t.SetPixel(x, y, barrel || body || stock || mag || grip ? Color.white : Color.clear);
            }
        t.Apply();
        return t;
    }

    public static void Rect(Rect r, Color c)
    {
        Color old = GUI.color;
        GUI.color = c;
        GUI.DrawTexture(r, white);
        GUI.color = old;
    }

    // glass panel: dark navy gradient, thin border, cyan corner ticks
    public static void Panel(Rect r)
    {
        GUI.DrawTexture(r, glass);
        Color edge = new Color(Cyan.r, Cyan.g, Cyan.b, 0.16f);
        Rect(new Rect(r.x, r.y, r.width, 1), edge);
        Rect(new Rect(r.x, r.yMax - 1, r.width, 1), edge);
        Rect(new Rect(r.x, r.y, 1, r.height), edge);
        Rect(new Rect(r.xMax - 1, r.y, 1, r.height), edge);
        Color tick = new Color(Cyan.r, Cyan.g, Cyan.b, 0.8f);
        float k = Mathf.Min(10f, r.height / 3f);
        Rect(new Rect(r.x, r.y, k, 2), tick); Rect(new Rect(r.x, r.y, 2, k), tick);
        Rect(new Rect(r.xMax - k, r.y, k, 2), tick); Rect(new Rect(r.xMax - 2, r.y, 2, k), tick);
        Rect(new Rect(r.x, r.yMax - 2, k, 2), tick); Rect(new Rect(r.x, r.yMax - k, 2, k), tick);
        Rect(new Rect(r.xMax - k, r.yMax - 2, k, 2), tick); Rect(new Rect(r.xMax - 2, r.yMax - k, 2, k), tick);
    }

    // panel with a header row: title on the left, optional status on the right, divider line
    public static void PanelHeader(Rect r, string title, string right, Color rightColor)
    {
        Panel(r);
        Text(new Rect(r.x + 10, r.y + 5, r.width - 20, 20), title, header, Cyan);
        if (!string.IsNullOrEmpty(right))
            Text(new Rect(r.x + 10, r.y + 7, r.width - 20, 20), "<b>" + right + "</b>", new GUIStyle(tiny) { fontSize = 11, alignment = TextAnchor.UpperRight }, rightColor);
        Rect(new Rect(r.x + 10, r.y + 25, r.width - 20, 1), new Color(Cyan.r, Cyan.g, Cyan.b, 0.18f));
    }

    // straight line between two GUI points (a thin rotated rectangle)
    public static void Line(Vector2 a, Vector2 b, Color c, float width)
    {
        Vector2 d = b - a;
        float len = d.magnitude;
        if (len < 0.5f) return;
        Matrix4x4 m = GUI.matrix;
        GUIUtility.RotateAroundPivot(Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, a);
        Rect(new Rect(a.x, a.y - width / 2, len, width), c);
        GUI.matrix = m;
    }

    // texture rotated about its centre (map icons)
    public static void Icon(Texture2D tex, Vector2 centre, float size, float angle, Color c)
    {
        Matrix4x4 m = GUI.matrix;
        GUIUtility.RotateAroundPivot(angle, centre);
        Color old = GUI.color;
        GUI.color = c;
        GUI.DrawTexture(new Rect(centre.x - size / 2, centre.y - size / 2, size, size), tex);
        GUI.color = old;
        GUI.matrix = m;
    }

    // identification-stage colour and short label (shared by target HUD, feeds and map)
    public static Color StageColor(Identifiable.Stage s)
    {
        switch (s)
        {
            case Identifiable.Stage.Detected: return Color.white;
            case Identifiable.Stage.Analysing: return Cyan;
            case Identifiable.Stage.WeaponSeen: return Amber;
            case Identifiable.Stage.Identified:
            case Identifiable.Stage.RiskCritical:
            case Identifiable.Stage.Locked: return Red;
            case Identifiable.Stage.Friendly: return Green;
            default: return Dim;
        }
    }

    public static string StageShort(Identifiable.Stage s)
    {
        switch (s)
        {
            case Identifiable.Stage.Detected: return "UNIDENTIFIED";
            case Identifiable.Stage.Analysing: return "ANALYSING";
            case Identifiable.Stage.WeaponSeen: return "WEAPON";
            case Identifiable.Stage.Identified: return "TERRORIST";
            case Identifiable.Stage.RiskCritical: return "RISK CRITICAL";
            case Identifiable.Stage.Locked: return "LOCKED";
            case Identifiable.Stage.Friendly: return "FRIENDLY";
            default: return "DOWN";
        }
    }

    // vertical gradient for glass panels (lighter at the top)
    static Texture2D MakeGlass()
    {
        Texture2D t = new Texture2D(1, 32, TextureFormat.RGBA32, false);
        for (int y = 0; y < 32; y++)
        {
            float k = y / 31f;              // 0 bottom, 1 top
            t.SetPixel(0, y, new Color(0.03f + 0.03f * k, 0.06f + 0.04f * k, 0.1f + 0.05f * k, 0.78f + 0.06f * k));
        }
        t.wrapMode = TextureWrapMode.Clamp;
        t.Apply();
        return t;
    }

    // arrow / triangle pointing up (map icon for MARKHOR)
    static Texture2D MakeTriangle()
    {
        Texture2D t = new Texture2D(32, 32, TextureFormat.RGBA32, false);
        for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
            {
                // row 0 is the bottom of the texture; apex at row 29, base at row 3
                float dx = Mathf.Abs(x - 15.5f);
                bool inside = y >= 3 && y <= 29 && dx < (29 - y) * 0.45f;
                bool notch = y < 10 && dx < (10 - y) * 0.9f;
                t.SetPixel(x, y, inside && !notch ? Color.white : Color.clear);
            }
        t.Apply();
        return t;
    }

    static Texture2D MakeRing()
    {
        Texture2D t = new Texture2D(128, 128, TextureFormat.RGBA32, false);
        for (int y = 0; y < 128; y++)
            for (int x = 0; x < 128; x++)
            {
                float d = new Vector2(x - 63.5f, y - 63.5f).magnitude / 63.5f;
                float a = Mathf.Clamp01(1f - Mathf.Abs(d - 0.97f) * 40f) + (d < 1f ? 0.08f : 0f);
                t.SetPixel(x, y, new Color(1, 1, 1, a));
            }
        t.Apply();
        return t;
    }

    static Texture2D MakeNoise()
    {
        Texture2D t = new Texture2D(128, 128, TextureFormat.RGBA32, false);
        for (int y = 0; y < 128; y++)
            for (int x = 0; x < 128; x++)
            {
                float v = Random.value * 0.35f + ((y % 3 == 0) ? 0.05f : 0f);
                t.SetPixel(x, y, new Color(v, v, v * 1.1f, 1));
            }
        t.filterMode = FilterMode.Point;
        t.Apply();
        return t;
    }

    public static void Text(Rect r, string text, GUIStyle style, Color c)
    {
        Color old = style.normal.textColor;
        style.normal.textColor = new Color(0, 0, 0, 0.75f);
        GUI.Label(new Rect(r.x + 1, r.y + 1, r.width, r.height), text, style);
        style.normal.textColor = c;
        GUI.Label(r, text, style);
        style.normal.textColor = old;
    }

    public static void Bar(Rect r, float fraction, Color c)
    {
        Rect(r, new Color(1, 1, 1, 0.12f));
        Rect(new Rect(r.x, r.y, r.width * Mathf.Clamp01(fraction), r.height), c);
    }

    public static string Hex(Color c) { return ColorUtility.ToHtmlStringRGB(c); }
}
