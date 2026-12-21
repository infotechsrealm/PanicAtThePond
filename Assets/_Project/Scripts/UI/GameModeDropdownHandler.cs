using Mirror;
using Photon.Pun;
using UnityEngine;
using UnityEngine.UI;

using PanicAtThePond.Managers;
using PanicAtThePond.Controllers;
using PanicAtThePond.Gameplay;
using PanicAtThePond.Shop;
using PanicAtThePond.Data;
using PanicAtThePond.Utilities;

namespace PanicAtThePond.UI
{
public class GameModeDropdownHandler : MonoBehaviourPunCallbacks
{
    [Header("Assign UI Elements")]
    public Dropdown gameModeDropdown; 
    [SerializeField] private Text gameModeTitleText;
    public Text gameModeDescriptionText;

    public static GameModeDropdownHandler Instance;
    private void Awake()
    {
        Instance = this;

        // Clear old options (optional)
        gameModeDropdown.ClearOptions();

        // Add 4 options
        gameModeDropdown.AddOptions(new System.Collections.Generic.List<string>()
        {
            "Quick Survivalist",
            "Quick Cast",
            "Deep Sea Fishing"
        });

        // Listener add
        gameModeDropdown.onValueChanged.AddListener(OnGameModeChanged);

    }

    [SerializeField] private int gameModeDropDownIndex = 0;

    /// <summary>A lobby opening shows the mode actually chosen (it used to show the first option
    /// while the description underneath already said Deep Sea Fishing).</summary>
    public override void OnEnable()
    {
        base.OnEnable();
        ShowMode(GS.Instance != null ? GS.Instance.currentGameMode : 0);
    }

    /// <summary>Puts the dropdown and its texts on a mode without broadcasting it.</summary>
    public void ShowMode(int mode)
    {
        if (gameModeDropdown == null || mode < 0 || mode >= gameModeDropdown.options.Count)
        {
            return;
        }
        gameModeDropdown.SetValueWithoutNotify(mode);
        gameModeDropdown.RefreshShownValue();
        ApplyTexts(mode);
    }

    private void ApplyTexts(int mode)
    {
        gameModeDropDownIndex = mode;
        string[] titles = { "Quick Survivalist", "Quick Cast", "Deep Sea Fishing" };
        string[] descriptions =
        {
            "A single chaotic round where Fish and Fisherman clash. Win or lose-no points.",
            "Compete in 1 rounds and snag some points.",
            "Compete across 5 rounds and catch a bunch of points."
        };
        if (gameModeTitleText != null) gameModeTitleText.text = titles[mode];
        if (gameModeDescriptionText != null) gameModeDescriptionText.text = descriptions[mode];
    }

    public void OnGameModeChanged(int index)
    {
        string selectedOption = gameModeDropdown.options[index].text;

        switch (selectedOption)
        {
            case "Quick Survivalist":
                {
                    gameModeDropDownIndex = 0;
                    if (GS.Instance != null) GS.Instance.currentGameMode = 0;
                    gameModeTitleText.text = "Quick Survivalist";
                    gameModeDescriptionText.text = "A single chaotic round where Fish and Fisherman clash. Win or lose-no points.";
                    break;
                }

            case "Quick Cast":
                {
                    gameModeDropDownIndex = 1;
                    if (GS.Instance != null) GS.Instance.currentGameMode = 1;
                    gameModeTitleText.text = "Quick Cast";
                    gameModeDescriptionText.text = "Compete in 1 rounds and snag some points.";
                    break;
                }

            case "Deep Sea Fishing":
                {
                    gameModeDropDownIndex = 2;
                    if (GS.Instance != null) GS.Instance.currentGameMode = 2;
                    gameModeTitleText.text = "Deep Sea Fishing";
                    gameModeDescriptionText.text = "Compete across 5 rounds and catch a bunch of points.";
                    break;
                }
        }

        GS gsObj = GS.Instance;
        if (gsObj.isLan)
        {
            #if MIRROR
            if (gsObj.IsMirrorMasterClient)
            {
                if (CustomNetworkManager.Instence != null)
                    CustomNetworkManager.Instence.CallBroadcastGameMode();
            }
            #else
            if (gsObj.IsMirrorMasterClient)
            {
                if (CustomNetworkManager.Instence != null)
                    CustomNetworkManager.Instence.CallBroadcastGameMode();
            }
            #endif
        }
        else
        {
            if (PhotonNetwork.IsMasterClient)
            {
                if (CreateJoinManager.Instance != null)
                    CreateJoinManager.Instance.CallGameMode_Photon_RPC();
            }
        }

    }
}
}