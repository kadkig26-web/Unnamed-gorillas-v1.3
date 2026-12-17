using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

public class GoreManager : MonoBehaviour
{
    const int MaxDecals = 90;
    const int MaxGibs = 36;
    const int MaxPending = 48;

    static readonly int WorldMask = Physics.DefaultRaycastLayers & ~((1 << LocalPlayer.BodyLayer) | (1 << PressTarget.Layer));

    class Decal
    {
        public Transform t;
        public MeshRenderer r;
        public bool growing;
        public float age, growTime, from, to;
        public Vector3 baseScale;
    }

    class Gib
    {
        public Transform t;
        public MeshFilter filter;
        public MeshRenderer renderer;
        public Vector3 vel, spin;
        public float radius;
        public int bounces;
        public bool active;
    }

    struct Pending
    {
        public float due;
        public Vector3 point, normal;
        public float size;
    }

    bool built;
    Mesh quad, cubeMesh, sphereMesh;
    Material[] splatMats;
    Material poolMat, dropMat, vignetteMat;
    Material meatMat, darkMeatMat;
    AudioClip[] clips;
    ParticleSystem spray, drips;
    MaterialPropertyBlock block;

    readonly Decal[] decals = new Decal[MaxDecals];
    int decalIndex;
    readonly List<Decal> growing = new List<Decal>();
    readonly Gib[] gibs = new Gib[MaxGibs];
    int gibIndex;
    readonly List<Pending> pending = new List<Pending>();

    readonly List<Transform> drippers = new List<Transform>();
    readonly List<float> dripTimers = new List<float>();

    MeshRenderer screen;
    float screenLevel;

    // ---------- setup ----------

    public void Warm()
    {
        if (built) return;
        built = true;

        block = new MaterialPropertyBlock();
        quad = MakeQuad();
        cubeMesh = PrimitiveMesh(PrimitiveType.Cube);
        sphereMesh = PrimitiveMesh(PrimitiveType.Sphere);

        splatMats = new Material[4];
        for (int i = 0; i < splatMats.Length; i++) splatMats[i] = SpriteMat(SplatTexture(11 + i * 37));
        poolMat = SpriteMat(PoolTexture());
        dropMat = SpriteMat(DropTexture());
        vignetteMat = SpriteMat(VignetteTexture());

        meatMat = TexGen.Flat(new Color(0.42f, 0.03f, 0.04f));
        darkMeatMat = TexGen.Flat(new Color(0.22f, 0.02f, 0.03f));

        clips = new[] { MakeSplatClip(3), MakeSplatClip(17), MakeSplatClip(29) };

        spray = MakeSystem("BloodSpray", dropMat, 700, 1.3f, true, 0.07f);
        drips = MakeSystem("BloodDrips", dropMat, 200, 1f, true, 0.05f);
    }

    static Material SpriteMat(Texture2D tex)
    {
        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Unlit/Texture");
        Material m = new Material(shader);
        m.mainTexture = tex;
        return m;
    }

