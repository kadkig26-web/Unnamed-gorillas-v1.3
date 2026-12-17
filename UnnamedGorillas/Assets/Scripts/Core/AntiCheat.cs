using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;

// Client-side integrity checks. Every check records WHAT it found (name + detail) so the loading
// screen can tell the player exactly which cheat / mod / tool tripped it.
//
// Codes:  AC1 root   AC2 blocked app   AC3 injected library   AC4 repackaged   AC5 debuggable
//         AC6 bad signature   AC7 ADB over TCP (port 5555)   AC8 Frida   AC9 debugger attached
public static class AntiCheat
{
    public const string ExpectedPackage = "com.unnamedgorillas.fangame";
    public const string ExpectedSignatureSha256 = "";

    // Set to false only while you are testing on your own headset with wireless ADB turned on.
    public static readonly bool BlockAdbOverTcp = true;
    public const int AdbTcpPort = 5555;
    public const int FridaPort = 27042;
    public const int FridaAltPort = 27043;

    public sealed class Detection
    {
        public string Code;
        public string Name;
        public string Detail;
    }

    static readonly object gate = new object();
    static readonly List<Detection> found = new List<Detection>();
    static volatile bool blocked;
    static int probesPending;

    public static bool Blocked => blocked;
    public static bool ProbesDone => Volatile.Read(ref probesPending) == 0;

    public static string Code
    {
        get { lock (gate) return found.Count > 0 ? found[0].Code : ""; }
    }

    public static string FirstName
    {
        get { lock (gate) return found.Count > 0 ? found[0].Name : ""; }
    }

    static readonly Dictionary<string, string> PackageNames = new Dictionary<string, string>
    {
        { "io.github.sds100.keymapper", "Key Mapper" },
        { "com.topjohnwu.magisk", "Magisk" },
        { "io.github.vvb2060.magisk", "Magisk (Alpha)" },
        { "io.github.huskydg.magisk", "Magisk (Delta)" },
        { "me.weishu.kernelsu", "KernelSU" },
        { "me.bmax.apatch", "APatch" },
        { "org.lsposed.manager", "LSPosed" },
        { "de.robv.android.xposed.installer", "Xposed Installer" },
        { "moe.shizuku.privileged.api", "Shizuku" },
        { "com.saurik.substrate", "Cydia Substrate" },
        { "eu.chainfire.supersu", "SuperSU" },
        { "com.koushikdutta.superuser", "Superuser" },
        { "com.noshufou.android.su", "Superuser" },
        { "com.thirdparty.superuser", "Superuser" },
        { "com.devadvance.rootcloak", "RootCloak" },
        { "com.chelpus.lackypatch", "Lucky Patcher" },
        { "com.dimonvideo.luckypatch", "Lucky Patcher" }
    };

    // Kept public so the manifest <queries> list can be kept in sync with it.
    public static readonly string[] BlockedPackages = new List<string>(PackageNames.Keys).ToArray();

    // token (lower case, matched inside /proc/self/maps paths)  ->  name shown to the player
    static readonly string[][] LibraryNames =
    {
        new[] { "frida", "Frida" },
        new[] { "gum-js", "Frida" },
        new[] { "gadget", "Frida Gadget" },
        new[] { "lsposed", "LSPosed" },
        new[] { "edxposed", "EdXposed" },
        new[] { "xposed", "Xposed" },
        new[] { "substrate", "Cydia Substrate" },
        new[] { "zygisk", "Zygisk module" },
        new[] { "riru", "Riru module" },
        new[] { "magisk", "Magisk" },
        new[] { "keymapper", "Key Mapper" },
        new[] { "libmod", "Mod library" },
        new[] { "modmenu", "Mod menu" },
        new[] { "singularity", "Mod menu (singularity)" },
        new[] { "ocular", "Mod menu (ocular)" },
        new[] { "migraine", "Mod menu (migraine)" },
        new[] { "libhook", "Hooking library" },
        new[] { "libinject", "Injected library" }
    };

    static readonly string[] RootFiles =
    {
        "/system/bin/su", "/system/xbin/su", "/sbin/su", "/su/bin/su", "/system/sd/xbin/su", "/system/bin/failsafe/su",
        "/data/local/su", "/data/local/xbin/su", "/data/local/bin/su", "/system/app/Superuser.apk",
        "/data/adb/magisk", "/sbin/.magisk", "/data/adb/ksu", "/system/bin/.ext/.su"
    };

