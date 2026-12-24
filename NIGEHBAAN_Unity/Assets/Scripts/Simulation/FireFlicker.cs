using UnityEngine;

// Random flicker for a fire light: intensity follows smoothed noise.
public class FireFlicker : MonoBehaviour
{
    Light l;
    float baseIntensity, seed;

    void Start()
    {
        l = GetComponent<Light>();
        baseIntensity = l.intensity;
        seed = Random.value * 100f;
    }

    void Update()
    {
        float n = Mathf.PerlinNoise(seed, Time.time * 6f);
        l.intensity = baseIntensity * (0.65f + 0.7f * n);
    }
}
