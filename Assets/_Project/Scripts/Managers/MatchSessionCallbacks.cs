using Photon.Pun;
using UnityEngine;

namespace PanicAtThePond.Managers
{
/// <summary>
/// Lives for the whole session (like SaltShopPhotonSync) so it sees every room join. When the
/// room being joined is already in a match, Photon's scene sync loads the Play scene during the
/// join itself, before any lobby object's OnJoinedRoom can run (the lobby is gone by then). This
/// is the one place that reliably hears the join, so it restores the match state here, before
/// the cached fish, fisherman and worms of the running round arrive.
/// </summary>
public class MatchSessionCallbacks : MonoBehaviourPunCallbacks
{
    private static MatchSessionCallbacks instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        if (instance != null)
        {
            return;
        }

        GameObject go = new GameObject("MatchSessionCallbacks");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<MatchSessionCallbacks>();
    }

    public override void OnLeftRoom()
    {
        if (GS.Instance != null && GS.Instance.reloadMenuAfterLeaving)
        {
            GS.Instance.reloadMenuAfterLeaving = false;
            UnityEngine.SceneManagement.SceneManager.LoadScene("Dash");
        }
    }

    public override void OnJoinedRoom()
    {
        MakeMyIdentityUnique();
        MatchSession.PublishMySid();
        MakeMyNameUnique();
        if (GS.Instance == null || GS.Instance.isLan)
        {
            return;
        }

        bool running = MatchSession.IsInGame;
        GS.Instance.joinedMidMatch = running;
        if (running)
        {
            MatchSession.RestoreMatchStateForLateJoiner();
            GS.Instance.LoadScoreSystemSettingsFromPhotonRoomProperties();
        }
    }

    /// <summary>
    /// Client, Dec 21 (item 10): scores, chests and the winner are keyed by display name, so two
    /// players with the same Steam name merged into one chest. A duplicate name gets " 2", " 3"...
    /// </summary>
    private static void MakeMyNameUnique()
    {
        if (!PhotonNetwork.InRoom)
        {
            return;
        }

        string baseName = PhotonNetwork.LocalPlayer.NickName;
        string name = baseName;
        int n = 2;
        while (NameTaken(name))
        {
            name = baseName + " " + n++;
        }

        if (name != baseName)
        {
            PhotonNetwork.NickName = name;
            if (GS.Instance != null) GS.Instance.nickName = name;
            Debug.Log($"[MatchSession] Name '{baseName}' is taken in this room - playing as '{name}'.");
        }
    }

    private static void MakeMyIdentityUnique()
    {
        MatchSession.SidSuffix = string.Empty;
        string mine = MatchSession.MySid;
        foreach (Photon.Realtime.Player p in PhotonNetwork.PlayerListOthers)
        {
            if (MatchSession.SidOf(p) == mine)
            {
                MatchSession.SidSuffix = "#" + PhotonNetwork.LocalPlayer.ActorNumber;
                Debug.Log($"[MatchSession] Identity {mine} is already in this room (same Steam account) - using {MatchSession.MySid}.");
                return;
            }
        }
    }

    private static bool NameTaken(string name)
    {
        foreach (Photon.Realtime.Player p in PhotonNetwork.PlayerListOthers)
        {
            if (p.NickName == name) return true;
        }
        return false;
    }
}

}
