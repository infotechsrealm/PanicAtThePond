using ExitGames.Client.Photon;
using Mirror;
using Photon.Pun;
using Photon.Realtime;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

using PanicAtThePond.Controllers;
using PanicAtThePond.Gameplay;
using PanicAtThePond.UI;
using PanicAtThePond.Shop;
using PanicAtThePond.Data;
using PanicAtThePond.Utilities;

namespace PanicAtThePond.Managers
{
public class CoustomeRoomManager : MonoBehaviourPunCallbacks
{
    public static CoustomeRoomManager Instance;

    [SerializeField] private CreateJoinManager createJoinManager;
    
    [SerializeField] private RoomTableManager roomManager;
    public Button startButton;
    [SerializeField] private bool destroyRoom = false;

    [SerializeField] private InputField createRoomName;
    public Text
        createRoomNameError,
        playerLimitError,
        roomPasswordInput,
        roomPasswordInputError;

    [SerializeField] private InputField playerLimitInput;

    internal Text joinRoomName;

    internal GameObject lobby;

    [Header("Room Settings")]
    public int maxPlayers;


    private string selectedWaterType = "All Visible";
    


    private void Awake()
    {
        Instance = this;
        // Subscribe to scene loaded event to handle returning to lobby
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        // Unsubscribe from scene loaded event
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // When Dash scene loads, check if we're returning from a game
        if (scene.name == "Dash")
        {
            // Delay to ensure mirror network state is re-established after scene load
            Invoke(nameof(ActivateLobbyIfInRoom), 0.3f);
            // If we're the server, broadcast the current player list to all clients
            if (NetworkServer.active)
            {
                Invoke(nameof(BroadcastPlayerListOnReturn), 0.5f);
            }
        }
    }

    private void BroadcastPlayerListOnReturn()
    {
        if (CustomNetworkManager.Instence != null && NetworkServer.active)
        {
            CustomNetworkManager.Instence.SendUpdatedPlayerListToAll();
        }
    }

    private void ActivateLobbyIfInRoom()
    {
        Debug.Log("=== ActivateLobbyIfInRoom called ===");
        Debug.Log($"isLan: {GS.Instance.isLan}");
        Debug.Log($"InRoom: {PhotonNetwork.InRoom}");
        Debug.Log($"IsConnected: {PhotonNetwork.IsConnected}");
        Debug.Log($"IsMasterClient: {PhotonNetwork.IsMasterClient}");
        
        if (GS.Instance.isLan)
        {
            // On the server (host), check via NetworkServer. On clients, NetworkClient.isConnected.
            bool isMirrorConnected = NetworkServer.active || NetworkClient.isConnected;
            Debug.Log($"LAN - NetworkServer.active: {NetworkServer.active}, NetworkClient.isConnected: {NetworkClient.isConnected}");

            if (isMirrorConnected)
            {
                if (GS.Instance.IsMirrorMasterClient)
                {
                    createJoinManager.hostLobby.gameObject.SetActive(true);
                    createJoinManager.createPanel.gameObject.SetActive(true);
                    Debug.Log("✅ Host Lobby activated (LAN)");
                    startButton.interactable = true;
                }
                else
                {
                    createJoinManager.clientLobby.gameObject.SetActive(true);
                    createJoinManager.JoinPanel.gameObject.SetActive(true);
                    Debug.Log("✅ Client Lobby activated (LAN)");
                }
                createJoinManager.createAndJoinButtons.SetActive(true);
            }
            else
            {
                Debug.LogWarning("⚠️ LAN: Not server-active or client-connected - not returning from a game.");
            }
        }
        else
        {
            if (PhotonNetwork.InRoom)
            {
                int playerCount = PhotonNetwork.CurrentRoom.PlayerCount;
                Debug.Log($"✅ In Room - Room: {PhotonNetwork.CurrentRoom.Name}, PlayerCount: {playerCount}");
                
                if (playerCount > 1)
                {
                    if (PhotonNetwork.IsMasterClient)
                    {
                        createJoinManager.hostLobby.gameObject.SetActive(true);
                        createJoinManager.createPanel.gameObject.SetActive(true);
                        Debug.Log("✅ Host Lobby activated - returning from game");
                        startButton.interactable = true;
                    }
                    else
                    {
                        createJoinManager.clientLobby.gameObject.SetActive(true);
                        createJoinManager.JoinPanel.gameObject.SetActive(true);
                        Debug.Log("✅ Client Lobby activated - returning from game");
                    }
                    createJoinManager.createAndJoinButtons.SetActive(true);
                }
                else
                {
                    Debug.LogWarning($"⚠️ In room but only {playerCount} player(s)");
                }
            }
            else
            {
                Debug.LogWarning("⚠️ Not in room - Cannot activate lobby");
                if (PhotonNetwork.IsConnected)
                {
                    Debug.Log("Connected but not in room - Player may have been disconnected");
                }
                else
                {
                    Debug.LogWarning("Not connected - Player was disconnected");
                }
            }
        }
    }

