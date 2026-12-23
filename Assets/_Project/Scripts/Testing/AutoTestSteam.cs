using System.Collections;
using PanicAtThePond.Managers;
using Photon.Pun;
using Steamworks;
using UnityEngine;
using UnityEngine.UI;

namespace PanicAtThePond.Testing
{
    /// <summary><c>-testcheck steam</c>: what the real Steam client holds while this player is in a lobby.</summary>
    public sealed partial class AutoTestDirector
    {
        private IEnumerator SteamCheck()
        {
            if (!SteamManager.Initialized) { Fail("Steam is not running or refused the game"); yield break; }
            yield return new WaitForSeconds(3f);

            // Read back from Steam, not from the game: this is the value a friend's client gets.
            CSteamID me = SteamUser.GetSteamID();
            string wanted = SteamInvites.ConnectString;
            string held = SteamFriends.GetFriendRichPresence(me, "connect");
            string group = SteamFriends.GetFriendRichPresence(me, "steam_player_group");
            Log("MATCH", $"steam: app={SteamUtils.GetAppID()} owned={SteamApps.BIsSubscribed()} connect='{held}' group='{group}' overlay={SteamUtils.IsOverlayEnabled()}");
            if (held != wanted || held.Length == 0) Fail($"Steam holds '{held}', the lobby is '{wanted}'");
            if (!SteamInvites.TryParse(held, out string room, out _) || room != roomName) Fail("the connect value does not lead back to this room");

            bool overlayOpened = false;
            using Callback<GameOverlayActivated_t> opened = Callback<GameOverlayActivated_t>.Create(o => { if (o.m_bActive != 0) overlayOpened = true; });
            GameObject button = GameObject.Find("Invite Friends");
            if (button == null) { Fail("no Invite Friends button"); yield break; }
            button.GetComponent<Button>().onClick.Invoke();
            Log("STEP", "pressed Invite Friends");
            yield return new WaitForSeconds(1f);
            yield return Shot("steam-invite"); // the message fades after a few seconds
            float until = Time.realtimeSinceStartup + 6f;
            while (Time.realtimeSinceStartup < until && !overlayOpened) yield return null;
            Log("MATCH", $"steam overlay opened={overlayOpened}");

            PhotonNetwork.LeaveRoom();
            yield return Step("left the room", () => !PhotonNetwork.InRoom);
            yield return new WaitForSeconds(2f);
            string after = SteamFriends.GetFriendRichPresence(me, "connect");
            Log("MATCH", $"steam after leaving: connect='{after}'");
            if (after.Length > 0) Fail("friends could still try to join a lobby this player left");
        }
    }
}
