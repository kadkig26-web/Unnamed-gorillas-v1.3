#if PHOTON_UNITY_NETWORKING
using ExitGames.Client.Photon;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;
using UnityEngine.XR;
using Hashtable = ExitGames.Client.Photon.Hashtable;

public enum RState { Waiting = 0, PreRound = 1, Playing = 2, Result = 3 }

public class GameManager : MonoBehaviourPunCallbacks, IOnEventCallback
{
    public static GameManager I;
    public static string WatchText = "";
    public const byte TagEvent = 1;

    static readonly string[] ModeNames = { "ONE MONSTER", "TWO MONSTERS", "SHAPE SHIFTER" };

    LobbyInfo lobby;
    MapData currentMap;
    bool inMap;
    int appliedRound = -1;
    float waitTimer;
    int lastMap = -1;
    float nextTag;
    string resultMessage = "";
    int localVote = -1;
    bool localVolunteer;
    readonly Collider[] buffer = new Collider[16];
    readonly System.Collections.Generic.Dictionary<int, int> strikes = new System.Collections.Generic.Dictionary<int, int>();
    readonly System.Collections.Generic.Dictionary<int, System.Collections.Generic.HashSet<int>> reporters = new System.Collections.Generic.Dictionary<int, System.Collections.Generic.HashSet<int>>();
    const byte FlagEvent = 2;

    public int MyVote => localVote;

    // BE THE MONSTER: open it on the pad in the gamemodes area to go into the monster queue, press it again to exit.
    public bool Volunteer => PhotonNetwork.InRoom ? PlayerInt(PhotonNetwork.LocalPlayer, "vol", 0) == 1 : localVolunteer;

    public void SetVolunteer(bool on)
    {
        localVolunteer = on;
        if (PhotonNetwork.InRoom)
            PhotonNetwork.LocalPlayer.SetCustomProperties(new Hashtable { { "vol", on ? 1 : 0 } });
    }
    public bool RoundActive => PhotonNetwork.InRoom && State != RState.Waiting;

    public RState State => (RState)RoomInt("st", 0);
    public static GameMode Mode => (GameMode)RoomInt("mode", 0);

    void Awake()
    {
        I = this;
    }

    public void Init(LobbyInfo l)
    {
        lobby = l;
        EnterLobby();
    }

    // ---------- property helpers ----------

    static int RoomInt(string key, int fallback)
    {
        if (!PhotonNetwork.InRoom) return fallback;
        return PhotonNetwork.CurrentRoom.CustomProperties.TryGetValue(key, out object v) && v is int i ? i : fallback;
    }

    static double RoomDouble(string key, double fallback)
    {
        if (!PhotonNetwork.InRoom) return fallback;
        return PhotonNetwork.CurrentRoom.CustomProperties.TryGetValue(key, out object v) && v is double d ? d : fallback;
    }

    public static Team TeamOf(Player p)
    {
        if (p == null) return Team.Spectator;
        return p.CustomProperties.TryGetValue("team", out object v) && v is int i ? (Team)i : Team.Spectator;
    }

    static int PlayerInt(Player p, string key, int fallback)
    {
        return p != null && p.CustomProperties.TryGetValue(key, out object v) && v is int i ? i : fallback;
    }

    // ---------- voting ----------

    public void SetVote(int mode)
    {
        localVote = mode;
        if (PhotonNetwork.InRoom)
            PhotonNetwork.LocalPlayer.SetCustomProperties(new Hashtable { { "vote", mode } });
    }

    public int[] VoteCounts()
    {
        int[] counts = new int[3];
        if (!PhotonNetwork.InRoom)
        {
            if (localVote >= 0) counts[localVote]++;
            return counts;
        }
        foreach (Player p in PhotonNetwork.PlayerList)
        {
            int v = PlayerInt(p, "vote", -1);
            if (v >= 0 && v < 3) counts[v]++;
        }
        return counts;
    }

    // ---------- main loop ----------

    void Update()
    {
        if (lobby == null || LocalPlayer.I == null) return;

        // In the hub a volunteer looks like a monster so everybody can see who is in the queue.
        if (!inMap) LocalPlayer.I.avatar.SetMonster(Volunteer && State == RState.Waiting);

        if (!PhotonNetwork.InRoom)
        {
            if (inMap) EnterLobby();
            WatchText = "NOT IN A SERVER\nPRESS THE WALL\nBUTTON TO JOIN";
            return;
        }

        if (PhotonNetwork.IsMasterClient) MasterTick();
        ClientSync();
        TagCheck();
        UpdateWatch();
    }

