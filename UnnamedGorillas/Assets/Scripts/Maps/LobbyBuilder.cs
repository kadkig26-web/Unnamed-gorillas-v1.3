using UnityEngine;

public class LobbyInfo
{
    public GameObject root;
    public Vector3 spawn = new Vector3(0f, 0.1f, -6f);
    public float spawnYaw = 0f;
    public Color ambient = new Color(0.42f, 0.42f, 0.47f);
}

// The hub: a big industrial hall (spawn, computer, colour pedestals) with a doorway into the GAMEMODES room.
//
//   x:  -14 ................ +14 | +14 ............. +38
//        HUB (spawn, computer)    |   GAMEMODES room (mode stations)
//   z: -12 .. +12 for both.  The two are joined by the doorway in the wall at x = 14.
public static class LobbyBuilder
{
    public static readonly string[] ModeLabels = { "ONE MONSTER", "TWO MONSTERS", "SHAPE SHIFTER" };

    static readonly Color[] ColorPresets =
    {
        new Color(0.6f, 0.4f, 0.2f), new Color(0.9f, 0.2f, 0.2f), new Color(0.2f, 0.5f, 0.95f),
        new Color(0.2f, 0.8f, 0.3f), new Color(0.95f, 0.85f, 0.2f), new Color(0.7f, 0.3f, 0.9f),
        new Color(0.95f, 0.5f, 0.1f), new Color(0.95f, 0.95f, 0.95f), new Color(0.15f, 0.15f, 0.18f)
    };

    const float WestX = -14f, DividerX = 14f, EastX = 38f, SouthZ = -12f, NorthZ = 12f, Height = 8f;
    static readonly Color Orange = new Color(1f, 0.55f, 0.05f);
    static readonly Color NeonGreen = new Color(0.25f, 1f, 0.2f);

    public static LobbyInfo Build()
    {
        LobbyInfo lobby = new LobbyInfo();
        lobby.root = new GameObject("Lobby");
        Transform r = lobby.root.transform;

        BuildShell(r);
        BuildFloorDetails(r);
        BuildCeiling(r);
        BuildDecor(r);

        BuildTitleSign(r);
        BuildComputer(r);
        BuildJoinButton(r);
        BuildColorPedestals(r);
        BuildBoards(r);
        BuildGamemodesRoom(r);

        GameObject updater = new GameObject("LobbyUpdater");
        updater.transform.SetParent(r, false);
        return lobby;
    }

    // ---------- small helpers ----------

    public static TextMesh Text(Transform parent, string content, Vector3 pos, float yaw, float height, Color color, TextAnchor anchor = TextAnchor.MiddleCenter, float pitch = 0f)
    {
        GameObject go = new GameObject("Text");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(pitch, yaw, 0f);
        TextMesh t = go.AddComponent<TextMesh>();
        t.font = UiFont.Get();
        go.GetComponent<MeshRenderer>().sharedMaterial = t.font.material;
        t.text = content;
        t.fontSize = 80;
        t.characterSize = height / 8f;
        t.anchor = anchor;
        t.alignment = anchor == TextAnchor.UpperLeft || anchor == TextAnchor.MiddleLeft ? TextAlignment.Left : TextAlignment.Center;
        t.color = color;
        return t;
    }

    static GameObject GlowBox(Transform parent, Vector3 center, Vector3 size, Color c, float emission, float yaw = 0f)
    {
        GameObject g = MapBuilder.Glow(parent, center, size, c, emission);
        g.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        return g;
    }

    // A square outline made of four glowing bars lying on the floor.
    static void Ring(Transform parent, Vector3 center, float size, float thickness, Color c, float emission, float yaw)
    {
        for (int i = 0; i < 4; i++)
        {
            float angle = yaw + i * 90f;
            Vector3 offset = Quaternion.Euler(0f, angle, 0f) * new Vector3(0f, 0f, size / 2f);
            GlowBox(parent, center + offset, new Vector3(size + thickness, 0.02f, thickness), c, emission, angle);
        }
    }

