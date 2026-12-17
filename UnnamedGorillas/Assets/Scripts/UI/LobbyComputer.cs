using System.Text;
using UnityEngine;

public class LobbyComputer : MonoBehaviour
{
    public TextMesh screen;
    public Renderer swatch;

    static readonly string[] SectionNames = { "NAME", "COLOR", "MODE", "ROOM", "SETTINGS" };
    static readonly string[] ModeNames = { "ONE MONSTER", "TWO MONSTERS", "SHAPE SHIFTER" };
    static readonly Color[] Presets =
    {
        new Color(0.6f, 0.4f, 0.2f), new Color(0.9f, 0.2f, 0.2f), new Color(0.2f, 0.5f, 0.95f),
        new Color(0.2f, 0.8f, 0.3f), new Color(0.95f, 0.85f, 0.2f), new Color(0.7f, 0.3f, 0.9f),
        new Color(0.95f, 0.5f, 0.1f), new Color(0.95f, 0.95f, 0.95f), new Color(0.15f, 0.15f, 0.18f)
    };

    int section;
    int settingIndex;
    string nameBuffer;
    string codeBuffer = "";
    float nextRefresh;
    string flash = "";
    float flashUntil;

    void Start()
    {
        nameBuffer = SettingsStore.PlayerName;
        Refresh();
    }

    void Update()
    {
        if (Time.time < nextRefresh) return;
        nextRefresh = Time.time + 0.25f;
        Refresh();
    }

    public void OnKey(PressTarget key)
    {
        string k = key.id;

        if (k == "LEFT") { section = (section + SectionNames.Length - 1) % SectionNames.Length; Refresh(); return; }
        if (k == "RIGHT") { section = (section + 1) % SectionNames.Length; Refresh(); return; }

        switch (section)
        {
            case 0: NameKey(k); break;
            case 1: ColorKey(k); break;
            case 2: ModeKey(k); break;
            case 3: RoomKey(k); break;
            case 4: SettingsKey(k); break;
        }
        Refresh();
    }

    void NameKey(string k)
    {
        if (k == "DEL")
        {
            if (nameBuffer.Length > 0) nameBuffer = nameBuffer.Substring(0, nameBuffer.Length - 1);
        }
        else if (k == "ENTER")
        {
            if (nameBuffer.Trim().Length > 0)
            {
                SettingsStore.PlayerName = nameBuffer.Trim();
                if (NetManager.I) NetManager.I.PushLocalInfo();
                if (LocalPlayer.I) LocalPlayer.I.avatar.SetName(SettingsStore.PlayerName);
                Flash("NAME SAVED");
            }
        }
        else if (k == "SPACE")
        {
            if (nameBuffer.Length < 12) nameBuffer += " ";
        }
        else if (k.Length == 1 && nameBuffer.Length < 12)
        {
            nameBuffer += k;
        }
    }

