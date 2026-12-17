using System.Collections.Generic;
using UnityEngine;

public class MapData
{
    public GameObject root;
    public List<Vector3> survivorSpawns = new List<Vector3>();
    public List<Vector3> monsterSpawns = new List<Vector3>();
    public Color ambient = new Color(0.05f, 0.05f, 0.05f);
    public Color fogColor = Color.black;
    public float fogDensity = 0.03f;
    public float spawnYaw;
}

public class FlickerLight : MonoBehaviour
{
    public Light target;
    public float baseIntensity = 1f;
    float seed;
    float nextCut;
    float cutUntil;

    void Start()
    {
        seed = Random.value * 100f;
        nextCut = Time.time + Random.Range(2f, 12f);
    }

    void Update()
    {
        if (!target) return;
        if (Time.time > nextCut)
        {
            cutUntil = Time.time + Random.Range(0.05f, 0.35f);
            nextCut = Time.time + Random.Range(3f, 14f);
        }
        float k = Time.time < cutUntil ? 0.05f : 0.85f + 0.15f * Mathf.PerlinNoise(seed, Time.time * 6f);
        target.intensity = baseIntensity * k;
    }
}

public class ScrollTexture : MonoBehaviour
{
    public Vector2 speed = new Vector2(0f, 0.25f);
    Material mat;

    void Start()
    {
        Renderer r = GetComponent<Renderer>();
        mat = new Material(r.sharedMaterial);
        r.material = mat;
    }

    void Update()
    {
        Vector2 o = mat.mainTextureOffset + speed * Time.deltaTime;
        mat.mainTextureOffset = new Vector2(o.x % 1f, o.y % 1f);
    }
}

public static class MapBuilder
{
    public static readonly Vector3 MapOrigin = new Vector3(0f, 0f, 600f);
    public static readonly string[] Names = { "BACKROOMS", "SCHOOL", "CAVES", "FACTORY" };

    static System.Random rng;

    static float R(float a, float b) { return a + (float)rng.NextDouble() * (b - a); }

    public static MapData Build(MapId id, int seed)
    {
        rng = new System.Random(seed);
        MapData d = new MapData();
        d.root = new GameObject("Map_" + id);
        d.root.transform.position = MapOrigin;

        switch (id)
        {
            case MapId.Backrooms: Backrooms(d); break;
            case MapId.School: School(d); break;
            case MapId.Caves: Caves(d); break;
            default: Factory(d); break;
        }

        Decorate(d, id);
        StaticBatchingUtility.Combine(d.root);
        return d;
    }

    // ---------- DECOR: the detail pass that makes every map feel lived in (and died in) ----------

    static bool NearSpawn(MapData d, Vector3 p)
    {
        foreach (Vector3 s in d.survivorSpawns)
            if ((new Vector3(s.x, 0f, s.z) - new Vector3(p.x, 0f, p.z)).sqrMagnitude < 9f) return true;
        return false;
    }

    static void Flat(Transform r, Vector3 center, float w, float dd, float yaw, Color c)
    {
        GameObject g = Glow(r, center, new Vector3(w, 0.014f, dd), c, 0f);
        g.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
    }

