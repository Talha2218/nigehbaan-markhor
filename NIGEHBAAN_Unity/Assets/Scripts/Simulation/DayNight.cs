using UnityEngine;
using UnityEngine.Rendering;

// Day / night for the mission (key N, or Settings).
//  DAY   : bright sun, blue procedural sky, light haze. Vision: optical only.
//  NIGHT : dim blue moonlight, star sky with a moon, dark fog, Humvee headlights,
//          burning vehicles and muzzle flashes light up the valley.
//          Vision modes (T): optical -> night vision -> thermal.
// The choice is remembered (PlayerPrefs), so F5 restarts the mission in the same mode.
// Command line: -night or -day forces a mode (used by the automatic test).
public class DayNight : MonoBehaviour
{
    public static DayNight I;
    public static bool Night;

    public Light sun;                       // the directional light (sun by day, moon by night)
    public Material daySky, nightSky;
    public GameObject moon;                 // billboard disc, night only
    public Light[] headlights;              // one spot per Humvee
    public VehicleDamage[] headlightOwners; // headlight goes out when its vehicle is hit

    const string PrefKey = "nigehbaan_night";

    void Awake()
    {
        I = this;
        Night = PlayerPrefs.GetInt(PrefKey, 0) == 1;
        string[] args = System.Environment.GetCommandLineArgs();
        if (System.Array.IndexOf(args, "-night") >= 0) Night = true;
        if (System.Array.IndexOf(args, "-day") >= 0) Night = false;
        Apply();
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.N)) Set(!Night);

        for (int i = 0; i < headlights.Length; i++)
        {
            bool on = Night && !(headlightOwners[i] != null && headlightOwners[i].damaged);
            if (headlights[i].enabled != on) headlights[i].enabled = on;
        }
        // keep the moon far away in its direction, wherever the camera is
        if (moon != null && moon.activeSelf && Camera.main != null)
        {
            Transform c = Camera.main.transform;
            moon.transform.position = c.position - sun.transform.forward * 600f;
            moon.transform.rotation = Quaternion.LookRotation(moon.transform.position - c.position);
        }
    }

    public void Set(bool night)
    {
        if (night == Night) return;
        Night = night;
        PlayerPrefs.SetInt(PrefKey, night ? 1 : 0);
        PlayerPrefs.Save();
        Apply();
        EventLog.Add(night ? "Night mode - moonlight, vision modes available [T]" : "Day mode - optical view", EventLog.Level.Info);
    }

    void Apply()
    {
        EventLog.StartSeconds = Night ? 2 * 3600 + 40 * 60 : 6 * 3600 + 42 * 60;   // 02:40 or 06:42
        if (Night)
        {
            // the "sun" becomes a dim, blue-white moon from a different direction
            sun.color = new Color(0.55f, 0.66f, 0.95f);
            sun.intensity = 0.22f;
            sun.shadowStrength = 0.6f;
            sun.transform.rotation = Quaternion.Euler(32f, 140f, 0f);
            RenderSettings.skybox = nightSky;
            RenderSettings.ambientSkyColor = new Color(0.07f, 0.09f, 0.15f);
            RenderSettings.ambientEquatorColor = new Color(0.05f, 0.06f, 0.09f);
            RenderSettings.ambientGroundColor = new Color(0.03f, 0.03f, 0.04f);
            RenderSettings.fogColor = new Color(0.035f, 0.045f, 0.08f);
            RenderSettings.fogStartDistance = 50f;
            RenderSettings.fogEndDistance = 360f;
            RenderSettings.reflectionIntensity = 0.25f;
        }
        else
        {
            sun.color = new Color(1f, 0.94f, 0.84f);
            sun.intensity = 1.25f;
            sun.shadowStrength = 0.8f;
            sun.transform.rotation = Quaternion.Euler(38f, -55f, 0f);
            RenderSettings.skybox = daySky;
            RenderSettings.ambientSkyColor = new Color(0.56f, 0.63f, 0.74f);
            RenderSettings.ambientEquatorColor = new Color(0.5f, 0.5f, 0.48f);
            RenderSettings.ambientGroundColor = new Color(0.3f, 0.27f, 0.22f);
            RenderSettings.fogColor = new Color(0.69f, 0.74f, 0.8f);
            RenderSettings.fogStartDistance = 90f;
            RenderSettings.fogEndDistance = 480f;
            RenderSettings.reflectionIntensity = 1f;
        }
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.sun = sun;
        if (moon != null) moon.SetActive(Night);
        DynamicGI.UpdateEnvironment();          // refresh sky reflections for the new sky
    }

    // smoke and dust particles are not lit by the scene, so darken them at night
    public static float ParticleBrightness { get { return Night ? 0.22f : 1f; } }
}
