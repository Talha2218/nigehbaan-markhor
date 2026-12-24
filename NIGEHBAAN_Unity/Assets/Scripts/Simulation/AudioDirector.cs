using UnityEngine;

// Music, ambience and interface sounds - all generated in code (no audio files), like MineGuard.
//
// Music is built from two looping layers that fade with the mission phase:
//   pad     : slow minor chords (A minor -> F major), always playing softly
//   tension : low heartbeat pulse + ticking hi-hat, rises during the ambush and the engagement
// plus a one-shot major-chord "sting" when the area is secured, and a wind loop for ambience.
//
// Short sounds: radio squelch (every radio line), IED scanner beep, critical alarm,
// target-lock tone, weapon-pod servo.
public class AudioDirector : MonoBehaviour
{
    public static AudioDirector I;
    public AmbushScenario scenario;

    [Range(0, 1)] public float musicVolume = 0.7f;
    [Range(0, 1)] public float effectsVolume = 1f;

    const int Rate = 22050;
    AudioSource pad, tension, wind, crickets, ui;
    AudioClip radio, beep, alarm, lockTone, servo, sting;
    float nextBeep;
    bool stingPlayed;

    void Awake()
    {
        I = this;
        pad = Loop("Music_Pad", MakePad(), 0f);
        tension = Loop("Music_Tension", MakeTension(), 0f);
        wind = Loop("Ambience_Wind", MakeWind(), 0.1f);
        crickets = Loop("Ambience_Crickets", MakeCrickets(), 0f);
        ui = gameObject.AddComponent<AudioSource>();
        ui.spatialBlend = 0f;
        radio = MakeRadio();
        beep = Tone("beep", 0.07f, 1320f, 0f, 60f);
        lockTone = MakeLock();
        alarm = MakeAlarm();
        servo = MakeServo();
        sting = MakeSting();
    }

    AudioSource Loop(string name, AudioClip clip, float vol)
    {
        AudioSource a = gameObject.AddComponent<AudioSource>();
        a.clip = clip;
        a.loop = true;
        a.volume = vol;
        a.spatialBlend = 0f;
        a.Play();
        return a;
    }

    void Update()
    {
        if (scenario == null) return;
        // target volume of each music layer for the current phase
        float padV = 0.22f, tenV = 0f;
        switch (scenario.phase)
        {
            case AmbushScenario.Phase.IEDHold: tenV = 0.12f; break;
            case AmbushScenario.Phase.Ambush:
            case AmbushScenario.Phase.Critical: tenV = 0.42f; padV = 0.28f; break;
            case AmbushScenario.Phase.Deploying: tenV = 0.3f; break;
            case AmbushScenario.Phase.Operation:
                tenV = 0.3f;
                foreach (MarkhorAI m in scenario.markhors) if (m.state == MarkhorAI.State.Engage) tenV = 0.5f;
                break;
            case AmbushScenario.Phase.Secured: tenV = 0f; padV = 0.16f; break;
        }
        pad.volume = Mathf.MoveTowards(pad.volume, padV * musicVolume, Time.unscaledDeltaTime * 0.15f);
        tension.volume = Mathf.MoveTowards(tension.volume, tenV * musicVolume, Time.unscaledDeltaTime * 0.25f);
        bool night = DayNight.Night;
        wind.volume = (0.07f + 0.04f * Mathf.Sin(Time.time * 0.21f)) * effectsVolume * (night ? 0.6f : 1f);
        // crickets at night, quiet once the shooting starts
        bool quiet = scenario.phase >= AmbushScenario.Phase.Ambush && scenario.phase < AmbushScenario.Phase.Secured;
        crickets.volume = Mathf.MoveTowards(crickets.volume, night && !quiet ? 0.09f * effectsVolume : 0f, Time.unscaledDeltaTime * 0.1f);

        if (scenario.phase == AmbushScenario.Phase.Secured && !stingPlayed)
        {
            stingPlayed = true;
            ui.PlayOneShot(sting, 0.55f * musicVolume);
        }

        // IED scanner: beeps faster as the device gets closer (as in MineGuard)
        if (scenario.scanner != null && scenario.scanner.scanning && scenario.scanner.level > 0 && Time.time > nextBeep)
        {
            int lv = scenario.scanner.level;
            ui.pitch = 1f;
            ui.PlayOneShot(beep, 0.25f * effectsVolume * lv / 3f + 0.1f);
            nextBeep = Time.time + (lv == 3 ? 0.18f : lv == 2 ? 0.45f : 0.9f);
        }
    }

