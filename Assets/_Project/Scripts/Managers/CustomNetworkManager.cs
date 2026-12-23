using Mirror;
using System.Collections.Generic;
using UnityEngine;

using PanicAtThePond.Controllers;
using PanicAtThePond.Gameplay;
using PanicAtThePond.UI;
using PanicAtThePond.Shop;
using PanicAtThePond.Data;
using PanicAtThePond.Utilities;

namespace PanicAtThePond.Managers
{
public struct PlayerNameMessage : NetworkMessage
{
    public string playerName;
}

public struct PlayerListMessage : NetworkMessage
{
    public List<string> allPlayerNames;
}

public struct VisibilityMessage : NetworkMessage
{
    public bool reflectiveWater;
    public bool deepWaters;
    public bool murkyWaters;
    public bool clearWaters;
}

public struct GameModeMessage : NetworkMessage
{
    public int gameMode;
}

public struct ScoreSystemConfigMessage : NetworkMessage
{
    public string fishermanWinPoints;
    public string fishermanCatchFishPoints;
    public string fishermanBucketWormPoints;
    public string fishWinPoints;
    public string fishEatWormPoints;
    public string fishSurvivePoints;
    public string goldenFishBonusPoints;
    public string spacebarJamMin;
    public string spacebarJamMax;
    public string fishTimerSeconds;
    public string hungerWormRateAmount;
    public string hookWormHunger;
    public string hungerDepletionRate;
    public string bassSpeed;
    public string goldenFishSpeed;
    public string troutSpeed;
    public string wormSpawnRate;
    public string wormsPerPlayer;
    public string verticalSwimSpeed;
    public string snagEscapeTimer;
    public string baseReelSpeed;
    public string reelBoost;
    public string junkSpawnInterval;
    public string junkSpawnThreshold;
    public string junkMaxCount;
}

public class CustomNetworkManager : NetworkManager
{
    private Dictionary<int, string> playerNames = new Dictionary<int, string>();

    [SerializeField] private string localPlayerName = "Rajan";

    public static CustomNetworkManager Instence;

    [SerializeField] private DropdownHandler DropdownHandler;

    private void Awake()
    {
        Instence = this;

        // Automatically register Fish and Fisherman prefabs in LAN Network
        GameObject fishPrefab = Resources.Load<GameObject>("Fish");
        if (fishPrefab != null && !spawnPrefabs.Contains(fishPrefab))
        {
            spawnPrefabs.Add(fishPrefab);
        }

        GameObject fishermanPrefab = Resources.Load<GameObject>("Fisherman");
        if (fishermanPrefab != null && !spawnPrefabs.Contains(fishermanPrefab))
        {
            spawnPrefabs.Add(fishermanPrefab);
        }
    }

    public override void OnStartServer()
    {
        base.OnStartServer();
        NetworkServer.RegisterHandler<PlayerNameMessage>(OnReceivePlayerName);
        if (NetworkClient.active)
        {
            NetworkClient.RegisterHandler<VisibilityMessage>(OnClientReceive);
            NetworkClient.RegisterHandler<GameModeMessage>(OnReceiveGameMode_Client);
            NetworkClient.RegisterHandler<ScoreSystemConfigMessage>(OnReceiveScoreSystemSettings_Client);
        }
    }

    public override void OnStartClient()
    {
        base.OnStartClient();
        NetworkClient.RegisterHandler<PlayerListMessage>(OnReceivePlayerList);
        if (NetworkClient.active)
        {
            NetworkClient.RegisterHandler<VisibilityMessage>(OnClientReceive);
            NetworkClient.RegisterHandler<GameModeMessage>(OnReceiveGameMode_Client);
            NetworkClient.RegisterHandler<ScoreSystemConfigMessage>(OnReceiveScoreSystemSettings_Client);
        }
    }

    // ----------- CLIENT RECEIVE -----------
    private void OnClientReceive(VisibilityMessage msg)
    {

        SetVisibility(msg.reflectiveWater, msg.deepWaters, msg.murkyWaters, msg.clearWaters);

    }

    public void SetVisibility(bool reflectiveWater, bool deepWaters, bool murkyWaters, bool clearWaters)
    {
        GS gsObj = GS.Instance;

        gsObj.ClearWaters = clearWaters;
        gsObj.MurkyWaters = murkyWaters;
        gsObj.DeepWaters = deepWaters;
        gsObj.ReflectiveWater = reflectiveWater;

        gsObj.dropDownChangeAvalable = true;
    }
   
