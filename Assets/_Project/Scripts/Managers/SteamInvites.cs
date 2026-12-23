using Photon.Pun;
using Photon.Realtime;
using Steamworks;
using UnityEngine;
using UnityEngine.SceneManagement;

using PanicAtThePond.UI;
using PanicAtThePond.Utilities;

namespace PanicAtThePond.Managers
{
/// <summary>
/// Steam invites (client, 1.21). Steam only offers "Invite to Game" in its overlay while the game
/// publishes a "connect" rich presence value, which this game never did. Everyone in an online
/// room publishes one, so hosts and clients can both invite. Accepting an invite starts the game
/// with that value on the command line, or hands it over in a callback when it is already running;
/// either way this walks the player into that exact room, switching Photon region when needed.
/// </summary>
public class SteamInvites : MonoBehaviourPunCallbacks
{
    private const string JoinArgument = "+join_room";

    private static SteamInvites instance;

    private Callback<GameRichPresenceJoinRequested_t> joinRequested;
    private string publishedConnect = string.Empty;
    private float nextTick;

    private string pendingRoom;
    private string pendingRegion;
    private float pendingUntil;
    private bool joining;
    private string leavingRoom;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        if (instance != null) return;
        GameObject go = new GameObject("SteamInvites");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<SteamInvites>();
    }

    private void Start()
    {
        AcceptConnectString(string.Join(" ", System.Environment.GetCommandLineArgs()));
    }

    /// <summary>"+join_room NAME REGION" for the room we are in, or empty.</summary>
    public static string ConnectString
    {
        get
        {
            if (!PhotonNetwork.InRoom || PhotonNetwork.OfflineMode) return string.Empty;
            return JoinArgument + " " + PhotonNetwork.CurrentRoom.Name + " " + PlainRegion(PhotonNetwork.CloudRegion);
        }
    }

    /// <summary>Photon reports "eu/*" for some clusters; connecting wants just "eu".</summary>
    private static string PlainRegion(string region)
    {
        if (string.IsNullOrEmpty(region)) return string.Empty;
        int slash = region.IndexOf('/');
        return slash >= 0 ? region.Substring(0, slash) : region;
    }

    /// <summary>The Invite Friends button: Steam's own friend picker, sending this room's invite.
    /// Returns what to tell the player when it is not the overlay's picker, else null.</summary>
    public static string OpenInviteDialog()
    {
        string connect = ConnectString;
        if (connect.Length == 0) return "Invites work in online lobbies.";
        if (!SteamManager.Initialized) return "Start the game through Steam to invite friends.";
        if (!SteamUtils.IsOverlayEnabled())
        {
            // No overlay when the game was started from its exe, or when it is switched off in Steam.
            // Steam's own friends list can invite too, because this lobby's connect value is published.
            Debug.Log("[SteamInvites] No overlay - opening the Steam friends list instead: " + connect);
            Application.OpenURL("steam://open/friends");
            return "In your Steam friends list, right-click a friend and choose Invite to Game.";
        }
        Debug.Log("[SteamInvites] Opening the invite dialog: " + connect);
        SteamFriends.ActivateGameOverlayInviteDialogConnectString(connect);
        return null;
    }

    private void Update()
    {
        if (Time.unscaledTime < nextTick) return;
        nextTick = Time.unscaledTime + 0.5f;

        if (SteamManager.Initialized)
        {
            if (joinRequested == null)
            {
                joinRequested = Callback<GameRichPresenceJoinRequested_t>.Create(OnJoinRequested);
            }
            PublishPresence();
        }

        if (pendingRoom != null) StepIntoPendingRoom();
    }

    private void PublishPresence()
    {
        string connect = ConnectString;
        if (connect == publishedConnect) return;
        publishedConnect = connect;
        bool ok = SteamFriends.SetRichPresence("connect", connect);
        SteamFriends.SetRichPresence("steam_player_group", connect.Length > 0 ? PhotonNetwork.CurrentRoom.Name : string.Empty);
        Debug.Log($"[SteamInvites] Rich presence connect='{connect}' accepted={ok}");
    }

    private void OnJoinRequested(GameRichPresenceJoinRequested_t request)
    {
        Debug.Log("[SteamInvites] Invite accepted: " + request.m_rgchConnect);
        AcceptConnectString(request.m_rgchConnect);
    }

    /// <summary>Reads "+join_room NAME REGION" out of a connect string or command line.</summary>
    public static bool TryParse(string text, out string room, out string region)
    {
        room = region = null;
        string[] parts = (text ?? string.Empty).Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
        int at = System.Array.IndexOf(parts, JoinArgument);
        if (at < 0 || at + 1 >= parts.Length) return false;

        // The text comes from another player: accept only what this game itself would create.
        string name = parts[at + 1];
        string place = at + 2 < parts.Length ? parts[at + 2] : string.Empty;
        if (!System.Text.RegularExpressions.Regex.IsMatch(name, "^[A-Za-z0-9_]{1,40}$")) return false;
        room = name;
        region = System.Text.RegularExpressions.Regex.IsMatch(place, "^[a-z]{2,6}$") ? place : string.Empty;
        return true;
    }