    static void Decorate(MapData d, MapId id)
    {
        Transform r = d.root.transform;
        float hx, hz, ceil;
        switch (id)
        {
            case MapId.Backrooms: hx = 19f; hz = 19f; ceil = 3f; break;
            case MapId.School: hx = 29f; hz = 23f; ceil = 3.6f; break;
            case MapId.Caves: hx = 30f; hz = 30f; ceil = 15f; break;
            default: hx = 26f; hz = 19f; ceil = 13f; break;
        }

        // dried and fresh blood on the floor: big pools, drag smears and splatter
        int pools = id == MapId.Backrooms ? 20 : 34;
        for (int i = 0; i < pools; i++)
        {
            Vector3 p = new Vector3(R(-hx, hx), 0.012f, R(-hz, hz));
            if (NearSpawn(d, p)) continue;
            float w = R(0.5f, 1.7f);
            float shade = 0.18f + 0.04f * rng.Next(4);   // few distinct shades so the map still batches
            Flat(r, p, w, w * R(0.6f, 1.1f), R(0f, 180f), new Color(shade, 0.008f, 0.01f));
            for (int k = 0; k < 6; k++)   // splatter around the pool
                Flat(r, p + new Vector3(R(-1.4f, 1.4f), 0.002f, R(-1.4f, 1.4f)), R(0.04f, 0.18f), R(0.04f, 0.18f), R(0f, 180f), new Color(shade, 0.008f, 0.01f));
        }
        for (int i = 0; i < 10; i++)      // long drag marks
        {
            Vector3 p = new Vector3(R(-hx, hx), 0.013f, R(-hz, hz));
            if (NearSpawn(d, p)) continue;
            Flat(r, p, R(0.25f, 0.5f), R(3f, 7f), R(0f, 180f), new Color(0.22f, 0.006f, 0.008f));
        }

        // bones and chunks left behind
        for (int i = 0; i < 40; i++)
        {
            Vector3 p = new Vector3(R(-hx, hx), 0.04f, R(-hz, hz));
            if (NearSpawn(d, p)) continue;
            bool bone = rng.NextDouble() < 0.4;
            float s = R(0.06f, 0.2f);
            GameObject g = Glow(r, p, bone ? new Vector3(s * 0.5f, s * 0.4f, s * 2.2f) : new Vector3(s, s * 0.6f, s), bone ? new Color(0.82f, 0.78f, 0.66f) : new Color(0.4f, 0.03f, 0.04f), 0f);
            g.transform.localRotation = Quaternion.Euler(R(-20f, 20f), R(0f, 360f), R(-20f, 20f));
        }

        // warnings scrawled in blood across the floor, readable from above
        string[] words = { "RUN", "HE SEES YOU", "DONT LOOK", "BEHIND YOU", "NO WAY OUT", "HELP", "HE IS HERE" };
        for (int i = 0; i < 6; i++)
        {
            Vector3 p = new Vector3(R(-hx * 0.8f, hx * 0.8f), 0.02f, R(-hz * 0.8f, hz * 0.8f));
            if (NearSpawn(d, p)) continue;
            LobbyBuilder.Text(r, words[rng.Next(words.Length)], p, R(0f, 360f), R(0.5f, 0.9f), new Color(0.5f, 0.02f, 0.02f), TextAnchor.MiddleCenter, 90f);
        }

        // hanging cables / chains
        for (int i = 0; i < 26; i++)
        {
            float len = R(0.6f, 2.8f);
            Vector3 p = new Vector3(R(-hx, hx), ceil - len / 2f - 0.05f, R(-hz, hz));
            GameObject g = Glow(r, p, new Vector3(0.04f, len, 0.04f), new Color(0.08f, 0.08f, 0.09f), 0f);
            g.transform.localRotation = Quaternion.Euler(R(-4f, 4f), 0f, R(-4f, 4f));
        }

        switch (id)
        {
            case MapId.Backrooms:
                // damp, mouldy carpet and stained ceiling tiles
                for (int i = 0; i < 28; i++)
                    Flat(r, new Vector3(R(-hx, hx), 0.011f, R(-hz, hz)), R(1f, 3.5f), R(1f, 3.5f), R(0f, 180f), new Color(0.16f, 0.14f, 0.05f));
                for (int i = 0; i < 18; i++)
                    Glow(r, new Vector3(R(-hx, hx), ceil - 0.02f, R(-hz, hz)), new Vector3(R(0.8f, 2f), 0.02f, R(0.8f, 2f)), new Color(0.2f, 0.17f, 0.07f), 0f);
                break;

            case MapId.School:
                // scattered paper
                for (int i = 0; i < 90; i++)
                {
                    float shade = 0.75f + 0.1f * rng.Next(3);
                    Flat(r, new Vector3(R(-hx, hx), 0.016f, R(-hz, hz)), R(0.2f, 0.3f), R(0.28f, 0.4f), R(0f, 180f), new Color(shade, shade, shade * 0.95f));
                }
                break;

            case MapId.Caves:
                // glowing fungus (the cave already has its own stalactites)
                Color[] spores = { new Color(0.2f, 0.9f, 1f), new Color(0.7f, 0.3f, 1f), new Color(0.3f, 1f, 0.5f) };
                for (int i = 0; i < 36; i++)
                {
                    Vector3 p = new Vector3(R(-hx, hx), 0.15f, R(-hz, hz));
                    Color c = spores[rng.Next(spores.Length)];
                    float s = R(0.15f, 0.45f);
                    Glow(r, p, new Vector3(s, s * 0.8f, s), c, 2.2f);
                    if (i % 9 == 0) PointLight(r, p + Vector3.up * 0.6f, c, 7f, 0.9f, false);
                }
                break;

            default: // FACTORY
                // oil drums, hazard stripes and sparks
                for (int i = 0; i < 24; i++)
                {
                    Vector3 p = new Vector3(R(-hx, hx), 0.55f, R(-hz, hz));
                    if (Mathf.Abs(p.x) < 8f && Mathf.Abs(p.z) < 8f) continue;
                    Color[] drum = { new Color(0.6f, 0.12f, 0.1f), new Color(0.15f, 0.3f, 0.6f), new Color(0.55f, 0.5f, 0.1f) };
                    Shape(PrimitiveType.Cylinder, r, p, new Vector3(0.6f, 0.55f, 0.6f), "metal", null, 3f).GetComponent<Renderer>().sharedMaterial = TexGen.Mat("metal", 1f, 1f, drum[rng.Next(drum.Length)]);
                }
                for (int i = 0; i < 6; i++)
                    Flat(r, new Vector3(R(-hx, hx), 0.013f, R(-hz, hz)), 0.35f, R(6f, 14f), R(0f, 180f), new Color(0.9f, 0.7f, 0.05f));
                break;
        }
    }

    public static void Apply(MapData d)
    {
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = d.ambient;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = d.fogColor;
        RenderSettings.fogDensity = d.fogDensity;
        if (Camera.main) Camera.main.backgroundColor = d.fogColor;
    }

    // ---------- helpers ----------