    void ColorKey(string k)
    {
        Color c = SettingsStore.PlayerColor;
        bool changed = true;
        float step = 0.1f;

        if (k.Length == 1 && k[0] >= '1' && k[0] <= '9') c = Presets[k[0] - '1'];
        else if (k == "Q") c.r += step;
        else if (k == "A") c.r -= step;
        else if (k == "W") c.g += step;
        else if (k == "S") c.g -= step;
        else if (k == "E") c.b += step;
        else if (k == "D") c.b -= step;
        else changed = false;

        if (!changed) return;
        c = new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b));
        SettingsStore.PlayerColor = c;
        if (LocalPlayer.I) LocalPlayer.I.avatar.SetColor(c);
        if (NetManager.I) NetManager.I.PushLocalInfo();
    }

    // ROOM: type a code and press ENTER to join (or create) that private room. Up = make a new random room, Down = back to the public server.
    void RoomKey(string k)
    {
        if (k == "DEL")
        {
            if (codeBuffer.Length > 0) codeBuffer = codeBuffer.Substring(0, codeBuffer.Length - 1);
        }
        else if (k == "ENTER")
        {
            if (NetManager.I) NetManager.I.JoinCode(codeBuffer);
            Flash(codeBuffer.Length == 0 ? "JOINING PUBLIC SERVER" : "JOINING ROOM " + codeBuffer);
        }
        else if (k == "UP")
        {
            codeBuffer = NetManager.RandomCode();
            if (NetManager.I) NetManager.I.JoinCode(codeBuffer);
            Flash("NEW ROOM " + codeBuffer + "\nTELL FRIENDS THIS CODE");
        }
        else if (k == "DOWN")
        {
            codeBuffer = "";
            if (NetManager.I) NetManager.I.JoinCode("");
            Flash("JOINING PUBLIC SERVER");
        }
        else if (k.Length == 1 && char.IsLetterOrDigit(k[0]) && codeBuffer.Length < 8)
        {
            codeBuffer += k;
        }
    }

    void ModeKey(string k)
    {
        if (k == "4")
        {
            if (GameManager.I)
            {
                GameManager.I.SetVolunteer(!GameManager.I.Volunteer);
                Flash(GameManager.I.Volunteer ? "MONSTER QUEUE: ON" : "MONSTER QUEUE: OFF");
            }
            return;
        }
        if (k == "1" || k == "2" || k == "3")
        {
            int vote = k[0] - '1';
            if (GameManager.I) GameManager.I.SetVote(vote);
            Flash("VOTED " + ModeNames[vote]);
        }
    }

    void SettingsKey(string k)
    {
        if (k == "1" || k == "2" || k == "3" || k == "4") { settingIndex = k[0] - '1'; return; }

        int dir = k == "UP" ? 1 : (k == "DOWN" ? -1 : 0);
        if (dir == 0) return;

        if (settingIndex == 0) SettingsStore.MonsterVolume = Mathf.Clamp01(Mathf.Round((SettingsStore.MonsterVolume + dir * 0.1f) * 10f) / 10f);
        else if (settingIndex == 1) SettingsStore.TurnSpeed = Mathf.Clamp(SettingsStore.TurnSpeed + dir * 15f, 30f, 300f);
        else if (settingIndex == 2) SettingsStore.SmoothTurn = !SettingsStore.SmoothTurn;
        else
        {
            SettingsStore.GoreEnabled = !SettingsStore.GoreEnabled;
            if (!SettingsStore.GoreEnabled) Gore.Clear();
        }
    }

    void Flash(string message)
    {
        flash = message;
        flashUntil = Time.time + 2f;
    }

    void Refresh()
    {
        if (!screen) return;
        StringBuilder sb = new StringBuilder();

        for (int i = 0; i < SectionNames.Length; i++)
            sb.Append(i == section ? "[" + SectionNames[i] + "] " : SectionNames[i] + "  ");
        sb.Append("\n< > TO CHANGE SECTION\n\n");

        switch (section)
        {
            case 0:
                sb.Append("YOUR NAME\n> " + nameBuffer + "_\n\nTYPE WITH KEYBOARD\nDEL = ERASE   ENTER = SAVE\nSAVED: " + SettingsStore.PlayerName);
                break;
            case 1:
                Color c = SettingsStore.PlayerColor;
                sb.Append("COLOR   R " + Mathf.RoundToInt(c.r * 10) + "  G " + Mathf.RoundToInt(c.g * 10) + "  B " + Mathf.RoundToInt(c.b * 10));
                sb.Append("\n\nKEYS 1-9 = PRESET COLORS\nQ/A = RED +/-\nW/S = GREEN +/-\nE/D = BLUE +/-");
                break;
            case 2:
                int[] votes = GameManager.I ? GameManager.I.VoteCounts() : new int[3];
                int mine = GameManager.I ? GameManager.I.MyVote : -1;
                sb.Append("VOTE FOR NEXT GAMEMODE\n");
                for (int i = 0; i < 3; i++)
                    sb.Append((i + 1) + "  " + ModeNames[i] + "   VOTES " + votes[i] + (mine == i ? "  <" : "") + "\n");
                sb.Append("4  BE THE MONSTER   " + (GameManager.I != null && GameManager.I.Volunteer ? "ON  (PRESS 4 TO EXIT)" : "OFF (PRESS 4 TO OPEN)") + "\n");
                sb.Append("\nMORE MODES IN THE GAMEMODES ROOM");
                break;
            case 3:
                sb.Append("ROOM  " + NetManager.RoomLabel + "   " + NetManager.StatusText + "\n\nCODE > " + codeBuffer + "_\n\nTYPE A CODE, PRESS ENTER = JOIN\nDEL = ERASE\n^ = NEW PRIVATE ROOM\nv = BACK TO PUBLIC SERVER\n\nFRIENDS WITH THE SAME CODE\nJOIN THE SAME ROOM");
                break;
            default:
                sb.Append("SETTINGS   (1-4 SELECT, ^ v CHANGE)\n");
                sb.Append((settingIndex == 0 ? "> " : "  ") + "1 MONSTER VOLUME  " + Mathf.RoundToInt(SettingsStore.MonsterVolume * 100) + "%\n");
                sb.Append((settingIndex == 1 ? "> " : "  ") + "2 TURN SPEED      " + Mathf.RoundToInt(SettingsStore.TurnSpeed) + "\n");
                sb.Append((settingIndex == 2 ? "> " : "  ") + "3 TURN TYPE       " + (SettingsStore.SmoothTurn ? "SMOOTH" : "SNAP") + "\n");
                sb.Append((settingIndex == 3 ? "> " : "  ") + "4 BLOOD AND GORE  " + (SettingsStore.GoreEnabled ? "ON" : "OFF") + "\n");
                break;
        }

        if (Time.time < flashUntil) sb.Append("\n\n" + flash);
        screen.text = sb.ToString();
        if (swatch) swatch.sharedMaterial = TexGen.Flat(SettingsStore.PlayerColor, 0.8f);
    }
}