    static GameObject Cylinder(Transform parent, Vector3 center, float radius, float height, string tex, Color? tint = null, float emission = 0f, bool collider = true)
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        g.transform.SetParent(parent, false);
        g.transform.localPosition = center;
        g.transform.localScale = new Vector3(radius * 2f, height / 2f, radius * 2f);
        g.GetComponent<Renderer>().sharedMaterial = tex == null ? TexGen.Flat(tint ?? Color.white, emission) : TexGen.Mat(tex, 1f, 1f, tint, emission);
        if (!collider) Object.Destroy(g.GetComponent<Collider>());
        g.isStatic = true;
        return g;
    }

    // A neon sign: dark panel + glowing frame + text. yaw 0 = on a north wall facing south (readable from -Z).
    static void NeonSign(Transform r, string text, Vector3 center, float yaw, float width, float height, Color neon, float textHeight, string subText = null)
    {
        Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
        Vector3 right = rot * Vector3.right;
        Vector3 forward = rot * Vector3.forward;

        MapBuilder.Box(r, center, new Vector3(width, height, 0.14f), "metal", 3f, new Color(0.07f, 0.07f, 0.09f), 0f, false, rot);
        float t = 0.07f;
        GlowBox(r, center - forward * 0.09f + Vector3.up * (height / 2f), new Vector3(width + t, t, t), neon, 2.2f, yaw);
        GlowBox(r, center - forward * 0.09f - Vector3.up * (height / 2f), new Vector3(width + t, t, t), neon, 2.2f, yaw);
        GlowBox(r, center - forward * 0.09f + right * (width / 2f), new Vector3(t, height, t), neon, 2.2f, yaw);
        GlowBox(r, center - forward * 0.09f - right * (width / 2f), new Vector3(t, height, t), neon, 2.2f, yaw);

        Vector3 textPos = center - forward * 0.11f + (subText != null ? Vector3.up * (height * 0.12f) : Vector3.zero);
        Text(r, text, textPos, yaw, textHeight, neon);
        if (subText != null) Text(r, subText, center - forward * 0.11f - Vector3.up * (height * 0.3f), yaw, textHeight * 0.4f, Color.white);
    }

    static PressTarget MakeButton(Transform parent, string name, Vector3 pos, Vector3 size, Color color, Vector3 pressDirection, float travel, System.Action<PressTarget> onPress)
    {
        GameObject button = GameObject.CreatePrimitive(PrimitiveType.Cube);
        button.name = name;
        button.transform.SetParent(parent, false);
        button.transform.localPosition = pos;
        button.transform.localScale = size;
        button.layer = PressTarget.Layer;
        button.GetComponent<Renderer>().sharedMaterial = TexGen.Flat(color, 0.6f);

        // the trigger sticks out well beyond the visible button so a hand reaches it easily
        BoxCollider box = button.GetComponent<BoxCollider>();
        box.isTrigger = true;
        Vector3 p = new Vector3(Mathf.Abs(pressDirection.x), Mathf.Abs(pressDirection.y), Mathf.Abs(pressDirection.z));
        box.size = new Vector3(1f + p.x * 2f, 1f + p.y * 2f, 1f + p.z * 2f);

        PressTarget press = button.AddComponent<PressTarget>();
        press.id = name;
        press.pressDirection = pressDirection;
        press.travel = travel;
        press.onPress = onPress;
        return press;
    }

    // ---------- the building ----------

    static void BuildShell(Transform r)
    {
        float length = EastX - WestX;
        float cx = (EastX + WestX) / 2f;
        float depth = NorthZ - SouthZ;

        MapBuilder.Box(r, new Vector3(cx, -0.5f, 0f), new Vector3(length + 2f, 1f, depth + 2f), "concrete", 4f);
        MapBuilder.Box(r, new Vector3(cx, Height + 0.5f, 0f), new Vector3(length + 2f, 1f, depth + 2f), "metal", 4f, new Color(0.35f, 0.35f, 0.38f));

        MapBuilder.Box(r, new Vector3(WestX - 0.5f, Height / 2f, 0f), new Vector3(1f, Height, depth + 2f), "lobbywall", 4f, new Color(0.7f, 0.7f, 0.75f));
        MapBuilder.Box(r, new Vector3(EastX + 0.5f, Height / 2f, 0f), new Vector3(1f, Height, depth + 2f), "lobbywall", 4f, new Color(0.7f, 0.7f, 0.75f));
        MapBuilder.Box(r, new Vector3(cx, Height / 2f, SouthZ - 0.5f), new Vector3(length, Height, 1f), "lobbywall", 4f, new Color(0.7f, 0.7f, 0.75f));
        MapBuilder.Box(r, new Vector3(cx, Height / 2f, NorthZ + 0.5f), new Vector3(length, Height, 1f), "lobbywall", 4f, new Color(0.7f, 0.7f, 0.75f));

        // the wall between the hub and the gamemodes room, with a wide doorway at z = -3.5 .. 3.5
        const float doorHalf = 3.5f, doorHeight = 4.4f;
        float segLen = NorthZ - doorHalf;
        MapBuilder.Box(r, new Vector3(DividerX, Height / 2f, SouthZ + segLen / 2f), new Vector3(0.8f, Height, segLen), "lobbywall", 4f, new Color(0.7f, 0.7f, 0.75f));
        MapBuilder.Box(r, new Vector3(DividerX, Height / 2f, NorthZ - segLen / 2f), new Vector3(0.8f, Height, segLen), "lobbywall", 4f, new Color(0.7f, 0.7f, 0.75f));
        MapBuilder.Box(r, new Vector3(DividerX, (doorHeight + Height) / 2f, 0f), new Vector3(0.8f, Height - doorHeight, doorHalf * 2f), "lobbywall", 4f, new Color(0.7f, 0.7f, 0.75f));

        // orange door frame
        GlowBox(r, new Vector3(DividerX - 0.45f, doorHeight, 0f), new Vector3(0.12f, 0.12f, doorHalf * 2f), Orange, 2f);
        GlowBox(r, new Vector3(DividerX - 0.45f, doorHeight / 2f, -doorHalf), new Vector3(0.12f, doorHeight, 0.12f), Orange, 2f);
        GlowBox(r, new Vector3(DividerX - 0.45f, doorHeight / 2f, doorHalf), new Vector3(0.12f, doorHeight, 0.12f), Orange, 2f);

        // dark base strip + orange trim all round the walls (the Gilla look)
        MapBuilder.Box(r, new Vector3(cx, 0.6f, SouthZ + 0.1f), new Vector3(length, 1.2f, 0.2f), "metal", 3f, new Color(0.18f, 0.18f, 0.2f), 0f, false);
        MapBuilder.Box(r, new Vector3(cx, 0.6f, NorthZ - 0.1f), new Vector3(length, 1.2f, 0.2f), "metal", 3f, new Color(0.18f, 0.18f, 0.2f), 0f, false);
        MapBuilder.Box(r, new Vector3(WestX + 0.1f, 0.6f, 0f), new Vector3(0.2f, 1.2f, depth), "metal", 3f, new Color(0.18f, 0.18f, 0.2f), 0f, false);
        MapBuilder.Box(r, new Vector3(EastX - 0.1f, 0.6f, 0f), new Vector3(0.2f, 1.2f, depth), "metal", 3f, new Color(0.18f, 0.18f, 0.2f), 0f, false);
        GlowBox(r, new Vector3(cx, 1.25f, SouthZ + 0.12f), new Vector3(length, 0.06f, 0.05f), Orange, 1.6f);
        GlowBox(r, new Vector3(cx, 1.25f, NorthZ - 0.12f), new Vector3(length, 0.06f, 0.05f), Orange, 1.6f);
        GlowBox(r, new Vector3(WestX + 0.12f, 1.25f, 0f), new Vector3(0.05f, 0.06f, depth), Orange, 1.6f);
        GlowBox(r, new Vector3(EastX - 0.12f, 1.25f, 0f), new Vector3(0.05f, 0.06f, depth), Orange, 1.6f);
    }

    static void BuildFloorDetails(Transform r)
    {
        System.Random rng = new System.Random(11);

        // hazard-yellow walkway lines and a ring round the spawn point
        for (int i = -1; i <= 1; i += 2)
        {
            GlowBox(r, new Vector3(0f, 0.012f, i * 9f), new Vector3(24f, 0.02f, 0.12f), new Color(0.95f, 0.75f, 0.05f), 0.5f);
            GlowBox(r, new Vector3(i * 10f, 0.012f, 0f), new Vector3(0.12f, 0.02f, 20f), new Color(0.95f, 0.75f, 0.05f), 0.5f);
        }
        GlowBox(r, new Vector3(0f, 0.014f, -6f), new Vector3(2.4f, 0.02f, 2.4f), Orange, 0.8f);
        GlowBox(r, new Vector3(0f, 0.016f, -6f), new Vector3(2.1f, 0.02f, 2.1f), new Color(0.08f, 0.08f, 0.1f), 0f);

        // lit arrows on the floor pointing at the gamemodes door
        for (int i = 0; i < 4; i++)
        {
            float x = 6f + i * 1.6f;
            GlowBox(r, new Vector3(x, 0.015f, 0f), new Vector3(0.9f, 0.02f, 0.14f), NeonGreen, 1.4f);
            GlowBox(r, new Vector3(x + 0.28f, 0.015f, 0.2f), new Vector3(0.45f, 0.02f, 0.12f), NeonGreen, 1.4f, 45f);
            GlowBox(r, new Vector3(x + 0.28f, 0.015f, -0.2f), new Vector3(0.45f, 0.02f, 0.12f), NeonGreen, 1.4f, -45f);
        }

        // snow that blew in through the doors
        for (int i = 0; i < 70; i++)
        {
            float x = Mathf.Lerp(WestX + 1f, EastX - 1f, (float)rng.NextDouble());
            float z = Mathf.Lerp(SouthZ + 1f, NorthZ - 1f, (float)rng.NextDouble());
            float w = 0.5f + (float)rng.NextDouble() * 2.2f;
            float d = 0.5f + (float)rng.NextDouble() * 1.8f;
            float shade = 0.82f + (float)rng.NextDouble() * 0.16f;
            GlowBox(r, new Vector3(x, 0.01f, z), new Vector3(w, 0.014f, d), new Color(shade, shade, shade * 1.03f), 0f, (float)rng.NextDouble() * 180f);
        }
    }

    static void BuildCeiling(Transform r)
    {
        float cx = (EastX + WestX) / 2f;
        float length = EastX - WestX;

        // beams
        for (float x = WestX + 2f; x < EastX; x += 4f)
            MapBuilder.Box(r, new Vector3(x, Height - 0.25f, 0f), new Vector3(0.35f, 0.5f, NorthZ - SouthZ), "metal", 3f, new Color(0.22f, 0.22f, 0.25f), 0f, false);
        MapBuilder.Box(r, new Vector3(cx, Height - 0.15f, -6f), new Vector3(length, 0.3f, 0.3f), "metal", 3f, new Color(0.22f, 0.22f, 0.25f), 0f, false);
        MapBuilder.Box(r, new Vector3(cx, Height - 0.15f, 6f), new Vector3(length, 0.3f, 0.3f), "metal", 3f, new Color(0.22f, 0.22f, 0.25f), 0f, false);

        // fluorescent panels
        for (float x = WestX + 4f; x < EastX; x += 8f)
            for (float z = -8f; z <= 8f; z += 8f)
                MapBuilder.Glow(r, new Vector3(x, Height - 0.55f, z), new Vector3(2.4f, 0.06f, 0.5f), new Color(1f, 0.97f, 0.88f), 1.6f);

        // the few real lights
        MapBuilder.PointLight(r, new Vector3(-4f, 6.5f, -2f), new Color(1f, 0.95f, 0.85f), 18f, 1.1f, false);
        MapBuilder.PointLight(r, new Vector3(6f, 6.5f, 5f), new Color(1f, 0.95f, 0.85f), 16f, 1f, false);
        MapBuilder.PointLight(r, new Vector3(26f, 5.5f, 0f), new Color(0.8f, 1f, 0.8f), 22f, 1.1f, false);
        MapBuilder.PointLight(r, new Vector3(34f, 5.5f, 0f), new Color(1f, 0.6f, 0.4f), 14f, 0.9f, false);

        // festive string lights
        Color[] bulbs = { new Color(1f, 0.15f, 0.15f), new Color(0.2f, 1f, 0.3f), new Color(0.3f, 0.5f, 1f), new Color(1f, 0.85f, 0.2f) };
        for (int line = 0; line < 3; line++)
        {
            float z = -9f + line * 9f;
            for (int i = 0; i <= 50; i++)
            {
                float t = i / 50f;
                float x = Mathf.Lerp(WestX + 0.5f, EastX - 0.5f, t);
                float sag = Mathf.Sin(t * Mathf.PI * 6f);
                float y = Height - 1.1f - 0.45f * Mathf.Abs(sag);
                MapBuilder.Glow(r, new Vector3(x, y, z), new Vector3(0.11f, 0.14f, 0.11f), bulbs[(i + line) % bulbs.Length], 2.2f);
            }
        }
    }

    static void BuildDecor(Transform r)
    {
        // pillars with orange stripes
        float[] px = { -8f, 8f, 20f, 32f };
        float[] pz = { -8f, 0f, 8f };
        foreach (float x in px)
            foreach (float z in pz)
            {
                if (Mathf.Abs(x) < 9f && Mathf.Abs(z) < 1f) continue;       // keep the middle of the hub open
                if (x > 18f && Mathf.Abs(x - 32f) < 1f && Mathf.Abs(z) > 5f) continue; // stations live at the east wall
                MapBuilder.Box(r, new Vector3(x, Height / 2f, z), new Vector3(0.8f, Height, 0.8f), "concrete", 3f, new Color(0.75f, 0.75f, 0.78f));
                GlowBox(r, new Vector3(x, 1.0f, z), new Vector3(0.84f, 0.12f, 0.84f), Orange, 1.2f);
                GlowBox(r, new Vector3(x, 1.4f, z), new Vector3(0.84f, 0.06f, 0.84f), new Color(0.95f, 0.75f, 0.05f), 0.8f);
            }

        // crates and barrels piled in the corners
        System.Random rng = new System.Random(5);
        Vector3[] corners = { new Vector3(-9.5f, 0f, -10.6f), new Vector3(12.2f, 0f, -10.2f), new Vector3(-9.5f, 0f, 10.6f), new Vector3(36.2f, 0f, -10.5f), new Vector3(36.2f, 0f, 10.5f), new Vector3(16.5f, 0f, -10.5f) };
        foreach (Vector3 c in corners)
        {
            for (int i = 0; i < 3; i++)
            {
                float s = 0.9f + (float)rng.NextDouble() * 0.5f;
                Vector3 p = c + new Vector3((float)(rng.NextDouble() - 0.5) * 1.8f, s / 2f, (float)(rng.NextDouble() - 0.5) * 1.8f);
                GameObject crate = MapBuilder.Box(r, p, new Vector3(s, s, s), "crate", 1.2f, null, 0f, true, Quaternion.Euler(0f, (float)rng.NextDouble() * 90f, 0f));
                if (i == 2) crate.transform.localPosition += Vector3.up * s;
            }
            Cylinder(r, c + new Vector3(1.6f, 0.55f, 0.4f), 0.32f, 1.1f, "metal", new Color(0.6f, 0.15f, 0.12f));
        }

        // pipes along the north and south walls
        for (int i = 0; i < 2; i++)
        {
            float z = i == 0 ? SouthZ + 0.35f : NorthZ - 0.35f;
            GameObject pipe = Cylinder(r, new Vector3((WestX + EastX) / 2f, 6.4f, z), 0.18f, EastX - WestX, "metal", new Color(0.4f, 0.4f, 0.44f), 0f, false);
            pipe.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        }
    }

    // ---------- hub contents ----------

    static void BuildTitleSign(Transform r)
    {
        NeonSign(r, "UNNAMED GORILLAS", new Vector3(0f, 6.2f, NorthZ - 0.2f), 0f, 11f, 1.8f, Orange, 0.8f, "FAN GAME");
    }

    static void BuildComputer(Transform r)
    {
        GameObject root = new GameObject("Computer");
        root.transform.SetParent(r, false);
        LobbyComputer computer = root.AddComponent<LobbyComputer>();

        const float deskZ = 10.8f, deskTop = 0.9f;
        MapBuilder.Box(root.transform, new Vector3(0f, deskTop / 2f, deskZ), new Vector3(4.2f, deskTop, 1.5f), "wood", 1.5f);

        if (!BuildModelMonitor(root.transform, computer, deskTop, deskZ + 0.3f)) BuildPlainMonitor(root.transform, computer, deskZ);
        BuildKeyboard(root.transform, computer, deskTop, deskZ - 0.3f);
    }

    // The retro computer from Resources/Models/Computer. Size, facing and screen position are measured from the
    // model itself, so it works whatever scale the importer gives it.
    static bool BuildModelMonitor(Transform parent, LobbyComputer computer, float deskTop, float centerZ)
    {
        GameObject prefab = Resources.Load<GameObject>("Models/Computer");
        if (prefab == null) return false;

        Transform model = Object.Instantiate(prefab, parent).transform;
        model.localPosition = Vector3.zero;
        model.localRotation = Quaternion.identity;
        model.localScale = Vector3.one;

        Renderer monitor = null, keyboard = null;
        foreach (Renderer rend in model.GetComponentsInChildren<Renderer>(true))
        {
            if (rend.name.StartsWith("Monitor") && rend.name.Length == 7) monitor = rend;
            if (rend.name == "Keyboard") keyboard = rend;
        }
        if (monitor == null || keyboard == null) { Object.Destroy(model.gameObject); return false; }

        // the keyboard side is the front: turn the model so the front faces the spawn (-Z)
        Vector3 front = keyboard.bounds.center - monitor.bounds.center;
        front.y = 0f;
        if (front.sqrMagnitude < 0.000001f) front = Vector3.back;
        model.Rotate(0f, Vector3.SignedAngle(front, Vector3.back, Vector3.up), 0f, Space.World);

        // hide the model's keyboard (the real, pressable keyboard is built separately)
        foreach (Renderer rend in model.GetComponentsInChildren<Renderer>(true))
            if (rend.name == "Keyboard" || rend.name == "Keys") rend.enabled = false;

        Bounds body = BodyBounds(model);
        float k = 1.25f / Mathf.Max(0.0001f, body.size.x);
        model.localScale *= k;

        body = BodyBounds(model);
        model.position += new Vector3(-body.center.x, deskTop - body.min.y, centerZ - body.center.z);
        body = BodyBounds(model);

        // screen position from the model's own proportions (measured on the FBX: glass is 471 units square, centred
        // 633 units above the floor, 272 units in front of the middle of the body, body 693 units wide)
        float u = body.size.x / 693f;
        float half = 235.6f * u;
        float glassY = body.min.y + 633f * u;
        float glassZ = body.center.z - 272.4f * u;

        // dark phosphor-green screen in front of the glass
        MapBuilder.Glow(parent, new Vector3(body.center.x, glassY, glassZ - 0.004f), new Vector3(half * 1.62f, half * 1.62f, 0.006f), new Color(0.02f, 0.10f, 0.04f), 0.5f);

        computer.screen = Text(parent, "", new Vector3(body.center.x - half * 0.78f, glassY + half * 0.78f, glassZ - 0.012f), 0f, 0.034f, new Color(0.3f, 1f, 0.4f), TextAnchor.UpperLeft);

        GameObject swatch = MapBuilder.Glow(parent, new Vector3(body.center.x + half * 0.7f, glassY - half * 0.72f, glassZ - 0.012f), new Vector3(0.1f, 0.1f, 0.01f), SettingsStore.PlayerColor, 0.8f);
        computer.swatch = swatch.GetComponent<Renderer>();
        return true;
    }

    static Bounds BodyBounds(Transform model)
    {
        Bounds b = new Bounds(model.position, Vector3.zero);
        bool first = true;
        foreach (Renderer rend in model.GetComponentsInChildren<Renderer>(true))
        {
            if (rend.name == "Keyboard" || rend.name == "Keys") continue;
            if (first) { b = rend.bounds; first = false; }
            else b.Encapsulate(rend.bounds);
        }
        return b;
    }

    // fallback if the model is missing
    static void BuildPlainMonitor(Transform parent, LobbyComputer computer, float deskZ)
    {
        MapBuilder.Box(parent, new Vector3(0f, 1.45f, deskZ + 0.55f), new Vector3(0.3f, 1f, 0.2f), "metal", 1f, null, 0f, false);
        MapBuilder.Box(parent, new Vector3(0f, 2.15f, deskZ + 0.67f), new Vector3(2.9f, 1.55f, 0.12f), "metal", 3f, null, 0f, false);
        MapBuilder.Glow(parent, new Vector3(0f, 2.15f, deskZ + 0.6f), new Vector3(2.75f, 1.4f, 0.02f), new Color(0.02f, 0.12f, 0.05f), 0.5f);
        computer.screen = Text(parent, "", new Vector3(-1.3f, 2.8f, deskZ + 0.57f), 0f, 0.085f, new Color(0.3f, 1f, 0.4f), TextAnchor.UpperLeft);
        GameObject swatch = MapBuilder.Glow(parent, new Vector3(1.9f, 2.15f, deskZ + 0.65f), new Vector3(0.5f, 0.5f, 0.05f), SettingsStore.PlayerColor, 0.8f);
        computer.swatch = swatch.GetComponent<Renderer>();
    }

    static void BuildKeyboard(Transform parent, LobbyComputer computer, float deskTop, float z)
    {
        GameObject kb = new GameObject("Keyboard");
        kb.transform.SetParent(parent, false);
        kb.transform.localPosition = new Vector3(0f, deskTop + 0.05f, z);
        kb.transform.localRotation = Quaternion.Euler(-14f, 0f, 0f);
        MapBuilder.Box(kb.transform, new Vector3(0.1f, 0f, -0.02f), new Vector3(1.55f, 0.04f, 0.62f), "metal", 1f, new Color(0.5f, 0.5f, 0.55f), 0f, false);

        string[] rows = { "1234567890", "QWERTYUIOP", "ASDFGHJKL", "ZXCVBNM" };
        float[] rowZ = { 0.2f, 0.115f, 0.03f, -0.055f };
        float[] rowOffset = { 0f, 0.02f, 0.045f, 0.07f };
        float pitch = 0.085f;
        for (int row = 0; row < rows.Length; row++)
        {
            string letters = rows[row];
            for (int i = 0; i < letters.Length; i++)
            {
                float x = -0.4f + rowOffset[row] + i * pitch;
                MakeKey(kb.transform, computer, letters[i].ToString(), letters[i].ToString(), new Vector3(x, 0.035f, rowZ[row]), new Vector3(0.07f, 0.03f, 0.07f));
            }
        }
        MakeKey(kb.transform, computer, "DEL", "DEL", new Vector3(-0.4f + 0.07f + 7 * pitch + 0.03f, 0.035f, -0.055f), new Vector3(0.12f, 0.03f, 0.07f));
        MakeKey(kb.transform, computer, "SPACE", "SPACE", new Vector3(-0.15f, 0.035f, -0.14f), new Vector3(0.5f, 0.03f, 0.07f));
        MakeKey(kb.transform, computer, "ENTER", "ENTER", new Vector3(0.22f, 0.035f, -0.14f), new Vector3(0.18f, 0.03f, 0.07f));

        MakeKey(kb.transform, computer, "LEFT", "<", new Vector3(0.58f, 0.035f, -0.14f), new Vector3(0.07f, 0.03f, 0.07f));
        MakeKey(kb.transform, computer, "DOWN", "v", new Vector3(0.665f, 0.035f, -0.14f), new Vector3(0.07f, 0.03f, 0.07f));
        MakeKey(kb.transform, computer, "RIGHT", ">", new Vector3(0.75f, 0.035f, -0.14f), new Vector3(0.07f, 0.03f, 0.07f));
        MakeKey(kb.transform, computer, "UP", "^", new Vector3(0.665f, 0.035f, -0.055f), new Vector3(0.07f, 0.03f, 0.07f));
    }

    static void MakeKey(Transform parent, LobbyComputer computer, string id, string label, Vector3 pos, Vector3 size)
    {
        GameObject key = GameObject.CreatePrimitive(PrimitiveType.Cube);
        key.name = "Key_" + id;
        key.transform.SetParent(parent, false);
        key.transform.localPosition = pos;
        key.transform.localScale = size;
        key.GetComponent<Renderer>().sharedMaterial = TexGen.Flat(id.Length > 1 && id != "SPACE" ? new Color(0.25f, 0.45f, 0.8f) : new Color(0.12f, 0.12f, 0.14f));

        BoxCollider box = key.GetComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = new Vector3(1f, 3f, 1f);
        key.layer = PressTarget.Layer;

        PressTarget press = key.AddComponent<PressTarget>();
        press.id = id;
        press.travel = 0.012f;
        press.onPress = computer.OnKey;

        GameObject text = new GameObject("Label");
        text.transform.SetParent(key.transform, false);
        text.transform.localPosition = new Vector3(0f, 0.6f, 0f);
        text.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        text.transform.localScale = new Vector3(1f / size.x, 1f / size.y, 1f / size.z);
        TextMesh tm = text.AddComponent<TextMesh>();
        tm.font = UiFont.Get();
        text.GetComponent<MeshRenderer>().sharedMaterial = tm.font.material;
        tm.text = label;
        tm.fontSize = 80;
        tm.characterSize = (label.Length > 2 ? 0.02f : 0.032f) / 8f;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = Color.white;
    }

    static void BuildJoinButton(Transform r)
    {
        // a wall panel on the north wall, right of the computer desk
        MapBuilder.Box(r, new Vector3(7.5f, 1.5f, NorthZ - 0.1f), new Vector3(1.8f, 1.5f, 0.2f), "metal", 2f, null, 0f, false);
        PressTarget press = MakeButton(r, "JoinButton", new Vector3(7.5f, 1.4f, NorthZ - 0.32f), new Vector3(0.9f, 0.45f, 0.2f), new Color(0.15f, 0.7f, 0.2f), Vector3.forward, 0.08f,
            _ => { if (NetManager.I) NetManager.I.ToggleServer(); });

        TextMesh label = Text(r, "JOIN SERVER 1", new Vector3(7.5f, 2.45f, NorthZ - 0.25f), 0f, 0.2f, Color.white);
        TextMesh status = Text(r, "", new Vector3(7.5f, 0.8f, NorthZ - 0.25f), 0f, 0.12f, new Color(1f, 0.9f, 0.4f));

        JoinButtonView view = press.gameObject.AddComponent<JoinButtonView>();
        view.label = label;
        view.status = status;
        view.rend = press.GetComponent<Renderer>();
    }

    static void BuildColorPedestals(Transform r)
    {
        NeonSign(r, "PICK YOUR COLOR", new Vector3(WestX + 0.2f, 4.6f, -2f), -90f, 8f, 1.1f, NeonGreen, 0.55f);

        for (int i = 0; i < ColorPresets.Length; i++)
        {
            Color c = ColorPresets[i];
            float z = -10f + i * 2.4f;
            Vector3 p = new Vector3(WestX + 1.6f, 0f, z);
            Cylinder(r, p + Vector3.up * 0.03f, 0.62f, 0.06f, null, Orange, 1.6f, false);
            Cylinder(r, p + Vector3.up * 0.45f, 0.5f, 0.9f, "concrete", new Color(0.55f, 0.55f, 0.58f));
            Cylinder(r, p + Vector3.up * 0.93f, 0.52f, 0.06f, null, new Color(0.1f, 0.1f, 0.12f), 0f, false);
            MakeButton(r, "Color" + i, p + Vector3.up * 1.0f, new Vector3(0.5f, 0.1f, 0.5f), c, Vector3.down, 0.03f, _ =>
            {
                SettingsStore.PlayerColor = c;
                if (LocalPlayer.I) LocalPlayer.I.avatar.SetColor(c);
                if (NetManager.I) NetManager.I.PushLocalInfo();
            });
        }
    }

    static void BuildBoards(Transform r)
    {
        // controls board on the south wall (behind the spawn, so turn around to read it)
        MapBuilder.Box(r, new Vector3(0f, 2.8f, SouthZ + 0.1f), new Vector3(9f, 3.2f, 0.12f), "chalkboard", 3f, null, 0f, false);
        Text(r, "HOW TO PLAY", new Vector3(0f, 4.0f, SouthZ + 0.2f), 180f, 0.34f, Orange);
        Text(r, "TRIGGER = MIDDLE FINGER     GRIP = RING FINGER\nA / B / X / Y = THUMB     RIGHT STICK CLICK = FLASHLIGHT\n\nTYPE ON THE COMPUTER:  NAME  COLOR  MODE  ROOM  SETTINGS\nGAMEMODES = THE DOOR WITH THE GREEN SIGN",
            new Vector3(0f, 3.55f, SouthZ + 0.2f), 180f, 0.2f, new Color(0.92f, 0.92f, 0.82f), TextAnchor.UpperCenter);

        // roster board on the west wall
        MapBuilder.Box(r, new Vector3(WestX + 0.1f, 4.2f, 7.5f), new Vector3(0.1f, 2.6f, 5f), "chalkboard", 3f, null, 0f, false);
        TextMesh roster = Text(r, "", new Vector3(WestX + 0.2f, 5.35f, 5.1f), -90f, 0.15f, Color.white, TextAnchor.UpperLeft);
        RosterView view = roster.gameObject.AddComponent<RosterView>();
        view.text = roster;
    }

    // ---------- GAMEMODES room ----------

    static void BuildGamemodesRoom(Transform r)
    {
        // the green sign over the doorway, readable from the hub
        NeonSign(r, "GAMEMODES", new Vector3(DividerX - 0.5f, 5.9f, 0f), 90f, 7f, 1.7f, NeonGreen, 0.95f, "PLAY HERE");
        // and one inside, over the way back
        NeonSign(r, "HUB", new Vector3(DividerX + 0.5f, 5.9f, 0f), -90f, 3.5f, 1.3f, Orange, 0.8f);

        // floor emblem: three glowing rings
        Ring(r, new Vector3(26f, 0.012f, 0f), 10f, 0.2f, NeonGreen, 1.1f, 0f);
        Ring(r, new Vector3(26f, 0.013f, 0f), 7.4f, 0.14f, Orange, 1.0f, 45f);
        Ring(r, new Vector3(26f, 0.014f, 0f), 4.2f, 0.2f, NeonGreen, 1.1f, 0f);
        GlowBox(r, new Vector3(DividerX + 2.5f, 0.015f, 0f), new Vector3(5f, 0.02f, 0.1f), NeonGreen, 1.2f);

        // round status board on the south wall of the room
        MapBuilder.Box(r, new Vector3(26f, 3.6f, SouthZ + 0.1f), new Vector3(10f, 3.4f, 0.12f), "chalkboard", 3f, null, 0f, false);
        Text(r, "NEXT ROUND", new Vector3(26f, 4.85f, SouthZ + 0.2f), 180f, 0.36f, NeonGreen);
        TextMesh status = Text(r, "", new Vector3(26f, 4.3f, SouthZ + 0.2f), 180f, 0.22f, Color.white, TextAnchor.UpperCenter);
        RoundBoardView board = status.gameObject.AddComponent<RoundBoardView>();
        board.text = status;

        // four stations along the back wall: three votes + BE THE MONSTER
        for (int i = 0; i < 3; i++)
            BuildStation(r, i, ModeLabels[i], new Vector3(EastX - 3f, 0f, -7.5f + i * 5f), NeonGreen);
        BuildStation(r, 3, "BE THE MONSTER", new Vector3(EastX - 3f, 0f, 7.5f), new Color(1f, 0.15f, 0.1f));
    }

    // A station faces west (the player walks in from the hub): pedestal + big button + sign + live status text.
    static void BuildStation(Transform r, int index, string label, Vector3 floor, Color glow)
    {
        const float yaw = 90f; // text faces +X (into the east wall), readable from the west

        Cylinder(r, floor + Vector3.up * 0.03f, 0.75f, 0.06f, null, glow, 1.6f, false);
        Cylinder(r, floor + Vector3.up * 0.5f, 0.6f, 1f, "concrete", new Color(0.55f, 0.55f, 0.58f));
        Cylinder(r, floor + Vector3.up * 1.03f, 0.62f, 0.06f, null, new Color(0.1f, 0.1f, 0.12f), 0f, false);

        bool monsterStation = index == 3;
        PressTarget press = MakeButton(r, "Mode" + index, floor + Vector3.up * 1.12f, new Vector3(0.6f, 0.12f, 0.6f), glow, Vector3.down, 0.04f, _ =>
        {
            if (GameManager.I == null) return;
            if (monsterStation) GameManager.I.SetVolunteer(!GameManager.I.Volunteer);
            else GameManager.I.SetVote(index);
        });

        float wallX = EastX - 0.15f;
        MapBuilder.Box(r, new Vector3(wallX, 3.2f, floor.z), new Vector3(0.12f, 2.1f, 4.2f), "metal", 3f, new Color(0.1f, 0.1f, 0.12f), 0f, false);
        GlowBox(r, new Vector3(wallX - 0.08f, 4.28f, floor.z), new Vector3(0.05f, 0.06f, 4.2f), glow, 2f);
        GlowBox(r, new Vector3(wallX - 0.08f, 2.12f, floor.z), new Vector3(0.05f, 0.06f, 4.2f), glow, 2f);
        Text(r, label, new Vector3(wallX - 0.1f, 3.85f, floor.z), yaw, 0.3f, glow);
        TextMesh info = Text(r, "", new Vector3(wallX - 0.1f, 3.15f, floor.z), yaw, 0.2f, Color.white, TextAnchor.UpperCenter);

        StationView view = press.gameObject.AddComponent<StationView>();
        view.index = index;
        view.text = info;
        view.rend = press.GetComponent<Renderer>();
        view.baseColor = glow;
    }
}

