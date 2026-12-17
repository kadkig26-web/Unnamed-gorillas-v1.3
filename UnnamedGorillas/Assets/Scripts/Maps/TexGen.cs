using System;
using System.Collections.Generic;
using UnityEngine;

public static class TexGen
{
    const int S = 128;
    static readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
    static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
    static Shader shader;

    static float TN(float x, float y, float s)
    {
        float a = Mathf.PerlinNoise(x * s + 100f, y * s + 100f);
        float b = Mathf.PerlinNoise((x - 1f) * s + 100f, y * s + 100f);
        float c = Mathf.PerlinNoise(x * s + 100f, (y - 1f) * s + 100f);
        float d = Mathf.PerlinNoise((x - 1f) * s + 100f, (y - 1f) * s + 100f);
        return a * (1f - x) * (1f - y) + b * x * (1f - y) + c * (1f - x) * y + d * x * y;
    }

    static float Fbm(float x, float y, float s)
    {
        return TN(x, y, s) * 0.55f + TN(x, y, s * 2f) * 0.3f + TN(x, y, s * 4f) * 0.15f;
    }

    static Texture2D Make(Func<float, float, Color> f)
    {
        Texture2D t = new Texture2D(S, S, TextureFormat.RGBA32, true);
        Color[] px = new Color[S * S];
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
                px[y * S + x] = f(x / (float)S, y / (float)S);
        t.SetPixels(px);
        t.wrapMode = TextureWrapMode.Repeat;
        t.filterMode = FilterMode.Bilinear;
        t.Apply(true, false);
        return t;
    }

    static Color Shade(Color c, float k)
    {
        return new Color(Mathf.Clamp01(c.r * k), Mathf.Clamp01(c.g * k), Mathf.Clamp01(c.b * k), 1f);
    }

    public static Texture2D Get(string name)
    {
        if (textures.TryGetValue(name, out Texture2D t)) return t;
        t = Create(name);
        textures[name] = t;
        return t;
    }