    public static GameObject Box(Transform parent, Vector3 center, Vector3 size, string tex, float tile = 3f, Color? tint = null, float emission = 0f, bool collider = true, Quaternion? rot = null)
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.transform.SetParent(parent, false);
        g.transform.localPosition = center;
        g.transform.localScale = size;
        if (rot.HasValue) g.transform.localRotation = rot.Value;
        g.GetComponent<Renderer>().sharedMaterial = TexGen.TiledFor(tex, size, tile, tint, emission);
        if (!collider) Object.Destroy(g.GetComponent<Collider>());
        g.isStatic = true;
        return g;
    }

    public static GameObject Glow(Transform parent, Vector3 center, Vector3 size, Color c, float emission = 2f)
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.transform.SetParent(parent, false);
        g.transform.localPosition = center;
        g.transform.localScale = size;
        g.GetComponent<Renderer>().sharedMaterial = TexGen.Flat(c, emission);
        Object.Destroy(g.GetComponent<Collider>());
        g.isStatic = true;
        return g;
    }

    static GameObject Shape(PrimitiveType type, Transform parent, Vector3 center, Vector3 scale, string tex, Quaternion? rot = null, float tile = 3f)
    {
        GameObject g = GameObject.CreatePrimitive(type);
        g.transform.SetParent(parent, false);
        g.transform.localPosition = center;
        g.transform.localScale = scale;
        if (rot.HasValue) g.transform.localRotation = rot.Value;
        g.GetComponent<Renderer>().sharedMaterial = TexGen.Mat(tex, Mathf.Max(1f, scale.x / tile), Mathf.Max(1f, scale.y / tile));
        g.isStatic = true;
        return g;
    }

    public static Light PointLight(Transform parent, Vector3 pos, Color c, float range, float intensity, bool flicker)
    {
        GameObject go = new GameObject("Light");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        Light l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = c;
        l.range = range;
        l.intensity = intensity;
        l.shadows = LightShadows.None;
        if (flicker)
        {
            FlickerLight f = go.AddComponent<FlickerLight>();
            f.target = l;
            f.baseIntensity = intensity;
        }
        return l;
    }

    public static void Shell(Transform r, Vector3 size, string floor, string wall, string ceil, float thick = 1f, float tile = 3f)
    {
        float hx = size.x / 2f, hz = size.z / 2f;
        Box(r, new Vector3(0f, -0.5f, 0f), new Vector3(size.x + thick * 2f, 1f, size.z + thick * 2f), floor, tile);
        Box(r, new Vector3(0f, size.y + 0.5f, 0f), new Vector3(size.x + thick * 2f, 1f, size.z + thick * 2f), ceil, tile);
        Box(r, new Vector3(hx + thick / 2f, size.y / 2f, 0f), new Vector3(thick, size.y, size.z + thick * 2f), wall, tile);
        Box(r, new Vector3(-hx - thick / 2f, size.y / 2f, 0f), new Vector3(thick, size.y, size.z + thick * 2f), wall, tile);
        Box(r, new Vector3(0f, size.y / 2f, hz + thick / 2f), new Vector3(size.x, size.y, thick), wall, tile);
        Box(r, new Vector3(0f, size.y / 2f, -hz - thick / 2f), new Vector3(size.x, size.y, thick), wall, tile);
    }

    static void WallLine(Transform r, string tex, float x1, float z1, float x2, float z2, float h, float thick, float[] gaps, float gapWidth, float doorHeight = 2.5f)
    {
        bool alongX = Mathf.Abs(z1 - z2) < 0.001f;
        float a = alongX ? Mathf.Min(x1, x2) : Mathf.Min(z1, z2);
        float b = alongX ? Mathf.Max(x1, x2) : Mathf.Max(z1, z2);
        float fixedCoord = alongX ? z1 : x1;

        List<float> g = new List<float>(gaps ?? new float[0]);
        g.Sort();
        float cursor = a;
        foreach (float c in g)
        {
            float s = c - gapWidth / 2f;
            float e = c + gapWidth / 2f;
            if (s > cursor) Segment(r, tex, alongX, fixedCoord, cursor, s, 0f, h, thick);
            if (h > doorHeight) Segment(r, tex, alongX, fixedCoord, s, e, doorHeight, h, thick);
            cursor = e;
        }
        if (b > cursor) Segment(r, tex, alongX, fixedCoord, cursor, b, 0f, h, thick);
    }

    static void Segment(Transform r, string tex, bool alongX, float fixedCoord, float s, float e, float y0, float y1, float thick)
    {
        float len = e - s;
        float mid = (s + e) / 2f;
        float hgt = y1 - y0;
        Vector3 center = alongX ? new Vector3(mid, y0 + hgt / 2f, fixedCoord) : new Vector3(fixedCoord, y0 + hgt / 2f, mid);
        Vector3 size = alongX ? new Vector3(len, hgt, thick) : new Vector3(thick, hgt, len);
        Box(r, center, size, tex, 4f);
    }

    // ---------- BACKROOMS ----------

    static void Backrooms(MapData d)
    {
        Transform r = d.root.transform;
        const int N = 10;
        const float cell = 4f, H = 3f, T = 0.3f;
        float off = -N * cell / 2f;

        bool[,] east = new bool[N, N];
        bool[,] south = new bool[N, N];
        bool[,] seen = new bool[N, N];
        for (int x = 0; x < N; x++)
            for (int z = 0; z < N; z++) { east[x, z] = true; south[x, z] = true; }

        Stack<Vector2Int> stack = new Stack<Vector2Int>();
        stack.Push(Vector2Int.zero);
        seen[0, 0] = true;
        Vector2Int[] dirs = { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };
        while (stack.Count > 0)
        {
            Vector2Int c = stack.Peek();
            List<Vector2Int> options = new List<Vector2Int>();
            foreach (Vector2Int dir in dirs)
            {
                Vector2Int n = c + dir;
                if (n.x >= 0 && n.x < N && n.y >= 0 && n.y < N && !seen[n.x, n.y]) options.Add(n);
            }
            if (options.Count == 0) { stack.Pop(); continue; }
            Vector2Int pick = options[rng.Next(options.Count)];
            if (pick.x > c.x) east[c.x, c.y] = false;
            else if (pick.x < c.x) east[pick.x, pick.y] = false;
            else if (pick.y > c.y) south[c.x, c.y] = false;
            else south[pick.x, pick.y] = false;
            seen[pick.x, pick.y] = true;
            stack.Push(pick);
        }

        for (int x = 0; x < N; x++)
            for (int z = 0; z < N; z++)
            {
                if (x < N - 1 && east[x, z] && rng.NextDouble() < 0.3) east[x, z] = false;
                if (z < N - 1 && south[x, z] && rng.NextDouble() < 0.3) south[x, z] = false;
            }

        for (int i = 0; i < 3; i++)
        {
            int bx = rng.Next(1, N - 2), bz = rng.Next(1, N - 2);
            east[bx, bz] = false; east[bx, bz + 1] = false;
            south[bx, bz] = false; south[bx + 1, bz] = false;
            Box(r, new Vector3(off + (bx + 1) * cell, H / 2f, off + (bz + 1) * cell), new Vector3(0.8f, H, 0.8f), "wallpaper", 3f);
        }

        float full = N * cell;
        Box(r, new Vector3(0f, -0.5f, 0f), new Vector3(full + 2f, 1f, full + 2f), "carpet", 3f);
        Box(r, new Vector3(0f, H + 0.5f, 0f), new Vector3(full + 2f, 1f, full + 2f), "ceiling", 3f);
        Box(r, new Vector3(full / 2f + 0.5f, H / 2f, 0f), new Vector3(1f, H, full + 2f), "wallpaper", 3f);
        Box(r, new Vector3(-full / 2f - 0.5f, H / 2f, 0f), new Vector3(1f, H, full + 2f), "wallpaper", 3f);
        Box(r, new Vector3(0f, H / 2f, full / 2f + 0.5f), new Vector3(full, H, 1f), "wallpaper", 3f);
        Box(r, new Vector3(0f, H / 2f, -full / 2f - 0.5f), new Vector3(full, H, 1f), "wallpaper", 3f);

        for (int x = 0; x < N; x++)
            for (int z = 0; z < N; z++)
            {
                if (x < N - 1 && east[x, z])
                    Box(r, new Vector3(off + (x + 1) * cell, H / 2f, off + (z + 0.5f) * cell), new Vector3(T, H, cell + T), "wallpaper", 3f);
                if (z < N - 1 && south[x, z])
                    Box(r, new Vector3(off + (x + 0.5f) * cell, H / 2f, off + (z + 1) * cell), new Vector3(cell + T, H, T), "wallpaper", 3f);

                if (rng.NextDouble() < 0.38)
                    Glow(r, new Vector3(off + (x + 0.5f) * cell, H - 0.03f, off + (z + 0.5f) * cell), new Vector3(0.8f, 0.05f, 1.6f), new Color(1f, 0.95f, 0.7f), 1.6f);
            }

        for (int i = 0; i < 8; i++)
            PointLight(r, new Vector3(off + (rng.Next(N) + 0.5f) * cell, H - 0.4f, off + (rng.Next(N) + 0.5f) * cell), new Color(1f, 0.93f, 0.6f), 9f, 0.9f, true);

        for (int i = 0; i < 5; i++)
        {
            Vector3 p = new Vector3(off + (rng.Next(N) + 0.5f) * cell, 0.5f, off + (rng.Next(N) + 0.5f) * cell);
            Box(r, p, new Vector3(1.2f, 1f, 1.2f), "crate", 1f);
        }

        d.ambient = new Color(0.09f, 0.08f, 0.035f);
        d.fogColor = new Color(0.08f, 0.07f, 0.03f);
        d.fogDensity = 0.04f;
        for (int i = 0; i < 12; i++)
            d.survivorSpawns.Add(new Vector3(off + (rng.Next(0, 3) + 0.5f) * cell, 0.1f, off + (rng.Next(N) + 0.5f) * cell));
        for (int i = 0; i < 4; i++)
            d.monsterSpawns.Add(new Vector3(off + (rng.Next(N - 2, N) + 0.5f) * cell, 0.1f, off + (rng.Next(N) + 0.5f) * cell));
        d.spawnYaw = 90f;
    }

    // ---------- SCHOOL ----------

    static void School(MapData d)
    {
        Transform r = d.root.transform;
        const float H = 3.6f, T = 0.35f, BIG = 8f;

        Box(r, new Vector3(0f, -0.5f, 0f), new Vector3(64f, 1f, 52f), "tile", 3f);
        Box(r, new Vector3(0f, H + 0.2f, 19f), new Vector3(60f, 0.4f, 10f), "ceiling", 3f);
        Box(r, new Vector3(0f, H + 0.2f, -19f), new Vector3(60f, 0.4f, 10f), "ceiling", 3f);
        Box(r, new Vector3(25f, H + 0.2f, 0f), new Vector3(10f, 0.4f, 28f), "ceiling", 3f);
        Box(r, new Vector3(-25f, H + 0.2f, 0f), new Vector3(10f, 0.4f, 28f), "ceiling", 3f);
        Box(r, new Vector3(0f, BIG + 0.2f, 0f), new Vector3(40f, 0.4f, 28f), "ceiling", 3f);

        WallLine(r, "schoolwall", -30f, 24f, 30f, 24f, H + 0.4f, T, null, 0f);
        WallLine(r, "schoolwall", -30f, -24f, 30f, -24f, H + 0.4f, T, null, 0f);
        WallLine(r, "schoolwall", 30f, -24f, 30f, 24f, H + 0.4f, T, null, 0f);
        WallLine(r, "schoolwall", -30f, -24f, -30f, 24f, H + 0.4f, T, null, 0f);

        float[] topDoors = { -20f, -12f, -4f, 4f, 12f, 20f };
        WallLine(r, "schoolwall", -24f, 18f, 24f, 18f, H, T, topDoors, 2f);
        WallLine(r, "schoolwall", -24f, -18f, 24f, -18f, H, T, topDoors, 2f);
        float[] sideDoors = { -13.5f, -4.5f, 4.5f, 13.5f };
        WallLine(r, "schoolwall", 24f, -18f, 24f, 18f, H, T, sideDoors, 2f);
        WallLine(r, "schoolwall", -24f, -18f, -24f, 18f, H, T, sideDoors, 2f);

        foreach (float x in new[] { -24f, -16f, -8f, 0f, 8f, 16f, 24f })
        {
            WallLine(r, "schoolwall", x, 18f, x, 24f, H, T, null, 0f);
            WallLine(r, "schoolwall", x, -24f, x, -18f, H, T, null, 0f);
        }
        foreach (float z in new[] { -9f, 0f, 9f })
        {
            WallLine(r, "schoolwall", 24f, z, 30f, z, H, T, null, 0f);
            WallLine(r, "schoolwall", -30f, z, -24f, z, H, T, null, 0f);
        }
        WallLine(r, "schoolwall", 24f, 18f, 30f, 18f, H, T, null, 0f);
        WallLine(r, "schoolwall", 24f, -18f, 30f, -18f, H, T, null, 0f);
        WallLine(r, "schoolwall", -30f, 18f, -24f, 18f, H, T, null, 0f);
        WallLine(r, "schoolwall", -30f, -18f, -24f, -18f, H, T, null, 0f);

        float[] mid = { 0f };
        WallLine(r, "schoolwall", -20f, 14f, 20f, 14f, BIG, T, mid, 4f, 3f);
        WallLine(r, "schoolwall", -20f, -14f, 20f, -14f, BIG, T, mid, 4f, 3f);
        WallLine(r, "schoolwall", 20f, -14f, 20f, 14f, BIG, T, mid, 4f, 3f);
        WallLine(r, "schoolwall", -20f, -14f, -20f, 14f, BIG, T, mid, 4f, 3f);

        for (float x = -17.5f; x <= 17.5f; x += 1.2f)
        {
            if (Mathf.Abs(x) < 2.4f) continue;
            if (rng.NextDouble() < 0.08) continue;
            Box(r, new Vector3(x, 1.1f, 14.5f), new Vector3(0.9f, 2.2f, 0.5f), "locker", 1f);
            Box(r, new Vector3(x, 1.1f, -14.5f), new Vector3(0.9f, 2.2f, 0.5f), "locker", 1f);
        }
        for (float z = -11.5f; z <= 11.5f; z += 1.2f)
        {
            if (Mathf.Abs(z) < 2.4f) continue;
            if (rng.NextDouble() < 0.08) continue;
            Box(r, new Vector3(20.5f, 1.1f, z), new Vector3(0.5f, 2.2f, 0.9f), "locker", 1f);
            Box(r, new Vector3(-20.5f, 1.1f, z), new Vector3(0.5f, 2.2f, 0.9f), "locker", 1f);
        }

        foreach (float x in topDoors)
        {
            Room(r, x, 21f, 0f, 1);
            Room(r, x, -21f, 0f, -1);
        }
        foreach (float z in sideDoors)
        {
            Room(r, 27f, z, 90f, -1);
            Room(r, -27f, z, 90f, 1);
        }

        foreach (float x in topDoors)
            if (rng.NextDouble() < 0.25)
                Box(r, new Vector3(x, 0.9f, rng.NextDouble() < 0.5 ? 17.4f : -17.4f), new Vector3(1.8f, 1.8f, 0.8f), "wood", 1f);

        for (int i = 0; i < 4; i++)
        {
            float sx = i < 2 ? -1f : 1f;
            float sz = i % 2 == 0 ? -1f : 1f;
            for (int s = 0; s < 6; s++)
                Box(r, new Vector3(sx * (17f - s * 0.5f), (s + 1) * 0.35f, sz * 11f), new Vector3(2.2f, (s + 1) * 0.7f, 2f), "wood", 2f);
        }
        Box(r, new Vector3((float)R(-6f, 6f), 4.5f, (float)R(-4f, 4f)), new Vector3(8f, 0.4f, 5f), "concrete", 3f);
        Box(r, new Vector3(0f, 2.25f, 0f), new Vector3(0.8f, 4.5f, 0.8f), "concrete", 3f);

        for (float x = -18f; x <= 18f; x += 6f)
        {
            Glow(r, new Vector3(x, H - 0.03f, 16f), new Vector3(1.8f, 0.05f, 0.5f), new Color(0.9f, 0.95f, 1f), 1.5f);
            Glow(r, new Vector3(x, H - 0.03f, -16f), new Vector3(1.8f, 0.05f, 0.5f), new Color(0.9f, 0.95f, 1f), 1.5f);
        }
        for (int i = 0; i < 9; i++)
            PointLight(r, new Vector3(R(-18f, 18f), 3.2f, rng.NextDouble() < 0.5 ? 16f : -16f), new Color(0.85f, 0.92f, 1f), 9f, 0.8f, true);
        PointLight(r, new Vector3(0f, 7f, 0f), new Color(0.8f, 0.85f, 1f), 18f, 0.7f, true);

        d.ambient = new Color(0.07f, 0.08f, 0.09f);
        d.fogColor = new Color(0.04f, 0.05f, 0.06f);
        d.fogDensity = 0.022f;
        for (int i = 0; i < 12; i++)
            d.survivorSpawns.Add(new Vector3(R(-12f, 12f), 0.1f, R(-8f, 8f)));
        d.monsterSpawns.Add(new Vector3(-22f, 0.1f, 16f));
        d.monsterSpawns.Add(new Vector3(22f, 0.1f, -16f));
        d.monsterSpawns.Add(new Vector3(22f, 0.1f, 16f));
        d.monsterSpawns.Add(new Vector3(-22f, 0.1f, -16f));
        d.spawnYaw = 0f;
    }

    static void Room(Transform r, float cx, float cz, float yaw, int towards)
    {
        Quaternion q = Quaternion.Euler(0f, yaw, 0f);
        Vector3 c = new Vector3(cx, 0f, cz);
        Vector3 back = q * new Vector3(0f, 0f, 2.6f * towards);
        Vector3 boardSize = yaw == 0f ? new Vector3(3f, 1.2f, 0.1f) : new Vector3(0.1f, 1.2f, 3f);
        Box(r, c + back + new Vector3(0f, 1.7f, 0f), boardSize, "chalkboard", 3f, null, 0f, false);
        for (int i = -1; i <= 1; i += 2)
            for (int j = 0; j < 2; j++)
            {
                Vector3 p = c + q * new Vector3(i * 1.6f, 0f, (j - 0.5f) * 1.8f * -towards);
                Box(r, p + new Vector3(0f, 0.7f, 0f), new Vector3(0.9f, 0.1f, 0.6f), "wood", 1f);
                Box(r, p + new Vector3(0f, 0.35f, 0f), new Vector3(0.1f, 0.7f, 0.1f), "metal", 1f);
            }
        Box(r, c + q * new Vector3(0f, 0.4f, 1.5f * towards), new Vector3(1.6f, 0.8f, 0.8f), "wood", 1f);
    }

    // ---------- CAVES ----------

    static Mesh coneMesh;

    static Mesh Cone()
    {
        if (coneMesh) return coneMesh;
        const int seg = 8;
        Vector3[] v = new Vector3[seg * 3 + 1];
        Vector2[] uv = new Vector2[v.Length];
        List<int> tri = new List<int>();
        for (int i = 0; i < seg; i++)
        {
            float a0 = i * Mathf.PI * 2f / seg;
            float a1 = (i + 1) * Mathf.PI * 2f / seg;
            int b = i * 3;
            v[b] = new Vector3(Mathf.Cos(a0) * 0.5f, 0f, Mathf.Sin(a0) * 0.5f);
            v[b + 1] = new Vector3(Mathf.Cos(a1) * 0.5f, 0f, Mathf.Sin(a1) * 0.5f);
            v[b + 2] = new Vector3(0f, 1f, 0f);
            uv[b] = new Vector2(0f, 0f);
            uv[b + 1] = new Vector2(1f, 0f);
            uv[b + 2] = new Vector2(0.5f, 1f);
            tri.Add(b); tri.Add(b + 2); tri.Add(b + 1);
        }
        coneMesh = new Mesh();
        coneMesh.vertices = v;
        coneMesh.uv = uv;
        coneMesh.triangles = tri.ToArray();
        coneMesh.RecalculateNormals();
        coneMesh.RecalculateBounds();
        return coneMesh;
    }

    static void ConeAt(Transform r, Vector3 pos, float radius, float height, bool hanging)
    {
        GameObject g = new GameObject(hanging ? "Stalactite" : "Stalagmite");
        g.transform.SetParent(r, false);
        g.transform.localPosition = pos;
        g.transform.localRotation = hanging ? Quaternion.Euler(180f, 0f, 0f) : Quaternion.identity;
        g.transform.localScale = new Vector3(radius * 2f, height, radius * 2f);
        g.AddComponent<MeshFilter>().sharedMesh = Cone();
        g.AddComponent<MeshRenderer>().sharedMaterial = TexGen.Mat("rock2", 1f, 1f);
        g.AddComponent<MeshCollider>().sharedMesh = Cone();
        g.isStatic = true;
    }

    static void Caves(MapData d)
    {
        Transform r = d.root.transform;
        const float W = 70f, Hh = 16f;
        Shell(r, new Vector3(W, Hh, W), "rock", "rock", "rock", 2f, 5f);

        for (int i = 0; i < 55; i++)
        {
            float rad = R(1.4f, 4f);
            Vector3 p = new Vector3(R(-31f, 31f), rad * 0.35f, R(-31f, 31f));
            if (p.x * p.x + p.z * p.z < 25f) continue;
            Shape(PrimitiveType.Sphere, r, p, new Vector3(rad * 2f, rad * 2f * R(0.6f, 1f), rad * 2f), "rock2", Quaternion.Euler(0f, R(0f, 360f), 0f), 4f);
        }
        for (int i = 0; i < 24; i++)
            ConeAt(r, new Vector3(R(-32f, 32f), 0f, R(-32f, 32f)), R(0.5f, 1.4f), R(2f, 6f), false);
        for (int i = 0; i < 34; i++)
            ConeAt(r, new Vector3(R(-33f, 33f), Hh, R(-33f, 33f)), R(0.5f, 1.6f), R(3f, 7f), true);

        for (int i = 0; i < 7; i++)
        {
            float sx = R(6f, 11f), sz = R(4f, 8f);
            Vector3 c = new Vector3(R(-24f, 20f), R(3.5f, 8.5f), R(-26f, 26f));
            Box(r, c, new Vector3(sx, 0.7f, sz), "rock2", 4f);
            float top = c.y + 0.35f;
            float theta = 24f * Mathf.Deg2Rad;
            float run = top / Mathf.Tan(theta);
            float len = top / Mathf.Sin(theta);
            Box(r, new Vector3(c.x + sx / 2f + run / 2f, top / 2f - 0.2f, c.z), new Vector3(len, 0.5f, Mathf.Min(sz, 3.5f)), "rock2", 4f, null, 0f, true, Quaternion.Euler(0f, 0f, -24f));
            Box(r, new Vector3(c.x - sx / 2f - 1.2f, c.y / 2f, c.z), new Vector3(2.4f, c.y, Mathf.Min(sz, 3f)), "rock", 4f);
        }

        for (int i = 0; i < 3; i++)
            Glow(r, new Vector3(R(-22f, 22f), 0.03f, R(-22f, 22f)), new Vector3(R(5f, 9f), 0.02f, R(5f, 9f)), new Color(0.1f, 0.35f, 0.7f), 0.6f);

        Color[] crystal = { new Color(0.2f, 0.9f, 1f), new Color(0.7f, 0.3f, 1f), new Color(0.3f, 1f, 0.5f) };
        for (int i = 0; i < 14; i++)
        {
            Color c = crystal[rng.Next(crystal.Length)];
            Vector3 p = new Vector3(R(-32f, 32f), R(0.4f, 3f), R(-32f, 32f));
            GameObject g = Glow(r, p, new Vector3(0.4f, R(0.6f, 1.4f), 0.4f), c, 2.5f);
            g.transform.localRotation = Quaternion.Euler(R(-20f, 20f), R(0f, 360f), R(-20f, 20f));
            if (i % 2 == 0) PointLight(r, p + Vector3.up * 0.8f, c, 12f, 0.7f, false);
        }

        d.ambient = new Color(0.035f, 0.04f, 0.06f);
        d.fogColor = new Color(0.02f, 0.025f, 0.04f);
        d.fogDensity = 0.028f;
        for (int i = 0; i < 12; i++)
            d.survivorSpawns.Add(new Vector3(R(-8f, 8f), 0.1f, R(-8f, 8f)));
        for (int i = 0; i < 4; i++)
            d.monsterSpawns.Add(new Vector3(R(24f, 31f), 0.1f, R(24f, 31f)));
        d.spawnYaw = 0f;
    }

    // ---------- FACTORY ----------

    static void Factory(MapData d)
    {
        Transform r = d.root.transform;
        const float L = 64f, Wd = 48f, Hh = 14f, CW = 5.5f;
        Shell(r, new Vector3(L, Hh, Wd), "metal", "metal", "metal", 1f, 4f);

        for (float x = -26f; x <= 26f; x += 8f)
            foreach (float z in new[] { -16f, 16f })
                Box(r, new Vector3(x, CW / 2f, z), new Vector3(0.5f, CW, 0.5f), "metal", 2f);
        foreach (float z in new[] { -16f, 16f })
        {
            Box(r, new Vector3(0f, CW, z), new Vector3(54f, 0.3f, 3f), "metal", 3f);
            Box(r, new Vector3(0f, CW + 0.55f, z + (z > 0 ? 1.45f : -1.45f)), new Vector3(54f, 1f, 0.1f), "hazard", 2f);
        }
        foreach (float x in new[] { -26f, 26f })
        {
            Box(r, new Vector3(x, CW, 0f), new Vector3(3f, 0.3f, 32f), "metal", 3f);
            Box(r, new Vector3(x + (x > 0 ? 1.45f : -1.45f), CW + 0.55f, 0f), new Vector3(0.1f, 1f, 32f), "hazard", 2f);
        }
        for (float z = -8f; z <= 8f; z += 8f)
            foreach (float x in new[] { -26f, 26f })
                Box(r, new Vector3(x, CW / 2f, z), new Vector3(0.5f, CW, 0.5f), "metal", 2f);

        for (int s = 0; s < 12; s++)
        {
            float top = (s + 1) * 0.46f;
            Box(r, new Vector3(-12f + s * 0.6f, top / 2f, 11f), new Vector3(0.6f, top, 3f), "metal", 2f);
            Box(r, new Vector3(12f - s * 0.6f, top / 2f, -11f), new Vector3(0.6f, top, 3f), "metal", 2f);
        }
        Box(r, new Vector3(-4.2f, CW, 11f), new Vector3(8f, 0.3f, 3f), "metal", 3f);
        Box(r, new Vector3(4.2f, CW, -11f), new Vector3(8f, 0.3f, 3f), "metal", 3f);
        Box(r, new Vector3(0f, CW, 13.8f), new Vector3(1f, 0.3f, 4f), "metal", 3f);

        for (int i = 0; i < 42; i++)
        {
            float s = R(1.4f, 3f);
            Vector3 p = new Vector3(R(-27f, 27f), s / 2f, R(-20f, 20f));
            if (Mathf.Abs(p.x) < 6f && Mathf.Abs(p.z) < 6f) continue;
            string tex = rng.NextDouble() < 0.2 ? "hazard" : "crate";
            Box(r, p, new Vector3(s, s, s), tex, 1.5f, null, 0f, true, Quaternion.Euler(0f, R(0f, 90f), 0f));
            if (rng.NextDouble() < 0.35)
                Box(r, p + new Vector3(0f, s * 0.8f, 0f), new Vector3(s * 0.7f, s * 0.7f, s * 0.7f), "crate", 1.5f);
        }

        for (int i = 0; i < 6; i++)
        {
            Vector3 p = new Vector3(R(-26f, 26f), 2.5f, R(-18f, 18f));
            if (Mathf.Abs(p.x) < 8f && Mathf.Abs(p.z) < 8f) continue;
            Box(r, p, new Vector3(6f, 5f, 4f), "metal", 3f);
            Box(r, p + new Vector3(0f, 2.6f, 0f), new Vector3(6.2f, 0.4f, 4.2f), "hazard", 2f);
        }

        for (int i = 0; i < 3; i++)
        {
            float z = -8f + i * 8f;
            GameObject belt = Box(r, new Vector3(0f, 0.4f, z), new Vector3(20f, 0.8f, 2f), "belt", 2f);
            belt.AddComponent<ScrollTexture>().speed = new Vector2(i % 2 == 0 ? 0.3f : -0.3f, 0f);
        }

        for (float z = -18f; z <= 18f; z += 9f)
            Shape(PrimitiveType.Cylinder, r, new Vector3(0f, Hh - 1.2f, z), new Vector3(0.8f, 31f, 0.8f), "metal", Quaternion.Euler(0f, 0f, 90f), 3f);
        for (float x = -28f; x <= 28f; x += 14f)
            Shape(PrimitiveType.Cylinder, r, new Vector3(x, Hh - 2.2f, 0f), new Vector3(0.6f, 22f, 0.6f), "metal", Quaternion.Euler(90f, 0f, 0f), 3f);

        for (float x = -24f; x <= 24f; x += 12f)
            for (float z = -15f; z <= 15f; z += 15f)
            {
                Glow(r, new Vector3(x, Hh - 0.4f, z), new Vector3(2.4f, 0.15f, 1.2f), new Color(1f, 0.97f, 0.9f), 1.8f);
                if (rng.NextDouble() < 0.4) PointLight(r, new Vector3(x, Hh - 1.5f, z), new Color(1f, 0.95f, 0.85f), 14f, 1f, true);
            }
        for (int i = 0; i < 4; i++)
            PointLight(r, new Vector3(R(-26f, 26f), 5f, R(-18f, 18f)), new Color(1f, 0.15f, 0.1f), 10f, 1.1f, true);

        d.ambient = new Color(0.06f, 0.06f, 0.07f);
        d.fogColor = new Color(0.04f, 0.04f, 0.05f);
        d.fogDensity = 0.02f;
        for (int i = 0; i < 12; i++)
            d.survivorSpawns.Add(new Vector3(R(-6f, 6f), 0.1f, R(-5f, 5f)));
        d.monsterSpawns.Add(new Vector3(-26f, CW + 0.2f, -16f));
        d.monsterSpawns.Add(new Vector3(26f, CW + 0.2f, 16f));
        d.monsterSpawns.Add(new Vector3(-26f, CW + 0.2f, 16f));
        d.monsterSpawns.Add(new Vector3(26f, CW + 0.2f, -16f));
        d.spawnYaw = 0f;
    }
}