    private void Start()
    {
        playerLimitInput.text = "7";
        PhotonNetwork.NickName = GS.Instance.nickName;

        PhotonNetwork.AutomaticallySyncScene = true;

        // Activate lobby if players are already in room (e.g., when returning from game)
        ActivateLobbyIfInRoom();
    }

    // ------------------ Create Custome Room ------------------
    public void OnValueChanged(InputField playerLimit)
    {
        if (int.TryParse(playerLimit.text, out int value))
        {
            if (value > 7)
            {
                playerLimitInput.text = "7";
            }
            else if (value < 2)
            {
                playerLimitInput.text = "2";
            }
        }
    }

    internal void CreateCustomeRoom()
    {
        string value = playerLimitInput.text;
        if (value != "")
        {
            maxPlayers = int.Parse(value);
        }

        // ✅ Username validation
        string username = createRoomName.text.Trim();

        if (string.IsNullOrEmpty(username))
        {
            createRoomNameError.text = "Username is required";
            return;
        }
        else if (username.Length < 3 || username.Length > 10)
        {
            createRoomNameError.text = "Username must be between 3 and 10 characters long";
            return;
        }
        else if (!Regex.IsMatch(username, @"^[a-zA-Z0-9_]+$"))
        {
            createRoomNameError.text = "Username can only contain letters, numbers, and underscores";
            return;
        }
        else
        {
            createRoomNameError.text = "";
        }

    
        // ✅ Password validation
        if (string.IsNullOrEmpty(roomPasswordInput.text))
        {
           /* roomPasswordInputError.text = "Password is required";
            return;*/
        }
        else if (roomPasswordInput.text.Length < 6)
        {
            roomPasswordInputError.text = "A minimum 6-digit password is required";
            return;
        }
        else
        {
            roomPasswordInputError.text = "";
        }

        createRoomNameError.text = "";

        lobby = createJoinManager.hostLobby.gameObject;

        GS.Instance.GeneratePreloder(DashManager.Instance.prefabPanret.transform);


        string roomName = createRoomName.text;
        string password = roomPasswordInput.text; // <-- Add a password InputField in your UI

        // Debug: Show what region Photon is using
        Debug.Log($"[RoomCreation] Creating room '{roomName}' with CloudRegion: '{PhotonNetwork.CloudRegion}'");

        if (roomPasswordInput.text.ToString() != null)
        {
            ExitGames.Client.Photon.Hashtable customProperties = new ExitGames.Client.Photon.Hashtable();
            customProperties["pwd"] = password;
            customProperties["region"] = PhotonNetwork.CloudRegion; // Automatically store current region
            
            // Store creator's Steam ID for friends filtering
            if (SteamManager.Initialized)
            {
                customProperties["creatorSteamId"] = Steamworks.SteamUser.GetSteamID().ToString();
            }

            RoomOptions options = new RoomOptions
            {
                MaxPlayers = maxPlayers,
                IsOpen = true,
                IsVisible = true,

                CustomRoomProperties = customProperties,
                CustomRoomPropertiesForLobby = new string[] { "pwd", "region" } // Make region visible in lobby
            };

            MatchSession.PublishMySid();

            PhotonNetwork.CreateRoom(roomName, options, TypedLobby.Default);
        }
        else
        {
            ExitGames.Client.Photon.Hashtable customProperties = new ExitGames.Client.Photon.Hashtable();
            customProperties["region"] = PhotonNetwork.CloudRegion; // Automatically store current region
            
            // Store creator's Steam ID for friends filtering
            if (SteamManager.Initialized)
            {
                customProperties["creatorSteamId"] = Steamworks.SteamUser.GetSteamID().ToString();
            }
            
            RoomOptions options = new RoomOptions
            {
                MaxPlayers = maxPlayers,
                IsOpen = true,
                IsVisible = true,

                CustomRoomProperties = customProperties,
                CustomRoomPropertiesForLobby = new string[] { "pwd", "region" } // Make region visible in lobby
            };

            MatchSession.PublishMySid();

            PhotonNetwork.CreateRoom(roomName, options, TypedLobby.Default);
        }
    }

