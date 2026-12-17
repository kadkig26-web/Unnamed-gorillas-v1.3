using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Christmas loading screen: a dithered pixel-art gorilla in a Santa hat (built from the real player
// face texture, so no art files are needed), falling snow, a red title with a green shadow, a
// segmented green progress bar and a yellow "LOADING x%" line. The picture sharpens in steps
// (4 -> 128 pixels) while the game loads.
public class LoadingScreen : MonoBehaviour
{
    const int Source = 128;
    static readonly int[] Levels = { 4, 8, 16, 32, 64, 128 };
    const float SecondsPerLevel = 0.9f;
    const int BarCells = 40;
    const int FlakeCount = 70;

    static readonly Color TitleRed = new Color(1f, 0.16f, 0.2f);
    static readonly Color TitleGreen = new Color(0.04f, 0.42f, 0.1f);
    static readonly Color StatusYellow = new Color(1f, 0.8f, 0.2f);
    static readonly Color StatusShadow = new Color(0.35f, 0.2f, 0f);
    static readonly Color CellOn = new Color(0.25f, 0.95f, 0.35f);
    static readonly Color CellOff = new Color(0.04f, 0.17f, 0.07f);

    // Detected-cheat screen (unchanged behaviour)
    RawImage panel;
    Text title;
    Text subtitle;
    Text detectList;
    Text detectFooter;
    bool detected;
    float quitAt;

    // Normal loading screen
    GameObject normal;
    RawImage art;
    RawImage statusArt;
    RawImage[] cells;
    RectTransform[] flakes;
    float[] flakeX, flakeY, flakeSpeed, flakePhase;
    Texture2D[] frames;
    Texture2D statusTexture;
    string shownStatus;
    string customStatus;
    float timer;
    float progress;
    float shown;
    int level = -1;
    int litCells = -1;

    public static LoadingScreen Create(Transform head)
    {
        GameObject go = new GameObject("LoadingScreen");
        go.transform.SetParent(head, false);
        go.transform.localPosition = new Vector3(0f, 0f, 1.7f);
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one * 0.0022f;

        Canvas canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(900f, 700f);

        LoadingScreen screen = go.AddComponent<LoadingScreen>();
        screen.Build(rt);
        return screen;
    }

    void Build(RectTransform root)
    {
        Quad(root, Vector2.zero, new Vector2(4000f, 3000f), Color.black);
        panel = Quad(root, new Vector2(0f, 20f), new Vector2(860f, 640f), new Color(0.16f, 0.04f, 0.05f));
        panel.gameObject.SetActive(false);

        normal = new GameObject("Normal", typeof(RectTransform));
        RectTransform nr = (RectTransform)normal.transform;
        nr.SetParent(root, false);
        nr.anchoredPosition = Vector2.zero;

        // Gorilla + hat
        frames = new Texture2D[Levels.Length];
        Color[] source = DrawSanta();
        for (int i = 0; i < Levels.Length; i++) frames[i] = Downsample(source, Levels[i]);
        art = Quad(nr, new Vector2(0f, 95f), new Vector2(440f, 440f), Color.white);
        art.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 5f);
        SetLevel(0);

        // Title (red, green shadow)
        Texture2D titleTex = RenderText(GameConfig.GameName, TitleRed, TitleGreen);
        RawImage titleImg = Quad(nr, new Vector2(0f, -165f), Vector2.zero, Color.white);
        titleImg.texture = titleTex;
        titleImg.rectTransform.sizeDelta = FitSize(titleTex, 7f, 860f);

        // Status line
        statusArt = Quad(nr, new Vector2(0f, -225f), Vector2.zero, Color.white);

        // Segmented bar
        float cell = 14f, gap = 2f, total = BarCells * (cell + gap) - gap;
        cells = new RawImage[BarCells];
        for (int i = 0; i < BarCells; i++)
            cells[i] = Quad(nr, new Vector2(-total / 2f + cell / 2f + i * (cell + gap), -272f), new Vector2(cell, 16f), CellOff);

        // Version
        Texture2D versionTex = RenderText("V" + GameConfig.GameVersion, new Color(0.62f, 0.62f, 0.66f), new Color(0.12f, 0.12f, 0.14f));
        RawImage versionImg = Quad(nr, new Vector2(0f, -322f), Vector2.zero, Color.white);
        versionImg.texture = versionTex;
        versionImg.rectTransform.sizeDelta = FitSize(versionTex, 3f, 860f);

        BuildSnow(nr);

        // Shown instead of everything above when a cheat / mod is detected.
        title = Label(root, "ACCESS DENIED", new Vector2(0f, 280f), 76, new Color(1f, 0.25f, 0.2f));
        subtitle = Label(root, "CHEAT / MOD DETECTED", new Vector2(0f, 215f), 40, new Color(1f, 0.55f, 0.2f));
        title.gameObject.SetActive(false);
        subtitle.gameObject.SetActive(false);

        detectList = Label(root, "", new Vector2(0f, 30f), 30, new Color(1f, 0.85f, 0.8f));
        detectList.rectTransform.sizeDelta = new Vector2(800f, 340f);
        detectList.horizontalOverflow = HorizontalWrapMode.Wrap;
        detectList.verticalOverflow = VerticalWrapMode.Truncate;
        detectList.gameObject.SetActive(false);

        detectFooter = Label(root, "", new Vector2(0f, -245f), 26, new Color(1f, 0.7f, 0.2f));
        detectFooter.rectTransform.sizeDelta = new Vector2(820f, 90f);
        detectFooter.horizontalOverflow = HorizontalWrapMode.Wrap;
        detectFooter.gameObject.SetActive(false);
    }

    void BuildSnow(RectTransform parent)
    {
        flakes = new RectTransform[FlakeCount];
        flakeX = new float[FlakeCount];
        flakeY = new float[FlakeCount];
        flakeSpeed = new float[FlakeCount];
        flakePhase = new float[FlakeCount];
        float[] sizes = { 6f, 8f, 10f, 14f };
        for (int i = 0; i < FlakeCount; i++)
        {
            float size = sizes[Random.Range(0, sizes.Length)];
            Color c = Random.value < 0.35f ? new Color(0.75f, 0.78f, 1f, 0.85f) : new Color(1f, 1f, 1f, 0.95f);
            RawImage flake = Quad(parent, Vector2.zero, new Vector2(size, size), c);
            flakes[i] = flake.rectTransform;
            flakeX[i] = Random.Range(-900f, 900f);
            flakeY[i] = Random.Range(-620f, 620f);
            flakeSpeed[i] = 35f + size * 6f + Random.Range(0f, 30f);
            flakePhase[i] = Random.Range(0f, 6.28f);
        }
    }

    static RawImage Quad(RectTransform parent, Vector2 pos, Vector2 size, Color color)
    {
        GameObject go = new GameObject("Quad");
        go.transform.SetParent(parent, false);
        RawImage img = go.AddComponent<RawImage>();
        img.texture = Texture2D.whiteTexture;
        img.color = color;
        img.raycastTarget = false;
        img.rectTransform.anchoredPosition = pos;
        img.rectTransform.sizeDelta = size;
        return img;
    }

    static Text Label(RectTransform parent, string text, Vector2 pos, int size, Color color)
    {
        GameObject go = new GameObject("Label");
        go.transform.SetParent(parent, false);
        Text t = go.AddComponent<Text>();
        t.font = UiFont.Get();
        t.text = text;
        t.fontSize = size;
        t.fontStyle = FontStyle.Bold;
        t.alignment = TextAnchor.MiddleCenter;
        t.color = color;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.rectTransform.anchoredPosition = pos;
        t.rectTransform.sizeDelta = new Vector2(860f, 80f);
        Outline outline = go.AddComponent<Outline>();
        outline.effectColor = Color.black;
        outline.effectDistance = new Vector2(3f, -3f);
        return t;
    }

    static Vector2 FitSize(Texture2D tex, float scale, float maxWidth)
    {
        float s = Mathf.Min(scale, maxWidth / tex.width);
        return new Vector2(tex.width * s, tex.height * s);
    }

    public void SetProgress(float p)
    {
        progress = Mathf.Clamp01(p);
    }

    // Replaces the "LOADING x%" line (pass null to go back to it).
    public void SetStatus(string text)
    {
        customStatus = text;
    }

    // Stops the load and tells the player exactly which cheat / mod was found.
    public void ShowDetected(string report, float quitAfterSeconds)
    {
        detected = true;
        quitAt = Time.unscaledTime + quitAfterSeconds;

        normal.SetActive(false);
        panel.gameObject.SetActive(true);
        title.gameObject.SetActive(true);
        subtitle.gameObject.SetActive(true);

        detectList.text = report;
        detectList.gameObject.SetActive(true);
        detectFooter.gameObject.SetActive(true);
    }

    public void Finish()
    {
        Destroy(gameObject);
    }

    void OnDestroy()
    {
        if (frames != null) foreach (Texture2D t in frames) if (t) Destroy(t);
        if (statusTexture) Destroy(statusTexture);
    }

    void Update()
    {
        if (detected)
        {
            int left = Mathf.Max(0, Mathf.CeilToInt(quitAt - Time.unscaledTime));
            detectFooter.text = "TURN IT OFF OR REMOVE IT, THEN RESTART THE GAME\nCLOSING IN " + left;
            if (left <= 0) Application.Quit();
            return;
        }

        float dt = Time.unscaledDeltaTime;
        timer += dt;

        int wanted = Mathf.Min(Levels.Length - 1, Mathf.FloorToInt(timer / SecondsPerLevel));
        if (wanted != level) SetLevel(wanted);

        shown = Mathf.MoveTowards(shown, progress, dt * 0.6f);
        int lit = Mathf.Clamp(Mathf.RoundToInt(shown * BarCells), shown > 0.001f ? 1 : 0, BarCells);
        if (lit != litCells)
        {
            litCells = lit;
            for (int i = 0; i < BarCells; i++) cells[i].color = i < lit ? CellOn : CellOff;
        }

        string text = customStatus != null ? customStatus : "LOADING " + Mathf.RoundToInt(shown * 100f) + "%";
        if (text != shownStatus) SetStatusText(text);

        for (int i = 0; i < FlakeCount; i++)
        {
            flakeY[i] -= flakeSpeed[i] * dt;
            if (flakeY[i] < -620f)
            {
                flakeY[i] = 620f;
                flakeX[i] = Random.Range(-900f, 900f);
            }
            flakes[i].anchoredPosition = new Vector2(flakeX[i] + Mathf.Sin(timer * 1.2f + flakePhase[i]) * 18f, flakeY[i]);
        }
    }

    void SetStatusText(string text)
    {
        shownStatus = text;
        if (statusTexture) Destroy(statusTexture);
        statusTexture = RenderText(text, StatusYellow, StatusShadow);
        statusArt.texture = statusTexture;
        statusArt.rectTransform.sizeDelta = FitSize(statusTexture, 4f, 860f);
    }

    void SetLevel(int i)
    {
        level = i;
        art.texture = frames[i];
    }

    // ---------- pixel font ----------

    // 5x7 glyphs, rows top to bottom, 1 = lit.
    const string FontData =
        "A:01110,10001,10001,11111,10001,10001,10001;B:11110,10001,10001,11110,10001,10001,11110;" +
        "C:01110,10001,10000,10000,10000,10001,01110;D:11110,10001,10001,10001,10001,10001,11110;" +
        "E:11111,10000,10000,11110,10000,10000,11111;F:11111,10000,10000,11110,10000,10000,10000;" +
        "G:01110,10001,10000,10111,10001,10001,01111;H:10001,10001,10001,11111,10001,10001,10001;" +
        "I:01110,00100,00100,00100,00100,00100,01110;J:00111,00010,00010,00010,00010,10010,01100;" +
        "K:10001,10010,10100,11000,10100,10010,10001;L:10000,10000,10000,10000,10000,10000,11111;" +
        "M:10001,11011,10101,10101,10001,10001,10001;N:10001,11001,10101,10011,10001,10001,10001;" +
        "O:01110,10001,10001,10001,10001,10001,01110;P:11110,10001,10001,11110,10000,10000,10000;" +
        "Q:01110,10001,10001,10001,10101,10010,01101;R:11110,10001,10001,11110,10100,10010,10001;" +
        "S:01111,10000,10000,01110,00001,00001,11110;T:11111,00100,00100,00100,00100,00100,00100;" +
        "U:10001,10001,10001,10001,10001,10001,01110;V:10001,10001,10001,10001,10001,01010,00100;" +
        "W:10001,10001,10001,10101,10101,10101,01010;X:10001,10001,01010,00100,01010,10001,10001;" +
        "Y:10001,10001,01010,00100,00100,00100,00100;Z:11111,00001,00010,00100,01000,10000,11111;" +
        "0:01110,10001,10011,10101,11001,10001,01110;1:00100,01100,00100,00100,00100,00100,01110;" +
        "2:01110,10001,00001,00010,00100,01000,11111;3:11110,00001,00001,01110,00001,00001,11110;" +
        "4:00010,00110,01010,10010,11111,00010,00010;5:11111,10000,11110,00001,00001,10001,01110;" +
        "6:00110,01000,10000,11110,10001,10001,01110;7:11111,00001,00010,00100,01000,01000,01000;" +
        "8:01110,10001,10001,01110,10001,10001,01110;9:01110,10001,10001,01111,00001,00010,01100;" +
        ".:00000,00000,00000,00000,00000,01100,01100;" +
        "%:11001,11010,00010,00100,01000,01011,10011;" +
        "::00000,01100,01100,00000,01100,01100,00000;" +
        "-:00000,00000,00000,11111,00000,00000,00000;" +
        "!:00100,00100,00100,00100,00100,00000,00100;" +
        "/:00001,00001,00010,00100,01000,10000,10000;" +
        "?:01110,10001,00001,00010,00100,00000,00100;" +
        "':00100,00100,01000,00000,00000,00000,00000;" +
        ",:00000,00000,00000,00000,01100,00100,01000";

    static Dictionary<char, int[]> font;

    static void EnsureFont()
    {
        if (font != null) return;
        font = new Dictionary<char, int[]>();
        foreach (string entry in FontData.Split(';'))
        {
            if (entry.Length < 9) continue;
            char c = entry[0];
            string[] rows = entry.Substring(2).Split(',');
            int[] bits = new int[7];
            for (int r = 0; r < 7; r++)
                for (int x = 0; x < 5; x++)
                    if (rows[r][x] == '1') bits[r] |= 1 << (4 - x);
            font[c] = bits;
        }
    }

    // Draws text (several lines allowed) into a point-filtered texture: slanted letters, 1px drop shadow.
    static Texture2D RenderText(string text, Color main, Color shadow)
    {
        EnsureFont();
        string[] lines = text.ToUpperInvariant().Split('\n');
        int longest = 1;
        foreach (string l in lines) longest = Mathf.Max(longest, l.Length);
        int w = longest * 6 + 5;
        int h = (lines.Length - 1) * 10 + 8;
        Color32[] px = new Color32[w * h];

        for (int pass = 0; pass < 2; pass++)
        {
            Color32 color = pass == 0 ? (Color32)shadow : (Color32)main;
            int offset = pass == 0 ? 1 : 0;
            for (int li = 0; li < lines.Length; li++)
            {
                string line = lines[li];
                int baseY = (lines.Length - 1 - li) * 10;
                int startX = 1 + (longest - line.Length) * 3;
                for (int i = 0; i < line.Length; i++)
                {
                    int[] glyph;
                    if (!font.TryGetValue(line[i], out glyph)) continue;
                    for (int r = 0; r < 7; r++)
                    {
                        int slant = (6 - r) / 3;
                        for (int x = 0; x < 5; x++)
                        {
                            if ((glyph[r] & (1 << (4 - x))) == 0) continue;
                            int tx = startX + i * 6 + x + slant + offset;
                            int ty = baseY + 7 - r - offset;
                            if (tx >= 0 && tx < w && ty >= 0 && ty < h) px[ty * w + tx] = color;
                        }
                    }
                }
            }
        }

        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.SetPixels32(px);
        tex.Apply();
        return tex;
    }

    // ---------- pixel art ----------

    // The player's own face texture (Resources/PlayerModel/ChimpFace2), copied through a render texture
    // because the PNG is not marked readable.
    static Color[] LoadFace(out int w, out int h)
    {
        w = 0;
        h = 0;
        try
        {
            Texture2D tex = Resources.Load<Texture2D>("PlayerModel/ChimpFace2");
            if (tex == null) return null;
            w = tex.width;
            h = tex.height;
            RenderTexture rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(tex, rt);
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = rt;
            Texture2D copy = new Texture2D(w, h, TextureFormat.RGBA32, false);
            copy.ReadPixels(new UnityEngine.Rect(0, 0, w, h), 0, 0);
            Color[] pixels = copy.GetPixels();
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);
            Destroy(copy);
            return pixels;
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("Loading screen face texture unavailable: " + e.Message);
            return null;
        }
    }

    static float Lum(Color c)
    {
        return 0.299f * c.r + 0.587f * c.g + 0.114f * c.b;
    }

    // true = background (reachable from the corners through near-black pixels), false = the face itself
    static bool[] FaceBackground(Color[] face, int w, int h)
    {
        bool[] outside = new bool[w * h];
        Stack<int> stack = new Stack<int>();
        int[] seeds = { 0, w - 1, (h - 1) * w, h * w - 1 };
        foreach (int s in seeds) if (Lum(face[s]) < 0.05f) { outside[s] = true; stack.Push(s); }
        while (stack.Count > 0)
        {
            int p = stack.Pop();
            int x = p % w, y = p / w;
            for (int k = 0; k < 4; k++)
            {
                int nx = x + (k == 0 ? 1 : k == 1 ? -1 : 0);
                int ny = y + (k == 2 ? 1 : k == 3 ? -1 : 0);
                if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                int n = ny * w + nx;
                if (outside[n] || Lum(face[n]) >= 0.05f) continue;
                outside[n] = true;
                stack.Push(n);
            }
        }
        return outside;
    }

    static Color[] DrawSanta()
    {
        Color[] px = new Color[Source * Source]; // all transparent

        Color blue = new Color(0.08f, 0.42f, 0.92f);
        Color ear = new Color(0.62f, 0.64f, 0.7f);
        Color red = new Color(0.85f, 0.07f, 0.12f);
        Color white = new Color(0.97f, 0.97f, 1f);

        Disc(px, 15, 50, 10, 12, ear, 0.05f, 0);
        Disc(px, 113, 50, 10, 12, ear, 0.05f, 0);
        Disc(px, 64, 50, 46, 47, blue, 0.05f, 0);

        int fw, fh;
        Color[] face = LoadFace(out fw, out fh);
        if (face != null) PaintFace(px, face, fw, fh);
        else
        {
            Disc(px, 64, 40, 30, 26, new Color(0.7f, 0.7f, 0.72f), 0.04f, 0);
            Disc(px, 50, 56, 9, 8, Color.black, 0f, 0);
            Disc(px, 78, 56, 9, 8, Color.black, 0f, 0);
        }

        // Hat: drooping tail (quadratic curve), dome, fluffy brim, pom-pom.
        for (float t = 0f; t <= 1f; t += 0.02f)
        {
            float u = 1f - t;
            float x = u * u * 46f + 2f * u * t * 8f + t * t * 14f;
            float y = u * u * 104f + 2f * u * t * 112f + t * t * 74f;
            Disc(px, Mathf.RoundToInt(x), Mathf.RoundToInt(y), Mathf.RoundToInt(9f - 3f * t), Mathf.RoundToInt(9f - 3f * t), red * 0.8f, 0.06f, 0);
        }
        Disc(px, 66, 90, 42, 30, red, 0.07f, 80);
        Disc(px, 64, 82, 47, 9, white, 0.14f, 0);
        Disc(px, 14, 74, 9, 9, white, 0.16f, 0);
        return px;
    }

    static void PaintFace(Color[] px, Color[] face, int fw, int fh)
    {
        bool[] background = FaceBackground(face, fw, fh);
        const float destW = 100f;
        float destH = destW * fh / fw;
        float x0 = 64f - destW / 2f, y0 = 46f - destH / 2f;

        for (int y = Mathf.FloorToInt(y0); y <= Mathf.CeilToInt(y0 + destH); y++)
            for (int x = Mathf.FloorToInt(x0); x <= Mathf.CeilToInt(x0 + destW); x++)
            {
                if (x < 0 || y < 0 || x >= Source || y >= Source) continue;
                int sx = Mathf.Clamp(Mathf.FloorToInt((x - x0) / destW * fw), 0, fw - 1);
                int sy = Mathf.Clamp(Mathf.FloorToInt((y - y0) / destH * fh), 0, fh - 1);
                int si = sy * fw + sx;
                if (background[si]) continue;
                Color c = face[si];
                float boost = 1.35f;
                px[y * Source + x] = new Color(Mathf.Clamp01(c.r * boost), Mathf.Clamp01(c.g * boost), Mathf.Clamp01(c.b * boost), 1f);
            }
    }

    // Lit ellipse with optional fur-like noise; pixels below minY are skipped (used to flatten the hat's base).
    static void Disc(Color[] px, int cx, int cy, int rx, int ry, Color c, float fuzz, int minY)
    {
        for (int y = Mathf.Max(minY, cy - ry); y <= cy + ry; y++)
            for (int x = cx - rx; x <= cx + rx; x++)
            {
                if (x < 0 || y < 0 || x >= Source || y >= Source) continue;
                float dx = (x - cx) / (float)rx, dy = (y - cy) / (float)ry;
                float d = dx * dx + dy * dy;
                if (d > 1f) continue;

                float light = 0.8f + 0.3f * ((-dx * 0.45f + dy * 0.6f) * 0.5f + 0.5f) - 0.12f * d;
                float noise = fuzz > 0f ? 1f - fuzz + 2f * fuzz * Mathf.PerlinNoise(x * 0.45f + 3.1f, y * 0.45f + 7.7f) : 1f;
                float k = light * noise;
                px[y * Source + x] = new Color(Mathf.Clamp01(c.r * k), Mathf.Clamp01(c.g * k), Mathf.Clamp01(c.b * k), 1f);
            }
    }

    // Ordered (Bayer) dither gives the stippled look: colours are cut to 6 steps per channel and the
    // edge of the picture is broken up the same way.
    static readonly int[] Bayer = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };

    static Texture2D Downsample(Color[] source, int size)
    {
        Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, false);
        t.filterMode = FilterMode.Point;
        t.wrapMode = TextureWrapMode.Clamp;
        int block = Source / size;
        const float steps = 5f;
        Color[] result = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float r = 0f, g = 0f, b = 0f, a = 0f;
                for (int by = 0; by < block; by++)
                    for (int bx = 0; bx < block; bx++)
                    {
                        Color s = source[(y * block + by) * Source + (x * block + bx)];
                        r += s.r * s.a; g += s.g * s.a; b += s.b * s.a; a += s.a;
                    }
                if (a <= 0f) continue;
                r /= a; g /= a; b /= a;
                a /= block * block;

                float threshold = (Bayer[(y & 3) * 4 + (x & 3)] + 0.5f) / 16f;
                if (a < threshold) continue;
                float bias = (threshold - 0.5f) / steps;
                result[y * size + x] = new Color(
                    Mathf.Round(Mathf.Clamp01(r + bias) * steps) / steps,
                    Mathf.Round(Mathf.Clamp01(g + bias) * steps) / steps,
                    Mathf.Round(Mathf.Clamp01(b + bias) * steps) / steps, 1f);
            }
        t.SetPixels(result);
        t.Apply();
        return t;
    }
}