public class JoinButtonView : MonoBehaviour
{
    public TextMesh label, status;
    public Renderer rend;
    float next;

    void Update()
    {
        if (Time.time < next) return;
        next = Time.time + 0.25f;

        bool inRoom = NetManager.InRoom;
        string room = NetManager.IsPublicRoom ? "SERVER 1" : "ROOM " + NetManager.RoomCode;
        label.text = inRoom ? "LEAVE " + room : (NetManager.IsConnecting ? "CONNECTING..." : "JOIN " + room);
        status.text = NetManager.StatusText + "\nPLAYERS " + NetManager.PlayerCount + "/" + GameConfig.MaxPlayers;
        rend.sharedMaterial = TexGen.Flat(inRoom ? new Color(0.8f, 0.15f, 0.15f) : new Color(0.15f, 0.7f, 0.2f), 0.8f);
    }
}

public class RosterView : MonoBehaviour
{
    public TextMesh text;
    float next;

    void Update()
    {
        if (Time.time < next) return;
        next = Time.time + 0.5f;
        text.text = "ROOM  " + NetManager.RoomLabel + "\nPLAYERS ONLINE\n" + NetManager.RosterText();
    }
}

public class RoundBoardView : MonoBehaviour
{
    public TextMesh text;
    float next;

    void Update()
    {
        if (Time.time < next) return;
        next = Time.time + 0.5f;
        text.text = "ROOM  " + NetManager.RoomLabel + "     PLAYERS " + NetManager.PlayerCount + "/" + GameConfig.MaxPlayers + "\n\n" + GameManager.WatchText;
    }
}

public class StationView : MonoBehaviour
{
    public int index;
    public TextMesh text;
    public Renderer rend;
    public Color baseColor;
    float next;
    bool lastOn;

    void Update()
    {
        if (Time.time < next) return;
        next = Time.time + 0.3f;

        GameManager gm = GameManager.I;
        if (index == 3)
        {
            bool on = gm != null && gm.Volunteer;
            text.text = on ? "YOU ARE IN THE MONSTER QUEUE\nPRESS AGAIN TO EXIT" : "PRESS TO OPEN\nYOU PLAY THE MONSTER NEXT ROUND";
            if (on != lastOn || rend.sharedMaterial == null)
            {
                lastOn = on;
                rend.sharedMaterial = TexGen.Flat(on ? new Color(1f, 0.85f, 0.1f) : baseColor, 0.8f);
            }
            return;
        }

        int[] votes = gm != null ? gm.VoteCounts() : new int[3];
        int mine = gm != null ? gm.MyVote : -1;
        text.text = "PRESS TO VOTE\nVOTES " + votes[index] + (mine == index ? "   < YOURS" : "");
    }
}
