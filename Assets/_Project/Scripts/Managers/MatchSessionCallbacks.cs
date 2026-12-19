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

    public override void OnJoinedRoom()
    {
        MatchSession.PublishMySid();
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
}

}