    // Frida server / gadget files that are dropped in /data/local/tmp.
    const string TmpDir = "/data/local/tmp";
    static readonly string[] FridaFileNames =
    {
        "frida-server", "frida", "re.frida.server", "frida-gadget.so", "libfrida-gadget.so", "frida-agent.so",
        "frida-agent-64.so", "frida-agent-32.so", "frida-inject", "frida-helper-64", "frida-helper-32",
        "fridaserver", "hluda-server", "frida-server-arm64", "frida-server-android-arm64"
    };
    static readonly string[] FridaNameTokens = { "frida", "hluda", "gum-js", "re.frida" };

    static void Add(string code, string name, string detail)
    {
        lock (gate)
        {
            for (int i = 0; i < found.Count; i++)
                if (found[i].Code == code && found[i].Name == name) return;
            if (found.Count >= 12) return;
            found.Add(new Detection { Code = code, Name = name, Detail = detail ?? "" });
            blocked = true;
        }
        Debug.LogWarning("Integrity check failed: " + code + " " + name + " " + detail);
    }

    public static Detection[] Snapshot()
    {
        lock (gate) return found.ToArray();
    }

    // Text for the loading screen: one wrapped line per detection.
    public static string Report(int maxItems = 6)
    {
        Detection[] all = Snapshot();
        StringBuilder sb = new StringBuilder();
        int shown = Mathf.Min(all.Length, maxItems);
        for (int i = 0; i < shown; i++)
        {
            sb.Append("- ").Append(all[i].Name.ToUpperInvariant());
            if (all[i].Detail.Length > 0) sb.Append("  (").Append(all[i].Detail).Append(")");
            sb.Append('\n');
        }
        if (all.Length > shown) sb.Append("+ ").Append(all.Length - shown).Append(" MORE\n");

        sb.Append("\nCODES:");
        foreach (Detection d in all) sb.Append(' ').Append(d.Code);
        return sb.ToString();
    }

    // Short text for the wrist watch.
    public static string WatchText()
    {
        Detection[] all = Snapshot();
        if (all.Length == 0) return "";
        string more = all.Length > 1 ? "\n+" + (all.Length - 1) + " MORE" : "";
        return "CHEAT DETECTED\n" + all[0].Name.ToUpperInvariant() + more + "\nCODE " + all[0].Code;
    }

    static void Step(Action check)
    {
        try { check(); }
        catch (Exception e) { Debug.LogWarning("Integrity check error: " + e.Message); }
    }

    public static void Run()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        Step(CheckRoot);
        Step(CheckPackages);
        Step(CheckAccessibility);
        Step(CheckLoadedLibraries);
        Step(CheckRepack);
        Step(CheckFridaFiles);
        Step(CheckFridaThreads);
        Step(CheckTracer);
        Step(CheckAdbProperty);
        StartPortProbes();
#endif
    }

    public static void Recheck()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        Step(CheckRoot);
        Step(CheckAccessibility);
        Step(CheckLoadedLibraries);
        Step(CheckFridaFiles);
        Step(CheckFridaThreads);
        Step(CheckTracer);
        Step(CheckAdbProperty);
        StartPortProbes();
