using UnityEngine;

// Which "vision" each camera uses: OPTICAL, NIGHT VISION or THERMAL.
//  DAY   : everything is optical. Night vision and thermal are night tools, so T only shows a hint.
//  NIGHT : T cycles the main view  OPTICAL -> NIGHT VISION -> THERMAL.
//          Each MARKHOR feed chooses by itself: THERMAL while it scans, identifies and engages
//          (heat signatures stand out), NIGHT VISION while it moves.
public class VisionModes : MonoBehaviour
{
    public enum Mode { Optical, NightVision, Thermal }

    public static VisionModes I;
    public static Mode Main { get { return I != null ? I.main : Mode.Optical; } }

    public Shader nightVisionShader;
    public Camera mainCam;
    public Camera[] feedCams;               // same order as markhors
    public MarkhorAI[] markhors;

    Mode main = Mode.Optical;
    [HideInInspector] public float hintUntil;  // "night only" hint on the HUD

    void Awake()
    {
        I = this;
        if (nightVisionShader != null) NightVisionCam.material = new Material(nightVisionShader);
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.T)) Cycle();
        if (!DayNight.Night) main = Mode.Optical;

        Apply(mainCam, main);
        for (int i = 0; i < feedCams.Length; i++) Apply(feedCams[i], FeedMode(i));
    }

    public void Cycle()
    {
        if (!DayNight.Night)
        {
            hintUntil = Time.time + 3f;
            EventLog.Add("Night vision / thermal are night-time tools - press N for night", EventLog.Level.Info);
            return;
        }
        SetMain(main == Mode.Optical ? Mode.NightVision : main == Mode.NightVision ? Mode.Thermal : Mode.Optical);
    }

    public void SetMain(Mode m)
    {
        if (!DayNight.Night) m = Mode.Optical;
        if (m == main) return;
        main = m;
        EventLog.Add("Main view: " + Name(m), EventLog.Level.Info);
    }

    public Mode FeedMode(int i)
    {
        if (!DayNight.Night || markhors == null || i >= markhors.Length) return Mode.Optical;
        switch (markhors[i].state)
        {
            case MarkhorAI.State.Scan:
            case MarkhorAI.State.Identify:
            case MarkhorAI.State.AwaitingAuthorisation:
            case MarkhorAI.State.Engage:
                return Mode.Thermal;
            default:
                return Mode.NightVision;
        }
    }

    public static string Name(Mode m)
    {
        return m == Mode.NightVision ? "NIGHT VISION" : m == Mode.Thermal ? "THERMAL" : "OPTICAL";
    }

    static void Apply(Camera cam, Mode m)
    {
        if (cam == null) return;
        if (ThermalView.I != null) ThermalView.I.SetCamera(cam, m == Mode.Thermal);
        NightVisionCam nv = cam.GetComponent<NightVisionCam>();
        if (nv != null && nv.enabled != (m == Mode.NightVision)) nv.enabled = m == Mode.NightVision;
    }
}