    static Mesh MakeQuad()
    {
        Mesh m = new Mesh();
        m.name = "GoreQuad";
        m.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f) };
        m.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
        m.colors = new[] { Color.white, Color.white, Color.white, Color.white };
        m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        m.RecalculateBounds();
        return m;
    }

    static Mesh PrimitiveMesh(PrimitiveType type)
    {
        GameObject tmp = GameObject.CreatePrimitive(type);
        tmp.transform.position = new Vector3(0f, -5000f, 0f);
        Mesh mesh = tmp.GetComponent<MeshFilter>().sharedMesh;
        Object.Destroy(tmp);
        return mesh;
    }

    ParticleSystem MakeSystem(string systemName, Material material, int max, float gravity, bool stretch, float velocityScale)
    {
        GameObject go = new GameObject(systemName);
        go.transform.SetParent(transform, false);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.maxParticles = max;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = gravity;
        main.startSpeed = 0f;
        main.startSize = 0.05f;
        main.startLifetime = 1f;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = false;
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = false;

        ParticleSystem.ColorOverLifetimeModule fade = ps.colorOverLifetime;
        fade.enabled = true;
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.65f), new GradientAlphaKey(0f, 1f) });
        fade.color = gradient;

        ParticleSystemRenderer pr = go.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = material;
        pr.renderMode = stretch ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
        pr.velocityScale = velocityScale;
        pr.lengthScale = 1.6f;
        pr.maxParticleSize = 0.6f;
        pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        pr.receiveShadows = false;

        ps.Play();
        return ps;
    }

    // ---------- procedural textures ----------

    static Texture2D Finish(Texture2D t, Color32[] px)
    {
        t.SetPixels32(px);
        t.wrapMode = TextureWrapMode.Clamp;
        t.filterMode = FilterMode.Bilinear;
        t.Apply(true, true);
        return t;
    }

    // Same curve as the shader smoothstep(edge0, edge1, x) (Mathf.SmoothStep is a different function).
    static float Smooth(float edge0, float edge1, float x)
    {
        float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
        return t * t * (3f - 2f * t);
    }

    static Color32 Blood(float shade, float alpha)
    {
        Color c = Color.Lerp(new Color(0.18f, 0f, 0.01f), new Color(0.62f, 0.02f, 0.03f), Mathf.Clamp01(shade));
        return new Color32((byte)(c.r * 255f), (byte)(c.g * 255f), (byte)(c.b * 255f), (byte)(Mathf.Clamp01(alpha) * 255f));
    }

    // A splatter: central blob, streaks that end in droplets, and stray specks.
    static Texture2D SplatTexture(int seed)
    {
        const int N = 64;
        System.Random rng = new System.Random(seed);
        List<Vector3> circles = new List<Vector3>();

        circles.Add(new Vector3(0.5f, 0.5f, 0.14f + 0.05f * (float)rng.NextDouble()));
        int arms = 5 + rng.Next(4);
        for (int a = 0; a < arms; a++)
        {
            float angle = (float)(rng.NextDouble() * Mathf.PI * 2.0);
            float length = 0.12f + 0.26f * (float)rng.NextDouble();
            float width = 0.03f + 0.035f * (float)rng.NextDouble();
            const int steps = 6;
            for (int s = 1; s <= steps; s++)
            {
                float k = s / (float)steps;
                float d = 0.08f + length * k;
                circles.Add(new Vector3(0.5f + Mathf.Cos(angle) * d, 0.5f + Mathf.Sin(angle) * d, Mathf.Lerp(width, width * 0.4f, k)));
            }
            float tip = 0.08f + length + 0.05f + 0.05f * (float)rng.NextDouble();
            circles.Add(new Vector3(0.5f + Mathf.Cos(angle) * tip, 0.5f + Mathf.Sin(angle) * tip, 0.014f + 0.016f * (float)rng.NextDouble()));
        }
        int specks = 8 + rng.Next(8);
        for (int i = 0; i < specks; i++)
        {
            float angle = (float)(rng.NextDouble() * Mathf.PI * 2.0);
            float d = 0.2f + 0.27f * (float)rng.NextDouble();
            circles.Add(new Vector3(0.5f + Mathf.Cos(angle) * d, 0.5f + Mathf.Sin(angle) * d, 0.008f + 0.014f * (float)rng.NextDouble()));
        }

        float[] field = new float[N * N];
        foreach (Vector3 c in circles)
        {
            int x0 = Mathf.Max(0, Mathf.FloorToInt((c.x - c.z) * N)), x1 = Mathf.Min(N - 1, Mathf.CeilToInt((c.x + c.z) * N));
            int y0 = Mathf.Max(0, Mathf.FloorToInt((c.y - c.z) * N)), y1 = Mathf.Min(N - 1, Mathf.CeilToInt((c.y + c.z) * N));
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float dx = (x + 0.5f) / N - c.x, dy = (y + 0.5f) / N - c.y;
                    float f = 1f - Mathf.Sqrt(dx * dx + dy * dy) / c.z;
                    if (f > field[y * N + x]) field[y * N + x] = f;
                }
        }

        Color32[] px = new Color32[N * N];
        for (int i = 0; i < px.Length; i++) px[i] = Blood(field[i] * 1.6f, field[i] * 3.5f * 0.95f);
        return Finish(new Texture2D(N, N, TextureFormat.RGBA32, true), px);
    }

    // A wobbly round puddle with a wet highlight.
    static Texture2D PoolTexture()
    {
        const int N = 64;
        Color32[] px = new Color32[N * N];
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float dx = (x + 0.5f) / N - 0.5f, dy = (y + 0.5f) / N - 0.5f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float angle = Mathf.Atan2(dy, dx);
                float edge = 0.36f + 0.05f * Mathf.Sin(angle * 3f + 1.3f) + 0.03f * Mathf.Sin(angle * 5f + 4.1f) + 0.02f * Mathf.Sin(angle * 8f + 0.4f);
                float alpha = 1f - Smooth(edge - 0.06f, edge, d);
                float highlight = Mathf.Clamp01(1f - Mathf.Sqrt((dx + 0.1f) * (dx + 0.1f) + (dy - 0.1f) * (dy - 0.1f)) / 0.16f);
                px[y * N + x] = Blood(0.35f + 0.3f * (1f - d / 0.4f) + 0.35f * highlight, alpha * 0.96f);
            }
        return Finish(new Texture2D(N, N, TextureFormat.RGBA32, true), px);
    }

    static Texture2D DropTexture()
    {
        const int N = 16;
        Color32[] px = new Color32[N * N];
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float dx = (x + 0.5f) / N - 0.5f, dy = (y + 0.5f) / N - 0.5f;
                float d = Mathf.Sqrt(dx * dx + dy * dy) * 2f;
                byte a = (byte)(255f * (1f - Smooth(0.5f, 1f, d)));
                px[y * N + x] = new Color32(255, 255, 255, a);
            }
        return Finish(new Texture2D(N, N, TextureFormat.RGBA32, false), px);
    }

    // Blood creeping in from the edges of the screen.
    static Texture2D VignetteTexture()
    {
        const int N = 128;
        Color32[] px = new Color32[N * N];
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float nx = x / (N - 1f) * 2f - 1f, ny = y / (N - 1f) * 2f - 1f;
                float r = Mathf.Sqrt(nx * nx + ny * ny);
                float big = Mathf.PerlinNoise(x * 0.07f + 13f, y * 0.07f + 7f);
                float fine = Mathf.PerlinNoise(x * 0.22f + 3f, y * 0.22f + 21f);
                float edge = Smooth(0.35f, 1.05f, r);
                float a = Mathf.Clamp01(edge * 1.25f + (big - 0.5f) * 1.1f * Smooth(0.2f, 0.8f, r) + (fine - 0.5f) * 0.25f * edge);
                px[y * N + x] = Blood(0.25f + 0.55f * fine, a);
            }
        return Finish(new Texture2D(N, N, TextureFormat.RGBA32, true), px);
    }

    // A wet splat: filtered noise + a low thump + a couple of bubbling pops.
    static AudioClip MakeSplatClip(int seed)
    {
        const int rate = 22050;
        int n = (int)(rate * 0.55f);
        float[] data = new float[n];
        System.Random rng = new System.Random(seed);
        float low = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            low += (noise - low) * Mathf.Lerp(0.5f, 0.05f, t / 0.55f);
            float thump = Mathf.Sin(2f * Mathf.PI * (75f - 45f * t) * t) * Mathf.Exp(-t * 13f);
            float wet = low * 1.7f * Mathf.Exp(-t * 7f);
            float pops = 0f;
            for (int p = 0; p < 3; p++)
            {
                float start = 0.09f + p * 0.09f;
                float local = t - start;
                if (local > 0f && local < 0.05f) pops += Mathf.Sin(2f * Mathf.PI * (380f - 4000f * local) * local) * (1f - local / 0.05f) * 0.35f;
            }
            data[i] = Mathf.Clamp((wet + thump * 0.9f + pops) * 0.7f, -1f, 1f);
        }
        AudioClip clip = AudioClip.Create("gore_splat", n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    // ---------- main events ----------

    static Color BloodColor(float alpha = 1f)
    {
        float k = Random.Range(0.75f, 1.1f);
        return new Color(0.55f * k, 0.015f, 0.025f, alpha);
    }

    static void Emit(ParticleSystem ps, Vector3 position, Vector3 velocity, float size, float lifetime, Color color)
    {
        ParticleSystem.EmitParams ep = new ParticleSystem.EmitParams();
        ep.position = position;
        ep.velocity = velocity;
        ep.startSize = size;
        ep.startLifetime = lifetime;
        ep.startColor = color;
        ps.Emit(ep, 1);
    }

    public void Kill(Vector3 position, Color fur, bool local)
    {
        Warm();
        Vector3 chest = position + Vector3.down * 0.35f;

        // spray
        for (int i = 0; i < 80; i++)
        {
            Vector3 dir = Random.onUnitSphere;
            dir.y = dir.y * 0.6f + 0.35f;
            dir.Normalize();
            Emit(spray, chest + dir * 0.1f, dir * Random.Range(1.5f, 6.5f), Random.Range(0.035f, 0.09f), Random.Range(0.7f, 1.5f), BloodColor());
        }
        // mist
        for (int i = 0; i < 20; i++)
        {
            Vector3 dir = Random.onUnitSphere;
            Emit(spray, chest + dir * 0.15f, dir * Random.Range(0.4f, 1.8f), Random.Range(0.18f, 0.3f), Random.Range(0.45f, 0.9f), BloodColor(0.4f));
        }

        // splatter on whatever is around
        for (int i = 0; i < 18; i++)
        {
            Vector3 dir = i < 5 ? (Vector3.down + Random.insideUnitSphere * 0.45f) : Random.onUnitSphere;
            if (Physics.Raycast(chest, dir.normalized, out RaycastHit hit, 3.4f, WorldMask, QueryTriggerInteraction.Ignore))
                Stamp(hit.point, hit.normal, Random.Range(0.3f, 0.8f) * Mathf.Lerp(1.25f, 0.6f, hit.distance / 3.4f), false);
        }

        // puddle that slowly spreads
        if (Physics.Raycast(chest, Vector3.down, out RaycastHit floor, 4f, WorldMask, QueryTriggerInteraction.Ignore))
            Stamp(floor.point, floor.normal, Random.Range(0.95f, 1.4f), true);

        // chunks
        Color furShade = new Color(Mathf.Round(fur.r * 5f) / 5f, Mathf.Round(fur.g * 5f) / 5f, Mathf.Round(fur.b * 5f) / 5f) * 0.8f;
        furShade.a = 1f;
        for (int i = 0; i < 8; i++)
        {
            Vector3 dir = Random.onUnitSphere;
            dir.y = Mathf.Abs(dir.y) * 0.7f + 0.3f;
            Material mat = i % 4 == 3 ? TexGen.Flat(furShade) : (i % 2 == 0 ? meatMat : darkMeatMat);
            SpawnGib(chest + dir * 0.1f, dir.normalized * Random.Range(2.2f, 5.5f), mat);
        }

        AudioSource.PlayClipAtPoint(clips[Random.Range(0, clips.Length)], chest, 1f);

        if (local)
        {
            screenLevel = 1f;
            EnsureScreen();
            Buzz();
        }
    }

    static void Buzz()
    {
        InputDevice left = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
        InputDevice right = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        if (left.isValid) left.SendHapticImpulse(0, 1f, 0.4f);
        if (right.isValid) right.SendHapticImpulse(0, 1f, 0.4f);
    }

    // ---------- decals ----------

    Decal NextDecal()
    {
        Decal d = decals[decalIndex];
        decalIndex = (decalIndex + 1) % MaxDecals;
        if (d == null)
        {
            GameObject go = new GameObject("Blood");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = quad;
            MeshRenderer r = go.AddComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            d = new Decal { t = go.transform, r = r };
            decals[(decalIndex + MaxDecals - 1) % MaxDecals] = d;
        }
        d.growing = false;
        growing.Remove(d);
        d.t.gameObject.SetActive(true);
        return d;
    }

    void Stamp(Vector3 point, Vector3 normal, float size, bool pool)
    {
        Decal d = NextDecal();

        // Lift the quad off the surface a little more the further away it is (depth precision on a headset).
        Camera cam = Camera.main;
        float distance = cam ? Vector3.Distance(cam.transform.position, point) : 3f;
        float lift = 0.012f + 0.003f * distance;

        d.t.position = point + normal * lift;
        d.t.rotation = Quaternion.AngleAxis(Random.Range(0f, 360f), normal) * Quaternion.LookRotation(normal);
        d.r.sharedMaterial = pool ? poolMat : splatMats[Random.Range(0, splatMats.Length)];

        // Decals are unlit, so darken them in dark maps instead of letting them glow.
        float ambient = Mathf.Lerp(0.5f, 1f, Mathf.Clamp01(RenderSettings.ambientLight.grayscale * 2.5f));
        float shade = Random.Range(0.8f, 1f) * ambient;
        block.SetColor("_Color", new Color(shade, shade, shade, pool ? 0.97f : Random.Range(0.85f, 1f)));
        d.r.SetPropertyBlock(block);

        if (pool)
        {
            d.growing = true;
            d.age = 0f;
            d.growTime = Random.Range(5f, 8f);
            d.from = size * 0.15f;
            d.to = size;
            d.t.localScale = new Vector3(d.from, d.from, 1f);
            growing.Add(d);
        }
        else
        {
            d.t.localScale = new Vector3(size, size, 1f);
        }
    }

    // ---------- gibs ----------

    void SpawnGib(Vector3 position, Vector3 velocity, Material material)
    {
        Gib g = gibs[gibIndex];
        gibIndex = (gibIndex + 1) % MaxGibs;
        if (g == null)
        {
            GameObject go = new GameObject("Gib");
            go.transform.SetParent(transform, false);
            g = new Gib { t = go.transform, filter = go.AddComponent<MeshFilter>(), renderer = go.AddComponent<MeshRenderer>() };
            g.renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            g.renderer.receiveShadows = false;
            gibs[(gibIndex + MaxGibs - 1) % MaxGibs] = g;
        }

        float size = Random.Range(0.06f, 0.16f);
        g.t.gameObject.SetActive(true);
        g.t.position = position;
        g.t.rotation = Random.rotation;
        g.t.localScale = new Vector3(size * Random.Range(0.6f, 1.4f), size * Random.Range(0.6f, 1.4f), size * Random.Range(0.6f, 1.4f));
        g.filter.sharedMesh = Random.value < 0.5f ? cubeMesh : sphereMesh;
        g.renderer.sharedMaterial = material;
        g.vel = velocity;
        g.spin = Random.onUnitSphere * Random.Range(200f, 700f);
        g.radius = size * 0.5f;
        g.bounces = 0;
        g.active = true;
    }

    void UpdateGibs(float dt)
    {
        for (int i = 0; i < MaxGibs; i++)
        {
            Gib g = gibs[i];
            if (g == null || !g.active) continue;

            g.vel += Physics.gravity * dt;
            Vector3 delta = g.vel * dt;
            float distance = delta.magnitude;
            Vector3 position = g.t.position;

            if (distance > 0.0001f && Physics.SphereCast(position, g.radius, delta / distance, out RaycastHit hit, distance, WorldMask, QueryTriggerInteraction.Ignore))
            {
                g.t.position = hit.point + hit.normal * g.radius;
                g.vel = Vector3.Reflect(g.vel, hit.normal) * 0.32f;
                g.spin *= 0.5f;
                g.bounces++;
                Stamp(hit.point, hit.normal, Random.Range(0.12f, 0.3f), false);
                if (g.vel.sqrMagnitude < 0.6f || g.bounces > 4) g.active = false;
            }
            else
            {
                g.t.position = position + delta;
            }
            g.t.Rotate(g.spin * dt, Space.World);
        }
    }

    // ---------- drips ----------

    public void AddDripper(Transform t)
    {
        if (drippers.Contains(t)) return;
        drippers.Add(t);
        dripTimers.Add(Random.value * 0.6f);
    }

    public void RemoveDripper(Transform t)
    {
        int index = drippers.IndexOf(t);
        if (index < 0) return;
        drippers.RemoveAt(index);
        dripTimers.RemoveAt(index);
    }

    void UpdateDrips(float dt)
    {
        for (int i = drippers.Count - 1; i >= 0; i--)
        {
            Transform t = drippers[i];
            if (t == null) { drippers.RemoveAt(i); dripTimers.RemoveAt(i); continue; }
            if (!t.gameObject.activeInHierarchy) continue;

            float timer = dripTimers[i] - dt;
            if (timer > 0f) { dripTimers[i] = timer; continue; }
            dripTimers[i] = Random.Range(0.3f, 0.9f);

            Vector3 p = t.position + Random.insideUnitSphere * 0.03f;
            Emit(drips, p, new Vector3(Random.Range(-0.1f, 0.1f), -0.2f, Random.Range(-0.1f, 0.1f)), Random.Range(0.025f, 0.045f), Random.Range(1.2f, 2f), BloodColor());

            if (pending.Count < MaxPending && Physics.Raycast(p, Vector3.down, out RaycastHit hit, 3.5f, WorldMask, QueryTriggerInteraction.Ignore))
            {
                pending.Add(new Pending
                {
                    due = Time.time + Mathf.Sqrt(2f * hit.distance / 9.81f),
                    point = hit.point,
                    normal = hit.normal,
                    size = Random.Range(0.05f, 0.12f)
                });
            }
        }
    }

    void UpdatePending()
    {
        for (int i = pending.Count - 1; i >= 0; i--)
        {
            if (Time.time < pending[i].due) continue;
            Stamp(pending[i].point, pending[i].normal, pending[i].size, false);
            pending.RemoveAt(i);
        }
    }

    void UpdateGrowing(float dt)
    {
        for (int i = growing.Count - 1; i >= 0; i--)
        {
            Decal d = growing[i];
            d.age += dt;
            float k = Mathf.Clamp01(d.age / d.growTime);
            float eased = 1f - (1f - k) * (1f - k);
            float s = Mathf.Lerp(d.from, d.to, eased);
            d.t.localScale = new Vector3(s, s, 1f);
            if (k >= 1f) { d.growing = false; growing.RemoveAt(i); }
        }
    }

    // ---------- screen blood ----------

    void EnsureScreen()
    {
        if (screen != null || LocalPlayer.I == null) return;
        GameObject go = new GameObject("ScreenBlood");
        go.transform.SetParent(LocalPlayer.I.head, false);
        go.transform.localPosition = new Vector3(0f, 0f, 0.25f);
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = new Vector3(1.8f, 1.8f, 1f);
        go.AddComponent<MeshFilter>().sharedMesh = quad;
        screen = go.AddComponent<MeshRenderer>();
        screen.sharedMaterial = vignetteMat;
        screen.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        screen.receiveShadows = false;
        screen.enabled = false;
    }

    void UpdateScreen(float dt)
    {
        if (screen == null) return;
        if (screenLevel <= 0f)
        {
            if (screen.enabled) screen.enabled = false;
            return;
        }

        screenLevel -= dt / 5f;
        float pulse = screenLevel > 0.4f ? 0.9f + 0.1f * Mathf.Sin(Time.time * 10f) : 1f;
        float alpha = Mathf.Clamp01(screenLevel * 1.4f) * pulse;
        block.SetColor("_Color", new Color(1f, 1f, 1f, alpha));
        screen.SetPropertyBlock(block);
        screen.enabled = true;
    }

    // ---------- upkeep ----------

    void Update()
    {
        if (!built) return;
        float dt = Time.deltaTime;

        UpdateGibs(dt);
        UpdateGrowing(dt);
        UpdatePending();
        if (SettingsStore.GoreEnabled) UpdateDrips(dt);
        UpdateScreen(dt);
    }

    public void Clear()
    {
        if (!built) return;
        for (int i = 0; i < MaxDecals; i++)
            if (decals[i] != null) decals[i].t.gameObject.SetActive(false);
        growing.Clear();
        pending.Clear();
        for (int i = 0; i < MaxGibs; i++)
            if (gibs[i] != null) { gibs[i].active = false; gibs[i].t.gameObject.SetActive(false); }
        if (spray) spray.Clear();
        if (drips) drips.Clear();
    }
}
