using UnityEngine;

// Public entry points for blood and gore. Everything is procedural (no art files) and cheap enough
// for a standalone headset: pooled decals, one shared particle system, a handful of physics-free gibs.
// Turn it off with SettingsStore.GoreEnabled (lobby computer > SETTINGS > 4).
public static class Gore
{
    static GoreManager manager;

    static GoreManager Manager
    {
        get
        {
            if (manager == null)
            {
                GameObject go = new GameObject("Gore");
                Object.DontDestroyOnLoad(go);
                manager = go.AddComponent<GoreManager>();
            }
            return manager;
        }
    }

    public static bool Enabled => SettingsStore.GoreEnabled;

    // Builds textures / pools during the loading screen so the first kill does not hitch.
    public static void Prewarm()
    {
        if (Enabled) Manager.Warm();
    }

    // A survivor is torn apart: blood spray, chunks, splatter on nearby walls and a pool on the floor.
    public static void Kill(Vector3 position, Color fur)
    {
        if (Enabled) Manager.Kill(position, fur, false);
    }

    // Same, but it is YOU: also floods your screen with blood and buzzes the controllers.
    public static void LocalCaught(Vector3 position, Color fur)
    {
        if (Enabled) Manager.Kill(position, fur, true);
    }

    // Blood dripping from a monster's head / hands. Register the bones; unregister when it stops being one.
    public static void AddDripper(Transform t)
    {
        if (t != null) Manager.AddDripper(t);
    }

    public static void RemoveDripper(Transform t)
    {
        if (manager != null && t != null) manager.RemoveDripper(t);
    }

    // Wipes decals, gibs and particles (round change / back to lobby / gore switched off).
    public static void Clear()
    {
        if (manager != null) manager.Clear();
    }
}
