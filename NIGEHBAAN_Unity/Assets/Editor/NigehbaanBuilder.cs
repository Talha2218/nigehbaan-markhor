using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// Builds the whole NIGEHBAAN prototype scene from code.
// Menu: NIGEHBAAN > Build Prototype Scene
// Everything (terrain, road, rocks, Humvees, MARKHOR, lights, camera, HUD) is created here,
// so the scene can be rebuilt at any time with one click.
public static class NigehbaanBuilder
{
    public const string SCENE = "Assets/Scenes/NIGEHBAAN.unity";

    // ---------------------------------------------------------------- terrain shape
    public const float TerrainSize = 300f;     // metres (x and z)
    public const float TerrainHeight = 100f;   // maximum height
    public const float FloorY = 2f;            // height of the valley floor / road

    // the road curves gently through the valley (centre line x for a given z)
    public static float RoadX(float z)
    {
        return 150f + 18f * Mathf.Sin(z * 0.02f) + 7f * Mathf.Sin(z * 0.05f + 1f);
    }

    static float Smooth(float a, float b, float x)
    {
        float t = Mathf.Clamp01((x - a) / (b - a));
        return t * t * (3f - 2f * t);
    }

    // height of the ground (metres) at world position x, z
    static float GroundHeight(float x, float z)
    {
        float d = Mathf.Abs(x - RoadX(z));              // distance from the road
        float side = x > RoadX(z) ? 1f : 0f;
        float slope = Smooth(8f, 80f, d);               // 0 on the valley floor, 1 high up
        float ridge = 40f + 32f * Mathf.PerlinNoise(z * 0.011f + side * 17f, 3.1f + side * 5f);
        float bumps = (Mathf.PerlinNoise(x * 0.045f, z * 0.045f) - 0.5f) * 9f
                    + (Mathf.PerlinNoise(x * 0.12f + 40f, z * 0.12f) - 0.5f) * 3f;
        float floorBumps = (Mathf.PerlinNoise(x * 0.08f, z * 0.08f) - 0.5f) * 0.6f * Smooth(5f, 9f, d);
        float h = FloorY + floorBumps + Mathf.Pow(slope, 1.35f) * ridge + bumps * slope + Mathf.Max(0f, d - 80f) * 0.12f;
        return Mathf.Clamp(h, 0f, TerrainHeight - 1f);
    }

    // ---------------------------------------------------------------- helpers
    static Dictionary<string, Material> mats = new Dictionary<string, Material>();