    void MasterTick()
    {
        RState st = State;
        double now = PhotonNetwork.Time;
        double end = RoomDouble("end", 0);
        int players = PhotonNetwork.CurrentRoom.PlayerCount;

        switch (st)
        {
            case RState.Waiting:
                if (players >= 2)
                {
                    waitTimer += Time.deltaTime;
                    if (waitTimer >= 6f) { waitTimer = 0f; StartRound(); }
                }
                else waitTimer = 0f;
                break;

            case RState.PreRound:
                if (now >= end)
                    SetRoom(new Hashtable { { "st", (int)RState.Playing }, { "end", now + GameConfig.RoundLength } });
                break;

            case RState.Playing:
                int survivors = CountTeam(Team.Survivor);
                int monsters = CountTeam(Team.Monster);
                if (survivors == 0) EndRound(2);
                else if (monsters == 0 || players < 2) EndRound(0);
                else if (now >= end) EndRound(1);
                break;

            case RState.Result:
                if (now >= end) SetRoom(new Hashtable { { "st", (int)RState.Waiting } });
                break;
        }
    }

    static void SetRoom(Hashtable props)
    {
        PhotonNetwork.CurrentRoom.SetCustomProperties(props);
    }

    static int CountTeam(Team team)
    {
        int n = 0;
        foreach (Player p in PhotonNetwork.PlayerList)
            if (TeamOf(p) == team) n++;
        return n;
    }

    void StartRound()
    {
        Player[] players = PhotonNetwork.PlayerList;

        int[] votes = VoteCounts();
        int best = 0, bestVotes = -1;
        for (int i = 0; i < 3; i++)
        {
            if (votes[i] > bestVotes || (votes[i] == bestVotes && Random.value < 0.5f)) { best = i; bestVotes = votes[i]; }
        }
        if (bestVotes <= 0) best = Random.Range(0, 3);

        int map;
        do { map = Random.Range(0, 4); } while (map == lastMap);
        lastMap = map;

        int round = RoomInt("round", 0) + 1;
        int monsterCount = (GameMode)best == GameMode.TwoMonsters && players.Length >= 4 ? 2 : 1;

        int[] order = new int[players.Length];
        for (int i = 0; i < order.Length; i++) order[i] = i;
        for (int i = order.Length - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            int tmp = order[i]; order[i] = order[j]; order[j] = tmp;
        }

        // players who opened BE THE MONSTER go first, so they get the monster role(s) before anyone else
        System.Collections.Generic.List<int> sorted = new System.Collections.Generic.List<int>();
        for (int i = 0; i < order.Length; i++) if (PlayerInt(players[order[i]], "vol", 0) == 1) sorted.Add(order[i]);
        for (int i = 0; i < order.Length; i++) if (PlayerInt(players[order[i]], "vol", 0) != 1) sorted.Add(order[i]);
        order = sorted.ToArray();

        for (int i = 0; i < order.Length; i++)
        {
            Team t = i < monsterCount ? Team.Monster : Team.Survivor;
            players[order[i]].SetCustomProperties(new Hashtable { { "team", (int)t }, { "tr", round }, { "rev", 0.0 } });
        }

        SetRoom(new Hashtable
        {
            { "mode", best }, { "map", map }, { "seed", Random.Range(1, int.MaxValue) }, { "round", round },
            { "win", 0 }, { "st", (int)RState.PreRound }, { "end", PhotonNetwork.Time + GameConfig.PreRoundTime }
        });
    }

    void EndRound(int winner)
    {
        SetRoom(new Hashtable { { "win", winner }, { "st", (int)RState.Result }, { "end", PhotonNetwork.Time + GameConfig.ResultTime } });
    }

    // ---------- client side ----------

    void ClientSync()
    {
        RState st = State;
        int round = RoomInt("round", 0);
        Player me = PhotonNetwork.LocalPlayer;
        Team myTeam = TeamOf(me);
        bool inThisRound = PlayerInt(me, "tr", -1) == round && myTeam != Team.Spectator;

        if (st == RState.Waiting)
        {
            if (inMap) EnterLobby();
            return;
        }

        if (st == RState.PreRound && appliedRound != round)
        {
            if (inThisRound) EnterMap(round, myTeam);
            else appliedRound = round;
        }

        if (!inMap) return;

        if (st == RState.Playing) LocalPlayer.I.move.locked = false;

        if (st == RState.Playing && LocalPlayer.I.team == Team.Survivor && myTeam != Team.Survivor)
            Gore.LocalCaught(LocalPlayer.I.head.position, SettingsStore.PlayerColor);

        if (myTeam == Team.Spectator && st == RState.Playing)
        {
            resultMessage = "YOU WERE CAUGHT";
            EnterLobby();
            return;
        }

        bool showMonster = myTeam == Team.Monster;
        if (LocalPlayer.I.team != myTeam) LocalPlayer.I.SetTeam(myTeam, showMonster);
    }

