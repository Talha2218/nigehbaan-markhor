using System.Collections;
using UnityEngine;

// All visual and sound effects in one place:
// explosions, muzzle flashes, tracers, impact dust, smoke columns, sounds.
// Particle systems are created in code (no prefabs), with materials made by the builder.
public class FX : MonoBehaviour
{
    public static FX I;

    public Material smokeMat;     // alpha blended soft puff
    public Material fireMat;      // additive soft glow
    public Material tracerMat;    // additive, for LineRenderer tracers
    public Material burnedMat;    // burnt vehicle paint
    public Material rpgMat;       // RPG rocket body

    AudioClip shot, shotFar, boom, whoosh;
    Color smokeTint;
    int nightApplied = -1;

    void Awake()
    {
        I = this;
        shot = Noise("shot", 0.14f, 22f, 0.55f, 1);
        shotFar = Noise("shotFar", 0.18f, 16f, 0.25f, 2);
        boom = Noise("boom", 1.6f, 3.2f, 0.92f, 3);
        whoosh = Noise("whoosh", 0.9f, 2.2f, 0.75f, 4);
    }

    // Smoke and dust particles are not lit by the scene, so at night their shared material is
    // darkened (otherwise grey smoke would glow against the night sky).
    void Update()
    {
        int night = DayNight.Night ? 1 : 0;
        if (night == nightApplied || smokeMat == null) return;
        if (nightApplied < 0) smokeTint = smokeMat.HasProperty("_TintColor") ? smokeMat.GetColor("_TintColor") : smokeMat.color;
        nightApplied = night;
        Color c = smokeTint * DayNight.ParticleBrightness;
        c.a = smokeTint.a;
        if (smokeMat.HasProperty("_TintColor")) smokeMat.SetColor("_TintColor", c); else smokeMat.color = c;
    }

    void OnDestroy()
    {
        // put the shared material back (matters in the editor, where it is an asset)
        if (nightApplied >= 0 && smokeMat != null)
        {
            if (smokeMat.HasProperty("_TintColor")) smokeMat.SetColor("_TintColor", smokeTint); else smokeMat.color = smokeTint;
        }
    }