    private void OnReceiveGameMode_Client(GameModeMessage msg)
    {
        GS.Instance.currentGameMode = msg.gameMode;
        if (GameModeDropdownHandler.Instance != null && GameModeDropdownHandler.Instance.gameModeDropdown != null)
        {
            GameModeDropdownHandler.Instance.gameModeDropdown.value = msg.gameMode;
        }
    }

    private void OnReceiveScoreSystemSettings_Client(ScoreSystemConfigMessage msg)
    {
        if (GS.Instance == null)
        {
            return;
        }

        if (GS.Instance.scoreSystemSettings == null)
        {
            GS.Instance.scoreSystemSettings = new ScoreSystemSettings();
        }

        GS.Instance.scoreSystemSettings.fishermanWinPoints = DefaultIfBlank(msg.fishermanWinPoints, ScoreSystemSettings.DefaultFishermanWinPoints.ToString());
        GS.Instance.scoreSystemSettings.fishermanCatchFishPoints = DefaultIfBlank(msg.fishermanCatchFishPoints, ScoreSystemSettings.DefaultFishermanCatchFishPoints.ToString());
        GS.Instance.scoreSystemSettings.fishermanBucketWormPoints = DefaultIfBlank(msg.fishermanBucketWormPoints, ScoreSystemSettings.DefaultFishermanBucketWormPoints.ToString());
        GS.Instance.scoreSystemSettings.fishWinPoints = DefaultIfBlank(msg.fishWinPoints, ScoreSystemSettings.DefaultFishWinPoints.ToString());
        GS.Instance.scoreSystemSettings.fishEatWormPoints = DefaultIfBlank(msg.fishEatWormPoints, ScoreSystemSettings.DefaultFishEatWormPoints.ToString());
        GS.Instance.scoreSystemSettings.fishSurvivePoints = DefaultIfBlank(msg.fishSurvivePoints, ScoreSystemSettings.DefaultFishSurvivePoints.ToString());
        GS.Instance.scoreSystemSettings.goldenFishBonusPoints = DefaultIfBlank(msg.goldenFishBonusPoints, ScoreSystemSettings.DefaultGoldenFishBonusPoints.ToString());
        GS.Instance.scoreSystemSettings.spacebarJamMin = DefaultIfBlank(msg.spacebarJamMin, ScoreSystemSettings.DefaultSpacebarJamMin.ToString());
        GS.Instance.scoreSystemSettings.spacebarJamMax = DefaultIfBlank(msg.spacebarJamMax, ScoreSystemSettings.DefaultSpacebarJamMax.ToString());
        GS.Instance.scoreSystemSettings.fishTimerSeconds = DefaultIfBlank(msg.fishTimerSeconds, ScoreSystemSettings.DefaultFishTimerSeconds.ToString());
        GS.Instance.scoreSystemSettings.hungerWormRateAmount = DefaultIfBlank(msg.hungerWormRateAmount, ScoreSystemSettings.DefaultHungerWormRateAmount.ToString());
        GS.Instance.scoreSystemSettings.hookWormHunger = DefaultIfBlank(msg.hookWormHunger, ScoreSystemSettings.DefaultHookWormHunger.ToString());
        GS.Instance.scoreSystemSettings.hungerDepletionRate = DefaultIfBlank(msg.hungerDepletionRate, ScoreSystemSettings.DefaultHungerDepletionRate.ToString());
        GS.Instance.scoreSystemSettings.bassSpeed = DefaultIfBlank(msg.bassSpeed, ScoreSystemSettings.DefaultBassSpeed.ToString());
        GS.Instance.scoreSystemSettings.goldenFishSpeed = DefaultIfBlank(msg.goldenFishSpeed, ScoreSystemSettings.DefaultGoldenFishSpeed.ToString());
        GS.Instance.scoreSystemSettings.troutSpeed = DefaultIfBlank(msg.troutSpeed, ScoreSystemSettings.DefaultTroutSpeed.ToString());
        GS.Instance.scoreSystemSettings.wormSpawnRate = DefaultIfBlank(msg.wormSpawnRate, ScoreSystemSettings.DefaultWormSpawnRate.ToString());
        GS.Instance.scoreSystemSettings.wormsPerPlayer = DefaultIfBlank(msg.wormsPerPlayer, ScoreSystemSettings.DefaultWormsPerPlayer.ToString());
        GS.Instance.scoreSystemSettings.verticalSwimSpeed = DefaultIfBlank(msg.verticalSwimSpeed, ScoreSystemSettings.DefaultVerticalSwimSpeed.ToString());
        GS.Instance.scoreSystemSettings.snagEscapeTimer = DefaultIfBlank(msg.snagEscapeTimer, ScoreSystemSettings.DefaultSnagEscapeTimer.ToString());
        GS.Instance.scoreSystemSettings.baseReelSpeed = DefaultIfBlank(msg.baseReelSpeed, ScoreSystemSettings.DefaultBaseReelSpeed.ToString());
        GS.Instance.scoreSystemSettings.reelBoost = DefaultIfBlank(msg.reelBoost, ScoreSystemSettings.DefaultReelBoost.ToString());
        GS.Instance.scoreSystemSettings.junkSpawnInterval = DefaultIfBlank(msg.junkSpawnInterval, ScoreSystemSettings.DefaultJunkSpawnInterval.ToString());
        GS.Instance.scoreSystemSettings.junkSpawnThreshold = DefaultIfBlank(msg.junkSpawnThreshold, ScoreSystemSettings.DefaultJunkSpawnThreshold.ToString());
        GS.Instance.scoreSystemSettings.junkMaxCount = DefaultIfBlank(msg.junkMaxCount, ScoreSystemSettings.DefaultJunkMaxCount.ToString());
    }
    // 🔹 जब client connect करे तो अपना नाम भेज`
    public override void OnClientConnect()
    {
        base.OnClientConnect();

        NetworkClient.Send(new PlayerNameMessage
        {
            playerName = GS.Instance.nickName,
        });

        LANDiscoveryMenu.Instance.StopRoomFindCoroutine();
        Debug.Log($"✅ Connected to server, name sent: {GS.Instance.nickName}");
        
        // As a client, fetch the latest UI state from the connected host
        if (!GS.Instance.IsMirrorMasterClient)
        {
            if (GameModeDropdownHandler.Instance != null && GameModeDropdownHandler.Instance.gameModeDropdown != null)
            {
                GameModeDropdownHandler.Instance.gameModeDropdown.interactable = false; // Disable local modification for clients
            }
        }
    }