    // ------------------ Join Custome Room ------------------

    public void JoinRandomAvailableRoom()
    {
        List<RoomInfo> joinableRooms = roomManager.GetJoinableRooms();

        if (joinableRooms.Count == 0)
        {
            return;
        }

        GS.Instance.GeneratePreloder(DashManager.Instance.prefabPanret.transform);


        RoomInfo selectedRoom = joinableRooms[Random.Range(0, joinableRooms.Count)];

        lobby = createJoinManager.clientLobby.gameObject;

        if (selectedRoom.CustomProperties.TryGetValue("pwd", out object pwdObj))
        {
            string roomPassword = pwdObj as string;

            if (!string.IsNullOrEmpty(roomPassword))
            {
                ShowPasswordPopup(selectedRoom, roomPassword);
                return;
            }
        }
        MatchSession.PublishMySid();
        PhotonNetwork.JoinRoom(selectedRoom.Name);
    }

    /// <summary>Joins the lobby of an accepted Steam invite. An invited friend needs no password.</summary>
    internal bool JoinInvitedRoom(string roomName)
    {
        GS.Instance.GeneratePreloder(DashManager.Instance.prefabPanret.transform);
        createJoinManager.isCreating = false;
        createJoinManager.isJoining = true;
        createJoinManager.createAndJoinButtons.SetActive(true);
        createJoinManager.createPanel.gameObject.SetActive(false);
        createJoinManager.JoinPanel.gameObject.SetActive(true);
        lobby = createJoinManager.clientLobby.gameObject;
        MatchSession.PublishMySid();
        return PhotonNetwork.JoinRoom(roomName);
    }

    private void ShowPasswordPopup(RoomInfo room, string correctPassword)
    {
        Debug.Log("Room requires a password.");
        GameObject popup = Instantiate(GS.Instance.passwordPopupPrefab, transform);
        popup.GetComponent<PasswordPopup>().Init(room, correctPassword);
    }

    internal void JoinCustomeRoom()
    {
        if (joinRoomName == null || string.IsNullOrEmpty(joinRoomName.text))
        {
            Debug.Log("Please enter a room name to join.");
            return;
        }

        string roomName = joinRoomName.text;

        RoomInfo targetRoom = null;

        if (aliveRooms.ContainsKey(roomName))
        {
            targetRoom = aliveRooms[roomName];
        }

        if (targetRoom == null)
        {
            Debug.Log("Room not found in the current room list!");
            return;
        }

        lobby = createJoinManager.clientLobby.gameObject;

        // Check for password property
        if (targetRoom.CustomProperties.TryGetValue("pwd", out object pwdObj))
        {
            string roomPassword = pwdObj as string;

            if (!string.IsNullOrEmpty(roomPassword))
            {
                // Show password popup for verification
                ShowPasswordPopup(targetRoom, roomPassword);
                return;
            }
        }

        // If no password, join directly
        GS.Instance.GeneratePreloder(DashManager.Instance.prefabPanret.transform);


        joinRoomName = null;

        MatchSession.PublishMySid();

        PhotonNetwork.JoinRoom(roomName);
    }

    // ------------------ Room Callbacks ------------------
   