    static Texture2D SaveTex(string name, int size, System.Func<int, int, Color> f, bool alpha = false)
    {
        Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, false);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++) t.SetPixel(x, y, f(x, y));
        string path = "Assets/Textures/" + name + ".png";
        File.WriteAllBytes(path, t.EncodeToPNG());
        AssetDatabase.ImportAsset(path);
        TextureImporter ti = (TextureImporter)AssetImporter.GetAtPath(path);
        ti.alphaIsTransparency = alpha;
        ti.wrapMode = alpha ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
        ti.maxTextureSize = 512;
        ti.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // tileable noise (wraps at the texture edge so the terrain has no seams)
    static float TileNoise(int x, int y, int size, float freq, float seed)
    {
        float u = x / (float)size, v = y / (float)size;
        float a = u * Mathf.PI * 2f, b = v * Mathf.PI * 2f;
        float r = freq / (Mathf.PI * 2f);
        // sample noise on a torus so it repeats
        return Mathf.PerlinNoise(seed + r * Mathf.Cos(a) + r * Mathf.Sin(b) * 0.37f, seed * 0.5f + r * Mathf.Sin(a) + r * Mathf.Cos(b) * 0.37f);
    }

    static Material Mat(string name, Color c, float smooth = 0.2f, float metal = 0f, Texture2D tex = null, bool emissive = false)
    {
        string path = "Assets/Materials/" + name + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Standard")); AssetDatabase.CreateAsset(m, path); }
        m.color = c;
        m.SetFloat("_Glossiness", smooth);
        m.SetFloat("_Metallic", metal);
        m.mainTexture = tex;
        if (emissive)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * 1.6f);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        }
        else m.DisableKeyword("_EMISSION");
        m.enableInstancing = true;
        EditorUtility.SetDirty(m);
        mats[name] = m;
        return m;
    }

    // A primitive with a material. Colliders are removed unless asked for
    // (each vehicle / robot gets one simple collider on its root instead).
    static Transform Prim(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale,
                          string mat, Vector3 euler = default(Vector3), bool collider = false)
    {
        GameObject g = GameObject.CreatePrimitive(type);
        g.name = name;
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localEulerAngles = euler;
        g.transform.localScale = scale;
        g.GetComponent<Renderer>().sharedMaterial = mats[mat];
        if (!collider) Object.DestroyImmediate(g.GetComponent<Collider>());
        return g.transform;
    }

    static Transform Box(string name, Transform parent, Vector3 pos, Vector3 scale, string mat, Vector3 euler = default(Vector3))
    {
        return Prim(PrimitiveType.Cube, name, parent, pos, scale, mat, euler);
    }

    static Transform Empty(string name, Transform parent, Vector3 pos, Vector3 euler = default(Vector3))
    {
        Transform t = new GameObject(name).transform;
        t.SetParent(parent, false);
        t.localPosition = pos;
        t.localEulerAngles = euler;
        return t;
    }

    // ---------------------------------------------------------------- textures & materials
    static Texture2D grassTex, rockTex, roadTex, snowTex, camoTex, burnedTex, woodlandTex, softTex, smokeTex, ringTex;

    static void MakeTextures()
    {
        System.Random r = new System.Random(7);
        grassTex = SaveTex("DryGrass", 256, (x, y) =>
        {
            float n = TileNoise(x, y, 256, 6f, 1f) * 0.6f + TileNoise(x, y, 256, 24f, 4f) * 0.4f - 0.5f;
            float sp = r.NextDouble() < 0.04 ? -0.07f : 0f;
            return new Color(0.50f + n * 0.16f + sp, 0.46f + n * 0.14f + sp, 0.30f + n * 0.08f + sp);
        });
        rockTex = SaveTex("Rock", 256, (x, y) =>
        {
            float n = TileNoise(x, y, 256, 5f, 9f) * 0.5f + TileNoise(x, y, 256, 30f, 2f) * 0.5f - 0.5f;
            // cracks: thin dark lines where a ridged noise is near zero (no directional streaks)
            float rid = Mathf.Abs(TileNoise(x, y, 256, 7f, 3f) - 0.5f);
            float streak = rid < 0.025f ? -0.09f : rid < 0.05f ? -0.03f : 0f;
            return new Color(0.47f + n * 0.2f + streak, 0.44f + n * 0.18f + streak, 0.40f + n * 0.16f + streak);
        });
        roadTex = SaveTex("RoadDirt", 256, (x, y) =>
        {
            float n = TileNoise(x, y, 256, 10f, 5f) * 0.6f + TileNoise(x, y, 256, 40f, 8f) * 0.4f - 0.5f;
            float pebble = r.NextDouble() < 0.05 ? 0.08f : 0f;
            return new Color(0.58f + n * 0.12f + pebble, 0.52f + n * 0.1f + pebble, 0.42f + n * 0.08f + pebble);
        });
        snowTex = SaveTex("Snow", 128, (x, y) =>
        {
            float n = TileNoise(x, y, 128, 6f, 11f) - 0.5f;
            return new Color(0.88f + n * 0.08f, 0.9f + n * 0.08f, 0.95f + n * 0.05f);
        });
        camoTex = SaveTex("DesertCamo", 256, (x, y) =>
        {
            float a = TileNoise(x, y, 256, 4f, 21f), b = TileNoise(x, y, 256, 5f, 33f);
            if (a > 0.63f) return new Color(0.47f, 0.38f, 0.25f);
            if (b > 0.62f) return new Color(0.74f, 0.66f, 0.49f);
            return new Color(0.64f, 0.56f, 0.40f);
        });
        // burnt Humvee paint: the desert camo pattern darkened, with soot and rusty patches
        burnedTex = SaveTex("BurnedCamo", 256, (x, y) =>
        {
            float a = TileNoise(x, y, 256, 4f, 21f), b = TileNoise(x, y, 256, 5f, 33f);
            Color c = a > 0.6f ? new Color(0.36f, 0.3f, 0.22f) : b > 0.62f ? new Color(0.42f, 0.36f, 0.26f) : new Color(0.38f, 0.33f, 0.25f);
            float soot = TileNoise(x, y, 256, 6f, 71f);
            float rust = TileNoise(x, y, 256, 9f, 83f);
            c *= Mathf.Lerp(0.75f, 0.15f, Mathf.Clamp01((soot - 0.35f) * 2.5f));
            if (rust > 0.68f) c = Color.Lerp(c, new Color(0.35f, 0.17f, 0.08f), 0.6f);
            return c;
        });
        // soldiers' green woodland camouflage
        woodlandTex = SaveTex("WoodlandCamo", 128, (x, y) =>
        {
            float a = TileNoise(x, y, 128, 5f, 51f), b = TileNoise(x, y, 128, 6f, 63f), c = TileNoise(x, y, 128, 7f, 77f);
            if (a > 0.64f) return new Color(0.16f, 0.17f, 0.11f);
            if (b > 0.62f) return new Color(0.40f, 0.36f, 0.24f);
            if (c > 0.6f) return new Color(0.22f, 0.30f, 0.16f);
            return new Color(0.32f, 0.38f, 0.22f);
        });
        // effects: soft round particle, cloudy smoke puff, scanner ring
        softTex = SaveTex("FX_Soft", 64, (x, y) =>
        {
            float d = new Vector2(x - 31.5f, y - 31.5f).magnitude / 31.5f;
            float a = Mathf.Clamp01(1f - d);
            return new Color(1, 1, 1, a * a);
        }, true);
        smokeTex = SaveTex("FX_Smoke", 64, (x, y) =>
        {
            float d = new Vector2(x - 31.5f, y - 31.5f).magnitude / 31.5f;
            float n = Mathf.PerlinNoise(x * 0.12f, y * 0.12f) * 0.6f + Mathf.PerlinNoise(x * 0.3f + 5, y * 0.3f) * 0.4f;
            float a = Mathf.Clamp01(1f - d) * (0.5f + n * 0.7f);
            return new Color(1, 1, 1, Mathf.Clamp01(a * 1.3f));
        }, true);
        ringTex = SaveTex("FX_Ring", 128, (x, y) =>
        {
            float d = new Vector2(x - 63.5f, y - 63.5f).magnitude / 63.5f;
            float a = Mathf.Clamp01(1f - Mathf.Abs(d - 0.9f) * 14f) + (d < 0.88f ? 0.1f * d : 0);
            return new Color(1, 1, 1, d > 1 ? 0 : a);
        }, true);
    }

    static Material FxMat(string name, string shader, Texture2D tex, Color tint)
    {
        string path = "Assets/Materials/" + name + ".mat";
        AssetDatabase.DeleteAsset(path);
        Shader sh = Shader.Find(shader);
        if (sh == null) sh = Shader.Find("Sprites/Default");
        Material m = new Material(sh);
        m.mainTexture = tex;
        if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", tint);
        else m.color = tint;
        AssetDatabase.CreateAsset(m, path);
        mats[name] = m;
        return m;
    }

    static void MakeMaterials()
    {
        // Humvee
        Mat("HV_Paint", Color.white, 0.18f, 0f, camoTex);
        Mat("HV_PaintPlain", new Color(0.62f, 0.54f, 0.38f), 0.15f);
        Mat("HV_Tyre", new Color(0.07f, 0.07f, 0.07f), 0.1f);
        Mat("HV_Hub", new Color(0.35f, 0.33f, 0.27f), 0.25f, 0.3f);
        Mat("HV_Dark", new Color(0.12f, 0.12f, 0.11f), 0.2f);
        Mat("HV_Glass", new Color(0.12f, 0.17f, 0.2f), 0.9f, 0.2f);
        Mat("HV_Light", new Color(1f, 0.92f, 0.7f), 0.5f, 0f, null, true);
        Mat("HV_Gun", new Color(0.1f, 0.1f, 0.1f), 0.45f, 0.6f);
        Mat("Sensor_Green", new Color(0.25f, 1f, 0.45f), 0.5f, 0f, null, true);
        // MARKHOR
        Mat("MK_Graphite", new Color(0.17f, 0.18f, 0.19f), 0.38f, 0.35f);
        Mat("MK_Charcoal", new Color(0.09f, 0.09f, 0.1f), 0.3f, 0.3f);
        Mat("MK_Panel", new Color(0.32f, 0.33f, 0.35f), 0.4f, 0.3f);
        Mat("MK_Rubber", new Color(0.05f, 0.05f, 0.05f), 0.08f);
        Mat("MK_Cyan", new Color(0.2f, 0.85f, 1f), 0.6f, 0f, null, true);
        Mat("MK_Amber", new Color(1f, 0.62f, 0.1f), 0.6f, 0f, null, true);
        Mat("MK_Lens", new Color(0.05f, 0.25f, 0.3f), 0.95f, 0.2f, null, true);
        // environment
        Mat("Rock", Color.white, 0.08f, 0f, rockTex);
        Mat("Burned", Color.white, 0.08f, 0f, burnedTex);
        Mat("IED", new Color(0.3f, 0.27f, 0.2f), 0.1f);
        Mat("MarkerRed", new Color(1f, 0.15f, 0.1f), 0.4f, 0f, null, true);
        // soldiers
        Mat("SO_Uniform", Color.white, 0.1f, 0f, woodlandTex);
        Mat("SO_Gear", new Color(0.22f, 0.25f, 0.15f), 0.15f);
        Mat("Skin", new Color(0.72f, 0.54f, 0.4f), 0.2f);
        Mat("Boots", new Color(0.08f, 0.07f, 0.06f), 0.2f);
        // terrorists: dusty mountain clothing, dark chest rig and head wrap
        Mat("TR_Cloth", new Color(0.43f, 0.39f, 0.33f), 0.08f);
        Mat("TR_Vest", new Color(0.23f, 0.19f, 0.14f), 0.12f);
        Mat("TR_Wrap", new Color(0.17f, 0.17f, 0.18f), 0.1f);
        Mat("Weapon", new Color(0.09f, 0.09f, 0.09f), 0.4f, 0.5f);
        Mat("RPGTube", new Color(0.28f, 0.3f, 0.2f), 0.25f, 0.2f);
        // effects
        FxMat("FX_SmokeMat", "Legacy Shaders/Particles/Alpha Blended", smokeTex, new Color(0.5f, 0.5f, 0.5f, 0.5f));
        FxMat("FX_FireMat", "Legacy Shaders/Particles/Additive", softTex, new Color(0.5f, 0.5f, 0.5f, 0.5f));
        FxMat("FX_TracerMat", "Legacy Shaders/Particles/Additive", softTex, new Color(0.6f, 0.6f, 0.6f, 0.6f));
        FxMat("FX_RingMat", "Sprites/Default", ringTex, Color.white);
    }

    // ---------------------------------------------------------------- terrain
    static Terrain BuildTerrain()
    {
        TerrainData td = new TerrainData();
        td.heightmapResolution = 257;
        td.alphamapResolution = 256;
        td.baseMapResolution = 256;
        td.size = new Vector3(TerrainSize, TerrainHeight, TerrainSize);
        // save the asset first, so the paint (alphamap) textures are stored inside it
        AssetDatabase.CreateAsset(td, "Assets/Terrain/Valley.asset");

        int hr = td.heightmapResolution;
        float[,] h = new float[hr, hr];
        for (int zi = 0; zi < hr; zi++)
            for (int xi = 0; xi < hr; xi++)
            {
                float x = xi / (float)(hr - 1) * TerrainSize;
                float z = zi / (float)(hr - 1) * TerrainSize;
                h[zi, xi] = GroundHeight(x, z) / TerrainHeight;
            }
        td.SetHeights(0, 0, h);

        // paint: 0 dry grass, 1 rock, 2 road, 3 snow
        TerrainLayer[] layers =
        {
            Layer("Grass", grassTex, 7f),
            Layer("Rock", rockTex, 13f),
            Layer("Road", roadTex, 5f),
            Layer("Snow", snowTex, 12f),
        };
        td.terrainLayers = layers;

        int ar = td.alphamapResolution;
        float[,,] a = new float[ar, ar, 4];
        for (int zi = 0; zi < ar; zi++)
            for (int xi = 0; xi < ar; xi++)
            {
                float u = (xi + 0.5f) / ar, v = (zi + 0.5f) / ar;
                float x = u * TerrainSize, z = v * TerrainSize;
                float d = Mathf.Abs(x - RoadX(z));
                float height = td.GetInterpolatedHeight(u, v);
                float steep = td.GetSteepness(u, v);

                float road = 1f - Smooth(3.2f, 5.5f, d);
                float rock = Smooth(24f, 36f, steep) + (Mathf.PerlinNoise(x * 0.07f, z * 0.07f) - 0.5f) * 0.4f * Smooth(10f, 25f, d);
                rock = Mathf.Clamp01(rock) * (1f - road);
                float snow = Smooth(52f, 62f, height + (Mathf.PerlinNoise(x * 0.05f, z * 0.05f) - 0.5f) * 10f) * (1f - Smooth(38f, 50f, steep));
                snow = Mathf.Clamp01(snow) * (1f - road);
                float grass = Mathf.Max(0f, 1f - road - rock - snow);
                float sum = grass + rock + road + snow;
                a[zi, xi, 0] = grass / sum;
                a[zi, xi, 1] = rock / sum;
                a[zi, xi, 2] = road / sum;
                a[zi, xi, 3] = snow / sum;
            }
        td.SetAlphamaps(0, 0, a);
        EditorUtility.SetDirty(td);
        AssetDatabase.SaveAssets();

        GameObject go = Terrain.CreateTerrainGameObject(td);
        go.name = "Terrain_Valley";
        Terrain t = go.GetComponent<Terrain>();
        t.heightmapPixelError = 6;
        t.basemapDistance = 160;
        t.drawTreesAndFoliage = false;
        t.drawInstanced = false;           // so the thermal replacement shader can draw the terrain
        t.shadowCastingMode = ShadowCastingMode.On;
        return t;
    }

    static TerrainLayer Layer(string name, Texture2D tex, float tile)
    {
        TerrainLayer l = new TerrainLayer();
        l.diffuseTexture = tex;
        l.tileSize = new Vector2(tile, tile);
        l.smoothness = 0.05f;
        AssetDatabase.CreateAsset(l, "Assets/Terrain/" + name + ".terrainlayer");
        return l;
    }

    // ---------------------------------------------------------------- road path
    static RoadPath BuildRoad(Terrain t)
    {
        RoadPath road = new GameObject("RoadPath").AddComponent<RoadPath>();
        for (float z = 4f; z <= TerrainSize - 4f; z += 4f)
        {
            Vector3 p = new Vector3(RoadX(z), 0, z);
            p.y = t.SampleHeight(p);
            road.points.Add(p);
        }
        return road;
    }

    // ---------------------------------------------------------------- rocks
    static Mesh[] rockMeshes;

    // low-poly rock: a subdivided icosahedron pushed in and out with noise, flat shaded
    static Mesh MakeRockMesh(int seed)
    {
        float g = (1f + Mathf.Sqrt(5f)) / 2f;
        List<Vector3> v = new List<Vector3>
        {
            new Vector3(-1, g, 0), new Vector3(1, g, 0), new Vector3(-1, -g, 0), new Vector3(1, -g, 0),
            new Vector3(0, -1, g), new Vector3(0, 1, g), new Vector3(0, -1, -g), new Vector3(0, 1, -g),
            new Vector3(g, 0, -1), new Vector3(g, 0, 1), new Vector3(-g, 0, -1), new Vector3(-g, 0, 1)
        };
        int[] f =
        {
            0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
            3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1
        };
        // subdivide once
        Dictionary<long, int> mid = new Dictionary<long, int>();
        System.Func<int, int, int> Mid = (i, j) =>
        {
            long key = i < j ? ((long)i << 32) + j : ((long)j << 32) + i;
            int k;
            if (mid.TryGetValue(key, out k)) return k;
            v.Add((v[i] + v[j]) * 0.5f);
            mid[key] = v.Count - 1;
            return v.Count - 1;
        };
        List<int> f2 = new List<int>();
        for (int i = 0; i < f.Length; i += 3)
        {
            int a = f[i], b = f[i + 1], c = f[i + 2];
            int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
            f2.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
        }
        // push vertices in / out
        System.Random r = new System.Random(seed);
        for (int i = 0; i < v.Count; i++)
        {
            Vector3 n = v[i].normalized;
            float k = 0.78f + (float)r.NextDouble() * 0.36f;
            v[i] = n * k;
        }
        // flat shading: every triangle gets its own 3 vertices
        List<Vector3> fv = new List<Vector3>();
        List<int> ft = new List<int>();
        for (int i = 0; i < f2.Count; i += 3)
        {
            Vector3 a = v[f2[i]], b = v[f2[i + 1]], c = v[f2[i + 2]];
            Vector3 normal = Vector3.Cross(b - a, c - a);
            if (Vector3.Dot(normal, a + b + c) < 0) { Vector3 tmp = b; b = c; c = tmp; }   // face outwards (Unity winding)
            int s = fv.Count;
            fv.Add(a); fv.Add(b); fv.Add(c);
            ft.Add(s); ft.Add(s + 1); ft.Add(s + 2);
        }
        Mesh m = new Mesh { name = "Rock" + seed };
        m.SetVertices(fv);
        m.SetTriangles(ft, 0);
        Vector2[] uv = new Vector2[fv.Count];
        for (int i = 0; i < fv.Count; i++) uv[i] = new Vector2(fv[i].x + fv[i].y * 0.5f, fv[i].z + fv[i].y * 0.5f);
        m.uv = uv;
        m.RecalculateNormals();
        m.RecalculateBounds();
        AssetDatabase.CreateAsset(m, "Assets/Terrain/RockMesh" + seed + ".asset");
        return m;
    }

    static void BuildRocks(Terrain t)
    {
        rockMeshes = new[] { MakeRockMesh(1), MakeRockMesh(2), MakeRockMesh(3), MakeRockMesh(4) };
        Transform parent = new GameObject("Rocks").transform;
        System.Random r = new System.Random(42);
        int placed = 0, tries = 0;
        while (placed < 90 && tries < 2000)
        {
            tries++;
            float z = 10f + (float)r.NextDouble() * (TerrainSize - 20f);
            float side = r.NextDouble() < 0.5 ? -1f : 1f;
            // most rocks near the road (cover), some up the slopes
            float d = r.NextDouble() < 0.55 ? 7f + (float)r.NextDouble() * 16f : 20f + (float)r.NextDouble() * 70f;
            float x = RoadX(z) + side * d;
            if (x < 5 || x > TerrainSize - 5) continue;
            if (Blocked(new Vector3(x, 0, z))) continue;      // keep robot paths and positions clear
            float size = d < 25f ? 0.8f + (float)r.NextDouble() * 2.2f : 1.5f + (float)r.NextDouble() * 4f;

            Vector3 p = new Vector3(x, 0, z);
            p.y = t.SampleHeight(p) - size * 0.25f;
            GameObject g = new GameObject("Rock_" + placed);
            g.transform.SetParent(parent, false);
            g.transform.position = p;
            g.transform.rotation = Quaternion.Euler((float)r.NextDouble() * 20f, (float)r.NextDouble() * 360f, (float)r.NextDouble() * 20f);
            g.transform.localScale = new Vector3(size * (0.9f + (float)r.NextDouble() * 0.6f), size * (0.55f + (float)r.NextDouble() * 0.3f), size);
            Mesh mesh = rockMeshes[r.Next(rockMeshes.Length)];
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            g.AddComponent<MeshRenderer>().sharedMaterial = mats["Rock"];
            MeshCollider mc = g.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;
            mc.convex = true;
            GameObjectUtility.SetStaticEditorFlags(g, StaticEditorFlags.BatchingStatic);
            placed++;
        }
    }

    // ---------------------------------------------------------------- Humvee
    // Origin = centre of the vehicle on the ground, +Z = forward.
    // Real HMMWV: 4.6 m long, 2.2 m wide, 1.8 m to the roof.
    static Transform BuildHumvee(string name, bool lead)
    {
        Transform root = new GameObject(name).transform;
        BoxCollider col = root.gameObject.AddComponent<BoxCollider>();
        col.center = new Vector3(0, 1.15f, 0);
        col.size = new Vector3(2.2f, 1.7f, 4.7f);

        Transform b = Empty("Body", root, Vector3.zero);
        // lower body between the wheels
        Box("Hull", b, new Vector3(0, 0.95f, 0.05f), new Vector3(1.5f, 0.62f, 4.3f), "HV_Paint");
        // wide flat bonnet over the front wheels
        Box("Bonnet", b, new Vector3(0, 1.3f, 1.45f), new Vector3(2.16f, 0.16f, 1.65f), "HV_Paint", new Vector3(2.5f, 0, 0));
        Box("BonnetHump", b, new Vector3(0, 1.39f, 1.35f), new Vector3(1.1f, 0.06f, 1.3f), "HV_PaintPlain", new Vector3(2.5f, 0, 0));
        // fenders over the wheels and rockers between them
        for (int s = -1; s <= 1; s += 2)
        {
            Box("FenderF", b, new Vector3(s * 0.9f, 1.12f, 1.65f), new Vector3(0.44f, 0.24f, 1.25f), "HV_Paint");
            Box("FenderR", b, new Vector3(s * 0.9f, 1.12f, -1.65f), new Vector3(0.44f, 0.24f, 1.25f), "HV_Paint");
            Box("Rocker", b, new Vector3(s * 0.92f, 1.0f, 0f), new Vector3(0.4f, 0.55f, 2.05f), "HV_Paint");
            Box("Step", b, new Vector3(s * 1.08f, 0.72f, 0f), new Vector3(0.12f, 0.06f, 1.9f), "HV_Dark");
        }
        // front: grille, bumper, headlights
        Box("Grille", b, new Vector3(0, 1.05f, 2.24f), new Vector3(1.4f, 0.42f, 0.06f), "HV_Dark");
        for (int i = -3; i <= 3; i++)
            Box("Slat", b, new Vector3(i * 0.18f, 1.05f, 2.27f), new Vector3(0.04f, 0.38f, 0.03f), "HV_PaintPlain");
        Box("Bumper", b, new Vector3(0, 0.72f, 2.3f), new Vector3(2.1f, 0.2f, 0.18f), "HV_Dark");
        Box("HeadlightL", b, new Vector3(-0.72f, 1.16f, 2.27f), new Vector3(0.16f, 0.12f, 0.03f), "HV_Light");
        Box("HeadlightR", b, new Vector3(0.72f, 1.16f, 2.27f), new Vector3(0.16f, 0.12f, 0.03f), "HV_Light");
        // headlight beam (one spot light for both lamps, switched on at night by DayNight)
        Transform beam = Empty("HeadlightBeam", b, new Vector3(0, 1.14f, 2.4f), new Vector3(7f, 0, 0));
        Light hl = beam.gameObject.AddComponent<Light>();
        hl.type = LightType.Spot;
        hl.color = new Color(1f, 0.93f, 0.78f);
        hl.range = 48f;
        hl.spotAngle = 68f;
        hl.intensity = 2.4f;
        hl.shadows = LightShadows.None;
        hl.renderMode = LightRenderMode.ForcePixel;
        hl.enabled = false;
        // cabin
        Box("Cabin", b, new Vector3(0, 1.66f, -0.25f), new Vector3(2.04f, 0.68f, 1.9f), "HV_Paint");
        Box("Roof", b, new Vector3(0, 2.03f, -0.25f), new Vector3(2.1f, 0.07f, 2.0f), "HV_PaintPlain");
        Box("WindshieldL", b, new Vector3(-0.47f, 1.73f, 0.71f), new Vector3(0.86f, 0.46f, 0.04f), "HV_Glass", new Vector3(-8f, 0, 0));
        Box("WindshieldR", b, new Vector3(0.47f, 1.73f, 0.71f), new Vector3(0.86f, 0.46f, 0.04f), "HV_Glass", new Vector3(-8f, 0, 0));
        Box("Pillar", b, new Vector3(0, 1.73f, 0.72f), new Vector3(0.08f, 0.5f, 0.05f), "HV_PaintPlain", new Vector3(-8f, 0, 0));
        for (int s = -1; s <= 1; s += 2)
        {
            Box("WinFront", b, new Vector3(s * 1.025f, 1.76f, 0.25f), new Vector3(0.03f, 0.36f, 0.68f), "HV_Glass");
            Box("WinRear", b, new Vector3(s * 1.025f, 1.76f, -0.65f), new Vector3(0.03f, 0.36f, 0.62f), "HV_Glass");
            Box("DoorLine", b, new Vector3(s * 1.025f, 1.35f, -0.2f), new Vector3(0.025f, 0.6f, 0.03f), "HV_Dark");
            Box("Mirror", b, new Vector3(s * 1.15f, 1.72f, 0.62f), new Vector3(0.05f, 0.2f, 0.14f), "HV_Dark");
        }
        // rear cargo bay = MARKHOR bay
        Box("CargoBay", b, new Vector3(0, 1.5f, -1.75f), new Vector3(2.04f, 0.42f, 1.45f), "HV_Paint");
        Box("CargoCover", b, new Vector3(0, 1.74f, -1.75f), new Vector3(2.0f, 0.08f, 1.45f), "HV_PaintPlain");
        Box("Taillights", b, new Vector3(0, 1.2f, -2.18f), new Vector3(1.9f, 0.08f, 0.04f), "HV_Dark");
        // rear hatch: hinged at the bottom, folds down into a ramp for MARKHOR deployment
        Transform hatch = Empty("RearHatch", b, new Vector3(0, 0.95f, -2.5f));
        Box("HatchPanel", hatch, new Vector3(0, 0.42f, 0), new Vector3(1.7f, 0.84f, 0.06f), "HV_PaintPlain");
        Box("HatchBar", hatch, new Vector3(0, 0.62f, -0.04f), new Vector3(1.4f, 0.04f, 0.04f), "HV_Dark");
        Box("HatchStripe", hatch, new Vector3(0, 0.3f, -0.035f), new Vector3(1.2f, 0.05f, 0.02f), "MK_Amber");
        Transform rampExt = Empty("RampExtension", hatch, new Vector3(0, 0.42f, 0.045f));
        Box("RampPlate", rampExt, Vector3.zero, new Vector3(1.6f, 0.82f, 0.04f), "HV_Dark");
        Box("RearBumper", b, new Vector3(0, 0.74f, -2.3f), new Vector3(2.0f, 0.18f, 0.16f), "HV_Dark");

        // roof turret ring, gun shield and mounted gun
        Transform tur = Empty("Turret", b, new Vector3(0, 2.07f, -0.45f));
        Prim(PrimitiveType.Cylinder, "Ring", tur, new Vector3(0, 0.03f, 0), new Vector3(1.05f, 0.04f, 1.05f), "HV_Dark");
        Box("ShieldFront", tur, new Vector3(0, 0.32f, 0.5f), new Vector3(0.95f, 0.5f, 0.04f), "HV_PaintPlain", new Vector3(-6, 0, 0));
        Box("ShieldL", tur, new Vector3(-0.55f, 0.28f, 0.32f), new Vector3(0.04f, 0.42f, 0.42f), "HV_PaintPlain", new Vector3(0, -35, 0));
        Box("ShieldR", tur, new Vector3(0.55f, 0.28f, 0.32f), new Vector3(0.04f, 0.42f, 0.42f), "HV_PaintPlain", new Vector3(0, 35, 0));
        Box("GunBody", tur, new Vector3(0, 0.42f, 0.2f), new Vector3(0.14f, 0.14f, 0.55f), "HV_Gun");
        Prim(PrimitiveType.Cylinder, "GunBarrel", tur, new Vector3(0, 0.44f, 0.85f), new Vector3(0.05f, 0.42f, 0.05f), "HV_Gun", new Vector3(90, 0, 0));
        // whip antennas
        Prim(PrimitiveType.Cylinder, "AntennaL", b, new Vector3(-0.9f, 2.6f, -2.2f), new Vector3(0.02f, 0.9f, 0.02f), "HV_Dark", new Vector3(-6, 0, 0));
        Prim(PrimitiveType.Cylinder, "AntennaR", b, new Vector3(0.9f, 2.6f, -2.2f), new Vector3(0.02f, 0.9f, 0.02f), "HV_Dark", new Vector3(-6, 0, 0));

        // wheels: a pivot per wheel so ConvoyController can spin it around X
        Transform wheels = Empty("Wheels", root, Vector3.zero);
        float[] wx = { -0.92f, 0.92f, -0.92f, 0.92f };
        float[] wz = { 1.65f, 1.65f, -1.65f, -1.65f };
        for (int i = 0; i < 4; i++)
        {
            Transform w = Empty("Wheel" + i, wheels, new Vector3(wx[i], 0.48f, wz[i]));
            Prim(PrimitiveType.Cylinder, "Tyre", w, Vector3.zero, new Vector3(0.96f, 0.19f, 0.96f), "HV_Tyre", new Vector3(0, 0, 90));
            float side = Mathf.Sign(wx[i]);
            Prim(PrimitiveType.Cylinder, "Hub", w, new Vector3(side * 0.18f, 0, 0), new Vector3(0.5f, 0.03f, 0.5f), "HV_Hub", new Vector3(0, 0, 90));
            Box("Bolt", w, new Vector3(side * 0.21f, 0.14f, 0), new Vector3(0.03f, 0.06f, 0.06f), "HV_Dark");
            Box("Bolt", w, new Vector3(side * 0.21f, -0.14f, 0), new Vector3(0.03f, 0.06f, 0.06f), "HV_Dark");
        }

        // lead vehicle only: the MineGuard route-scanning IED sensor on a frame in front of the bumper
        if (lead)
        {
            Transform sensor = Empty("IED_Sensor", b, new Vector3(0, 0, 0));
            Box("ArmL", sensor, new Vector3(-0.7f, 0.62f, 2.7f), new Vector3(0.07f, 0.07f, 0.8f), "HV_Dark", new Vector3(10, 0, 0));
            Box("ArmR", sensor, new Vector3(0.7f, 0.62f, 2.7f), new Vector3(0.07f, 0.07f, 0.8f), "HV_Dark", new Vector3(10, 0, 0));
            Box("SensorBar", sensor, new Vector3(0, 0.52f, 3.12f), new Vector3(2.0f, 0.09f, 0.12f), "HV_Dark");
            for (int i = -1; i <= 1; i++)
            {
                Box("SensorHead", sensor, new Vector3(i * 0.7f, 0.42f, 3.12f), new Vector3(0.34f, 0.12f, 0.24f), "HV_PaintPlain");
                Box("SensorLed", sensor, new Vector3(i * 0.7f, 0.42f, 3.25f), new Vector3(0.2f, 0.04f, 0.02f), "Sensor_Green");
            }
            col.size = new Vector3(2.2f, 1.7f, 5.4f);
            col.center = new Vector3(0, 1.15f, 0.35f);

            // scanner logic + pulse ring on the ground in front
            Transform sensorPoint = Empty("SensorPoint", root, new Vector3(0, 0.45f, 3.25f));
            Transform ring = Prim(PrimitiveType.Quad, "ScanRing", root, new Vector3(0, 0.2f, 7f), Vector3.one, "FX_RingMat", new Vector3(90, 0, 0));
            ring.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            RouteScanner rs = root.gameObject.AddComponent<RouteScanner>();
            rs.sensorPoint = sensorPoint;
            rs.pulseRing = ring;

            HumveeHatch hh = root.gameObject.AddComponent<HumveeHatch>();
            hh.hatch = hatch;
            hh.rampExtension = rampExt;
        }
        root.gameObject.AddComponent<VehicleDamage>();
        return root;
    }

    // ---------------------------------------------------------------- MARKHOR
    // Origin = on the ground under the body centre, +Z = forward.
    static MarkhorAI BuildMarkhor(string unitName)
    {
        Transform root = new GameObject(unitName).transform;
        CharacterController cc = root.gameObject.AddComponent<CharacterController>();
        cc.center = new Vector3(0, 0.44f, 0);
        cc.height = 0.88f;
        cc.radius = 0.34f;
        cc.slopeLimit = 55f;
        cc.stepOffset = 0.35f;
        cc.skinWidth = 0.03f;

        Transform body = Empty("Body", root, new Vector3(0, 0.64f, 0));

        // chassis: short and stocky with a raised shoulder line
        Box("Chassis", body, new Vector3(0, 0, 0), new Vector3(0.4f, 0.26f, 0.95f), "MK_Graphite");
        Box("Shoulders", body, new Vector3(0, 0.06f, 0.3f), new Vector3(0.44f, 0.34f, 0.34f), "MK_Graphite");
        Box("Haunch", body, new Vector3(0, 0.02f, -0.34f), new Vector3(0.42f, 0.28f, 0.3f), "MK_Graphite");
        Box("SpinePlate", body, new Vector3(0, 0.15f, -0.18f), new Vector3(0.3f, 0.04f, 0.5f), "MK_Panel");
        Box("ShoulderPlate", body, new Vector3(0, 0.235f, 0.3f), new Vector3(0.36f, 0.03f, 0.28f), "MK_Panel");
        Box("Belly", body, new Vector3(0, -0.15f, 0), new Vector3(0.3f, 0.06f, 0.7f), "MK_Charcoal");
        for (int s = -1; s <= 1; s += 2)
        {
            Box("SideArmour", body, new Vector3(s * 0.212f, -0.01f, -0.06f), new Vector3(0.03f, 0.18f, 0.5f), "MK_Panel");
            Box("StatusStrip", body, new Vector3(s * 0.229f, 0.03f, -0.12f), new Vector3(0.012f, 0.025f, 0.22f), "MK_Cyan");
        }
        Box("Tail", body, new Vector3(0, 0.12f, -0.52f), new Vector3(0.05f, 0.05f, 0.12f), "MK_Charcoal", new Vector3(-35, 0, 0));

        // shoulder weapon pods: closed (STOWED) by default.
        // Pod -> Housing, Lid hinge (outer top edge), GunMount (yaw) -> GunPitch (pitch) -> gun parts + Muzzle
        WeaponPod[] pods = new WeaponPod[2];
        for (int s = -1; s <= 1; s += 2)
        {
            Transform pod = Empty(s < 0 ? "Pod_L" : "Pod_R", body, new Vector3(s * 0.275f, 0.1f, 0.28f));
            Box("Housing", pod, Vector3.zero, new Vector3(0.1f, 0.17f, 0.32f), "MK_Charcoal");
            Transform lid = Empty("Hatch", pod, new Vector3(s * 0.05f, 0.085f, 0));
            Box("Lid", lid, new Vector3(-s * 0.05f, 0.012f, 0), new Vector3(0.11f, 0.025f, 0.33f), "MK_Panel");
            Box("PodLight", pod, new Vector3(0, 0.03f, 0.165f), new Vector3(0.05f, 0.02f, 0.01f), "MK_Amber");

            Transform mount = Empty("GunMount", pod, new Vector3(0, 0.01f, 0.0f));
            Prim(PrimitiveType.Cylinder, "Turntable", mount, new Vector3(0, -0.02f, 0), new Vector3(0.08f, 0.012f, 0.08f), "MK_Panel");
            Transform pitch = Empty("GunPitch", mount, new Vector3(0, 0.03f, 0));
            Box("Receiver", pitch, new Vector3(0, 0, 0.03f), new Vector3(0.055f, 0.055f, 0.17f), "MK_Charcoal");
            Box("Sight", pitch, new Vector3(0, 0.035f, 0.0f), new Vector3(0.03f, 0.02f, 0.05f), "MK_Cyan");
            Prim(PrimitiveType.Cylinder, "Barrel", pitch, new Vector3(0, 0, 0.2f), new Vector3(0.018f, 0.09f, 0.018f), "MK_Charcoal", new Vector3(90, 0, 0));
            Box("MuzzleBrake", pitch, new Vector3(0, 0, 0.29f), new Vector3(0.03f, 0.03f, 0.03f), "MK_Panel");
            Transform muzzle = Empty("Muzzle", pitch, new Vector3(0, 0, 0.31f));

            WeaponPod wp = pod.gameObject.AddComponent<WeaponPod>();
            wp.side = s;
            wp.lid = lid;
            wp.gunMount = mount;
            wp.gunPitch = pitch;
            wp.muzzle = muzzle;
            pods[s < 0 ? 0 : 1] = wp;
        }

        // neck and head
        Box("Neck", body, new Vector3(0, 0.2f, 0.5f), new Vector3(0.15f, 0.15f, 0.3f), "MK_Graphite", new Vector3(-40, 0, 0));
        Transform head = Empty("Head", body, new Vector3(0, 0.33f, 0.64f));
        Box("Skull", head, new Vector3(0, 0, 0.05f), new Vector3(0.2f, 0.15f, 0.26f), "MK_Graphite");
        Box("Snout", head, new Vector3(0, -0.03f, 0.23f), new Vector3(0.14f, 0.1f, 0.13f), "MK_Panel");
        Box("Visor", head, new Vector3(0, 0.035f, 0.185f), new Vector3(0.185f, 0.03f, 0.02f), "MK_Cyan");
        Prim(PrimitiveType.Cylinder, "CameraLens", head, new Vector3(0, -0.02f, 0.3f), new Vector3(0.07f, 0.01f, 0.07f), "MK_Lens", new Vector3(90, 0, 0));
        Box("Beard", head, new Vector3(0, -0.11f, 0.19f), new Vector3(0.06f, 0.1f, 0.05f), "MK_Charcoal", new Vector3(10, 0, 0));
        Box("EarL", head, new Vector3(-0.12f, 0.05f, -0.02f), new Vector3(0.08f, 0.025f, 0.05f), "MK_Panel", new Vector3(0, 0, 20));
        Box("EarR", head, new Vector3(0.12f, 0.05f, -0.02f), new Vector3(0.08f, 0.025f, 0.05f), "MK_Panel", new Vector3(0, 0, -20));

        // twisted, swept-back horn masts (markhor signature). Left = comms antenna, right = 360 sensor.
        for (int s = -1; s <= 1; s += 2)
        {
            // Corkscrew horn: a chain of segments, each one a CHILD of the previous one, turned a little
            // (bend back, splay outward, twist). Small local rotations add up along the chain into a spiral
            // that sweeps up, back and out - the shape of a real markhor horn.
            Transform horn = Empty(s < 0 ? "Horn_Comms" : "Horn_Sensor360", head, new Vector3(s * 0.06f, 0.08f, -0.03f), new Vector3(-38f, s * 10f, -s * 18f));
            Transform link = horn;
            int segs = 12;
            float segLen = 0.046f;
            for (int i = 0; i < segs; i++)
            {
                float k = Mathf.Lerp(1f, 0.38f, i / (float)(segs - 1));        // taper towards the tip
                Transform next = Empty("Link" + i, link, new Vector3(0, i == 0 ? 0f : segLen, 0), new Vector3(-7f, s * 34f, -s * 4f));
                Box("Seg", next, new Vector3(0, segLen * 0.5f, 0), new Vector3(0.062f * k, segLen * 1.08f, 0.05f * k), "MK_Panel");
                // raised ridge on one face: as the links twist, the ridges form the spiral groove
                Box("Ridge", next, new Vector3(0.026f * k, segLen * 0.5f, 0), new Vector3(0.016f * k, segLen * 0.9f, 0.054f * k), "MK_Charcoal");
                link = next;
            }
            Prim(PrimitiveType.Sphere, "TipLight", link, new Vector3(0, segLen, 0), Vector3.one * 0.03f, "MK_Cyan");
        }

        // legs: hip pivot -> upper leg -> knee pivot -> lower leg -> foot pad
        string[] legNames = { "FL", "FR", "RL", "RR" };
        Vector3[] hipPos =
        {
            new Vector3(-0.24f, -0.06f, 0.36f), new Vector3(0.24f, -0.06f, 0.36f),
            new Vector3(-0.24f, -0.06f, -0.36f), new Vector3(0.24f, -0.06f, -0.36f)
        };
        Transform[] hips = new Transform[4], knees = new Transform[4];
        for (int i = 0; i < 4; i++)
        {
            bool front = i < 2;
            Transform hip = Empty("Hip_" + legNames[i], body, hipPos[i]);
            Prim(PrimitiveType.Cylinder, "HipJoint", hip, Vector3.zero, new Vector3(0.13f, 0.055f, 0.13f), "MK_Charcoal", new Vector3(0, 0, 90));
            Box("Upper", hip, new Vector3(0, -0.15f, 0), new Vector3(0.09f, 0.3f, front ? 0.12f : 0.13f), "MK_Graphite");
            Box("UpperPanel", hip, new Vector3(Mathf.Sign(hipPos[i].x) * 0.047f, -0.12f, 0), new Vector3(0.012f, 0.18f, 0.08f), "MK_Panel");
            Transform knee = Empty("Knee_" + legNames[i], hip, new Vector3(0, -0.3f, 0));
            Prim(PrimitiveType.Sphere, "KneeJoint", knee, Vector3.zero, Vector3.one * 0.085f, "MK_Charcoal");
            Box("Lower", knee, new Vector3(0, -0.135f, 0), new Vector3(0.065f, 0.27f, 0.075f), "MK_Panel");
            Box("Foot", knee, new Vector3(0, -0.285f, 0.015f), new Vector3(0.12f, 0.04f, 0.15f), "MK_Rubber");
            hips[i] = hip;
            knees[i] = knee;
        }

        MarkhorController mc = root.gameObject.AddComponent<MarkhorController>();
        mc.unitName = unitName;
        mc.controlled = false;
        MarkhorGait gait = root.gameObject.AddComponent<MarkhorGait>();
        gait.controller = mc;
        gait.body = body;
        gait.hips = hips;
        gait.knees = knees;

        MarkhorAI ai = root.gameObject.AddComponent<MarkhorAI>();
        ThreatIdentifier eyes = root.gameObject.AddComponent<ThreatIdentifier>();
        eyes.ai = ai;
        eyes.eye = head.Find("CameraLens");

        // live feed camera just in front of the lens (renders into a RenderTexture at runtime)
        Transform feed = Empty("FeedCam", head, new Vector3(0, -0.02f, 0.34f));
        Camera fc = feed.gameObject.AddComponent<Camera>();
        fc.fieldOfView = 40f;
        fc.nearClipPlane = 0.08f;
        fc.farClipPlane = 400f;
        fc.depth = -5;
        ai.unitName = unitName;
        ai.ctrl = mc;
        ai.eyes = eyes;
        ai.podL = pods[0];
        ai.podR = pods[1];
        ai.head = head;
        return ai;
    }

    // ---------------------------------------------------------------- mission layout
    // Positions are given in "road coordinates": s = metres along the road, offset = metres to the
    // right (+) or left (-) of the road centre. The lead Humvee stops at STOP_S.
    const float STOP_S = 175f, AMBUSH_S = 160f, IED_S = 92f;
    static RoadPath roadRef;
    static Terrain terrainRef;
    static List<Vector4> avoid = new List<Vector4>();    // xyz + radius: no random rocks here

    static Vector3 RoadPoint(float s, float offset)
    {
        Vector3 a = roadRef.PositionAt(s - 1f), b = roadRef.PositionAt(s + 1f);
        Vector3 f = b - a; f.y = 0; f.Normalize();
        Vector3 right = new Vector3(f.z, 0, -f.x);
        Vector3 p = roadRef.PositionAt(s) + right * offset;
        p.y = terrainRef.SampleHeight(p);
        return p;
    }

    static float RoadYaw(float s)
    {
        Vector3 d = roadRef.PositionAt(s + 1f) - roadRef.PositionAt(s - 1f);
        return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
    }

    static void Avoid(Vector3 p, float r) { avoid.Add(new Vector4(p.x, p.y, p.z, r)); }

    static bool Blocked(Vector3 p)
    {
        foreach (Vector4 a in avoid)
            if (new Vector2(p.x - a.x, p.z - a.z).magnitude < a.w) return true;
        return false;
    }

    // straight-line view between two points is not blocked by the ground
    static bool ClearView(Vector3 from, Vector3 to)
    {
        for (int i = 1; i < 40; i++)
        {
            Vector3 p = Vector3.Lerp(from, to, i / 40f);
            if (terrainRef.SampleHeight(p) > p.y - 0.25f) return false;
        }
        return true;
    }

    // terrorist positions: (s, offset, RPG gunner?)
    static readonly Vector3[] rightTerrorists = { new Vector3(188f, 45f, 1), new Vector3(205f, 45f, 0), new Vector3(166f, 44f, 0) };
    static readonly Vector3[] leftTerrorists = { new Vector3(188f, -46f, 1), new Vector3(210f, -38f, 0), new Vector3(166f, -46f, 0) };
    static readonly float[] climbS = { 168.5f, 171f, 174f, 177f };
    static readonly float[] climbOffset = { 3.5f, 8f, 13f, 18f };

    static Vector3[] ClimbPath(float side)
    {
        Vector3[] p = new Vector3[climbS.Length];
        for (int i = 0; i < p.Length; i++) p[i] = RoadPoint(climbS[i], climbOffset[i] * side);
        return p;
    }

    static void ReserveLayout()
    {
        avoid.Clear();
        Avoid(RoadPoint(STOP_S - 5f, 0), 5f);                   // ramp exit behind the lead Humvee
        for (int side = -1; side <= 1; side += 2)
        {
            Vector3[] path = ClimbPath(side);
            for (int i = 0; i < path.Length; i++)
            {
                Avoid(path[i], 3.5f);
                if (i > 0) for (int k = 1; k < 4; k++) Avoid(Vector3.Lerp(path[i - 1], path[i], k / 4f), 3f);
            }
        }
        // terrorist positions, and the sight-lines from each MARKHOR observation point to them
        for (int side = -1; side <= 1; side += 2)
        {
            Vector3 obs = ClimbPath(side)[climbS.Length - 1];
            Vector3 centre = Vector3.zero;
            Vector3[] set = side > 0 ? rightTerrorists : leftTerrorists;
            foreach (Vector3 t in set)
            {
                Vector3 p = RoadPoint(t.x, t.y);
                centre += p / set.Length;
                Avoid(p, 5f);
                for (int k = 1; k < 10; k++) Avoid(Vector3.Lerp(obs, p, k / 10f), 6f);
            }
            // where the camera sits, behind the robot
            Vector3 back = obs - centre; back.y = 0;
            Avoid(obs + back.normalized * 5f, 6f);
        }
        Avoid(RoadPoint(IED_S, 3f), 3f);
    }

    // ---------------------------------------------------------------- people
    // Root at the feet. Hips pivot -> thighs/knees (legs), torso, head, arms, weapon.
    static HumanRig BuildHuman(string name, bool terrorist, bool rpg, out Transform muzzle)
    {
        Transform root = new GameObject(name).transform;
        string cloth = terrorist ? "TR_Cloth" : "SO_Uniform";
        string gear = terrorist ? "TR_Vest" : "SO_Gear";
        Transform hips = Empty("Hips", root, new Vector3(0, 0.92f, 0));

        Transform[] thigh = new Transform[2], knee = new Transform[2];
        for (int i = 0; i < 2; i++)
        {
            float x = i == 0 ? -0.1f : 0.1f;
            thigh[i] = Empty(i == 0 ? "ThighL" : "ThighR", hips, new Vector3(x, 0, 0));
            Box("Thigh", thigh[i], new Vector3(0, -0.23f, 0), new Vector3(0.15f, 0.46f, 0.17f), cloth);
            knee[i] = Empty(i == 0 ? "KneeL" : "KneeR", thigh[i], new Vector3(0, -0.46f, 0));
            Box("Shin", knee[i], new Vector3(0, -0.21f, 0), new Vector3(0.13f, 0.42f, 0.14f), cloth);
            Box("Boot", knee[i], new Vector3(0, -0.44f, 0.04f), new Vector3(0.14f, 0.08f, 0.25f), "Boots");
        }

        Box("Torso", hips, new Vector3(0, 0.3f, 0), new Vector3(0.4f, 0.58f, 0.24f), cloth);
        if (terrorist) Box("LongShirt", hips, new Vector3(0, 0.02f, 0), new Vector3(0.44f, 0.32f, 0.27f), cloth);
        Box("Vest", hips, new Vector3(0, 0.34f, 0.02f), new Vector3(0.43f, 0.36f, 0.27f), gear);
        Box("Pouches", hips, new Vector3(0, 0.24f, 0.15f), new Vector3(0.3f, 0.1f, 0.06f), gear);

        Transform head = Empty("Head", hips, new Vector3(0, 0.68f, 0));
        Prim(PrimitiveType.Sphere, "Face", head, new Vector3(0, 0.1f, 0), new Vector3(0.2f, 0.24f, 0.21f), "Skin");
        if (!terrorist)
        {
            Prim(PrimitiveType.Sphere, "Helmet", head, new Vector3(0, 0.17f, -0.01f), new Vector3(0.27f, 0.19f, 0.29f), "SO_Gear");
        }
        else
        {
            Prim(PrimitiveType.Cylinder, "HeadWrap", head, new Vector3(0, 0.19f, 0), new Vector3(0.25f, 0.07f, 0.25f), "TR_Wrap");
            Box("FaceScarf", head, new Vector3(0, 0.04f, 0.03f), new Vector3(0.22f, 0.1f, 0.2f), "TR_Wrap");
        }

        for (int i = 0; i < 2; i++)
        {
            float x = i == 0 ? -0.25f : 0.25f;
            Transform arm = Empty(i == 0 ? "ArmL" : "ArmR", hips, new Vector3(x, 0.54f, 0), new Vector3(rpg ? -85f : -60f, 0, i == 0 ? 12f : -12f));
            Box("Arm", arm, new Vector3(0, -0.26f, 0), new Vector3(0.11f, 0.52f, 0.12f), cloth);
            Prim(PrimitiveType.Sphere, "Hand", arm, new Vector3(0, -0.53f, 0), Vector3.one * 0.1f, "Skin");
        }

        if (!rpg)
        {
            Transform gun = Empty("Rifle", hips, new Vector3(0.06f, 0.36f, 0.32f));
            Box("Body", gun, Vector3.zero, new Vector3(0.06f, 0.1f, 0.5f), "Weapon");
            Box("Mag", gun, new Vector3(0, -0.1f, 0.06f), new Vector3(0.04f, 0.14f, 0.07f), "Weapon", new Vector3(15, 0, 0));
            Prim(PrimitiveType.Cylinder, "Barrel", gun, new Vector3(0, 0.02f, 0.36f), new Vector3(0.025f, 0.12f, 0.025f), "Weapon", new Vector3(90, 0, 0));
            muzzle = Empty("Muzzle", gun, new Vector3(0, 0.02f, 0.5f));
        }
        else
        {
            Transform tube = Empty("RPG", hips, new Vector3(0.16f, 0.62f, 0.1f));
            Prim(PrimitiveType.Cylinder, "Tube", tube, Vector3.zero, new Vector3(0.09f, 0.55f, 0.09f), "RPGTube", new Vector3(90, 0, 0));
            Prim(PrimitiveType.Sphere, "Warhead", tube, new Vector3(0, 0, 0.66f), new Vector3(0.15f, 0.15f, 0.32f), "RPGTube");
            Box("Grip", tube, new Vector3(0, -0.09f, 0.1f), new Vector3(0.04f, 0.12f, 0.05f), "Weapon");
            muzzle = Empty("Muzzle", tube, new Vector3(0, 0, 0.85f));
        }

        HumanRig rig = root.gameObject.AddComponent<HumanRig>();
        rig.hips = hips;
        rig.thighL = thigh[0]; rig.thighR = thigh[1];
        rig.kneeL = knee[0]; rig.kneeR = knee[1];
        rig.head = head;
        Identifiable id = root.gameObject.AddComponent<Identifiable>();
        id.hostile = terrorist;
        id.head = head;
        return rig;
    }

    static TerroristUnit[] BuildTerrorists(Vector3 rightObs, Vector3 leftObs)
    {
        Transform parent = new GameObject("Terrorists").transform;
        List<TerroristUnit> list = new List<TerroristUnit>();
        int n = 0;
        for (int side = 1; side >= -1; side -= 2)
        {
            Vector3[] set = side > 0 ? rightTerrorists : leftTerrorists;
            Vector3 obs = side > 0 ? rightObs : leftObs;
            foreach (Vector3 t in set)
            {
                // move closer to the road until MARKHOR's observation point can see the head
                float offset = t.y;
                Vector3 p = RoadPoint(t.x, offset);
                for (int k = 0; k < 6 && !ClearView(obs + Vector3.up * 1.25f, p + Vector3.up * 1.6f); k++)
                {
                    offset -= side * 3f;
                    p = RoadPoint(t.x, offset);
                }
                Transform muzzle;
                bool rpg = t.z > 0.5f;
                HumanRig rig = BuildHuman("Terrorist_" + (++n) + (rpg ? "_RPG" : ""), true, rpg, out muzzle);
                Transform tr = rig.transform;
                tr.SetParent(parent, true);
                tr.position = p;
                Vector3 toRoad = RoadPoint(t.x - 6f, 0) - p; toRoad.y = 0;
                tr.rotation = Quaternion.LookRotation(toRoad);

                TerroristUnit tu = tr.gameObject.AddComponent<TerroristUnit>();
                tu.id = tr.GetComponent<Identifiable>();
                tu.id.sector = side > 0 ? "RIGHT" : "LEFT";
                tu.rig = rig;
                tu.muzzle = muzzle;
                tu.rpgGunner = rpg;
                list.Add(tu);

                // low cover rock between them and the road (head stays visible)
                GameObject rock = new GameObject("CoverRock");
                rock.transform.SetParent(parent, true);
                Vector3 rp = p + toRoad.normalized * 1.3f;
                rp.y = terrainRef.SampleHeight(rp) - 0.25f;
                rock.transform.position = rp;
                rock.transform.rotation = Quaternion.Euler(0, n * 47f, 0);
                rock.transform.localScale = new Vector3(1.6f, 0.75f, 1.0f);
                rock.AddComponent<MeshFilter>().sharedMesh = rockMeshes[n % rockMeshes.Length];
                rock.AddComponent<MeshRenderer>().sharedMaterial = mats["Rock"];
            }
        }
        return list.ToArray();
    }

    static SoldierAgent[] BuildSoldiers(Transform[] vehicles)
    {
        // (vehicle, door x, door z, cover s, cover offset)
        float[,] data =
        {
            { 0, -1.25f, -0.6f, 166f, -6.5f },   // captain
            { 0, -1.25f,  0.3f, 176.5f, -5f },
            { 1, -1.25f,  0.3f, 162f, -5f },
            { 1,  1.25f, -0.6f, 158f, -4.5f },
            { 2, -1.25f,  0.3f, 148f, -5f },
            { 2,  1.25f, -0.6f, 151f, 4.5f },
        };
        Transform parent = new GameObject("Soldiers").transform;
        SoldierAgent[] result = new SoldierAgent[data.GetLength(0)];
        for (int i = 0; i < result.Length; i++)
        {
            Transform muzzle;
            HumanRig rig = BuildHuman(i == 0 ? "Captain" : "Soldier_" + i, false, false, out muzzle);
            if (i == 0)
            {
                // captain carries the radio
                Box("Radio", rig.hips, new Vector3(0, 0.38f, -0.18f), new Vector3(0.28f, 0.32f, 0.12f), "SO_Gear");
                Prim(PrimitiveType.Cylinder, "RadioAntenna", rig.hips, new Vector3(0.1f, 0.85f, -0.2f), new Vector3(0.015f, 0.35f, 0.015f), "Weapon");
            }
            Transform t = rig.transform;
            t.SetParent(parent, true);
            Vector3 cover = RoadPoint(data[i, 3], data[i, 4]);
            t.position = cover;
            SoldierAgent sa = t.gameObject.AddComponent<SoldierAgent>();
            sa.rig = rig;
            sa.muzzle = muzzle;
            sa.isCaptain = i == 0;
            sa.vehicle = vehicles[(int)data[i, 0]];
            sa.doorLocal = new Vector3(data[i, 1], 0, data[i, 2]);
            sa.coverPoint = cover;
            Avoid(cover, 2f);
            t.gameObject.SetActive(false);       // riding inside the vehicle
            result[i] = sa;
        }
        return result;
    }

    static void BuildIED()
    {
        Vector3 p = RoadPoint(IED_S, 3f);
        Transform ied = new GameObject("SimulatedIED").transform;
        ied.position = p;
        Box("Device", ied, new Vector3(0, 0.08f, 0), new Vector3(0.5f, 0.22f, 0.36f), "IED", new Vector3(0, 25, 0));
        Prim(PrimitiveType.Cylinder, "Canister", ied, new Vector3(0.3f, 0.1f, 0.15f), new Vector3(0.18f, 0.12f, 0.18f), "IED", new Vector3(0, 0, 80));
        Box("Wire", ied, new Vector3(-0.35f, 0.03f, -0.1f), new Vector3(0.5f, 0.015f, 0.015f), "MarkerRed", new Vector3(0, 40, 0));
        Transform marker = Empty("Marker", ied, Vector3.zero);
        Prim(PrimitiveType.Cylinder, "Pole", marker, new Vector3(0, 0.75f, 0), new Vector3(0.05f, 0.75f, 0.05f), "MarkerRed");
        Box("Flag", marker, new Vector3(0.2f, 1.35f, 0), new Vector3(0.4f, 0.25f, 0.02f), "MarkerRed");
        Prim(PrimitiveType.Sphere, "Blink", marker, new Vector3(0, 1.58f, 0), Vector3.one * 0.14f, "MarkerRed");
        SimulatedIED s = ied.gameObject.AddComponent<SimulatedIED>();
        s.marker = marker.gameObject;
    }

    // ---------------------------------------------------------------- lighting & sky
    // ---------------------------------------------------------------- night sky
    // A 360-degree "latitude-longitude" picture (like a world map of the sky) used by the
    // Skybox/Panoramic shader: dark blue at the horizon to near-black overhead, a faint
    // Milky Way band and about 4000 stars. Mip-maps and compression are off so stars stay sharp.
    static Material MakeNightSky()
    {
        const int W = 2048, H = 1024;
        Color32[] px = new Color32[W * H];
        System.Random r = new System.Random(42);
        Vector3 bandNormal = new Vector3(0.35f, 0.55f, 0.76f).normalized;
        Color[] buf = new Color[W * H];

        for (int y = 0; y < H; y++)
        {
            float el = (y / (float)(H - 1) - 0.5f) * Mathf.PI;            // -90..+90 degrees
            for (int x = 0; x < W; x++)
            {
                float az = x / (float)W * Mathf.PI * 2f;
                Color c;
                if (el < 0) c = new Color(0.012f, 0.015f, 0.025f);
                else
                {
                    float t = Mathf.Pow(el / (Mathf.PI / 2f), 0.45f);
                    c = Color.Lerp(new Color(0.07f, 0.09f, 0.17f), new Color(0.006f, 0.01f, 0.026f), t);
                    Vector3 d = new Vector3(Mathf.Cos(el) * Mathf.Cos(az), Mathf.Sin(el), Mathf.Cos(el) * Mathf.Sin(az));
                    float dist = Mathf.Abs(Vector3.Dot(d, bandNormal));
                    float band = Mathf.Exp(-(dist / 0.16f) * (dist / 0.16f)) * (0.4f + 0.6f * Mathf.PerlinNoise(x * 0.012f, y * 0.012f));
                    c += new Color(0.05f, 0.055f, 0.07f) * band;
                }
                buf[y * W + x] = c;
            }
        }

        // stars: uniform over the upper half of the sphere (sin(elevation) uniform), more in the band
        for (int i = 0; i < 4200; i++)
        {
            float az = (float)r.NextDouble() * Mathf.PI * 2f;
            float el = Mathf.Asin((float)r.NextDouble());
            if (el < 0.03f) continue;
            Vector3 d = new Vector3(Mathf.Cos(el) * Mathf.Cos(az), Mathf.Sin(el), Mathf.Cos(el) * Mathf.Sin(az));
            float inBand = Mathf.Exp(-Mathf.Pow(Mathf.Abs(Vector3.Dot(d, bandNormal)) / 0.2f, 2f));
            if (i > 2600 && r.NextDouble() > inBand) continue;           // extra faint stars only in the band
            float b = Mathf.Pow((float)r.NextDouble(), 5f) * 0.85f + 0.12f;
            double tint = r.NextDouble();
            Color sc = tint < 0.2 ? new Color(0.75f, 0.85f, 1f) : tint < 0.3 ? new Color(1f, 0.9f, 0.75f) : Color.white;
            int cx = (int)(az / (Mathf.PI * 2f) * W);
            int cy = (int)((el / Mathf.PI + 0.5f) * (H - 1));
            int wide = Mathf.Clamp(Mathf.RoundToInt(1f / Mathf.Max(0.15f, Mathf.Cos(el))), 1, 6);   // stretch fix near the top
            bool big = b > 0.7f;
            for (int dy = big ? -1 : 0; dy <= (big ? 1 : 0); dy++)
                for (int dx = -(wide / 2) - (big ? 1 : 0); dx <= wide / 2 + (big ? 1 : 0); dx++)
                {
                    int xx = (cx + dx + W) % W, yy = Mathf.Clamp(cy + dy, 0, H - 1);
                    float k = (dx == 0 && dy == 0) || !big ? 1f : 0.35f;
                    buf[yy * W + xx] += sc * b * k;
                }
        }
        for (int i = 0; i < px.Length; i++) px[i] = buf[i];

        Texture2D t2 = new Texture2D(W, H, TextureFormat.RGBA32, false);
        t2.SetPixels32(px);
        t2.Apply();
        string path = "Assets/Textures/NightSky.png";
        File.WriteAllBytes(path, t2.EncodeToPNG());
        AssetDatabase.ImportAsset(path);
        TextureImporter ti = (TextureImporter)AssetImporter.GetAtPath(path);
        ti.mipmapEnabled = false;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.maxTextureSize = 2048;
        ti.wrapModeU = TextureWrapMode.Repeat;
        ti.wrapModeV = TextureWrapMode.Clamp;
        ti.SaveAndReimport();
        Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);

        string mpath = "Assets/Materials/NightSky.mat";
        AssetDatabase.DeleteAsset(mpath);
        Material m = new Material(Shader.Find("Skybox/Panoramic"));
        m.SetTexture("_MainTex", tex);
        m.SetFloat("_Mapping", 1f);                       // latitude-longitude layout
        m.EnableKeyword("_MAPPING_LATITUDE_LONGITUDE_LAYOUT");
        m.SetFloat("_ImageType", 0f);                     // full 360 degrees
        m.SetFloat("_Exposure", 1f);
        m.SetColor("_Tint", new Color(0.5f, 0.5f, 0.5f)); // 0.5 = unchanged for this shader
        AssetDatabase.CreateAsset(m, mpath);
        return m;
    }

    // moon: a quad with a cratered disc and a soft halo; DayNight keeps it far away in the
    // moonlight direction and turned to face the camera (a "billboard")
    static GameObject MakeMoon()
    {
        Texture2D tex = SaveTex("Moon", 256, (x, y) =>
        {
            float d = new Vector2(x - 127.5f, y - 127.5f).magnitude;
            if (d < 64f)
            {
                float limb = Mathf.Sqrt(1f - (d / 64f) * (d / 64f));          // darker towards the edge
                float maria = Mathf.PerlinNoise(x * 0.035f + 3f, y * 0.035f + 7f);
                float crater = Mathf.PerlinNoise(x * 0.16f, y * 0.16f);
                float v = 0.78f + 0.22f * limb - (maria > 0.55f ? 0.16f : 0f) - (crater > 0.72f ? 0.07f : 0f);
                return new Color(v * 0.95f, v * 0.96f, v, Mathf.Clamp01((64f - d) * 0.6f));
            }
            float halo = Mathf.Exp(-(d - 64f) / 18f) * 0.35f;
            return new Color(0.7f, 0.78f, 1f, halo);
        }, true);
        string mpath = "Assets/Materials/MoonMat.mat";
        AssetDatabase.DeleteAsset(mpath);
        Material m = new Material(Shader.Find("Sprites/Default"));
        m.mainTexture = tex;
        AssetDatabase.CreateAsset(m, mpath);

        GameObject moon = GameObject.CreatePrimitive(PrimitiveType.Quad);
        moon.name = "Moon";
        Object.DestroyImmediate(moon.GetComponent<Collider>());
        moon.transform.localScale = Vector3.one * 64f;
        MeshRenderer mr = moon.GetComponent<MeshRenderer>();
        mr.sharedMaterial = m;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
        moon.SetActive(false);
        return moon;
    }

    static Material daySkyMat;

    static Light BuildLighting()
    {
        GameObject sun = new GameObject("Sun");
        Light l = sun.AddComponent<Light>();
        l.type = LightType.Directional;
        l.color = new Color(1f, 0.94f, 0.84f);
        l.intensity = 1.25f;
        l.shadows = LightShadows.Soft;
        l.shadowStrength = 0.8f;
        sun.transform.rotation = Quaternion.Euler(38f, -55f, 0f);
        RenderSettings.sun = l;

        Material sky = new Material(Shader.Find("Skybox/Procedural"));
        sky.SetFloat("_SunSize", 0.035f);
        sky.SetFloat("_AtmosphereThickness", 0.9f);
        sky.SetFloat("_Exposure", 1.15f);
        sky.SetColor("_SkyTint", new Color(0.52f, 0.6f, 0.72f));
        sky.SetColor("_GroundColor", new Color(0.45f, 0.43f, 0.4f));
        AssetDatabase.CreateAsset(sky, "Assets/Materials/Sky.mat");
        RenderSettings.skybox = sky;
        daySkyMat = sky;

        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.56f, 0.63f, 0.74f);
        RenderSettings.ambientEquatorColor = new Color(0.5f, 0.5f, 0.48f);
        RenderSettings.ambientGroundColor = new Color(0.3f, 0.27f, 0.22f);

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.69f, 0.74f, 0.8f);
        RenderSettings.fogStartDistance = 90f;
        RenderSettings.fogEndDistance = 480f;
        return l;
    }

    // ---------------------------------------------------------------- scene
    [MenuItem("NIGEHBAAN/Build Scene")]
    public static void BuildScene()
    {
        foreach (string dir in new[] { "Assets/Scenes", "Assets/Materials", "Assets/Textures", "Assets/Terrain" })
            Directory.CreateDirectory(dir);
        // start clean: old generated terrain / meshes are replaced
        foreach (string f in Directory.GetFiles("Assets/Terrain"))
            if (!f.EndsWith(".meta")) AssetDatabase.DeleteAsset(f.Replace('\\', '/'));
        AssetDatabase.DeleteAsset("Assets/Materials/Sky.mat");

        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        mats.Clear();
        MakeTextures();
        MakeMaterials();

        Light sunLight = BuildLighting();
        Material nightSky = MakeNightSky();
        GameObject moon = MakeMoon();
        Terrain terrain = BuildTerrain();
        RoadPath road = BuildRoad(terrain);
        roadRef = road;
        terrainRef = terrain;
        ReserveLayout();
        BuildRocks(terrain);
        BuildIED();

        // convoy: lead Humvee (with IED sensor and MARKHOR bay) + two more
        Transform convoyRoot = new GameObject("Convoy").transform;
        Transform lead = BuildHumvee("Humvee_Lead", true);
        Transform h2 = BuildHumvee("Humvee_2", false);
        Transform h3 = BuildHumvee("Humvee_3", false);
        lead.SetParent(convoyRoot); h2.SetParent(convoyRoot); h3.SetParent(convoyRoot);
        ConvoyController convoy = convoyRoot.gameObject.AddComponent<ConvoyController>();
        convoy.road = road;
        convoy.vehicles = new[] { lead, h2, h3 };
        convoy.haltDistance = 999f;          // the scenario sets the real stop point
        convoy.leadDistance = convoy.startDistance;
        convoy.SnapToRoad();

        // two MARKHOR units ride (hidden) in the lead Humvee's bay
        MarkhorAI m1 = BuildMarkhor("MARKHOR-1");
        MarkhorAI m2 = BuildMarkhor("MARKHOR-2");
        Transform units = new GameObject("MARKHOR_Units").transform;
        float yaw = RoadYaw(climbS[climbS.Length - 1]);
        MarkhorAI[] markhors = { m1, m2 };
        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? 1f : -1f;
            MarkhorAI m = markhors[i];
            m.transform.SetParent(units, true);
            m.transform.position = lead.TransformPoint(new Vector3(0, 1.3f, -1.7f));
            m.sector = i == 0 ? "RIGHT" : "LEFT";
            m.climbPath = ClimbPath(side);
            // face half-way between the road direction and the terrorists' area
            Vector3 centre = Vector3.zero;
            Vector3[] set = side > 0 ? rightTerrorists : leftTerrorists;
            foreach (Vector3 t in set) centre += RoadPoint(t.x, t.y) / set.Length;
            Vector3 look = centre - m.climbPath[m.climbPath.Length - 1];
            float toThreat = Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg;
            m.observeYaw = yaw + Mathf.DeltaAngle(yaw, toThreat) * 0.5f;
            m.regroupPoint = RoadPoint(STOP_S - 8f, 2.8f * side);
            m.gameObject.SetActive(false);
        }

        TerroristUnit[] terrorists = BuildTerrorists(m1.climbPath[m1.climbPath.Length - 1], m2.climbPath[m2.climbPath.Length - 1]);
        SoldierAgent[] soldiers = BuildSoldiers(convoy.vehicles);

        // camera
        GameObject camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        Camera cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 55f;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 700f;
        camGo.AddComponent<AudioListener>();
        camGo.AddComponent<DemoRecorder>();                 // only active with -record
        Transform overview = Empty("OverviewPivot", null, RoadPoint(STOP_S + 10f, 0) + Vector3.up * 4f, new Vector3(0, RoadYaw(STOP_S), 0));
        OrbitCamera orbit = camGo.AddComponent<OrbitCamera>();
        orbit.views = new[]
        {
            new OrbitCamera.View { name = "MARKHOR-1", target = m1.transform, distance = 4.5f, height = 0.7f, pitch = 16f, minDistance = 1.5f, maxDistance = 20f },
            new OrbitCamera.View { name = "MARKHOR-2", target = m2.transform, distance = 4.5f, height = 0.7f, pitch = 16f, minDistance = 1.5f, maxDistance = 20f },
            new OrbitCamera.View { name = "Convoy", target = lead, distance = 16f, height = 1.6f, pitch = 12f, minDistance = 6f, maxDistance = 60f },
            new OrbitCamera.View { name = "Overview", target = overview, distance = 110f, height = 0f, pitch = 32f, minDistance = 60f, maxDistance = 260f, followYaw = false },
        };
        orbit.current = 2;
        orbit.transform.position = lead.position + new Vector3(0, 4, -14);

        // game manager: effects, scenario, captain, HUD, automatic test run
        GameObject gm = new GameObject("GameManager");
        FX fx = gm.AddComponent<FX>();
        fx.smokeMat = mats["FX_SmokeMat"];
        fx.fireMat = mats["FX_FireMat"];
        fx.tracerMat = mats["FX_TracerMat"];
        fx.burnedMat = mats["Burned"];
        fx.rpgMat = mats["RPGTube"];

        CaptainAuthorisation ca = gm.AddComponent<CaptainAuthorisation>();
        ca.captain = soldiers[0].transform;

        AmbushScenario sc = gm.AddComponent<AmbushScenario>();
        sc.convoy = convoy;
        sc.scanner = lead.GetComponent<RouteScanner>();
        sc.vehicleDamage = new[] { lead.GetComponent<VehicleDamage>(), h2.GetComponent<VehicleDamage>(), h3.GetComponent<VehicleDamage>() };
        sc.hatch = lead.GetComponent<HumveeHatch>();
        sc.soldiers = soldiers;
        sc.terrorists = terrorists;
        sc.markhors = markhors;
        sc.cam = orbit;
        sc.stopDistance = STOP_S;
        sc.ambushDistance = AMBUSH_S;

        MissionHUD hud = gm.AddComponent<MissionHUD>();
        hud.scenario = sc; hud.convoy = convoy; hud.scanner = sc.scanner; hud.markhors = markhors; hud.cam = orbit;
        TargetHUD th = gm.AddComponent<TargetHUD>();
        th.cam = cam;
        // Priority 3: camera feeds, tactical map, thermal view
        CameraFeeds feeds = gm.AddComponent<CameraFeeds>();
        feeds.markhors = markhors;
        feeds.feedCams = new[] { m1.head.Find("FeedCam").GetComponent<Camera>(), m2.head.Find("FeedCam").GetComponent<Camera>() };
        MiniMap map = gm.AddComponent<MiniMap>();
        map.terrain = terrain; map.road = road; map.scenario = sc;
        ThermalView tv = gm.AddComponent<ThermalView>();
        tv.thermalShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/Thermal.shader");
        if (tv.thermalShader == null) Debug.LogError("NIGEHBAAN: thermal shader not found");
        // day / night and the vision modes (night vision + thermal are night tools)
        cam.gameObject.AddComponent<NightVisionCam>().enabled = false;
        foreach (Camera fcam in feeds.feedCams) fcam.gameObject.AddComponent<NightVisionCam>().enabled = false;
        VisionModes vmodes = gm.AddComponent<VisionModes>();
        vmodes.nightVisionShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/NightVision.shader");
        if (vmodes.nightVisionShader == null) Debug.LogError("NIGEHBAAN: night vision shader not found");
        vmodes.mainCam = cam;
        vmodes.feedCams = feeds.feedCams;
        vmodes.markhors = markhors;
        DayNight dn = gm.AddComponent<DayNight>();
        dn.sun = sunLight;
        dn.daySky = daySkyMat;
        dn.nightSky = nightSky;
        dn.moon = moon;
        dn.headlights = new[] { lead.GetComponentInChildren<Light>(true), h2.GetComponentInChildren<Light>(true), h3.GetComponentInChildren<Light>(true) };
        dn.headlightOwners = new[] { lead.GetComponent<VehicleDamage>(), h2.GetComponent<VehicleDamage>(), h3.GetComponent<VehicleDamage>() };
        hud.map = map; hud.feeds = feeds;

        // Priority 4: music and sound, mission report export, settings panel
        AudioDirector ad = gm.AddComponent<AudioDirector>();
        ad.scenario = sc;
        MissionReport rep = gm.AddComponent<MissionReport>();
        rep.scenario = sc;
        gm.AddComponent<SettingsMenu>();

        AutoCapture ac = gm.AddComponent<AutoCapture>();
        ac.scenario = sc;

        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), SCENE);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(SCENE, true) };
        AssetDatabase.SaveAssets();
        Debug.Log("NIGEHBAAN: scene built -> " + SCENE);
    }

    // ---------------------------------------------------------------- Windows build
    [MenuItem("NIGEHBAAN/Build Windows Game")]
    public static void BuildGame()
    {
        BuildPlayerOptions o = new BuildPlayerOptions
        {
            scenes = new[] { SCENE },
            locationPathName = "../Build/NIGEHBAAN.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };
        BuildReport r = BuildPipeline.BuildPlayer(o);
        Debug.Log("NIGEHBAAN: build " + r.summary.result + "  size " + (r.summary.totalSize / 1048576f).ToString("0.0") + " MB");
        if (r.summary.result != BuildResult.Succeeded) throw new System.Exception("Build failed");
    }

    // command line:  Unity.exe -batchmode -projectPath ... -executeMethod NigehbaanBuilder.BuildAll -quit
    public static void BuildAll()
    {
        BuildScene();
        BuildGame();
    }
}