    // ------------------------------------------------------------ sounds (made in code)
    // white noise with an exponential fade; "smooth" low-passes it (higher = deeper sound)
    static AudioClip Noise(string name, float seconds, float decay, float smooth, int seed)
    {
        int rate = 22050, n = (int)(rate * seconds);
        float[] d = new float[n];
        System.Random r = new System.Random(seed);
        float prev = 0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float white = (float)r.NextDouble() * 2f - 1f;
            prev = prev * smooth + white * (1f - smooth);
            d[i] = prev * Mathf.Exp(-t * decay) * (smooth > 0.8f ? 3.2f : 1.6f);
        }
        AudioClip c = AudioClip.Create(name, n, 1, rate, false);
        c.SetData(d, 0);
        return c;
    }

    public static void Sound(string which, Vector3 pos, float volume)
    {
        if (I == null) return;
        AudioClip clip = which == "boom" ? I.boom : which == "whoosh" ? I.whoosh : which == "far" ? I.shotFar : I.shot;
        GameObject g = new GameObject("Sfx");
        g.transform.position = pos;
        AudioSource a = g.AddComponent<AudioSource>();
        a.clip = clip;
        a.volume = volume;
        a.spatialBlend = 0.6f;
        a.minDistance = 25f;
        a.maxDistance = 500f;
        a.pitch = Random.Range(0.92f, 1.08f);
        a.Play();
        Destroy(g, clip.length + 0.1f);
    }

    // ------------------------------------------------------------ particle helper
    static ParticleSystem MakePS(string name, Vector3 pos, Material mat)
    {
        GameObject g = new GameObject(name);
        g.transform.position = pos;
        ParticleSystem ps = g.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        g.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
        var main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.playOnAwake = false;
        var em = ps.emission;
        em.rateOverTime = 0;
        return ps;
    }

    static Gradient Fade(Color a, Color b, float alphaStart)
    {
        Gradient g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(a, 0), new GradientColorKey(b, 1) },
                  new[] { new GradientAlphaKey(alphaStart, 0), new GradientAlphaKey(alphaStart * 0.6f, 0.4f), new GradientAlphaKey(0, 1) });
        return g;
    }

    static void Burst(ParticleSystem ps, int count, float duration)
    {
        var main = ps.main;
        main.duration = duration;
        main.loop = false;
        var em = ps.emission;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        ps.Play();
    }

    // ------------------------------------------------------------ explosion
    public static void Explosion(Vector3 p, float size)
    {
        if (I == null) return;
        // fireball
        ParticleSystem fire = MakePS("Fireball", p, I.fireMat);
        var m = fire.main;
        m.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.6f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(2f * size, 7f * size);
        m.startSize = new ParticleSystem.MinMaxCurve(1.2f * size, 2.8f * size);
        m.startColor = new Color(1f, 0.6f, 0.2f);
        var sh = fire.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.4f * size;
        var col = fire.colorOverLifetime; col.enabled = true; col.color = Fade(new Color(1f, 0.85f, 0.4f), new Color(0.6f, 0.15f, 0.05f), 1f);
        Burst(fire, 26, 0.6f);
        Destroy(fire.gameObject, 1.5f);

        // dark smoke rising
        ParticleSystem smoke = MakePS("ExplosionSmoke", p, I.smokeMat);
        m = smoke.main;
        m.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 4.5f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(1f * size, 3.5f * size);
        m.startSize = new ParticleSystem.MinMaxCurve(2f * size, 4f * size);
        m.startColor = new Color(0.22f, 0.2f, 0.18f, 0.85f);
        m.gravityModifier = -0.05f;
        sh = smoke.shape; sh.shapeType = ParticleSystemShapeType.Hemisphere; sh.radius = 0.8f * size;
        col = smoke.colorOverLifetime; col.enabled = true; col.color = Fade(new Color(0.3f, 0.27f, 0.24f), new Color(0.5f, 0.48f, 0.45f), 0.9f);
        var sz = smoke.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.6f, 1, 1.6f));
        Burst(smoke, 22, 4.5f);
        Destroy(smoke.gameObject, 5.5f);

        // flying dirt
        ParticleSystem dirt = MakePS("Dirt", p, I.smokeMat);
        m = dirt.main;
        m.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(6f * size, 13f * size);
        m.startSize = new ParticleSystem.MinMaxCurve(0.2f, 0.5f);
        m.startColor = new Color(0.35f, 0.3f, 0.22f, 1f);
        m.gravityModifier = 1.4f;
        sh = dirt.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 35f; sh.radius = 0.3f;
        dirt.transform.rotation = Quaternion.Euler(-90, 0, 0);
        Burst(dirt, 30, 1.6f);
        Destroy(dirt.gameObject, 2.5f);

        Flash(p + Vector3.up, new Color(1f, 0.6f, 0.3f), 9f * size, 22f * size, 0.45f);
        Sound("boom", p, 1f);
        OrbitCamera.Shake(p, 0.6f * size);
    }

    // ------------------------------------------------------------ small effects
    public static void Muzzle(Vector3 p, Vector3 dir, Color c, float size)
    {
        if (I == null) return;
        ParticleSystem ps = MakePS("Muzzle", p, I.fireMat);
        var m = ps.main;
        m.startLifetime = 0.06f;
        m.startSpeed = 2f;
        m.startSize = new ParticleSystem.MinMaxCurve(0.25f * size, 0.5f * size);
        m.startColor = c;
        m.simulationSpace = ParticleSystemSimulationSpace.Local;
        ps.transform.rotation = Quaternion.LookRotation(dir);
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 12; sh.radius = 0.01f;
        Burst(ps, 4, 0.1f);
        Destroy(ps.gameObject, 0.3f);
        Flash(p, c, 2.5f * size, 5f * size, 0.06f);
    }

    public static void Tracer(Vector3 a, Vector3 b, Color c, float width)
    {
        if (I == null) return;
        I.StartCoroutine(I.TracerRoutine(a, b, c, width));
    }

    IEnumerator TracerRoutine(Vector3 a, Vector3 b, Color c, float width)
    {
        GameObject g = new GameObject("Tracer");
        LineRenderer lr = g.AddComponent<LineRenderer>();
        lr.sharedMaterial = tracerMat;
        lr.positionCount = 2;
        lr.widthMultiplier = width;
        lr.numCapVertices = 2;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        float dist = Vector3.Distance(a, b);
        float speed = 380f, len = Mathf.Min(6f, dist * 0.4f);
        Vector3 dir = (b - a).normalized;
        float t = 0;
        while (t * speed < dist + len)
        {
            float head = Mathf.Min(t * speed, dist), tail = Mathf.Clamp(t * speed - len, 0, dist);
            lr.SetPosition(0, a + dir * tail);
            lr.SetPosition(1, a + dir * head);
            lr.startColor = new Color(c.r, c.g, c.b, 0.2f);
            lr.endColor = c;
            t += Time.deltaTime;
            yield return null;
        }
        Destroy(g);
    }

    public static void Impact(Vector3 p, float size)
    {
        if (I == null) return;
        ParticleSystem ps = MakePS("Impact", p, I.smokeMat);
        var m = ps.main;
        m.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.1f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 2.5f);
        m.startSize = new ParticleSystem.MinMaxCurve(0.3f * size, 0.8f * size);
        m.startColor = new Color(0.6f, 0.54f, 0.42f, 0.8f);
        m.gravityModifier = 0.2f;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Hemisphere; sh.radius = 0.1f;
        Burst(ps, 6, 1.1f);
        Destroy(ps.gameObject, 1.5f);
    }

    // a continuous smoke column (burning vehicle), parented to the vehicle
    public static ParticleSystem SmokeColumn(Transform parent, Vector3 localPos, bool withFire)
    {
        if (I == null) return null;
        ParticleSystem ps = MakePS("SmokeColumn", parent.TransformPoint(localPos), I.smokeMat);
        ps.transform.SetParent(parent, true);
        var m = ps.main;
        m.loop = true;
        m.duration = 5f;
        m.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 6f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.4f);
        m.startSize = new ParticleSystem.MinMaxCurve(1.2f, 2.4f);
        m.startColor = new Color(0.16f, 0.15f, 0.14f, 0.75f);
        m.maxParticles = 120;
        var em = ps.emission; em.rateOverTime = 9;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.4f;
        var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(0.4f, 0.9f); vel.y = new ParticleSystem.MinMaxCurve(0.2f, 0.5f); vel.z = new ParticleSystem.MinMaxCurve(0.1f, 0.3f);
        var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(new Color(0.2f, 0.19f, 0.18f), new Color(0.55f, 0.55f, 0.55f), 0.8f);
        var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.5f, 1, 2.2f));
        ps.Play();

        if (withFire)
        {
            ParticleSystem f = MakePS("Fire", parent.TransformPoint(localPos), I.fireMat);
            f.transform.SetParent(parent, true);
            var fm = f.main;
            fm.loop = true;
            fm.duration = 2f;
            fm.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.7f);
            fm.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 1.8f);
            fm.startSize = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
            fm.startColor = new Color(1f, 0.55f, 0.15f);
            fm.maxParticles = 60;
            var fe = f.emission; fe.rateOverTime = 22;
            var fs = f.shape; fs.shapeType = ParticleSystemShapeType.Sphere; fs.radius = 0.35f;
            var fc = f.colorOverLifetime; fc.enabled = true; fc.color = Fade(new Color(1f, 0.8f, 0.3f), new Color(0.8f, 0.2f, 0.05f), 1f);
            f.Play();

            // the fire lights up its surroundings (very visible at night), with a flicker
            GameObject lg = new GameObject("FireLight");
            lg.transform.SetParent(parent, false);
            lg.transform.localPosition = localPos + Vector3.up * 0.8f;
            Light fl = lg.AddComponent<Light>();
            fl.type = LightType.Point;
            fl.color = new Color(1f, 0.55f, 0.2f);
            fl.range = 16f;
            fl.intensity = 2.2f;
            fl.shadows = LightShadows.None;
            fl.renderMode = LightRenderMode.ForcePixel;
            lg.AddComponent<FireFlicker>();
        }
        return ps;
    }

    // a smoke trail that follows a moving object (RPG)
    public static ParticleSystem Trail(Transform parent)
    {
        ParticleSystem ps = MakePS("Trail", parent.position, I.smokeMat);
        ps.transform.SetParent(parent, true);
        var m = ps.main;
        m.loop = true;
        m.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2f);
        m.startSpeed = 0.2f;
        m.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.6f);
        m.startColor = new Color(0.8f, 0.78f, 0.74f, 0.7f);
        m.maxParticles = 300;
        var em = ps.emission; em.rateOverDistance = 4f;
        var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white, new Color(0.7f, 0.7f, 0.7f), 0.7f);
        var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.6f, 1, 2.5f));
        ps.Play();
        return ps;
    }

    // ------------------------------------------------------------ light flash
    public static void Flash(Vector3 p, Color c, float intensity, float range, float seconds)
    {
        if (I == null) return;
        I.StartCoroutine(I.FlashRoutine(p, c, intensity, range, seconds));
    }

    IEnumerator FlashRoutine(Vector3 p, Color c, float intensity, float range, float seconds)
    {
        GameObject g = new GameObject("Flash");
        g.transform.position = p;
        Light l = g.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = c;
        l.range = range;
        l.shadows = LightShadows.None;
        for (float t = 0; t < seconds; t += Time.deltaTime)
        {
            l.intensity = intensity * (1f - t / seconds);
            yield return null;
        }
        Destroy(g);
    }
}