    public override void OnCreateRoomFailed(short returnCode, string message)
    {

        GS.Instance.DestroyPreloder();

        Debug.Log("Room Creation Failed: " + message);
        string displayMessage = "";

        switch (returnCode)
        {
            case 32760: // Room already exists
                displayMessage = "Room already exists. Please create another room.";

                break;

            case 32763: // GameId length invalid
                displayMessage = "Room name is invalid. Enter a valid name.";
                break;

            case 32765: // Server error / network problem
                displayMessage = "Network error. Please check your connection and try again.";
                break;

            default:
                displayMessage = "Room creation failed: " + message;
                break;
        }
        createRoomNameError.text = displayMessage;
    }

   

    public override void OnJoinedRoom()
    {

        // The room is in the middle of a match: Photon's scene sync is already loading the Play
        // scene for us, and GameManager spawns us straight into the round. Showing the lobby here
        // (as it always did) is what put stale fish and worms on top of the lobby menu.
        if (MatchSession.IsInGame)
        {
            // MatchSessionCallbacks has already restored the match state for this join.
            if (PasswordPopup.Instance != null)
            {
                Destroy(PasswordPopup.Instance.gameObject);
            }
            Debug.Log($"[CoustomeRoomManager] Joined '{PhotonNetwork.CurrentRoom.Name}' mid-match - going straight into the game.");
            return;
        }

        GS.Instance.DestroyPreloder();
        GS.Instance.LoadScoreSystemSettingsFromPhotonRoomProperties();


        Debug.Log("Joined Room: " + PhotonNetwork.CurrentRoom.Name +
           " | Player Name: " + PhotonNetwork.NickName +
           " | Players: " + PhotonNetwork.CurrentRoom.PlayerCount +
           " | MaxPlayers: " + PhotonNetwork.CurrentRoom.MaxPlayers);

        if (PhotonNetwork.InRoom)
        {
            int myId = PhotonNetwork.LocalPlayer.ActorNumber;
        }

       

        lobby.SetActive(true);

        if(PasswordPopup.Instance!=null)
        {
            Destroy(PasswordPopup.Instance.gameObject);
        }

        if (PhotonNetwork.CurrentRoom.PlayerCount >= 2)
        {
            photonView.RPC(nameof(EnableStartButton), RpcTarget.MasterClient);
        }
    }

    public override void OnRoomPropertiesUpdate(Hashtable propertiesThatChanged)
    {
        base.OnRoomPropertiesUpdate(propertiesThatChanged);

        if (GS.Instance != null)
        {
            GS.Instance.LoadScoreSystemSettingsFromPhotonRoomProperties();
        }

        if (CreateJoinManager.Instance != null && CreateJoinManager.Instance.hostLobby != null)
        {
            CreateJoinManager.Instance.hostLobby.RefreshScoreSystemUIFromState();
        }
    }


    [PunRPC]
    public void EnableStartButton()
    {

        Debug.Log("start Button Enable");

        startButton.interactable = true;
    }


    [PunRPC]
    public void customeStartGame()
    {
        if (PhotonNetwork.IsMasterClient)
        {
            GS.Instance.BroadcastScoreSystemSettingsIfHost();
            // The room keeps its lobby size during the match (it used to shrink to the players
            // present), so players can join a game in progress while a slot is free.
            {
                photonView.RPC(nameof(GeneratePreloder), RpcTarget.All);

                if (PhotonNetwork.NetworkingClient != null && PhotonNetwork.NetworkingClient.LoadBalancingPeer != null)
                {
                    PhotonNetwork.NetworkingClient.LoadBalancingPeer.DisconnectTimeout = 45000;
                }

                MatchSession.OnMasterLoadingPlay();
                PhotonNetwork.LoadLevel("Play");
                PhotonNetwork.SendAllOutgoingCommands(); // send it now
            }
        }
    }

    [PunRPC]
    public void GeneratePreloder()
    {
        GS.Instance.GeneratePreloder(DashManager.Instance.prefabPanret.transform);

    }