    static Texture2D Create(string name)
    {
        switch (name)
        {
            case "wallpaper":
                return Make((x, y) =>
                {
                    Color c = new Color(0.82f, 0.72f, 0.36f);
                    float stripe = ((x * 8f) % 1f) < 0.5f ? 1f : 0.88f;
                    float grain = 0.9f + 0.2f * TN(x, y, 30f);
                    float stain = 1f - 0.35f * Mathf.Clamp01((TN(x, y, 3f) - 0.55f) * 3f);
                    return Shade(c, stripe * grain * stain);
                });
            case "carpet":
                return Make((x, y) => Shade(new Color(0.5f, 0.45f, 0.22f), 0.75f + 0.5f * TN(x, y, 48f)));
            case "ceiling":
                return Make((x, y) =>
                {
                    bool line = (x * 2f) % 1f < 0.03f || (y * 2f) % 1f < 0.03f;
                    return Shade(new Color(0.78f, 0.76f, 0.7f), (line ? 0.55f : 1f) * (0.92f + 0.1f * TN(x, y, 40f)));
                });
            case "tile":
                return Make((x, y) =>
                {
                    bool check = (Mathf.FloorToInt(x * 4f) + Mathf.FloorToInt(y * 4f)) % 2 == 0;
                    bool line = (x * 4f) % 1f < 0.03f || (y * 4f) % 1f < 0.03f;
                    return Shade(check ? new Color(0.82f, 0.8f, 0.74f) : new Color(0.62f, 0.64f, 0.6f), (line ? 0.6f : 1f) * (0.9f + 0.15f * TN(x, y, 40f)));
                });
            case "schoolwall":
                return Make((x, y) =>
                {
                    Color c = y < 0.4f ? new Color(0.32f, 0.5f, 0.42f) : new Color(0.86f, 0.83f, 0.7f);
                    if (Mathf.Abs(y - 0.4f) < 0.02f) c = new Color(0.2f, 0.28f, 0.24f);
                    return Shade(c, 0.9f + 0.15f * TN(x, y, 36f));
                });
            case "locker":
                return Make((x, y) =>
                {
                    Color c = new Color(0.22f, 0.38f, 0.62f);
                    bool vent = x > 0.2f && x < 0.8f && y > 0.78f && y < 0.9f && ((y * 40f) % 1f) < 0.5f;
                    bool edge = x < 0.04f || x > 0.96f || y < 0.03f;
                    bool handle = x > 0.72f && x < 0.8f && y > 0.45f && y < 0.58f;
                    if (vent) return Shade(c, 0.35f);
                    if (edge) return Shade(c, 0.6f);
                    if (handle) return new Color(0.75f, 0.75f, 0.78f);
                    return Shade(c, 0.9f + 0.15f * TN(x, y, 30f));
                });
            case "wood":
                return Make((x, y) => Shade(new Color(0.52f, 0.34f, 0.18f), 0.8f + 0.25f * Mathf.Sin((y + TN(x, y, 4f) * 0.4f) * 60f) * 0.5f + 0.15f * TN(x, y, 20f)));
            case "chalkboard":
                return Make((x, y) => Shade(new Color(0.12f, 0.22f, 0.17f), 0.8f + 0.4f * TN(x, y, 10f)));
            case "rock":
                return Make((x, y) =>
                {
                    float n = Fbm(x, y, 5f);
                    float crack = Mathf.Abs(TN(x, y, 7f) - 0.5f) < 0.025f ? 0.45f : 1f;
                    return Shade(new Color(0.42f, 0.36f, 0.31f), (0.45f + n) * crack);
                });
            case "rock2":
                return Make((x, y) => Shade(new Color(0.5f, 0.48f, 0.46f), 0.45f + Fbm(x, y, 6f)));
            case "metal":
                return Make((x, y) =>
                {
                    bool seam = (x * 2f) % 1f < 0.025f || (y * 2f) % 1f < 0.025f;
                    float fx = (x * 2f) % 1f, fy = (y * 2f) % 1f;
                    bool rivet = (fx < 0.08f || fx > 0.92f) && (fy < 0.08f || fy > 0.92f);
                    float k = 0.85f + 0.25f * TN(x, y, 24f);
                    if (seam) k *= 0.4f;
                    if (rivet) k *= 1.4f;
                    return Shade(new Color(0.28f, 0.3f, 0.34f), k);
                });
            case "hazard":
                return Make((x, y) => ((x + y) * 6f) % 1f < 0.5f ? new Color(0.9f, 0.7f, 0.08f) : new Color(0.08f, 0.08f, 0.08f));
            case "concrete":
                return Make((x, y) => Shade(new Color(0.55f, 0.55f, 0.53f), 0.8f + 0.3f * Fbm(x, y, 8f)));
            case "crate":
                return Make((x, y) =>
                {
                    bool frame = x < 0.08f || x > 0.92f || y < 0.08f || y > 0.92f;
                    bool diag = Mathf.Abs(x - y) < 0.04f || Mathf.Abs(x + y - 1f) < 0.04f;
                    float k = (frame || diag) ? 0.65f : 1f;
                    return Shade(new Color(0.55f, 0.38f, 0.2f), k * (0.85f + 0.2f * Mathf.Sin(y * 90f + TN(x, y, 5f) * 3f) * 0.5f + 0.1f));
                });
            case "belt":
                return Make((x, y) =>
                {
                    bool chevron = ((y + Mathf.Abs(x - 0.5f)) * 4f) % 1f < 0.12f;
                    return chevron ? new Color(0.9f, 0.75f, 0.1f) : Shade(new Color(0.1f, 0.1f, 0.11f), 0.9f + 0.2f * TN(x, y, 30f));
                });
            case "lobbywall":
                return Make((x, y) => Shade(y < 0.3f ? new Color(0.3f, 0.45f, 0.3f) : new Color(0.88f, 0.84f, 0.7f), 0.92f + 0.12f * TN(x, y, 30f)));
            default:
                return Make((x, y) => Color.white);
        }
    }

    static Shader GetShader()
    {
        if (shader) return shader;
        shader = Shader.Find("Standard");
        if (!shader) shader = Shader.Find("Universal Render Pipeline/Lit");
        if (!shader) shader = Shader.Find("Sprites/Default");
        return shader;
    }

    public static Material Mat(string tex, float tx, float ty, Color? tint = null, float emission = 0f)
    {
        tx = Mathf.Max(0.25f, Mathf.Round(tx * 4f) / 4f);
        ty = Mathf.Max(0.25f, Mathf.Round(ty * 4f) / 4f);
        Color c = tint ?? Color.white;
        string key = tex + "|" + tx + "|" + ty + "|" + c + "|" + emission;
        if (materials.TryGetValue(key, out Material m)) return m;

        m = new Material(GetShader());
        m.mainTexture = Get(tex);
        m.mainTextureScale = new Vector2(tx, ty);
        m.color = c;
        SetNoGloss(m);
        if (emission > 0f)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * emission);
        }
        materials[key] = m;
        return m;
    }

    public static Material Flat(Color c, float emission = 0f)
    {
        string key = "flat|" + c + "|" + emission;
        if (materials.TryGetValue(key, out Material m)) return m;
        m = new Material(GetShader());
        m.color = c;
        SetNoGloss(m);
        if (emission > 0f)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * emission);
        }
        materials[key] = m;
        return m;
    }

    static void SetNoGloss(Material m)
    {
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0f);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0f);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
    }

    public static Material TiledFor(string tex, Vector3 size, float tile = 3f, Color? tint = null, float emission = 0f)
    {
        float horizontal = Mathf.Max(size.x, size.z);
        bool slab = size.y < Mathf.Min(size.x, size.z) * 0.5f;
        float u = slab ? size.x / tile : horizontal / tile;
        float v = slab ? size.z / tile : size.y / tile;
        return Mat(tex, u, v, tint, emission);
    }
}
