using System.Collections.Generic;
using ExitGames.Client.Photon;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;

using PanicAtThePond.Utilities;

namespace PanicAtThePond.Managers
{
/// <summary>
/// Match state that has to outlive a single player or a single master client (client feedback
/// "1.20 fixes", items 1-2 and 6): who each player is (Steam identity, not their display name),
/// which match is running, the match Worm Coins earned so far, and who was already counted in the
/// fisherman's worm allocation.
///
/// It all lives in Photon room properties because the master client moves around in this game
/// (the fisherman becomes master), and because a player who drops and rejoins arrives as a brand
/// new Photon actor with an empty GS: room properties are the only state that survives both.
/// </summary>
public static class MatchSession
{
    // Player property
    public const string SidKey = "sid";

    // Room properties
    public const string InGameKey = "ingame";       // bool: a match is running (Play scene)
    public const string HostSidKey = "hostSid";     // string: the room creator; if they leave the match ends
    public const string ModeKey = "mode";           // int: GS.currentGameMode
    public const string VisibilityKey = "vis";      // int: water visibility bits
    public const string RoundKey = "round";         // int: GS.currentRound
    public const string RoundTokenKey = "rtok";     // int: bumped by every Play load (unique per round)
    public const string ScoresKey = "scores";       // Hashtable nick -> int (match Worm Coins)
    public const string NamesKey = "names";         // Hashtable sid -> nick (last name seen for an identity)
    public const string AllocKey = "alloc";         // string[] sids counted in this round's worm allocation
    public const string OutKey = "outs";            // Hashtable sid -> round token they were caught/starved in
    public const string FishermanSidKey = "fmSid";  // string: this round's fisherman
    public const string FishermanWormsKey = "fmw";  // int: worms left in the fisherman's bucket
    public const string FishermanMaxWormsKey = "fmmax"; // int: the bucket's size this round
    public const string FishermanCaughtKey = "fmc"; // int: fish the fisherman has caught this round
    public const string TiebreakKey = "tie";        // string[]: tiebreaker players (empty when none)

    /// <summary>Test harness only: two copies on one PC share a Steam account, so it sets per-nick ids.</summary>
    public static string SidOverride;

    /// <summary>Added when another player in the room already has this identity: two copies of the
    /// game on one Steam account (how the client tests alone) must still count as two players.</summary>
    public static string SidSuffix = string.Empty;

    private const string DeviceIdPref = "patp_device_id";

    /// <summary>This player's identity: the Steam ID when Steam is running, else a per-install id.</summary>
    public static string MySid => BaseSid + SidSuffix;

    /// <summary>The player themself, without the suffix a second copy on the same account gets.</summary>
    public static string PlayerId => BaseSid;

    private static string BaseSid
    {
        get
        {
            if (!string.IsNullOrEmpty(SidOverride))
            {
                return SidOverride;
            }

            try
            {
                if (SteamManager.Initialized)
                {
                    return "steam:" + Steamworks.SteamUser.GetSteamID().m_SteamID;
                }
            }
            catch (System.Exception)
            {
                // Steam not available: fall through to the device id.
            }

            string id = PlayerPrefs.GetString(DeviceIdPref, string.Empty);
            if (string.IsNullOrEmpty(id))
            {
                id = System.Guid.NewGuid().ToString("N");
                PlayerPrefs.SetString(DeviceIdPref, id);
                PlayerPrefs.Save();
            }
            return "dev:" + id;
        }
    }

    /// <summary>Puts this player's identity on their Photon player so everyone can read it.</summary>
    public static void PublishMySid()
    {
        if (!PhotonNetwork.IsConnected || PhotonNetwork.LocalPlayer == null)
        {
            return;
        }

        string sid = MySid;
        if (PhotonNetwork.LocalPlayer.CustomProperties.TryGetValue(SidKey, out object current) && (current as string) == sid)
        {
            return;
        }
        PhotonNetwork.LocalPlayer.SetCustomProperties(new Hashtable { [SidKey] = sid });
    }

    public static string SidOf(Player player)
    {
        if (player == null)
        {
            return null;
        }
        if (player.IsLocal)
        {
            return MySid;
        }
        return player.CustomProperties.TryGetValue(SidKey, out object v) ? v as string : null;
    }

    public static Player FindPlayerBySid(string sid)
    {
        if (string.IsNullOrEmpty(sid) || !PhotonNetwork.InRoom)
        {
            return null;
        }
        foreach (Player p in PhotonNetwork.PlayerList)
        {
            if (SidOf(p) == sid)
            {
                return p;
            }
        }
        return null;
    }

    // ---------- room property helpers ----------

    public static T Get<T>(string key, T fallback = default)
    {
        if (!PhotonNetwork.InRoom || PhotonNetwork.CurrentRoom == null)
        {
            return fallback;
        }
        return PhotonNetwork.CurrentRoom.CustomProperties.TryGetValue(key, out object v) && v is T t ? t : fallback;
    }