    // ------------------------------------------------------------ calls from other scripts
    public static void Radio() { if (I != null) I.ui.PlayOneShot(I.radio, 0.35f * I.effectsVolume); }
    public static void Alarm() { if (I != null) I.ui.PlayOneShot(I.alarm, 0.4f * I.effectsVolume); }
    public static void Lock() { if (I != null) I.ui.PlayOneShot(I.lockTone, 0.3f * I.effectsVolume); }

    public static void Servo(Vector3 pos)
    {
        if (I == null) return;
        GameObject g = new GameObject("Sfx_Servo");
        g.transform.position = pos;
        AudioSource a = g.AddComponent<AudioSource>();
        a.clip = I.servo;
        a.volume = 0.6f * I.effectsVolume;
        a.spatialBlend = 0.7f;
        a.minDistance = 8f;
        a.Play();
        Destroy(g, I.servo.length + 0.1f);
    }

    // ------------------------------------------------------------ sound generation
    static AudioClip Clip(string name, float[] d)
    {
        AudioClip c = AudioClip.Create(name, d.Length, 1, Rate, false);
        c.SetData(d, 0);
        return c;
    }

    // a few harmonics of one note = soft "analogue" tone
    static float Voice(float f, float t)
    {
        float w = 2f * Mathf.PI * f * t;
        return Mathf.Sin(w) + 0.35f * Mathf.Sin(2 * w) + 0.15f * Mathf.Sin(3 * w);
    }