    void EnterMap(int round, Team team)
    {
        Gore.Clear();
        if (currentMap != null) Destroy(currentMap.root);

        currentMap = MapBuilder.Build((MapId)RoomInt("map", 0), RoomInt("seed", 1));
        MapBuilder.Apply(currentMap);
        lobby.root.SetActive(false);

        var spawns = team == Team.Monster ? currentMap.monsterSpawns : currentMap.survivorSpawns;
        int index = Mathf.Abs(PhotonNetwork.LocalPlayer.ActorNumber + round) % spawns.Count;
        LocalPlayer.I.Teleport(MapBuilder.MapOrigin + spawns[index], currentMap.spawnYaw);
        LocalPlayer.I.move.locked = team == Team.Monster;
        LocalPlayer.I.SetTeam(team, team == Team.Monster);

        inMap = true;
        appliedRound = round;
        resultMessage = "";
    }

    void EnterLobby()
    {
        Gore.Clear();
        if (currentMap != null)
        {
            Destroy(currentMap.root);
            currentMap = null;
        }
        lobby.root.SetActive(true);

        RenderSettings.fog = false;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = lobby.ambient;
        if (Camera.main) Camera.main.backgroundColor = new Color(0.1f, 0.1f, 0.12f);

        LocalPlayer.I.Teleport(lobby.spawn, lobby.spawnYaw);
        LocalPlayer.I.move.locked = false;
        LocalPlayer.I.SetTeam(Team.Spectator, false);
        inMap = false;
    }

    // ---------- tagging ----------

    void TagCheck()
    {
        if (!inMap || State != RState.Playing || LocalPlayer.I.team != Team.Monster || Time.time < nextTag) return;

        Transform[] hands = { LocalPlayer.I.leftHand, LocalPlayer.I.rightHand };
        for (int h = 0; h < hands.Length; h++)
        {
            int count = Physics.OverlapSphereNonAlloc(hands[h].position, 0.16f, buffer, 1 << LocalPlayer.BodyLayer, QueryTriggerInteraction.Collide);
            for (int i = 0; i < count; i++)
            {
                NetPlayer np = buffer[i].GetComponentInParent<NetPlayer>();
                if (np == null || np.photonView.IsMine || np.Team != Team.Survivor) continue;

                nextTag = Time.time + 0.4f;
                SendTag(np.photonView.OwnerActorNr);
                InputDevice device = InputDevices.GetDeviceAtXRNode(h == 0 ? XRNode.LeftHand : XRNode.RightHand);
                if (device.isValid) device.SendHapticImpulse(0, 0.8f, 0.15f);
                return;
            }
        }
    }

    void SendTag(int victimActor)
    {
        if (PhotonNetwork.IsMasterClient)
        {
            HandleTag(PhotonNetwork.LocalPlayer.ActorNumber, victimActor);
            return;
        }
        PhotonNetwork.RaiseEvent(TagEvent, victimActor, new RaiseEventOptions { Receivers = ReceiverGroup.MasterClient }, SendOptions.SendReliable);
    }

    public void OnEvent(EventData photonEvent)
    {
        if (!PhotonNetwork.IsMasterClient) return;
        if (photonEvent.Code == TagEvent) HandleTag(photonEvent.Sender, (int)photonEvent.CustomData);
        else if (photonEvent.Code == FlagEvent && photonEvent.CustomData is int[] data && data.Length == 2) AddStrike(data[0], photonEvent.Sender);
    }

    public static void ReportOffender(Player offender, int code)
    {
        if (offender == null || offender.IsLocal || !PhotonNetwork.InRoom) return;
        if (PhotonNetwork.IsMasterClient)
        {
            if (I != null) I.AddStrike(offender.ActorNumber, PhotonNetwork.LocalPlayer.ActorNumber);
            return;
        }
        PhotonNetwork.RaiseEvent(FlagEvent, new int[] { offender.ActorNumber, code }, new RaiseEventOptions { Receivers = ReceiverGroup.MasterClient }, SendOptions.SendReliable);
    }

    void AddStrike(int offenderActor, int reporterActor)
    {
        if (offenderActor == reporterActor) return;
        strikes[offenderActor] = (strikes.TryGetValue(offenderActor, out int n) ? n : 0) + 1;
        if (!reporters.TryGetValue(offenderActor, out var set)) reporters[offenderActor] = set = new System.Collections.Generic.HashSet<int>();
        set.Add(reporterActor);

        int others = PhotonNetwork.CurrentRoom.PlayerCount - 1;
        bool enough = strikes[offenderActor] >= 3 || (others >= 3 && set.Count >= 2);
        if (enough) Kick(PhotonNetwork.CurrentRoom.GetPlayer(offenderActor));
    }