    public static void Set(Hashtable props)
    {
        if (PhotonNetwork.InRoom && PhotonNetwork.CurrentRoom != null && props != null && props.Count > 0)
        {
            PhotonNetwork.CurrentRoom.SetCustomProperties(props);
        }
    }

    public static bool IsInGame => Get(InGameKey, false);

    public static string HostSid => Get<string>(HostSidKey, null);

    public static bool IsHost(Player player)
    {
        string host = HostSid;
        return !string.IsNullOrEmpty(host) && SidOf(player) == host;
    }

    public static int RoundToken => Get(RoundTokenKey, 0);

    // ---------- match lifecycle (master only) ----------

    /// <summary>
    /// The master is about to load the Play scene for a round. Clears Photon's event cache first:
    /// every fish, worm and hook instantiated in earlier rounds stays in the room's cache until
    /// it is removed, and a player who joins later gets all of them re-created in whatever scene
    /// they are in. That is what filled the lobby with worms and fish when a player rejoined
    /// ("MEGA BUG", item 2). Then publishes the match state a late joiner needs.
    /// </summary>
    public static void OnMasterLoadingPlay()
    {
        if (!PhotonNetwork.IsMasterClient)
        {
            return;
        }

        // Round 1 of any mode (and Play Again, which resets to round 1) starts a new match; the
        // later Deep Sea rounds and the tiebreaker continue the one that is running.
        bool newMatch = GS.Instance == null || (GS.Instance.currentRound <= 1 && !GS.Instance.isTiebreakerRound);

        ClearRoomEventCache();

        GS gs = GS.Instance;
        int vis = 0;
        if (gs != null)
        {
            if (gs.ClearWaters) vis |= 1;
            if (gs.MurkyWaters) vis |= 2;
            if (gs.DeepWaters) vis |= 4;
            if (gs.ReflectiveWater) vis |= 8;
        }

        Hashtable props = new Hashtable
        {
            [InGameKey] = true,
            [ModeKey] = gs != null ? gs.currentGameMode : 0,
            [VisibilityKey] = vis,
            [RoundKey] = gs != null ? gs.currentRound : 1,
            [RoundTokenKey] = RoundToken + 1,
            [AllocKey] = new string[0],
            [FishermanSidKey] = string.Empty,
            [FishermanWormsKey] = 0,
            [FishermanMaxWormsKey] = 0,
            [FishermanCaughtKey] = 0,
            [TiebreakKey] = gs != null && gs.isTiebreakerRound ? gs.tiebreakerPlayers.ToArray() : new string[0]
        };

        if (string.IsNullOrEmpty(HostSid))
        {
            props[HostSidKey] = MySid;
        }

        if (newMatch)
        {
            props[ScoresKey] = new Hashtable();
            props[NamesKey] = new Hashtable();
            props[OutKey] = new Hashtable();
        }

        Set(props);
    }

    /// <summary>The master is sending everyone back to the lobby: the match is over.</summary>
    public static void OnMasterReturningToLobby()
    {
        if (!PhotonNetwork.IsMasterClient)
        {
            return;
        }

        ClearRoomEventCache();
        Set(new Hashtable
        {
            [InGameKey] = false,
            [ScoresKey] = new Hashtable(),
            [NamesKey] = new Hashtable(),
            [OutKey] = new Hashtable(),
            [FishermanSidKey] = string.Empty
        });
    }

    /// <summary>
    /// Removes every cached instantiation and buffered RPC from the room. Objects that already
    /// exist are untouched; only players who join afterwards stop receiving stale ones.
    /// </summary>
    public static void ClearRoomEventCache()
    {
        if (!PhotonNetwork.IsMasterClient || !PhotonNetwork.InRoom)
        {
            return;
        }

        RaiseEventOptions remove = new RaiseEventOptions { CachingOption = EventCaching.RemoveFromRoomCache };
        // 202 = PunEvent.Instantiation, 200 = PunEvent.RPC (buffered RPCs), 204 = PunEvent.Destroy.
        // PhotonNetwork.RaiseEvent refuses codes 200+ (PUN reserves them), so this goes through the
        // Realtime client directly, the way PUN's own cache cleanup does.
        bool ok = true;
        foreach (byte code in new byte[] { 202, 200, 204 })
        {
            ok &= PhotonNetwork.NetworkingClient.OpRaiseEvent(code, null, remove, SendOptions.SendReliable);
        }
        if (!ok)
        {
            Debug.LogWarning("[MatchSession] A room cache cleanup request was not sent.");
        }
        PhotonNetwork.SendAllOutgoingCommands();
        Debug.Log("[MatchSession] Cleared the room's cached instantiations and buffered RPCs.");
    }

    // ---------- match Worm Coins ----------