    /// <summary>Starts joining the room of an accepted invite.</summary>
    public static void AcceptConnectString(string text)
    {
        if (instance == null || !TryParse(text, out string room, out string region)) return;
        instance.pendingRoom = room;
        instance.pendingRegion = region;
        instance.pendingUntil = Time.unscaledTime + 60f;
        instance.joining = false;
        instance.leavingRoom = null;
        Debug.Log($"[SteamInvites] Joining room '{room}' in region '{region}'.");
    }

    private void StepIntoPendingRoom()
    {
        if (Time.unscaledTime > pendingUntil)
        {
            Fail("Could not join your friend's lobby.");
            return;
        }

        if (GS.Instance == null || joining) return;

        if (GS.Instance.isLan && (Mirror.NetworkServer.active || Mirror.NetworkClient.active))
        {
            if (Mirror.NetworkServer.active) Mirror.NetworkManager.singleton.StopHost();
            else Mirror.NetworkManager.singleton.StopClient();
            return;
        }

        if (PhotonNetwork.InRoom)
        {
            if (PhotonNetwork.CurrentRoom.Name == pendingRoom)
            {
                pendingRoom = null;
                return;
            }
            // Leaving the current room loads a clean main menu (MatchSessionCallbacks).
            if (leavingRoom == PhotonNetwork.CurrentRoom.Name) return;
            leavingRoom = PhotonNetwork.CurrentRoom.Name;
            GS.Instance.reloadMenuAfterLeaving = true;
            bool lobbyHost = PhotonNetwork.IsMasterClient && SceneManager.GetActiveScene().name == "Dash" && CoustomeRoomManager.Instance != null;
            if (lobbyHost) CoustomeRoomManager.Instance.CallLeaveRoom(); // closes the lobby for the others first
            else PhotonNetwork.LeaveRoom();
            return;
        }

        // From here the main menu must be up: its lobby screens take over once the room is joined.
        if (SceneManager.GetActiveScene().name != "Dash" || DashManager.Instance == null
            || CoustomeRoomManager.Instance == null || CreateJoinManager.Instance == null
            || GS.Instance.reloadMenuAfterLeaving)
        {
            return;
        }

        if (!PhotonNetwork.IsConnected)
        {
            // Not ConnectToRegion: before the first connection of a session it has no app id yet
            // ("Invalid application id"), and that is exactly the state of a game started by an invite.
            Photon.Realtime.AppSettings settings = new Photon.Realtime.AppSettings();
            PhotonNetwork.PhotonServerSettings.AppSettings.CopyTo(settings);
            if (pendingRegion.Length > 0) settings.FixedRegion = pendingRegion;
            PhotonNetwork.ConnectUsingSettings(settings);
            return;
        }

        if (!PhotonNetwork.IsConnectedAndReady || PhotonNetwork.Server != ServerConnection.MasterServer) return;

        if (pendingRegion.Length > 0 && PlainRegion(PhotonNetwork.CloudRegion) != pendingRegion)
        {
            Debug.Log($"[SteamInvites] The lobby is in '{pendingRegion}', we are in '{PhotonNetwork.CloudRegion}': switching.");
            PhotonNetwork.Disconnect();
            return;
        }

        // Photon drops a join that is sent while it is still entering its lobby (seen right after a
        // region switch), so wait for a state that takes it and only count a join that was sent.
        ClientState state = PhotonNetwork.NetworkClientState;
        if (state != ClientState.JoinedLobby && state != ClientState.ConnectedToMasterServer) return;

        GS.Instance.isLan = false;
        joining = CoustomeRoomManager.Instance.JoinInvitedRoom(pendingRoom);
    }

    public override void OnJoinedRoom()
    {
        if (pendingRoom != null && PhotonNetwork.CurrentRoom.Name == pendingRoom)
        {
            Debug.Log($"[SteamInvites] In '{pendingRoom}' from an invite.");
            pendingRoom = null;
            joining = false;
        }
    }

    public override void OnJoinRoomFailed(short returnCode, string message)
    {
        if (pendingRoom == null || !joining) return;
        Fail(returnCode == ErrorCode.GameFull ? "Your friend's lobby is full." : "Your friend's lobby is no longer open.");
    }

    public override void OnDisconnected(DisconnectCause cause)
    {
        joining = false;
    }

    private void Fail(string why)
    {
        Debug.LogWarning($"[SteamInvites] {why} (room '{pendingRoom}')");
        pendingRoom = null;
        joining = false;
        if (GS.Instance != null)
        {
            GS.Instance.DestroyPreloder();
            GS.Instance.hostLeftMessage = why;
            GS.Instance.hostLeftMessagePending = true;
        }
        DashManager.ShowPendingMessage();
    }

    private void OnApplicationQuit()
    {
        if (SteamManager.Initialized) SteamFriends.ClearRichPresence();
    }
}

}