    void Kick(Player player)
    {
        if (player == null || player.IsLocal) return;

        string id = player.UserId;
        if (!string.IsNullOrEmpty(id))
        {
            string[] current = PhotonNetwork.CurrentRoom.CustomProperties.TryGetValue("ban", out object v) && v is string[] list ? list : new string[0];
            string[] next = new string[current.Length + 1];
            current.CopyTo(next, 0);
            next[current.Length] = id;
            PhotonNetwork.CurrentRoom.SetCustomProperties(new Hashtable { { "ban", next } });
        }
        PhotonNetwork.CloseConnection(player);
        strikes.Remove(player.ActorNumber);
        reporters.Remove(player.ActorNumber);
    }

    bool IsBanned(Player p)
    {
        if (p == null || string.IsNullOrEmpty(p.UserId)) return false;
        return PhotonNetwork.CurrentRoom.CustomProperties.TryGetValue("ban", out object v) && v is string[] list && System.Array.IndexOf(list, p.UserId) >= 0;
    }

    public override void OnPlayerEnteredRoom(Player newPlayer)
    {
        if (PhotonNetwork.IsMasterClient && IsBanned(newPlayer)) PhotonNetwork.CloseConnection(newPlayer);
    }

    void HandleTag(int senderActor, int victimActor)
    {
        if (State != RState.Playing) return;
        Player sender = PhotonNetwork.CurrentRoom.GetPlayer(senderActor);
        Player victim = PhotonNetwork.CurrentRoom.GetPlayer(victimActor);
        if (sender == null || victim == null) return;
        if (TeamOf(sender) != Team.Monster || TeamOf(victim) != Team.Survivor) return;

        if (!sender.IsLocal && !victim.IsLocal && NetPlayer.ByActor.TryGetValue(senderActor, out NetPlayer a) && NetPlayer.ByActor.TryGetValue(victimActor, out NetPlayer b) && a.HasPosition && b.HasPosition)
        {
            if (Vector3.Distance(a.HeadPos, b.HeadPos) > 5f) { AddStrike(senderActor, PhotonNetwork.LocalPlayer.ActorNumber); return; }
        }

        if (Mode == GameMode.ShapeShifter)
        {
            victim.SetCustomProperties(new Hashtable { { "team", (int)Team.Spectator } });
            sender.SetCustomProperties(new Hashtable { { "rev", PhotonNetwork.Time + 4.0 } });
        }
        else
        {
            victim.SetCustomProperties(new Hashtable { { "team", (int)Team.Monster } });
        }
    }

    // ---------- watch text ----------

    void UpdateWatch()
    {
        RState st = State;
        double left = System.Math.Max(0.0, RoomDouble("end", 0) - PhotonNetwork.Time);
        Team me = LocalPlayer.I.team;
        string mode = ModeNames[Mathf.Clamp((int)Mode, 0, 2)];
        string map = MapBuilder.Names[Mathf.Clamp(RoomInt("map", 0), 0, 3)];

        switch (st)
        {
            case RState.Waiting:
                WatchText = (resultMessage != "" ? resultMessage + "\n" : "") + "WAITING FOR PLAYERS\n" + PhotonNetwork.CurrentRoom.PlayerCount + "/" + GameConfig.MaxPlayers + "\nVOTE ON THE COMPUTER" + (Volunteer ? "\nMONSTER QUEUE: ON" : "");
                break;
            case RState.PreRound:
                WatchText = inMap ? (me == Team.Monster ? "YOU ARE THE MONSTER\nFROZEN " + Mathf.CeilToInt((float)left) : "HIDE! " + Mathf.CeilToInt((float)left)) + "\n" + map + "\n" + mode : "ROUND STARTING\nYOU WILL JOIN NEXT ROUND";
                break;
            case RState.Playing:
                if (!inMap) { WatchText = "ROUND IN PROGRESS\nWAIT FOR NEXT ROUND"; break; }
                string role = me == Team.Monster ? (Mode == GameMode.ShapeShifter ? "SHAPE SHIFTER" : "MONSTER") : "SURVIVOR";
                int mins = (int)(left / 60.0), secs = (int)(left % 60.0);
                WatchText = role + "\n" + mins + ":" + secs.ToString("00") + "\nSURVIVORS " + CountTeam(Team.Survivor) + "\n" + map;
                break;
            default:
                int win = RoomInt("win", 0);
                WatchText = win == 1 ? "SURVIVORS WIN" : (win == 2 ? "MONSTERS WIN" : "ROUND OVER");
                break;
        }
    }

    // ---------- callbacks ----------

    public override void OnLeftRoom()
    {
        waitTimer = 0f;
        resultMessage = "";
        if (lobby != null && inMap) EnterLobby();
    }

    public override void OnMasterClientSwitched(Player newMasterClient)
    {
        waitTimer = 0f;
    }
}

#endif