#endif
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    static AndroidJavaObject Activity()
    {
        using (AndroidJavaClass unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            return unity.GetStatic<AndroidJavaObject>("currentActivity");
    }

    // ---------- AC1 root ----------

    static void CheckRoot()
    {
        foreach (string path in RootFiles)
        {
            if (!File.Exists(path) && !Directory.Exists(path)) continue;
            string lower = path.ToLowerInvariant();
            string name = lower.Contains("magisk") ? "Magisk root"
                        : lower.Contains("ksu") ? "KernelSU root"
                        : lower.Contains("superuser") ? "Superuser app"
                        : "Root (su binary)";
            Add("AC1", name, path);
        }

        using (AndroidJavaClass build = new AndroidJavaClass("android.os.Build"))
        {
            string tags = build.GetStatic<string>("TAGS") ?? "";
            if (tags.Contains("test-keys")) Add("AC1", "Custom ROM (test-keys build)", "");
        }
    }

    // ---------- AC2 blocked apps ----------

    static void CheckPackages()
    {
        using (AndroidJavaObject activity = Activity())
        using (AndroidJavaObject pm = activity.Call<AndroidJavaObject>("getPackageManager"))
        {
            foreach (KeyValuePair<string, string> entry in PackageNames)
            {
                try
                {
                    using (AndroidJavaObject info = pm.Call<AndroidJavaObject>("getPackageInfo", entry.Key, 0))
                        if (info != null) Add("AC2", entry.Value, entry.Key);
                }
                catch (AndroidJavaException) { }
            }
        }
    }

    static void CheckAccessibility()
    {
        try
        {
            using (AndroidJavaObject activity = Activity())
            using (AndroidJavaClass secure = new AndroidJavaClass("android.provider.Settings$Secure"))
            using (AndroidJavaObject resolver = activity.Call<AndroidJavaObject>("getContentResolver"))
            {
                string services = secure.CallStatic<string>("getString", resolver, "enabled_accessibility_services") ?? "";
                string lowered = services.ToLowerInvariant();
                if (lowered.Contains("keymapper") || lowered.Contains("sds100"))
                    Add("AC2", "Key Mapper (accessibility service on)", "");
            }
        }
        catch (AndroidJavaException) { }
    }

    // ---------- AC3 injected libraries ----------

    static void CheckLoadedLibraries()
    {
        string package = Application.identifier;
        foreach (string line in File.ReadLines("/proc/self/maps"))
        {
            int slash = line.IndexOf('/');
            if (slash < 0) continue;
            string raw = line.Substring(slash);
            string path = raw.ToLowerInvariant();
            if (!path.Contains(".so") && !path.Contains(".dex") && !path.Contains(".jar")) continue;

            string file = Path.GetFileName(raw);
            bool matched = false;

            foreach (string[] entry in LibraryNames)
            {
                if (!path.Contains(entry[0])) continue;
                bool isFrida = entry[1] == "Frida" || entry[1] == "Frida Gadget";
                Add(isFrida ? "AC8" : "AC3", entry[1], file);
                matched = true;
                break;
            }
            if (matched) continue;

            if (path.Contains(".so") &&
                (path.StartsWith("/data/local/tmp") || path.StartsWith("/sdcard") || path.StartsWith("/storage/") ||
                 path.StartsWith("/mnt/") || path.StartsWith("/data/data/" + package) || path.StartsWith("/data/user/0/" + package)))
            {
                Add("AC3", "Injected library from an unsafe folder", file);
            }
        }
    }

    // ---------- AC4 / AC5 / AC6 repack ----------

    static void CheckRepack()
    {
        if (Application.identifier != ExpectedPackage) Add("AC4", "Repackaged / modified APK", Application.identifier);

        using (AndroidJavaObject activity = Activity())
        using (AndroidJavaObject appInfo = activity.Call<AndroidJavaObject>("getApplicationInfo"))
        {
            int flags = appInfo.Get<int>("flags");
            if (!Debug.isDebugBuild && (flags & 2) != 0) Add("AC5", "Debuggable APK", "");
        }

        if (ExpectedSignatureSha256.Length > 0)
        {
            string signature = ReadSignature();
            if (signature.Length > 0 && !string.Equals(signature, ExpectedSignatureSha256, StringComparison.OrdinalIgnoreCase))
                Add("AC6", "APK signature does not match", "");
        }
    }

    static string ReadSignature()
    {
        try
        {
            using (AndroidJavaObject activity = Activity())
            using (AndroidJavaObject pm = activity.Call<AndroidJavaObject>("getPackageManager"))
            using (AndroidJavaObject info = pm.Call<AndroidJavaObject>("getPackageInfo", Application.identifier, 64))
            {
                AndroidJavaObject[] signatures = info.Get<AndroidJavaObject[]>("signatures");
                if (signatures == null || signatures.Length == 0) return "";
                byte[] bytes = signatures[0].Call<byte[]>("toByteArray");
                using (System.Security.Cryptography.SHA256 sha = System.Security.Cryptography.SHA256.Create())
                    return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "");
            }
        }
        catch (Exception) { return ""; }
    }

    // ---------- AC8 Frida ----------

    // Frida server / gadget dropped in /data/local/tmp. Most devices do not let apps LIST that folder,
    // so this also probes the well known file names directly. The port, thread and memory checks
    // below are the reliable ones; this is an extra layer.
    static void CheckFridaFiles()
    {
        try
        {
            foreach (string entry in Directory.GetFileSystemEntries(TmpDir))
            {
                string name = Path.GetFileName(entry);
                string lower = name.ToLowerInvariant();
                foreach (string token in FridaNameTokens)
                    if (lower.Contains(token)) { Add("AC8", "Frida server files", TmpDir + "/" + name); break; }
            }
        }
        catch (Exception) { }

        foreach (string name in FridaFileNames)
        {
            string path = TmpDir + "/" + name;
            if (File.Exists(path) || Directory.Exists(path)) Add("AC8", "Frida server files", path);
        }
    }

    // A Frida agent running inside this process starts threads with very recognisable names.
    static void CheckFridaThreads()
    {
        foreach (string dir in Directory.GetDirectories("/proc/self/task"))
        {
            string comm;
            try { comm = File.ReadAllText(dir + "/comm").Trim().ToLowerInvariant(); }
            catch (Exception) { continue; }

            if (comm.Contains("frida") || comm == "gum-js-loop" || comm == "pool-frida")
            {
                Add("AC8", "Frida agent running in the game", comm);
                return;
            }
        }
    }

    // Something is attached with ptrace (debugger, Frida attach, gdb).
    static void CheckTracer()
    {
        if (Debug.isDebugBuild) return;
        foreach (string line in File.ReadLines("/proc/self/status"))
        {
            if (!line.StartsWith("TracerPid:")) continue;
            string value = line.Substring(10).Trim();
            if (value != "0" && value.Length > 0) Add("AC9", "Debugger / tracer attached", "pid " + value);
            return;
        }
    }

    // ---------- AC7 ADB over TCP (port 5555) ----------

    // adbd was switched to TCP with `adb tcpip 5555` (or the persist property is set).
    static void CheckAdbProperty()
    {
        if (!BlockAdbOverTcp) return;
        try
        {
            using (AndroidJavaClass props = new AndroidJavaClass("android.os.SystemProperties"))
            {
                string running = props.CallStatic<string>("get", "service.adb.tcp.port", "") ?? "";
                string saved = props.CallStatic<string>("get", "persist.adb.tcp.port", "") ?? "";
                if (running == AdbTcpPort.ToString() || saved == AdbTcpPort.ToString())
                    Add("AC7", "ADB over TCP enabled", "port " + AdbTcpPort + " (adb tcpip)");
            }
        }
        catch (Exception) { }
    }

    // Connecting to our own loopback is the check that works even when system properties are hidden.
    // It runs on dedicated background threads (not the thread pool: the connect callbacks need pool
    // threads, so blocking pool threads here would starve them) so a slow connect can never hitch the headset.
    static void StartPortProbes()
    {
        Interlocked.Add(ref probesPending, 2);

        RunProbe(() =>
        {
            if (BlockAdbOverTcp && PortOpen(AdbTcpPort, 400))
                Add("AC7", "ADB over TCP", "port " + AdbTcpPort + " is open");
        });

        RunProbe(() =>
        {
            if (PortOpen(FridaPort, 300) || PortOpen(FridaAltPort, 300))
                Add("AC8", "Frida server", "port " + FridaPort + " is open");
        });
    }

    static void RunProbe(Action probe)
    {
        Thread thread = new Thread(() =>
        {
            try { probe(); }
            catch (Exception) { }
            finally { Interlocked.Decrement(ref probesPending); }
        });
        thread.IsBackground = true;
        thread.Start();
    }

    static bool PortOpen(int port, int timeoutMs)
    {
        try
        {
            using (TcpClient client = new TcpClient(AddressFamily.InterNetwork))
            {
                IAsyncResult result = client.BeginConnect(IPAddress.Loopback, port, null, null);
                if (!result.AsyncWaitHandle.WaitOne(timeoutMs)) return false;
                client.EndConnect(result);
                return client.Connected;
            }
        }
        catch (Exception) { return false; }
    }
