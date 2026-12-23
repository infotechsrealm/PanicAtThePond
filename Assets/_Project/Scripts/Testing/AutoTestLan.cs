using System.Collections;
using System.Linq;
using Mirror;
using PanicAtThePond.Controllers;
using PanicAtThePond.Managers;
using PanicAtThePond.UI;
using Photon.Pun;
using UnityEngine;
using UnityEngine.UI;

namespace PanicAtThePond.Testing
{
    /// <summary>
    /// <c>-testlan</c>: the same match over the local network (Mirror). It goes through the real
    /// menus with the LAN toggle on; from the Play scene on, the shared checks take over.
    /// </summary>
    public sealed partial class AutoTestDirector
    {
        private bool lan;

        private void ForceLanMode(CreateJoinManager menu)
        {
            Toggle toggle = GetPrivateField<Toggle>(menu, "LAN");
            if (toggle == null)
            {
                Fail("LAN toggle not found");
                return;
            }
            toggle.isOn = true;
            Log("STEP", $"LAN toggle on (visible to the player: {toggle.gameObject.activeSelf})");
        }

        private IEnumerator LanHostFlow(CoustomeRoomManager rooms, CreateJoinManager menu)
        {
            Click(menu, "Create");
            yield return new WaitForSeconds(0.5f);
            if (!FillCreateRoomForm(rooms)) yield break;
            Click(menu, "Continue");
            yield return Step("LAN host running", () => NetworkServer.active && NetworkClient.isConnected);
            LANDiscoveryMenu found = LANDiscoveryMenu.Instance;
            Log("INFO", $"room='{found.roomName}' max={found.maxPlayers} errors='{found.createRoomNameError.text}{found.playerLimitError.text}'");
            yield return Step($"{playersToWait} players in room", () => NetworkServer.connections.Count >= playersToWait);
            yield return LobbyList();

            if (disbandAfter > 0f)
            {
                yield return new WaitForSeconds(disbandAfter);
                Log("STEP", "host closes the lobby with the Back button");
                FindAnyObjectByType<HostLobby>().Close();
                yield return Step("host stopped", () => !NetworkServer.active);
                yield break;
            }

            if (gameMode >= 0)
            {
                GS.Instance.currentGameMode = gameMode;
                CustomNetworkManager.Instence.CallBroadcastGameMode();
            }
            CustomNetworkManager.Instence.CallBroadcastVisibility();
            ApplyHostMatchSetup(menu);
            yield return new WaitForSeconds(2f);
            Click(menu, "Start");
            yield return PlayPhase();
        }

        private IEnumerator LanClientFlow(CreateJoinManager menu)
        {
            Click(menu, "Join");
            RoomRowPrefab row = null;
            yield return Step($"room '{roomName}' in the LAN list", () => (row = FindRoomRow(roomName)) != null);
            if (row == null) yield break;
            row.SelectRoom();
            yield return new WaitForSeconds(1.5f); // a player needs a moment between picking and Join
            yield return Shot("lan-list");
            Click(menu, "JoinCustome");
            yield return Step("connected to the LAN host", () => NetworkClient.isConnected);
            yield return LobbyList();

            if (expectDisband)
            {
                yield return Step("out of the lobby after the host closed it",
                    () => !NetworkClient.active && FindAnyObjectByType<ClientLobby>() == null);
                yield return new WaitForSeconds(1f);
                yield return Shot("lobby-closed");
                yield break;
            }
            yield return PlayPhase();
        }

        private IEnumerator LobbyList()
        {
            yield return Step("player list complete", () => PlayerTableManager.Instance != null && PlayerTableManager.Instance.players.Count >= playersToWait);
            Log("MATCH", $"LAN lobby players: {string.Join(", ", PlayerTableManager.Instance.players)}");
            yield return new WaitForSeconds(1.5f);
            yield return Shot("lan-lobby");
        }

        /// <summary>Each side parks its fish at its own spot; each must see the other's fish there.</summary>
        private IEnumerator LanSightCheck()
        {
            FishController me = GameManager.Instance.myFish;
            if (me == null) { Fail("this player has no fish on LAN"); yield break; }
            // Every player its own spot, so a fish standing in for another one cannot pass.
            Vector2[] spots = { new Vector2(-3f, -1f), new Vector2(3f, -2f), new Vector2(0f, -3f) };
            int seat = role == "host" ? 0 : ReadArg("-testnick") == "AutoThird" ? 2 : 1;
            Vector2 mine = spots[seat];
            yield return WaitForSharedMoment(5);
            float end = Time.time + 8f; // the other side may start one 5 s slot later
            while (Time.time < end)
            {
                me.GetComponent<Rigidbody2D>().position = mine;
                yield return new WaitForFixedUpdate();
            }
            FishController[] fish = FindObjectsByType<FishController>(FindObjectsSortMode.None);
            float off = 0f;
            for (int i = 0; i < playersToWait && i < spots.Length; i++)
            {
                if (i == seat) continue;
                float nearest = fish.Where(f => f != me).Select(f => Vector2.Distance(f.transform.position, spots[i])).DefaultIfEmpty(99f).Min();
                off = Mathf.Max(off, nearest);
            }
            Log("MATCH", $"LAN sight: fish={fish.Length} otherFishOffBy={off:0.00} mode={GS.Instance.currentGameMode} water=({GS.Instance.ClearWaters},{GS.Instance.MurkyWaters},{GS.Instance.DeepWaters},{GS.Instance.ReflectiveWater})");
            Log("MATCH", $"LAN Debug Mode settings here: junk every {GS.Instance.scoreSystemSettings.GetJunkSpawnInterval()} s, threshold {GS.Instance.scoreSystemSettings.GetJunkSpawnThreshold()}");
            if (fish.Length != playersToWait) Fail($"expected {playersToWait} fish, this side sees {fish.Length}");
            if (off > 0.5f) Fail("another player's fish is not where that player put it");
            GameObject golden = GameObject.FindObjectsByType<GoldenFishAI>(FindObjectsSortMode.None).Select(g => g.gameObject).FirstOrDefault();
            Log("MATCH", $"golden fish at {(golden != null ? golden.transform.position.ToString("F2") : "MISSING")}");
            if (golden == null) Fail("no golden fish on this side");
            yield return Shot("lan-sight");
        }

        private int PlayerCountNow => lan ? playersToWait : PhotonNetwork.CurrentRoom.PlayerCount;
    }
}