    void OnReceivePlayerName(NetworkConnectionToClient conn, PlayerNameMessage msg)
    {
        playerNames[conn.connectionId] = msg.playerName;
        Debug.Log($"🧩 Player joined: {msg.playerName} ({conn.address})");

        CallBroadcastVisibility();
        // सभी clients को updated list भेजो
        SendUpdatedPlayerListToAll();

        // Send current game mode and visibility to the newly joined client specifically
        if (GS.Instance.isLan && GS.Instance.IsMirrorMasterClient)
        {
            VisibilityMessage visMsg = new VisibilityMessage
            {
                reflectiveWater = GS.Instance.ReflectiveWater,
                deepWaters = GS.Instance.DeepWaters,
                murkyWaters = GS.Instance.MurkyWaters,
                clearWaters = GS.Instance.ClearWaters
            };
            conn.Send(visMsg);

            GameModeMessage modeMsg = new GameModeMessage { gameMode = GS.Instance.currentGameMode };
            conn.Send(modeMsg);
            conn.Send(CreateScoreSystemConfigMessage(GS.Instance.scoreSystemSettings));
        }
    }

    public void CallBroadcastVisibility()
    {
        if (GS.Instance.isLan)
        {
            if (GS.Instance.IsMirrorMasterClient)
            {
                BroadcastVisibility(GS.Instance.ReflectiveWater, GS.Instance.DeepWaters, GS.Instance.MurkyWaters, GS.Instance.ClearWaters);
            }
        }
    }

    public void CallBroadcastGameMode()
    {
        if (GS.Instance.isLan && GS.Instance.IsMirrorMasterClient)
        {
            BroadcastGameMode(GS.Instance.currentGameMode);
        }
    }

    // ----------- SERVER SEND (CALL THIS) -----------
    public void BroadcastVisibility(bool reflective, bool deep, bool murky, bool clear)
    {
        if (!NetworkServer.active)
        {
            Debug.LogError("BroadcastVisibility called but server is not active!");
            return;
        }

        VisibilityMessage msg = new VisibilityMessage
        {
            reflectiveWater = reflective,
            deepWaters = deep,
            murkyWaters = murky,
            clearWaters = clear
        };

        // Send to ALL clients
        NetworkServer.SendToAll(msg);

        Debug.Log("[Server] Visibility broadcasted to all clients.");

    }