    public override void OnPlayerEnteredRoom(Player newPlayer)
    {
        UpdateTablesUI();
        if (PhotonNetwork.IsMasterClient)
        {
            if (CreateJoinManager.Instance != null)
            {
                CreateJoinManager.Instance.CallGameMode_Photon_RPC();
            }
        }
    }

    public override void OnPlayerLeftRoom(Player otherPlayer)
    {
        UpdateTablesUI();

        if (destroyRoom)
        {
            LeaveRoom();
        }
    }

    public void UpdateTablesUI()
    {
        if (PlayerTableManager.Instance != null)
        {
            PlayerTableManager.Instance.UpdatePlayerTable();
        }
        if (RoomTableManager.instance != null)
        {
            RoomTableManager.instance.UpdateRoomTable();
        }
    }

    public override void OnCreatedRoom()
    {
        // The creator is the match host: if they leave mid-match the match ends for everyone.
        MatchSession.Set(new Hashtable { [MatchSession.HostSidKey] = MatchSession.MySid, [MatchSession.InGameKey] = false });
        Debug.Log("Room Created: " + PhotonNetwork.CurrentRoom.Name +
                  " | MaxPlayers: " + PhotonNetwork.CurrentRoom.MaxPlayers);
    }

    public override void OnJoinRoomFailed(short returnCode, string message)
    {
        GS.Instance.DestroyPreloder();


        Debug.Log("Join Room Failed: " + message);
        string displayMessage = "";

        switch (returnCode)
        {
            case 32758: // No random match found
                displayMessage = "No available room found. Enter valid room name or create a new one.";
                break;

            case 32765: // Server error / network problem
                displayMessage = "Network error. Please check your connection and try again.";
                break;

            default:
                displayMessage = "Failed to join room: " + message;
                break;
        }

    }

   

    void SetWaterType(string type)
    {
        selectedWaterType = type;
        Debug.Log("Selected Water Type: " + selectedWaterType);

        // (Optional) update room property for network sync
        if (PhotonNetwork.InRoom)
        {
            ExitGames.Client.Photon.Hashtable roomProps = new ExitGames.Client.Photon.Hashtable();
            roomProps["WaterType"] = selectedWaterType;
            PhotonNetwork.CurrentRoom.SetCustomProperties(roomProps);
        }
    }

    public string GetSelectedWaterType()
    {
        return selectedWaterType;
    }


    public void CallLeaveRoom()
    {
        destroyRoom = true;

        Debug.Log("Leaving room...");

        GS.Instance.GeneratePreloder(DashManager.Instance.prefabPanret.transform);

        createJoinManager.clientLobby.gameObject.SetActive(false);
        createJoinManager.hostLobby.gameObject.SetActive(false);

        LeaveRoom();
    }

    void  LeaveRoom()
    {
        if (PhotonNetwork.CurrentRoom.PlayerCount < 2)
        {
            Debug.Log("LeaveRoom Called");
            destroyRoom = false;
            PhotonNetwork.LeaveRoom();
        }
        else
        {
            photonView.RPC(nameof(LeaveRoomRPC), RpcTarget.Others);
        }
    }

    private void OnApplicationPause(bool pauseStatus)
    {
        if (pauseStatus && PhotonNetwork.IsMasterClient)
        {
            Debug.Log("Application quitting - Forcing AllLeave");
            AllLeave();
        }
    }

    private void OnApplicationQuit()
    {
        if (PhotonNetwork.IsMasterClient)
        {
            Debug.Log("OnApplicationQuit - Calling AllLeave directly");
            // Direct call without RPC for reliability
            photonView.RPC(nameof(ForceAllLeave), RpcTarget.All);
            PhotonNetwork.SendAllOutgoingCommands(); // send it now
        }
    }

