#if !PHOTON_UNITY_NETWORKING
using UnityEngine;

public class NetManager : MonoBehaviour
{
    public static NetManager I;
    public static string StatusText = "MULTIPLAYER NOT INSTALLED";
    public static bool IsConnecting = false;
    public static bool InRoom => false;
    public static int PlayerCount => 0;
    public bool ConnectedToMaster => false;
    public bool Settled => true;

    public static string RoomCode = GameConfig.RoomName;
    public static bool IsPublicRoom => true;
    public static string RoomLabel => RoomCode;
    public static string RandomCode() { return "ABCDE"; }
    public void JoinCode(string raw) { StatusText = "MULTIPLAYER NOT INSTALLED"; }

    public static string RosterText() { return "MULTIPLAYER FILES\nARE NOT INSTALLED"; }
    void Awake() { I = this; }
    public void Connect() { }
    public void ToggleServer() { StatusText = "MULTIPLAYER NOT INSTALLED"; }
    public void PushLocalInfo() { }
}

public class GameManager : MonoBehaviour
{
    public static GameManager I;
    public static string WatchText = "OFFLINE\nMULTIPLAYER FILES\nARE MISSING";
    public int MyVote { get; private set; } = -1;
    public bool RoundActive => false;
    public bool Volunteer { get; private set; }
    public void SetVolunteer(bool on) { Volunteer = on; }

    LobbyInfo lobby;

    void Awake() { I = this; }

    public void Init(LobbyInfo l)
    {
        lobby = l;
        lobby.root.SetActive(true);
        RenderSettings.fog = false;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = lobby.ambient;
        if (Camera.main) Camera.main.backgroundColor = new Color(0.1f, 0.1f, 0.12f);
        LocalPlayer.I.Teleport(lobby.spawn, lobby.spawnYaw);
        LocalPlayer.I.move.locked = false;
    }

    public void SetVote(int mode) { MyVote = mode; }
    public int[] VoteCounts() { int[] c = new int[3]; if (MyVote >= 0) c[MyVote]++; return c; }
}
#endif