    /// <summary>Master: mirrors GS.playerScores (match Worm Coins) into the room for late joiners.</summary>
    public static void PublishScores()
    {
        if (!PhotonNetwork.IsMasterClient || GS.Instance == null)
        {
            return;
        }

        Hashtable scores = new Hashtable();
        foreach (KeyValuePair<string, int> kv in GS.Instance.playerScores)
        {
            scores[kv.Key] = kv.Value;
        }

        Hashtable names = Get<Hashtable>(NamesKey, null) ?? new Hashtable();
        foreach (Player p in PhotonNetwork.PlayerList)
        {
            string sid = SidOf(p);
            if (!string.IsNullOrEmpty(sid) && !string.IsNullOrEmpty(p.NickName))
            {
                names[sid] = p.NickName;
            }
        }

        Set(new Hashtable { [ScoresKey] = scores, [NamesKey] = names });
    }

    /// <summary>
    /// The match scores of the players who are in the room now. A player who left keeps their coins
    /// for a rejoin, but has no chest and cannot win while away (client, 1.21).
    /// </summary>
    public static Dictionary<string, int> PresentScores()
    {
        Dictionary<string, int> present = new Dictionary<string, int>();
        if (GS.Instance == null) return present;
        bool online = !GS.Instance.isLan && PhotonNetwork.InRoom;
        HashSet<string> here = new HashSet<string>();
        if (online)
        {
            foreach (Player p in PhotonNetwork.PlayerList) here.Add(p.NickName);
        }
        foreach (KeyValuePair<string, int> kv in GS.Instance.playerScores)
        {
            if (!online || here.Contains(kv.Key)) present[kv.Key] = kv.Value;
        }
        return present;
    }

    /// <summary>
    /// A player who joins a running match: loads the match's mode, round, visibility and every
    /// player's match Worm Coins. Their own coins come back if their identity played this match
    /// before (even under another display name); otherwise they start at 0.
    /// </summary>
    public static void RestoreMatchStateForLateJoiner()
    {
        GS gs = GS.Instance;
        if (gs == null || !PhotonNetwork.InRoom)
        {
            return;
        }

        gs.currentGameMode = Get(ModeKey, gs.currentGameMode);
        gs.currentRound = Get(RoundKey, gs.currentRound);

        int vis = Get(VisibilityKey, -1);
        if (vis >= 0)
        {
            gs.ClearWaters = (vis & 1) != 0;
            gs.MurkyWaters = (vis & 2) != 0;
            gs.DeepWaters = (vis & 4) != 0;
            gs.ReflectiveWater = (vis & 8) != 0;
        }

        string[] tie = Get<string[]>(TiebreakKey, null);
        gs.isTiebreakerRound = tie != null && tie.Length > 0;
        gs.tiebreakerPlayers.Clear();
        if (tie != null)
        {
            gs.tiebreakerPlayers.AddRange(tie);
        }

        gs.playerScores.Clear();
        Hashtable scores = Get<Hashtable>(ScoresKey, null);
        if (scores != null)
        {
            foreach (System.Collections.DictionaryEntry e in scores)
            {
                if (e.Key is string nick && e.Value is int value)
                {
                    gs.playerScores[nick] = value;
                }
            }
        }

        string myNick = PhotonNetwork.LocalPlayer.NickName;
        Hashtable names = Get<Hashtable>(NamesKey, null);
        string oldNick = names != null && names.TryGetValue(MySid, out object n) ? n as string : null;
        if (!string.IsNullOrEmpty(oldNick) && oldNick != myNick && gs.playerScores.TryGetValue(oldNick, out int carried))
        {
            // Same Steam identity, new display name: the coins follow the identity.
            gs.playerScores.Remove(oldNick);
            gs.playerScores[myNick] = carried;
        }

        if (!gs.playerScores.ContainsKey(myNick))
        {
            gs.playerScores[myNick] = 0; // a new player starts the match with 0 match Worm Coins
        }

        Debug.Log($"[MatchSession] Late join: mode={gs.currentGameMode} round={gs.currentRound} my coins={gs.playerScores[myNick]} returning={!string.IsNullOrEmpty(oldNick)}");
    }

    // ---------- this round ----------

    /// <summary>True when this identity was caught or starved in the round that is running now.</summary>
    public static bool IsOutThisRound(string sid)
    {
        Hashtable outs = Get<Hashtable>(OutKey, null);
        return outs != null && !string.IsNullOrEmpty(sid) && outs.TryGetValue(sid, out object tok)
            && tok is int t && t == RoundToken;
    }

    /// <summary>Records that this player is out of the current round (caught or starved).</summary>
    public static void MarkMeOutThisRound()
    {
        if (!PhotonNetwork.InRoom)
        {
            return;
        }
        Hashtable outs = Get<Hashtable>(OutKey, null) ?? new Hashtable();
        outs[MySid] = RoundToken;
        Set(new Hashtable { [OutKey] = outs });
    }

    public static HashSet<string> GetAllocated()
    {
        string[] alloc = Get<string[]>(AllocKey, null);
        return alloc != null ? new HashSet<string>(alloc) : new HashSet<string>();
    }

    public static void SetAllocated(HashSet<string> sids)
    {
        string[] arr = new string[sids.Count];
        sids.CopyTo(arr);
        Set(new Hashtable { [AllocKey] = arr });
    }
}

}
