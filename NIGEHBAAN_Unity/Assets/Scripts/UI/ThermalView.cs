using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Thermal-style view for one or more cameras (switched by VisionModes; night only).
// How it works (Built-in Render Pipeline):
//  1. Every renderer gets a temperature "_Heat" through a MaterialPropertyBlock
//     (people hot, robots warm, burning vehicles hot, ground cold).
//  2. A thermal camera uses the replacement shader "NIGEHBAAN/Thermal", which turns the
//     temperature into an iron-palette colour instead of using the normal materials.
//  3. Its sky is replaced by a cold, dark background. (The shader ignores fog and lighting.)
// Each camera can be switched on its own, so the main view and the MARKHOR feeds can differ.
public class ThermalView : MonoBehaviour
{
    public static ThermalView I;

    public Shader thermalShader;

    float nextRefresh;
    MaterialPropertyBlock block;
    readonly Dictionary<Camera, CameraClearFlags> thermalCams = new Dictionary<Camera, CameraClearFlags>();

    enum Kind { Ground, Human, Robot, Vehicle, Effect }
    class Info { public Kind kind; public Component owner; }
    readonly Dictionary<Renderer, Info> cache = new Dictionary<Renderer, Info>();

    void Awake() { I = this; block = new MaterialPropertyBlock(); }

    public bool IsThermal(Camera cam) { return thermalCams.ContainsKey(cam); }

    void Update()
    {
        if (thermalCams.Count > 0 && Time.time >= nextRefresh)
        {
            nextRefresh = Time.time + 0.4f;
            Refresh();
        }
    }

    public void SetCamera(Camera cam, bool on)
    {
        if (cam == null || thermalShader == null || on == IsThermal(cam)) return;
        if (on)
        {
            thermalCams[cam] = cam.clearFlags;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.015f, 0.015f, 0.04f);
            cam.SetReplacementShader(thermalShader, "RenderType");
            Refresh();
        }
        else
        {
            cam.clearFlags = thermalCams[cam];
            cam.ResetReplacementShader();
            thermalCams.Remove(cam);
        }
    }

    // give every renderer in the scene its temperature
    void Refresh()
    {
        foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>())
            {
                Info info;
                if (!cache.TryGetValue(r, out info))
                {
                    info = Classify(r);
                    cache[r] = info;
                }
                block.Clear();
                block.SetFloat("_Heat", Heat(r, info));
                r.SetPropertyBlock(block);
            }
    }

    static Info Classify(Renderer r)
    {
        Info i = new Info { kind = Kind.Ground };
        if (r.name == "ScanRing") return i;                 // sensor graphic, not a heat source
        if (r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer) { i.kind = Kind.Effect; return i; }
        HumanRig h = r.GetComponentInParent<HumanRig>();
        if (h != null) { i.kind = Kind.Human; i.owner = h.GetComponent<Identifiable>(); return i; }
        MarkhorAI m = r.GetComponentInParent<MarkhorAI>();
        if (m != null) { i.kind = Kind.Robot; i.owner = m; return i; }
        VehicleDamage v = r.GetComponentInParent<VehicleDamage>();
        if (v != null) { i.kind = Kind.Vehicle; i.owner = v; return i; }
        if (r.GetComponentInParent<RPGProjectile>() != null) i.kind = Kind.Effect;
        return i;
    }

    static float Heat(Renderer r, Info info)
    {
        switch (info.kind)
        {
            case Kind.Human:
                Identifiable id = info.owner as Identifiable;
                if (id != null && id.stage == Identifiable.Stage.Neutralised)
                    return Mathf.Lerp(0.85f, 0.45f, id.StageAge / 25f);     // body slowly cools
                return 0.85f;
            case Kind.Robot:
                return 0.5f;                                                // motors and batteries
            case Kind.Vehicle:
                return ((VehicleDamage)info.owner).damaged ? 0.72f : 0.3f; // burning engine bay
            case Kind.Effect:
                Material m = r.sharedMaterial;
                if (FX.I != null && m == FX.I.smokeMat) return 0.22f;
                return 1f;                                                  // fire, tracers, rocket
            default:
                return 0f;
        }
    }
}