    public void BroadcastGameMode(int mode)
    {
        if (!NetworkServer.active) return;
        GameModeMessage msg = new GameModeMessage { gameMode = mode };
        NetworkServer.SendToAll(msg);
    }

    public void BroadcastScoreSystemSettings(ScoreSystemSettings settings)
    {
        if (!NetworkServer.active)
        {
            Debug.LogError("BroadcastScoreSystemSettings called but server is not active!");
            return;
        }

        NetworkServer.SendToAll(CreateScoreSystemConfigMessage(settings));
    }

    private bool quitting; // this game is closing: players dropping now end no round

    public override void OnApplicationQuit()
    {
        quitting = true;
        base.OnApplicationQuit();
    }

    // 🔹 जब कोई disconnect करे
    public override void OnServerDisconnect(NetworkConnectionToClient conn)
    {

        Debug.Log("& Client disconnected or connection lost.");

        if (playerNames.ContainsKey(conn.connectionId))
        {
            Debug.Log($"❌ Player left: {playerNames[conn.connectionId]}" +"is dead =" + conn.isDead);
            playerNames.Remove(conn.connectionId);
        }


        FishController leaverFish = conn.identity != null ? conn.identity.GetComponent<FishController>() : null;
        if (!quitting && FishController.Instance != null && leaverFish == null)
        {
            // The fisherman left: his player object is the boat, not a fish. The fish win.
            GameManager gm = GameManager.Instance;
            if (conn.identity != null && conn.identity.GetComponent<FishermanController>() != null && gm != null && !gm.RoundOver)
            {
                Debug.Log("[LAN] The fisherman left - the fish win the round.");
                gm.CallShowGameOverRPC("The fisherman left!\nFishes Win!");
            }
        }
        else if (!quitting && FishController.Instance != null)
        {
            FishController myFish = FishController.Instance;
            FishController oppFish = leaverFish;

            if (myFish.isFisherMan)
            {

                Debug.Log("oppFish => " + oppFish.isDead);

                if (!oppFish.isDead)
                {
                    GameManager.Instance.LessPlayerCount_Mirror();
                }
            }
            else
            {
                if (!oppFish.isDead)
                {
                    myFish.fishController_Mirror.CallLessPlayerCount_Mirror();
                }
            }
        }

        if (!quitting && FishController.Instance != null && leaverFish != null)
        {
            FishController myFish = FishController.Instance;
            if (myFish != null)
            {
                int curruntPlayer = NetworkServer.connections.Count;
                Debug.Log("curruntPlayer ===>" + curruntPlayer);
                if (curruntPlayer <= 1)
                {
                    if (myFish.isFisherMan)
                    {
                        FishermanController.Instance.CheckWorms();
                    }
                    else
                    {
                        myFish.WinFish_mirror();
                    }
                }
            }
        }

        base.OnServerDisconnect(conn);

        // सभी को अपडेट भेजो
        SendUpdatedPlayerListToAll();
    }

    // 🔹 Server सभी connected clients को नामों की list भेजे
    public void SendUpdatedPlayerListToAll()
    {
        var allNames = new List<string>(playerNames.Values);

        var msg = new PlayerListMessage
        {
            allPlayerNames = allNames
        };

        NetworkServer.SendToAll(msg);

        // Server पर print भी करो
        PrintAllPlayers_Server();
    }

   

    // 🔹 Server side पर players print
    void PrintAllPlayers_Server()
    {
        Debug.Log("📜 --- Server: Connected Players ---");
        if (playerNames.Count == 0)
        {
            Debug.Log("⚠️ कोई भी player connected नहीं है।");
            return;
        }

        foreach (var kvp in playerNames)
        {
            int id = kvp.Key;
            string name = kvp.Value;

            if (NetworkServer.connections.TryGetValue(id, out NetworkConnectionToClient conn))
                Debug.Log($"👤 {name} → {conn.address}");
            else
                Debug.Log($"👤 {name} → (missing connection)");
        }

    }

