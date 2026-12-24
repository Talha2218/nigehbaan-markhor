using UnityEngine;

// Settings panel (Esc, or the SETTINGS button in the top bar), as in MineGuard:
// graphics quality, resolution, full screen, music / effects volume, FPS counter, quit.
public class SettingsMenu : MonoBehaviour
{
    public static SettingsMenu I;
    public static bool Open { get { return I != null && I.open; } }
    public static bool ShowFPS = true;

    bool open;
    static readonly Vector2Int[] resolutions = { new Vector2Int(1280, 720), new Vector2Int(1600, 900), new Vector2Int(1920, 1080) };

    void Awake() { I = this; }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape)) open = !open;
    }

    public void Toggle() { open = !open; }

    void OnGUI()
    {
        if (!open) return;
        HudStyle.Init();
        float s = HudStyle.Scale;
        GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1));
        GUI.depth = -10;
        float w = HudStyle.Width;

        Rect r = new Rect(w / 2 - 190, 130, 380, 406);
        HudStyle.Rect(new Rect(0, 0, w, 720), new Color(0, 0, 0, 0.35f));
        HudStyle.PanelHeader(r, "SETTINGS", "Esc to close", HudStyle.Dim);
        float y = r.y + 38;

        // quality levels defined in the project (Very Low / Low ... as in MineGuard)
        Label(r, y, "Graphics quality");
        // all quality levels of the project: Very Low ... Ultra (step with the arrows)
        string[] names = QualitySettings.names;
        int q = QualitySettings.GetQualityLevel();
        if (Choice(new Rect(r.x + 140, y, 30, 24), "<", false) && q > 0) QualitySettings.SetQualityLevel(q - 1, true);
        HudStyle.Text(new Rect(r.x + 172, y, 116, 24), "<b>" + names[q] + "</b>", new GUIStyle(HudStyle.small) { alignment = TextAnchor.MiddleCenter }, HudStyle.Cyan);
        if (Choice(new Rect(r.x + 290, y, 30, 24), ">", false) && q < names.Length - 1) QualitySettings.SetQualityLevel(q + 1, true);
        y += 36;

        Label(r, y, "Time of day");
        if (DayNight.I != null)
        {
            if (Choice(new Rect(r.x + 140, y, 74, 24), "DAY", !DayNight.Night)) DayNight.I.Set(false);
            if (Choice(new Rect(r.x + 218, y, 74, 24), "NIGHT", DayNight.Night)) DayNight.I.Set(true);
        }
        y += 36;

        Label(r, y, "Resolution");
        for (int i = 0; i < resolutions.Length; i++)
        {
            Vector2Int res = resolutions[i];
            Rect b = new Rect(r.x + 140 + i * 78, y, 74, 24);
            bool cur = Screen.width == res.x && Screen.height == res.y;
            if (Choice(b, res.x + "x" + res.y, cur)) Screen.SetResolution(res.x, res.y, Screen.fullScreen);
        }
        y += 36;

        Label(r, y, "Full screen");
        if (Choice(new Rect(r.x + 140, y, 74, 24), "ON", Screen.fullScreen)) Screen.fullScreen = true;
        if (Choice(new Rect(r.x + 218, y, 74, 24), "OFF", !Screen.fullScreen)) Screen.fullScreen = false;
        y += 36;

        if (AudioDirector.I != null)
        {
            Label(r, y, "Music volume");
            AudioDirector.I.musicVolume = GUI.HorizontalSlider(new Rect(r.x + 140, y + 6, 180, 16), AudioDirector.I.musicVolume, 0f, 1f);
            HudStyle.Text(new Rect(r.x + 328, y, 50, 20), (AudioDirector.I.musicVolume * 100).ToString("0") + "%", HudStyle.small, HudStyle.Ink);
            y += 32;
            Label(r, y, "Effects volume");
            AudioDirector.I.effectsVolume = GUI.HorizontalSlider(new Rect(r.x + 140, y + 6, 180, 16), AudioDirector.I.effectsVolume, 0f, 1f);
            HudStyle.Text(new Rect(r.x + 328, y, 50, 20), (AudioDirector.I.effectsVolume * 100).ToString("0") + "%", HudStyle.small, HudStyle.Ink);
            y += 32;
        }
        Label(r, y, "Master volume");
        AudioListener.volume = GUI.HorizontalSlider(new Rect(r.x + 140, y + 6, 180, 16), AudioListener.volume, 0f, 1f);
        HudStyle.Text(new Rect(r.x + 328, y, 50, 20), (AudioListener.volume * 100).ToString("0") + "%", HudStyle.small, HudStyle.Ink);
        y += 32;

        Label(r, y, "FPS counter");
        if (Choice(new Rect(r.x + 140, y, 74, 24), "SHOW", ShowFPS)) ShowFPS = true;
        if (Choice(new Rect(r.x + 218, y, 74, 24), "HIDE", !ShowFPS)) ShowFPS = false;
        y += 42;

        if (Choice(new Rect(r.x + 20, y, 160, 30), "RESUME", false)) open = false;
        if (Choice(new Rect(r.x + 200, y, 160, 30), "QUIT GAME", false)) Application.Quit();
    }

    static void Label(Rect panel, float y, string text)
    {
        HudStyle.Text(new Rect(panel.x + 16, y + 3, 120, 20), text, HudStyle.small, HudStyle.Dim);
    }

    // flat button; highlighted when it is the current choice
    static bool Choice(Rect b, string text, bool selected)
    {
        Color c = selected ? HudStyle.Cyan : HudStyle.Dim;
        HudStyle.Rect(b, selected ? new Color(0.1f, 0.3f, 0.36f, 0.9f) : new Color(0.08f, 0.1f, 0.14f, 0.9f));
        HudStyle.Rect(new Rect(b.x, b.yMax - 2, b.width, 2), c);
        HudStyle.Text(b, "<b>" + text + "</b>", new GUIStyle(HudStyle.small) { alignment = TextAnchor.MiddleCenter }, selected ? Color.white : HudStyle.Ink);
        return GUI.Button(b, GUIContent.none, GUIStyle.none);
    }
}
