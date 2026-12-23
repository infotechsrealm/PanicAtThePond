using ExitGames.Client.Photon;
using Photon.Pun;
using UnityEngine;

using PanicAtThePond.Managers;

namespace PanicAtThePond.Shop
{
/// <summary>
/// Rolls the shop over when its window ends, and shares the host's Debug Mode rotation clock with
/// the room. The hats are not shared: each player has their own (client, 1.21).
/// Installs itself at startup so no scene wiring is needed.
/// </summary>
public class SaltShopPhotonSync : MonoBehaviourPunCallbacks
{
    private const string ClockKey = "shopClock";

    private static SaltShopPhotonSync instance;
    private float nextExpiryCheck;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        if (instance != null)
        {
            return;
        }

        GameObject go = new GameObject("SaltShopPhotonSync");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<SaltShopPhotonSync>();
    }

    public override void OnEnable()
    {
        base.OnEnable();
        SaltShopService.OnRotationSettingsChanged += OnRotationSettingsChanged;
    }

    public override void OnDisable()
    {
        base.OnDisable();
        SaltShopService.OnRotationSettingsChanged -= OnRotationSettingsChanged;
    }

    private void Update()
    {
        if (Time.unscaledTime < nextExpiryCheck)
        {
            return;
        }
        nextExpiryCheck = Time.unscaledTime + 0.25f;

        if (SaltShopClientState.IsExpired(System.DateTime.UtcNow))
        {
            SaltShopClientState.Invalidate();
        }
    }

    private static bool IAmHost => PhotonNetwork.InRoom
        && (string.IsNullOrEmpty(MatchSession.HostSid) ? PhotonNetwork.IsMasterClient : MatchSession.IsHost(PhotonNetwork.LocalPlayer));

    private void OnRotationSettingsChanged()
    {
        if (IAmHost)
        {
            MatchSession.Set(new Hashtable { [ClockKey] = SaltShopService.LocalClock });
        }
        SaltShopClientState.Invalidate();
    }

    public override void OnJoinedRoom()
    {
        if (IAmHost)
        {
            MatchSession.Set(new Hashtable { [ClockKey] = SaltShopService.LocalClock });
        }
        else
        {
            FollowRoomClock();
        }
    }

    public override void OnRoomPropertiesUpdate(Hashtable changed)
    {
        if (changed != null && changed.ContainsKey(ClockKey) && !IAmHost)
        {
            FollowRoomClock();
        }
    }

    public override void OnLeftRoom()
    {
        SaltShopService.SetRoomClock(null);
        SaltShopClientState.Invalidate();
    }

    private static void FollowRoomClock()
    {
        SaltShopService.SetRoomClock(MatchSession.Get<string>(ClockKey, null));
        SaltShopClientState.Invalidate();
    }
}

}