    // 8-second loop: A minor for 4 s, F major for 4 s, smooth cross-fade, slow tremolo.
    // Frequencies are rounded to multiples of 1/8 Hz so every wave ends exactly at the loop point.
    static AudioClip MakePad()
    {
        float len = 8f;
        int n = (int)(Rate * len);
        float[] d = new float[n];
        float[] am = { 110f, 130.75f, 164.75f, 220f };
        float[] fm = { 87.25f, 110f, 130.75f, 174.625f };
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float a = 0, b = 0;
            foreach (float f in am) a += Voice(f, t);
            foreach (float f in fm) b += Voice(f, t);
            float mix = 0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * t / len);   // 0 -> 1 -> 0 over the loop
            float trem = 0.85f + 0.15f * Mathf.Sin(2f * Mathf.PI * t / 2f);
            d[i] = (a * (1 - mix) + b * mix) * 0.06f * trem;
        }
        return Clip("pad", d);
    }

    // 8-second loop at 120 bpm: heartbeat thump on each beat, hi-hat tick on the off-beat
    static AudioClip MakeTension()
    {
        float len = 8f;
        int n = (int)(Rate * len);
        float[] d = new float[n];
        System.Random r = new System.Random(5);
        float hp = 0, prev = 0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float beat = t % 0.5f;
            float kick = Mathf.Sin(2f * Mathf.PI * (55f - beat * 40f) * beat) * Mathf.Exp(-beat * 14f);
            float off = (t + 0.25f) % 0.5f;
            float white = (float)r.NextDouble() * 2f - 1f;
            hp = white - prev; prev = white;                         // crude high-pass = hiss
            float hat = hp * Mathf.Exp(-off * 60f) * 0.25f;
            // a low drone note underneath (A1)
            float drone = Mathf.Sin(2f * Mathf.PI * 55f * t) * 0.18f;
            d[i] = (kick * 0.9f + hat + drone) * 0.5f;
        }
        return Clip("tension", d);
    }

    // brown noise, faded at both ends of the loop so it repeats without a click
    static AudioClip MakeWind()
    {
        float len = 6f;
        int n = (int)(Rate * len);
        float[] d = new float[n];
        System.Random r = new System.Random(9);
        float b = 0;
        for (int i = 0; i < n; i++)
        {
            b = Mathf.Clamp(b + ((float)r.NextDouble() * 2f - 1f) * 0.02f, -1f, 1f) * 0.998f;
            d[i] = b;
        }
        int fade = Rate / 2;
        for (int i = 0; i < fade; i++)
        {
            float k = i / (float)fade;
            d[i] = d[i] * k + d[n - fade + i] * (1 - k);              // overlap the end onto the start
        }
        float[] o = new float[n - fade];
        System.Array.Copy(d, o, o.Length);
        return Clip("wind", o);
    }

    // night crickets: short 4.5 kHz chirps in groups of three, at random times (4 s loop)
    static AudioClip MakeCrickets()
    {
        float len = 4f;
        int n = (int)(Rate * len);
        float[] d = new float[n];
        System.Random r = new System.Random(17);
        for (int c = 0; c < 9; c++)
        {
            float start = (float)r.NextDouble() * (len - 0.4f);
            float pitch = 4300f + (float)r.NextDouble() * 500f;
            float vol = 0.3f + (float)r.NextDouble() * 0.5f;
            for (int k = 0; k < 3; k++)
            {
                int s0 = (int)((start + k * 0.07f) * Rate), len1 = (int)(0.045f * Rate);
                for (int j = 0; j < len1 && s0 + j < n; j++)
                {
                    float t = j / (float)Rate;
                    float env = Mathf.Sin(Mathf.PI * j / len1);
                    d[s0 + j] += Mathf.Sin(2f * Mathf.PI * pitch * t) * env * vol * 0.4f;
                }
            }
        }
        return Clip("crickets", d);
    }

    static AudioClip Tone(string name, float seconds, float f0, float f1, float decay)
    {
        int n = (int)(Rate * seconds);
        float[] d = new float[n];
        float ph = 0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float f = f1 > 0 ? Mathf.Lerp(f0, f1, t / seconds) : f0;
            ph += 2f * Mathf.PI * f / Rate;
            float env = Mathf.Min(1f, t * 400f) * Mathf.Exp(-t * decay * 0.1f) * Mathf.Min(1f, (seconds - t) * 200f);
            d[i] = Mathf.Sin(ph) * env * 0.6f;
        }
        return Clip(name, d);
    }

    // radio: short burst of squelch noise, then a 1 kHz "roger" pip
    static AudioClip MakeRadio()
    {
        int n = (int)(Rate * 0.22f);
        float[] d = new float[n];
        System.Random r = new System.Random(3);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float noise = ((float)r.NextDouble() * 2f - 1f) * (t < 0.12f ? Mathf.Exp(-t * 18f) : 0f) * 0.5f;
            float pip = t > 0.13f && t < 0.2f ? Mathf.Sin(2f * Mathf.PI * 1000f * t) * 0.35f : 0f;
            d[i] = noise + pip;
        }
        return Clip("radio", d);
    }

    // two quick rising beeps
    static AudioClip MakeLock()
    {
        int n = (int)(Rate * 0.26f);
        float[] d = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float f = t < 0.11f ? 1600f : 2100f;
            bool on = t < 0.09f || (t > 0.13f && t < 0.24f);
            d[i] = on ? Mathf.Sin(2f * Mathf.PI * f * t) * 0.4f : 0f;
        }
        return Clip("lock", d);
    }

    // two-tone warning, three times
    static AudioClip MakeAlarm()
    {
        int n = (int)(Rate * 1.5f);
        float[] d = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float f = (t % 0.5f) < 0.25f ? 880f : 660f;
            float env = (t % 0.25f) < 0.22f ? 1f : 0f;
            d[i] = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * f * t)) * 0.15f * env;   // square wave
        }
        return Clip("alarm", d);
    }

    // electric motor: rising buzz
    static AudioClip MakeServo()
    {
        int n = (int)(Rate * 0.55f);
        float[] d = new float[n];
        float ph = 0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float f = Mathf.Lerp(180f, 520f, Mathf.Clamp01(t / 0.45f));
            ph += 2f * Mathf.PI * f / Rate;
            float saw = (ph / Mathf.PI) % 2f - 1f;
            float env = Mathf.Min(1f, t * 40f) * Mathf.Clamp01((0.55f - t) * 12f);
            d[i] = saw * 0.22f * env;
        }
        return Clip("servo", d);
    }

    // A major chord swelling in and out (area secured)
    static AudioClip MakeSting()
    {
        int n = (int)(Rate * 4f);
        float[] d = new float[n];
        float[] notes = { 110f, 138.6f, 164.8f, 220f, 277.2f };
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float s = 0;
            foreach (float f in notes) s += Voice(f, t);
            float env = Mathf.Min(1f, t / 0.8f) * Mathf.Exp(-Mathf.Max(0, t - 1f) * 1.1f);
            d[i] = s * 0.07f * env;
        }
        return Clip("sting", d);
    }
}