    // Alternative method without RPC
    [PunRPC]
    public void ForceAllLeave()
    {
        Debug.Log("ForceAllLeave called");

        if (!PhotonNetwork.IsMasterClient && GS.Instance != null)
        {
            GS.Instance.hostLeftMessagePending = true;
            GS.Instance.hostLeftMessage = "The host left the game.";
            GS.Instance.reloadMenuAfterLeaving = true;
        }

        // Local execution sab players ke liye
        if (Preloader.Instence == null && GS.Instance != null && GS.Instance.preloder != null)
        {
            if (DashManager.Instance != null && DashManager.Instance.prefabPanret != null)
            {
                GS.Instance.GeneratePreloder(DashManager.Instance.prefabPanret.transform);

            }
        }

        if (createJoinManager.clientLobby != null) createJoinManager.clientLobby.gameObject.SetActive(false);
        if (createJoinManager.hostLobby != null) createJoinManager.hostLobby.gameObject.SetActive(false);

        PhotonNetwork.LeaveRoom();
    }

    // Ya fir try karein with buffered RPC
    public void AllLeave()
    {
        Debug.Log("AllLeave called with buffered RPC");
        photonView.RPC(nameof(LeaveRoomRPC), RpcTarget.AllBuffered);
    }

    [PunRPC]
    public void LeaveRoomRPC()
    {
        Debug.Log("Leaving room...");

        // Client, Dec 21 (item 6): the host closed the lobby - everyone else goes to the main menu
        // and is told why (MatchSessionCallbacks reloads it once the room is left).
        if (!PhotonNetwork.IsMasterClient && GS.Instance != null)
        {
            GS.Instance.hostLeftMessagePending = true;
            GS.Instance.hostLeftMessage = "The host closed the lobby.";
            GS.Instance.reloadMenuAfterLeaving = true;
        }

        if (Preloader.Instence == null)
        {
            GS.Instance.GeneratePreloder(DashManager.Instance.prefabPanret.transform);

        }

        createJoinManager.clientLobby.gameObject.SetActive(false);
        createJoinManager.hostLobby.gameObject.SetActive(false);

        PhotonNetwork.LeaveRoom();
    }

    public Dictionary<string, RoomInfo> aliveRooms = new Dictionary<string, RoomInfo>();

    public override void OnLeftLobby()
    {
        Debug.Log("[CoustomeRoomManager] Left Lobby - Clearing room list");
        aliveRooms.Clear();
        if (RoomTableManager.instance != null)
        {
            RoomTableManager.instance.UpdateRoomTable();
        }
    }

    public override void OnDisconnected(DisconnectCause cause)
    {
        Debug.Log("[CoustomeRoomManager] Disconnected - Clearing room list. Cause: " + cause);
        aliveRooms.Clear();
        if (RoomTableManager.instance != null)
        {
            RoomTableManager.instance.UpdateRoomTable();
        }
    }

    public override void OnRoomListUpdate(List<RoomInfo> roomList)
    {
        Debug.Log($"[RoomList] OnRoomListUpdate on region '{PhotonNetwork.CloudRegion}' - received {roomList.Count} entries, InLobby: {PhotonNetwork.InLobby}");

        // Update local dictionary of alive rooms
        foreach (RoomInfo room in roomList)
        {
            Debug.Log($"[RoomList]   entry: '{room.Name}' players {room.PlayerCount}/{room.MaxPlayers} IsOpen:{room.IsOpen} IsVisible:{room.IsVisible} RemovedFromList:{room.RemovedFromList}");
            if (room.RemovedFromList)
            {
                aliveRooms.Remove(room.Name); // Remove closed rooms
            }
            else
            {
                aliveRooms[room.Name] = room; // Add or update alive rooms
            }
        }

        Debug.Log($"[RoomList] aliveRooms now holds {aliveRooms.Count} room(s). RoomTableManager.instance null? {RoomTableManager.instance == null}");

        if (RoomTableManager.instance != null)
        {
            RoomTableManager.instance.UpdateRoomTable();
        }

    }

    public void ValidateUsername()
    {
        string username = createRoomName.text.Trim();

        if (string.IsNullOrEmpty(username))
        {
            createRoomNameError.text = "Username is required";
        }
        else if (username.Length < 10)
        {
            createRoomNameError.text = "Username must be at least 10 characters long";
        }
        else if (!Regex.IsMatch(username, @"^[a-zA-Z0-9_]+$"))
        {
            createRoomNameError.text = "Username can only contain letters, numbers, and underscores";
        }
        else
        {
            createRoomNameError.text = "";
        }
        return;
    }
}

}