    // 🔹 Client side पर जब list मिले
    void OnReceivePlayerList(PlayerListMessage msg)
    {
       // Debug.Log("📜 --- Client: Connected Players ---");
        if (msg.allPlayerNames.Count == 0)
        {
            Debug.Log("⚠️ कोई भी player connected नहीं है।");
        }
        else
        {
            if (PlayerTableManager.Instance != null)
            {
                PlayerTableManager.Instance.players = msg.allPlayerNames;
                PlayerTableManager.Instance.UpdatePlayerTable();
            }
            
            if (GS.Instance != null)
            {
                foreach (var pName in msg.allPlayerNames)
                {
                    if (!GS.Instance.playerScores.ContainsKey(pName))
                    {
                        GS.Instance.playerScores[pName] = 0;
                    }
                }
            }
        }
    }

    public override void OnStopServer()
    {
        base.OnStopServer();
        playerNames.Clear();
        SendUpdatedPlayerListToAll();
        Debug.Log("🛑 Server stopped, clearing all player names.");
    }

    public override void OnClientDisconnect()
    {
        base.OnClientDisconnect();

        Debug.Log("🚨 Host disconnected or connection lost.");

        if (LANDiscoveryMenu.Instance != null)
        {
            if (CreateJoinManager.Instance.isJoining)
            {
                if (PlayerTableManager.Instance != null)
                {
                    PlayerTableManager.Instance.players.Clear();
                    PlayerTableManager.Instance.UpdatePlayerTable();
                }

                LANDiscoveryMenu.Instance.isConnected = false;

                LANDiscoveryMenu.Instance.CallDiscoverAllLANHosts_Unlimited();
                CreateJoinManager.Instance.clientLobby.gameObject.SetActive(false);
            }
        }


        if (FishController.Instance != null)
        {
            GameManager.Instance.ShowGameOver("GameOver!");
        }

    }
 

    [Server]
    public void LoadPlaySceneForAll()
    {
        Debug.Log("🔁 Loading play scene for all clients...");
        if (GS.Instance != null)
        {
            GS.Instance.BroadcastScoreSystemSettingsIfHost();
        }

        ServerChangeScene("Play");
    }

    private static ScoreSystemConfigMessage CreateScoreSystemConfigMessage(ScoreSystemSettings settings)
    {
        settings ??= new ScoreSystemSettings();

        return new ScoreSystemConfigMessage
        {
            fishermanWinPoints = settings.fishermanWinPoints ?? string.Empty,
            fishermanCatchFishPoints = settings.fishermanCatchFishPoints ?? string.Empty,
            fishermanBucketWormPoints = settings.fishermanBucketWormPoints ?? string.Empty,
            fishWinPoints = settings.fishWinPoints ?? string.Empty,
            fishEatWormPoints = settings.fishEatWormPoints ?? string.Empty,
            fishSurvivePoints = settings.fishSurvivePoints ?? string.Empty,
            goldenFishBonusPoints = settings.goldenFishBonusPoints ?? string.Empty,
            spacebarJamMin = settings.spacebarJamMin ?? string.Empty,
            spacebarJamMax = settings.spacebarJamMax ?? string.Empty,
            fishTimerSeconds = settings.fishTimerSeconds ?? string.Empty,
            hungerWormRateAmount = settings.hungerWormRateAmount ?? string.Empty,
            hookWormHunger = settings.hookWormHunger ?? string.Empty,
            hungerDepletionRate = settings.hungerDepletionRate ?? string.Empty,
            bassSpeed = settings.bassSpeed ?? string.Empty,
            goldenFishSpeed = settings.goldenFishSpeed ?? string.Empty,
            troutSpeed = settings.troutSpeed ?? string.Empty,
            wormSpawnRate = settings.wormSpawnRate ?? string.Empty,
            wormsPerPlayer = settings.wormsPerPlayer ?? string.Empty,
            verticalSwimSpeed = settings.verticalSwimSpeed ?? string.Empty,
            snagEscapeTimer = settings.snagEscapeTimer ?? string.Empty,
            baseReelSpeed = settings.baseReelSpeed ?? string.Empty,
            reelBoost = settings.reelBoost ?? string.Empty,
            junkSpawnInterval = settings.junkSpawnInterval ?? string.Empty,
            junkSpawnThreshold = settings.junkSpawnThreshold ?? string.Empty,
            junkMaxCount = settings.junkMaxCount ?? string.Empty
        };
    }

    private static string DefaultIfBlank(string value, string fallback)
    {
        return string.IsNullOrWhiteSpace(value) ? fallback : value;
    }
}

}