#endif
}

public class RemoteValidator
{
    const float MaxSpeed = 16f;
    const float MaxReach = 1.9f;
    const float MaxHeight = 45f;

    Vector3 lastHead;
    float lastTime;
    bool hasLast;
    int speedStrikes, reachStrikes;
    float cooldownUntil;
    float[] teleports = new float[8];
    int teleportIndex;

    public int Feed(Vector3 head, Vector3 left, Vector3 right, float now)
    {
        if (!hasLast)
        {
            hasLast = true;
            lastHead = head;
            lastTime = now;
            return 0;
        }

        float dt = now - lastTime;
        if (dt < 0.05f) return 0;

        float distance = Vector3.Distance(lastHead, head);
        lastHead = head;
        lastTime = now;

        if (now < cooldownUntil) return 0;

        if (distance > 8f && dt < 0.5f)
        {
            teleports[teleportIndex] = now;
            teleportIndex = (teleportIndex + 1) % teleports.Length;
            int recent = 0;
            for (int i = 0; i < teleports.Length; i++) if (now - teleports[i] < 30f) recent++;
            speedStrikes = 0;
            if (recent >= 6) return Flag(now, 4);
            return 0;
        }

        speedStrikes = distance / dt > MaxSpeed ? speedStrikes + 1 : Mathf.Max(0, speedStrikes - 1);
        if (speedStrikes >= 8) return Flag(now, 1);

        bool longArms = Vector3.Distance(head, left) > MaxReach || Vector3.Distance(head, right) > MaxReach;
        reachStrikes = longArms ? reachStrikes + 1 : Mathf.Max(0, reachStrikes - 1);
        if (reachStrikes >= 12) return Flag(now, 2);

        if (head.y > MaxHeight) return Flag(now, 3);
        return 0;
    }

    int Flag(float now, int code)
    {
        cooldownUntil = now + 10f;
        speedStrikes = 0;
        reachStrikes = 0;
        return code;
    }
}
