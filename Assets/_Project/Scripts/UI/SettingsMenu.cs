using Photon.Pun;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;


using PanicAtThePond.Managers;
using PanicAtThePond.Controllers;
using PanicAtThePond.Gameplay;
using PanicAtThePond.Shop;
using PanicAtThePond.Data;
using PanicAtThePond.Utilities;

namespace PanicAtThePond.UI
{
public class SettingsMenu : MonoBehaviour
{
    [Header("UI References")]
    public Slider masterVolumeSlider, musicVolumeSlider, sfxVolumeSlider;

    public Button backButton, controlsButton, achivementButton, modeButton, lobbyButton,closeButton;

    public GameObject controlsUI, achivementsUI, quitUI;

    [SerializeField] private Text modeButtonText;

    void Start()
    {
        float savedMusicVolume = PlayerPrefs.GetFloat("MusicVolume", 1f);
        musicVolumeSlider.value = savedMusicVolume;
        musicVolumeSlider.onValueChanged.AddListener(OnMusicVolumeChanged);

        float savedSFXVolume = PlayerPrefs.GetFloat("SFXVolume", 1f);
        sfxVolumeSlider.value = savedMusicVolume;
        sfxVolumeSlider.onValueChanged.AddListener(OnSFXVolumeChanged);

        float savedMasterVolume = PlayerPrefs.GetFloat("MasterVolume", 1f);
        masterVolumeSlider.value = savedMusicVolume;
        masterVolumeSlider.onValueChanged.AddListener(OnMasterVolumeChanged);

        // Back button event
        backButton.onClick.AddListener(OnBackPressed);
        controlsButton.onClick.AddListener(onControlPressed);
        achivementButton.onClick.AddListener(onAchivementsPressed);
        modeButton.onClick.AddListener(ChangeMode);
        // Client, Dec 21 (item 12): ask first, and work for the host while he plays a fish.
        for (int i = lobbyButton.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
        {
            lobbyButton.onClick.SetPersistentListenerState(i, UnityEngine.Events.UnityEventCallState.Off);
        }
        lobbyButton.onClick.AddListener(AskGotoLobby);
        closeButton.onClick.AddListener(InGame ? AskReturnToMenu : (UnityEngine.Events.UnityAction)Quit);
        ShowScreenMode();

        // Set lobby button interactability based on whether player is Host
        UpdateLobbyButtonState();
    }

    private void UpdateLobbyButtonState()
    {
        bool isHost = false;

        if (GS.Instance.isLan)
        {
            isHost = GS.Instance.IsMirrorMasterClient;
        }
        else
        {
            isHost = GS.Instance.isMasterClient;
        }

        // Only Host can use the lobby button to return all players to lobby
        lobbyButton.interactable = isHost;
    }

    private void OnEnable()
    {
        BackManager.EnsureInstance().RegisterScreen(backButton);
        ShowGameModeTitle();
        LegacyTextSharpener.EnsureSceneTextIsSharp(); // in Play nothing else sharpens the menu texts
    }

    private Text gameModeTitle;

    /// <summary>Client, Dec 21 (item 8): the in-game menu names the mode being played.</summary>
    private void ShowGameModeTitle()
    {
        if (GS.Instance == null || !InGame)
        {
            return;
        }

        if (gameModeTitle == null)
        {
            GameObject go = new GameObject("Game Mode Title", typeof(RectTransform));
            RectTransform rect = (RectTransform)go.transform;
            rect.SetParent(transform, false);
            rect.anchorMin = new Vector2(0.25f, 0.88f);
            rect.anchorMax = new Vector2(0.75f, 0.97f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            gameModeTitle = go.AddComponent<Text>();
            GameFonts.Apply(gameModeTitle);
            gameModeTitle.alignment = TextAnchor.MiddleCenter;
            gameModeTitle.resizeTextForBestFit = true;
            gameModeTitle.resizeTextMinSize = 20;
            gameModeTitle.resizeTextMaxSize = 80;
            gameModeTitle.color = Color.white;
            gameModeTitle.raycastTarget = false;
            Outline outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.6f);
        }

        int mode = GS.Instance.currentGameMode;
        string title = mode == 2 ? "DEEP SEA FISHING" : mode == 1 ? "QUICK CAST" : "QUICK SURVIVALIST";
        if (mode == 2)
        {
            title += "  -  ROUND " + Mathf.Clamp(GS.Instance.currentRound, 1, 5) + " / 5";
        }
        gameModeTitle.text = title;
        gameModeTitle.transform.SetAsLastSibling();
    }

    private void AskGotoLobby()
    {
        if (!ConfirmPopup.Show(transform, "Are you sure you want to go back to the lobby?", GotoLobby))
        {
            GotoLobby();
        }
    }

    private void OnMusicVolumeChanged(float value)
    {
        PlayerPrefs.SetFloat("MusicVolume", value);
        PlayerPrefs.Save();
        GS.Instance.SetMusicVolume();
    }

    private void OnSFXVolumeChanged(float value)
    {
        PlayerPrefs.SetFloat("SFXVolume", value);
        PlayerPrefs.Save();
    }

    private void OnMasterVolumeChanged(float value)
    {
        PlayerPrefs.SetFloat("MasterVolume", value);
        PlayerPrefs.Save();

        OnSFXVolumeChanged(value);
        sfxVolumeSlider.value = value;

        OnMusicVolumeChanged(value);
        musicVolumeSlider.value = value;
    }


    private void OnBackPressed()
    {
        BackManager.EnsureInstance().UnregisterScreen();

        gameObject.SetActive(false);
        if (GS.Instance.isLan)
        {
            if (GameManager.Instance != null)
            {
                if (GameManager.Instance.myFish != null)
                {
                    GameManager.Instance.myFish.fishController_Mirror.CallGamePause(false);
                }
            }
        }
        else
        {
            if (GameManager.Instance != null)
            {
                if (GameManager.Instance.myFish != null)
                {
                    GameManager.Instance.myFish.CallGamePauseRPC(false);
                }
            }
        }
    }

    private void onControlPressed()
    {
        if (controlsUI != null)
        {
            controlsUI.SetActive(true);
            ControlesManager controlesManager = controlsUI.GetComponent<ControlesManager>();
            if (controlesManager != null)
            {
                controlesManager.settingsPanel = gameObject;
            }
            BringToFrontWithinCanvas(controlsUI.transform);
            gameObject.SetActive(false);
        }
    }
    private void onAchivementsPressed()
    {
        if (achivementsUI != null)
        {
            achivementsUI.SetActive(true);
            AchivementsManager achivementsManager = achivementsUI.GetComponent<AchivementsManager>();
            if (achivementsManager != null)
            {
                achivementsManager.settingsPanel = gameObject;
            }
            BringToFrontWithinCanvas(achivementsUI.transform);
            gameObject.SetActive(false);
        }
    }

    public void ChangeMode()
    {
        GS.Instance.ChangeScreenMode();
        ShowScreenMode();
    }

    /// <summary>The button names the mode it switches to; the title beside it never changes.</summary>
    private void ShowScreenMode()
    {
        modeButtonText.text = GS.Instance.isFullscreen ? "Windowed Mode" : "Fullscreen Mode";
    }

    private static bool InGame => UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "Play";

    /// <summary>Client, 1.21: the in-game X goes back to the main menu; it no longer closes the game.</summary>
    private void AskReturnToMenu()
    {
        if (!ConfirmPopup.Show(transform, "Do you wish to return to the menu?", ReturnToMenu))
        {
            ReturnToMenu();
        }
    }

    private static void ReturnToMenu()
    {
        if (InGameMenu.Instance != null) InGameMenu.Instance.QuitToMainMenu();
    }

    public void GotoLobby()
    {
        Debug.Log("=== LOBBY BUTTON CLICKED (Settings Menu) ===");
        Debug.Log($"IsMasterClient: {PhotonNetwork.IsMasterClient}");
        Debug.Log($"isMasterClient (original): {GS.Instance.isMasterClient}");
        Debug.Log($"InRoom: {PhotonNetwork.InRoom}");
        Debug.Log($"IsConnected: {PhotonNetwork.IsConnected}");

        if (!GS.Instance.isLan && !GS.Instance.isMasterClient)
        {
            Debug.LogWarning("⚠️ Lobby button clicked but not original host - This should not happen!");
            return;
        }

        if (GS.Instance.isLan)
        {
            Debug.Log("LAN Mode - Using ServerChangeScene");

            if (Mirror.NetworkServer.active)
            {
                Debug.Log("Server is active - Loading Dash scene");
                Mirror.NetworkManager.singleton.ServerChangeScene("Dash");
            }
            else
            {
                Debug.LogWarning("Server is not active - Cannot load Dash scene");
            }
        }
        else
        {
            Debug.Log("Photon Mode - Using LoadLevel");

            bool hasRoomInfo = PhotonNetwork.CurrentRoom != null;
            bool inRoom = PhotonNetwork.InRoom;
            bool isConnected = PhotonNetwork.IsConnected;

            Debug.Log($"Room state check - InRoom: {inRoom}, HasRoomInfo: {hasRoomInfo}, IsConnected: {isConnected}");

            if (GS.Instance.isMasterClient && !PhotonNetwork.IsMasterClient && GameManager.Instance != null)
            {
                // The host is playing a fish: the fisherman holds the master role, so ask him to
                // take everyone back (and hand the host role back for the lobby).
                GameManager.Instance.RequestReturnAllToLobby();
            }
            else if (GS.Instance.isMasterClient && PhotonNetwork.IsMasterClient)
            {
                if (hasRoomInfo && isConnected)
                {
                    Debug.Log("✅ Loading Dash scene - returning to lobby with all players in room");
                    Debug.Log($"Room Name: {PhotonNetwork.CurrentRoom.Name}, Players: {PhotonNetwork.CurrentRoom.PlayerCount}");
                    MatchSession.OnMasterReturningToLobby();
                    PhotonNetwork.LoadLevel("Dash");
                }
                else if (inRoom)
                {
                    Debug.Log("✅ Loading Dash scene - returning to lobby with all players in room");
                    Debug.Log($"Room Name: {PhotonNetwork.CurrentRoom.Name}, Players: {PhotonNetwork.CurrentRoom.PlayerCount}");
                    MatchSession.OnMasterReturningToLobby();
                    PhotonNetwork.LoadLevel("Dash");
                }
                else if (isConnected)
                {
                    Debug.LogWarning("⚠️ Connected but no room info - Attempting to load Dash anyway");
                    MatchSession.OnMasterReturningToLobby();
                    PhotonNetwork.LoadLevel("Dash");
                }
                else
                {
                    Debug.LogError("❌ Cannot load lobby - not connected!");
                }
            }
            else
            {
                Debug.LogWarning("⚠️ Lobby button clicked but not master client or original host");
            }
        }
    }

    public void Quit()
    {
        ShowPanelInFront(quitUI);
    }

    private void ShowPanelInFront(GameObject panel)
    {
        if (panel == null)
        {
            return;
        }

        panel.SetActive(true);
        BringToFrontWithinCanvas(panel.transform);
    }

    private void BringToFrontWithinCanvas(Transform target)
    {
        Transform current = target;
        while (current != null)
        {
            current.SetAsLastSibling();

            Transform parent = current.parent;
            if (parent == null || parent.GetComponent<Canvas>() != null)
            {
                break;
            }

            current = parent;
        }
    }
}

}