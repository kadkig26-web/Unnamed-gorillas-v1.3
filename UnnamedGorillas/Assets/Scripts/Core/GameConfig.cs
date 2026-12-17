using UnityEngine;

public static class GameConfig
{
    public const string GameName = "Unnamed Gorillas";
    public const string GameVersion = "1.1";
    public const string PunAppId = "76d8cc14-82e9-4aaf-ac92-22e16c70b2e8";
    public const string VoiceAppId = "bd3bce44-1e1f-4f2c-bc51-0fa2862ca40f";
    public const int MaxPlayers = 10;
    public const string RoomName = "Server1";
    public const float RoundLength = 180f;
    public const float PreRoundTime = 8f;
    public const float ResultTime = 6f;
}

public enum GameMode { OneMonster = 0, TwoMonsters = 1, ShapeShifter = 2 }
public enum MapId { Backrooms = 0, School = 1, Caves = 2, Factory = 3 }
public enum Team { Survivor = 0, Monster = 1, Spectator = 2 }

public static class SettingsStore
{
    public static float MonsterVolume { get => Get("monsterVolume", 1f); set => Set("monsterVolume", value); }
    public static float TurnSpeed { get => Get("turnSpeed", 120f); set => Set("turnSpeed", value); }
    public static bool SmoothTurn { get => PlayerPrefs.GetInt("smoothTurn", 0) == 1; set { PlayerPrefs.SetInt("smoothTurn", value ? 1 : 0); PlayerPrefs.Save(); } }
    public static bool GoreEnabled { get => PlayerPrefs.GetInt("gore", 1) == 1; set { PlayerPrefs.SetInt("gore", value ? 1 : 0); PlayerPrefs.Save(); } }
    public static string PlayerName
    {
        get
        {
            if (!PlayerPrefs.HasKey("playerName")) PlayerPrefs.SetString("playerName", "GORILLA" + Random.Range(1000, 9999));
            return PlayerPrefs.GetString("playerName");
        }
        set { PlayerPrefs.SetString("playerName", value); PlayerPrefs.Save(); }
    }
    public static Color PlayerColor
    {
        get => new Color(Get("colR", 0.6f), Get("colG", 0.4f), Get("colB", 0.2f));
        set { Set("colR", value.r); Set("colG", value.g); Set("colB", value.b); }
    }
    static float Get(string k, float d) => PlayerPrefs.GetFloat(k, d);
    static void Set(string k, float v) { PlayerPrefs.SetFloat(k, v); PlayerPrefs.Save(); }
}
