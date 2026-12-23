using Mirror;
using Photon.Pun;
using System.Collections.Generic;
using System.Linq;
using TMPro;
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
public class HostLobby : MonoBehaviourPunCallbacks
{
    private const string FishermanWinFieldName = "FisherManWin_InputField";
    private const string FishermanFishFieldName = "FisherMan_Fish_InputField";
    private const string FishWinFieldName = "FishWinInputField";
    private const string FishEatWormFieldName = "Fish_Fish_InputField";
    private const string FishSurviveFieldName = "Fish_Fish_WormPoints_InputField";
    private const string SpacebarJamMinFieldName = "SpaceBar_Jam_Min_InputField";
    private const string SpacebarJamMaxFieldName = "SpaceBar_Jam_Max_InputField";
    private const string HungerWormRateFieldName = "Hunger Worm Rate_InputField";
    private const string WormSpawnRateFieldName = "Worm Spawn Rate";
    private const string BassSpeedFieldName = "Bass_Speed_InputField";
    private const string GoldenFishSpeedFieldName = "GoldenFish_Speed_InputField";
    private const string TroutSpeedFieldName = "Trout_Speed_InputField";
    private const string GoldenFishBonusFieldName = "Bonuses(Golden Fish)InputField";
    private const string FishTimerFieldName = "FishTimer_InputField";
    private const string HungerDepletionRateFieldName = "DepletionHungerRate_InputField";
    private static readonly Vector2 FishTimerInputOffset = new Vector2(0f, -70f);
    private static readonly Vector2 HungerDepletionInputOffset = new Vector2(155f, 0f);
    private static readonly Vector2 HungerDepletionLabelOffset = new Vector2(0f, 55f);
    private static readonly Vector2 BassSpeedInputOffset = new Vector2(0f, -62f);
    private static readonly Vector2 BassSpeedLabelOffset = new Vector2(-140f, 0f);
    private static readonly Vector2 ScoreResetButtonPosition = new Vector2(-190f, -105f);

    [SerializeField] private PlayerTableManager playerTableManager;
    public Button backButton, controlsButton, hintButton, pauseButton, ScoreSystem, BackScore;
    public GameObject hintUI, controlUI, pauseUI, ScoreUI;

    private readonly List<TMP_InputField> scoreInputs = new List<TMP_InputField>();
    private bool scoreInputsInitialized;
    private bool suppressScoreInputCallbacks;

    private TMP_InputField fishermanWinInput;
    private TMP_InputField fishermanCatchFishInput;
    private TMP_InputField fishermanBucketWormInput;
    private TMP_InputField fishWinInput;
    private TMP_InputField fishEatWormInput;
    private TMP_InputField fishSurviveInput;
    private TMP_InputField spacebarJamMinInput;
    private TMP_InputField spacebarJamMaxInput;
    private TMP_InputField fishTimerInput;
    private TMP_InputField hungerWormRateInput;
    private TMP_InputField wormSpawnRateInput;
    private TMP_InputField bassSpeedInput;
    private TMP_InputField hungerDepletionRateInput;
    private TMP_InputField goldenFishSpeedInput;
    private TMP_InputField troutSpeedInput;
    private TMP_InputField goldenFishBonusInput;
    private Button scoreResetButton;
    private GameObject scoreSecondPage;
    private GameObject scoreThirdPage;
    private Button resetPlayerButton;
    private Button scoreNextPageButton;
    private Button scorePreviousPageButton;
    private bool scoreLayoutAdjusted;
    private bool scorePagesInitialized;

    private void Start()
    {
        controlsButton.onClick.AddListener(OnControlPressed);
        hintButton.onClick.AddListener(OnHintPressed);
        pauseButton.onClick.AddListener(Pause);
        ScoreSystem.onClick.AddListener(Open_Score);
        BackScore.onClick.AddListener(Close_Score);
        RefreshScoreSystemUIFromState();

        // Client, 1.21: Invite Friends above Hints; Debug Mode beside it (the host's lobby only).
        InviteFriendsButton.Create(hintButton, ScoreSystem);
    }

    public override void OnEnable()
    {
        base.OnEnable();
        BackManager.EnsureInstance().RegisterScreen(pauseButton);
        playerTableManager.UpdatePlayerTable();
        RefreshScoreSystemUIFromState();
    }

    public void Open_Score()
    {
        ScoreUI.SetActive(true);
        RefreshScoreSystemUIFromState();
        CloseScoreSecondPage();
        ApplyScoreDebugExactRects();
    }

    public void Close_Score()
    {
        SaveScoreSystemSettingsFromInputs();
        ScoreUI.SetActive(false);
    }

    private void OnControlPressed()
    {
        controlUI.SetActive(true);
    }

    private void OnHintPressed()
    {
        hintUI.SetActive(true);
    }

    private void Pause()
    {
        if (DashManager.Instance != null)
        {
            if (DashManager.Instance.settingUI != null && DashManager.Instance.settingUI.activeSelf)
            {
                SettingsMenu settings = DashManager.Instance.settingUI.GetComponent<SettingsMenu>();
                if (settings != null && settings.backButton != null)
                {
                    settings.backButton.onClick.Invoke();
                }
                else
                {
                    DashManager.Instance.settingUI.SetActive(false);
                }
            }
            else
            {
                DashManager.Instance.OpenSettings();
            }
        }
        else if (pauseUI != null)
        {
            pauseUI.SetActive(!pauseUI.activeSelf);
        }
    }

    public void Close()
    {
        BackManager.EnsureInstance().UnregisterScreen();
        ResetScoreSystemAfterLeavingLobby();

        if (PhotonNetwork.InRoom)
        {
            if (PhotonNetwork.IsMasterClient)
            {
                CoustomeRoomManager.Instance.CallLeaveRoom();
            }
            else
            {
                Debug.Log("Leaving room...");
                GS.Instance.GeneratePreloder(DashManager.Instance.prefabPanret.transform);
                gameObject.SetActive(false);
                PhotonNetwork.LeaveRoom();
            }
        }
        else
        {
            LANDiscoveryMenu.Instance.networkDiscovery.StopDiscovery();

            if (NetworkServer.active && NetworkClient.isConnected)
            {
                NetworkManager.singleton.StopHost();
            }
            else if (NetworkServer.active)
            {
                NetworkManager.singleton.StopServer();
            }

            gameObject.SetActive(false);
        }
    }

    public override void OnLeftRoom()
    {
        ResetScoreSystemAfterLeavingLobby();
        Debug.Log("Left room successfully!");
    }

    private static void ResetScoreSystemAfterLeavingLobby()
    {
        if (GS.Instance != null)
        {
            GS.Instance.ResetScoreSystemSettings();
        }
    }

    public void RefreshScoreSystemUIFromState()
    {
        InitializeScoreSystemInputs();
        ApplyScoreSystemSettingsToInputs();
        UpdateScoreInputInteractivity();
    }

    private void InitializeScoreSystemInputs()
    {
        if (scoreInputsInitialized || ScoreUI == null)
        {
            return;
        }

        Transform secondPageTransform = FindChildByName(ScoreUI.transform, "2nd Panel");
        scoreSecondPage = secondPageTransform != null ? secondPageTransform.gameObject : null;

        // Find and destroy the duplicate fisherman input under 2nd Panel
        if (secondPageTransform != null)
        {
            Transform dupInput = FindChildByName(secondPageTransform, FishermanFishFieldName);
            if (dupInput != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(dupInput.gameObject);
                }
                else
                {
                    DestroyImmediate(dupInput.gameObject);
                }
            }
        }

        CreateThirdPage();
        SwapFishHeadings();

        List<TMP_InputField> allInputs = ScoreUI.GetComponentsInChildren<TMP_InputField>(true).ToList();

        fishermanWinInput = FindInput(allInputs, FishermanWinFieldName);

        List<TMP_InputField> fishermanFishInputs = FindInputs(allInputs, FishermanFishFieldName)
            .Where(input => secondPageTransform == null || !input.transform.IsChildOf(secondPageTransform))
            .OrderBy(GetInputXPosition)
            .ToList();
        fishermanCatchFishInput = fishermanFishInputs.ElementAtOrDefault(0);
        fishermanBucketWormInput = fishermanFishInputs.ElementAtOrDefault(1);

        fishWinInput = FindInput(allInputs, FishWinFieldName);
        fishEatWormInput = FindInput(allInputs, FishEatWormFieldName);
        fishSurviveInput = FindInput(allInputs, FishSurviveFieldName);
        spacebarJamMinInput = FindInput(allInputs, SpacebarJamMinFieldName);
        spacebarJamMaxInput = FindInput(allInputs, SpacebarJamMaxFieldName);
        fishTimerInput = FindInput(allInputs, FishTimerFieldName);
        hungerWormRateInput = FindInput(allInputs, HungerWormRateFieldName);
        wormSpawnRateInput = FindInput(allInputs, WormSpawnRateFieldName);
        bassSpeedInput = FindInput(allInputs, BassSpeedFieldName);
        hungerDepletionRateInput = FindInput(allInputs, HungerDepletionRateFieldName);
        goldenFishSpeedInput = FindInput(allInputs, GoldenFishSpeedFieldName);
        troutSpeedInput = FindInput(allInputs, TroutSpeedFieldName);
        goldenFishBonusInput = FindInput(allInputs, GoldenFishBonusFieldName);
        CreateAdditionalDebugInputs(allInputs);
        CreatePage2Extras(allInputs);
        ArrangeMovedSettings(allInputs);

        scoreInputs.Clear();
        TryRegisterInput(fishermanWinInput);
        TryRegisterInput(fishermanCatchFishInput);
        TryRegisterInput(fishermanBucketWormInput);
        TryRegisterInput(fishWinInput);
        TryRegisterInput(fishEatWormInput);
        TryRegisterInput(fishSurviveInput);
        TryRegisterInput(spacebarJamMinInput);
        TryRegisterInput(spacebarJamMaxInput);
        TryRegisterInput(fishTimerInput);
        TryRegisterInput(hungerWormRateInput);
        TryRegisterInput(wormSpawnRateInput);
        TryRegisterInput(bassSpeedInput);
        TryRegisterInput(hungerDepletionRateInput);
        TryRegisterInput(goldenFishSpeedInput);
        TryRegisterInput(troutSpeedInput);
        TryRegisterInput(goldenFishBonusInput);
        foreach (ExtraField extra in extraFields)
        {
            TryRegisterInput(extra.input);
        }

        CreateScoreResetButton();
        InitializeScoreSystemPages();
        AdjustScoreSystemDebugLayout();
        scoreInputsInitialized = true;
    }

    private void SaveScoreSystemSettingsFromInputs()
    {
        if (suppressScoreInputCallbacks || GS.Instance == null)
        {
            return;
        }

        if (GS.Instance.scoreSystemSettings == null)
        {
            GS.Instance.scoreSystemSettings = new ScoreSystemSettings();
        }

        GS.Instance.scoreSystemSettings.fishermanWinPoints = ReadInputValue(fishermanWinInput);
        GS.Instance.scoreSystemSettings.fishermanCatchFishPoints = ReadInputValue(fishermanCatchFishInput);
        GS.Instance.scoreSystemSettings.fishermanBucketWormPoints = ReadInputValue(fishermanBucketWormInput);
        GS.Instance.scoreSystemSettings.fishWinPoints = ReadInputValue(fishWinInput);
        GS.Instance.scoreSystemSettings.fishEatWormPoints = ReadInputValue(fishEatWormInput);
        GS.Instance.scoreSystemSettings.fishSurvivePoints = ReadInputValue(fishSurviveInput);
        GS.Instance.scoreSystemSettings.spacebarJamMin = ReadInputValue(spacebarJamMinInput);
        GS.Instance.scoreSystemSettings.spacebarJamMax = ReadInputValue(spacebarJamMaxInput);
        GS.Instance.scoreSystemSettings.fishTimerSeconds = ReadInputValue(fishTimerInput);
        GS.Instance.scoreSystemSettings.hungerWormRateAmount = ReadInputValue(hungerWormRateInput);
        GS.Instance.scoreSystemSettings.wormSpawnRate = ReadInputValue(wormSpawnRateInput);
        GS.Instance.scoreSystemSettings.bassSpeed = ReadInputValue(bassSpeedInput);
        GS.Instance.scoreSystemSettings.hungerDepletionRate = ReadInputValue(hungerDepletionRateInput);
        GS.Instance.scoreSystemSettings.goldenFishSpeed = ReadInputValue(goldenFishSpeedInput);
        GS.Instance.scoreSystemSettings.troutSpeed = ReadInputValue(troutSpeedInput);
        GS.Instance.scoreSystemSettings.goldenFishBonusPoints = ReadInputValue(goldenFishBonusInput);
        foreach (ExtraField extra in extraFields)
        {
            if (extra.input != null) extra.set(GS.Instance.scoreSystemSettings, ReadInputValue(extra.input));
        }
        GS.Instance.scoreSystemSettings.FillBlankValuesWithDefaults();
        RefreshJunkChanceText();

        GS.Instance.BroadcastScoreSystemSettingsIfHost();
    }

    private void ApplyScoreSystemSettingsToInputs()
    {
        if (GS.Instance == null || GS.Instance.scoreSystemSettings == null)
        {
            return;
        }

        GS.Instance.scoreSystemSettings.FillBlankValuesWithDefaults();

        suppressScoreInputCallbacks = true;

        WriteInputValue(fishermanWinInput, GS.Instance.scoreSystemSettings.fishermanWinPoints);
        WriteInputValue(fishermanCatchFishInput, GS.Instance.scoreSystemSettings.fishermanCatchFishPoints);
        WriteInputValue(fishermanBucketWormInput, GS.Instance.scoreSystemSettings.fishermanBucketWormPoints);
        WriteInputValue(fishWinInput, GS.Instance.scoreSystemSettings.fishWinPoints);
        WriteInputValue(fishEatWormInput, GS.Instance.scoreSystemSettings.fishEatWormPoints);
        WriteInputValue(fishSurviveInput, GS.Instance.scoreSystemSettings.fishSurvivePoints);
        WriteInputValue(spacebarJamMinInput, GS.Instance.scoreSystemSettings.spacebarJamMin);
        WriteInputValue(spacebarJamMaxInput, GS.Instance.scoreSystemSettings.spacebarJamMax);
        WriteInputValue(fishTimerInput, GS.Instance.scoreSystemSettings.fishTimerSeconds);
        WriteInputValue(hungerWormRateInput, GS.Instance.scoreSystemSettings.hungerWormRateAmount);
        WriteInputValue(wormSpawnRateInput, GS.Instance.scoreSystemSettings.wormSpawnRate);
        WriteInputValue(bassSpeedInput, GS.Instance.scoreSystemSettings.bassSpeed);
        WriteInputValue(hungerDepletionRateInput, GS.Instance.scoreSystemSettings.hungerDepletionRate);
        WriteInputValue(goldenFishSpeedInput, GS.Instance.scoreSystemSettings.goldenFishSpeed);
        WriteInputValue(troutSpeedInput, GS.Instance.scoreSystemSettings.troutSpeed);
        WriteInputValue(goldenFishBonusInput, GS.Instance.scoreSystemSettings.goldenFishBonusPoints);
        foreach (ExtraField extra in extraFields)
        {
            WriteInputValue(extra.input, extra.get(GS.Instance.scoreSystemSettings));
        }

        suppressScoreInputCallbacks = false;
        RefreshJunkChanceText();
    }

    private void UpdateScoreInputInteractivity()
    {
        bool canEdit = CanEditScoreSystemSettings();

        foreach (TMP_InputField input in scoreInputs)
        {
            if (input != null)
            {
                input.interactable = canEdit;
            }
        }

        if (scoreResetButton != null)
        {
            scoreResetButton.interactable = canEdit;
        }
    }

    private void InitializeScoreSystemPages()
    {
        if (ScoreUI == null || scorePagesInitialized)
        {
            return;
        }

        Transform secondPageTransform = FindChildByName(ScoreUI.transform, "2nd Panel");
        scoreSecondPage = secondPageTransform != null ? secondPageTransform.gameObject : null;

        Button[] buttons = ScoreUI.GetComponentsInChildren<Button>(true);
        scoreNextPageButton = buttons.FirstOrDefault(button =>
            NormalizeInputName(button.name) == "Right" &&
            (scoreSecondPage == null || !button.transform.IsChildOf(scoreSecondPage.transform)));
        scorePreviousPageButton = buttons.FirstOrDefault(button =>
            NormalizeInputName(button.name) == "Left" &&
            scoreSecondPage != null &&
            button.transform.IsChildOf(scoreSecondPage.transform));

        if (scoreNextPageButton != null)
        {
            scoreNextPageButton.onClick.RemoveListener(OpenScoreSecondPage);
            scoreNextPageButton.onClick.AddListener(OpenScoreSecondPage);
        }

        if (scorePreviousPageButton != null)
        {
            scorePreviousPageButton.onClick.RemoveListener(CloseScoreSecondPage);
            scorePreviousPageButton.onClick.AddListener(CloseScoreSecondPage);
        }

        // Page 2 gets the same "next" arrow as page 1; page 3's "back" arrow returns to page 2.
        if (scoreNextPageButton != null && scoreSecondPage != null && scoreThirdPage != null)
        {
            Button toThird = Instantiate(scoreNextPageButton, scoreNextPageButton.transform.parent);
            toThird.name = "Right Page 2";
            toThird.transform.SetParent(scoreSecondPage.transform, true);
            toThird.onClick = new Button.ButtonClickedEvent();
            toThird.onClick.AddListener(() => ShowThirdPage(true));

            Button toSecond = scoreThirdPage.GetComponentInChildren<Button>(true);
            if (toSecond != null)
            {
                toSecond.onClick = new Button.ButtonClickedEvent();
                toSecond.onClick.AddListener(() => ShowThirdPage(false));
            }
        }

        CloseScoreSecondPage();
        scorePagesInitialized = true;
    }

    private void OpenScoreSecondPage()
    {
        if (scoreSecondPage != null)
        {
            scoreSecondPage.SetActive(true);
        }

        ApplyScoreDebugExactRects();
    }

    private void ShowThirdPage(bool show)
    {
        if (scoreThirdPage != null) scoreThirdPage.SetActive(show);
        ApplyScoreDebugExactRects();
    }

    private void CloseScoreSecondPage()
    {
        if (scoreThirdPage != null) scoreThirdPage.SetActive(false);
        if (scoreSecondPage != null)
        {
            scoreSecondPage.SetActive(false);
        }
    }

    private bool CanEditScoreSystemSettings()
    {
        if (GS.Instance == null)
        {
            return true;
        }

        if (GS.Instance.isLan)
        {
            return NetworkServer.active || !NetworkClient.isConnected || GS.Instance.IsMirrorMasterClient;
        }

        return !PhotonNetwork.InRoom || PhotonNetwork.IsMasterClient;
    }

    private void TryRegisterInput(TMP_InputField input)
    {
        if (input == null || scoreInputs.Contains(input))
        {
            return;
        }

        input.onValueChanged.RemoveListener(OnScoreInputValueChanged);
        input.onValueChanged.AddListener(OnScoreInputValueChanged);
        scoreInputs.Add(input);
    }

    private void OnScoreInputValueChanged(string _)
    {
        SaveScoreSystemSettingsFromInputs();
    }

    private void ResetScoreSystemToDefaults()
    {
        if (GS.Instance == null)
        {
            return;
        }

        if (GS.Instance.scoreSystemSettings == null)
        {
            GS.Instance.scoreSystemSettings = new ScoreSystemSettings();
        }

        GS.Instance.scoreSystemSettings.Reset();
        ApplyScoreSystemSettingsToInputs();
        GS.Instance.BroadcastScoreSystemSettingsIfHost();
    }

    private void CreateScoreResetButton()
    {
        if (ScoreUI == null || scoreResetButton != null)
        {
            return;
        }

        TextMeshProUGUI title = ScoreUI.GetComponentsInChildren<TextMeshProUGUI>(true)
            .FirstOrDefault(text => NormalizeInputName(text.text).Equals("score system", System.StringComparison.OrdinalIgnoreCase));

        Transform parent = ScoreUI.transform;
        GameObject resetObject = new GameObject("ScoreSystem_ResetButton", typeof(RectTransform), typeof(Image), typeof(Button));
        resetObject.transform.SetParent(parent, false);

        RectTransform resetRect = resetObject.GetComponent<RectTransform>();
        resetRect.anchorMin = new Vector2(1f, 1f);
        resetRect.anchorMax = new Vector2(1f, 1f);
        resetRect.pivot = new Vector2(1f, 1f);
        resetRect.sizeDelta = new Vector2(70f, 20f);
        resetRect.anchoredPosition = ScoreResetButtonPosition;
        resetRect.localScale = Vector3.one * 4f;
        resetRect.SetAsLastSibling();

        Image resetImage = resetObject.GetComponent<Image>();
        resetImage.color = new Color(0.05f, 0.45f, 0.55f, 0.85f);

        scoreResetButton = resetObject.GetComponent<Button>();
        scoreResetButton.targetGraphic = resetImage;
        scoreResetButton.onClick.RemoveAllListeners();
        scoreResetButton.onClick.AddListener(ResetScoreSystemToDefaults);

        GameObject labelObject = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        labelObject.transform.SetParent(resetObject.transform, false);
        RectTransform labelRect = labelObject.GetComponent<RectTransform>();
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = Vector2.zero;
        labelRect.offsetMax = Vector2.zero;

        TextMeshProUGUI label = labelObject.GetComponent<TextMeshProUGUI>();
        label.text = "Reset";
        label.alignment = TextAlignmentOptions.Center;
        label.fontSize = 16f;
        label.color = Color.white;
        if (title != null && title.font != null)
        {
            label.font = title.font;
        }
    }

    private void AdjustScoreSystemDebugLayout()
    {
        if (ScoreUI == null || scoreLayoutAdjusted)
        {
            return;
        }

        ExpandClickableInput(fishWinInput);
        ExpandClickableInput(fishEatWormInput);
        ExpandClickableInput(fishSurviveInput);

        TextMeshProUGUI[] labels = ScoreUI.GetComponentsInChildren<TextMeshProUGUI>(true);
        foreach (TextMeshProUGUI label in labels)
        {
            if (label == null)
            {
                continue;
            }

            string normalizedText = NormalizeInputName(label.text);
            if (normalizedText == "Spacebar Jam" ||
                normalizedText == "Fish Timer" ||
                normalizedText == "Hunger Worm Rate")
            {
                MoveLabelLeft(label, 22f);
            }
        }


        ApplyScoreDebugExactRects();
        scoreLayoutAdjusted = true;
    }

    private void CreateAdditionalDebugInputs(List<TMP_InputField> allInputs)
    {
        if (fishTimerInput == null)
        {
            fishTimerInput = CreateScoreInput(FishTimerFieldName, spacebarJamMaxInput, FishTimerInputOffset, ScoreSystemSettings.DefaultFishTimerSeconds.ToString(), allInputs);
        }

        if (hungerDepletionRateInput == null)
        {
            hungerDepletionRateInput = CreateScoreInput(HungerDepletionRateFieldName, goldenFishBonusInput, HungerDepletionInputOffset, ScoreSystemSettings.DefaultHungerDepletionRate.ToString(), allInputs);
            GameObject depLabelObj = CreateScoreLabel("Depletion\nHunger Rate:", hungerDepletionRateInput, HungerDepletionLabelOffset);
            if (depLabelObj != null) depLabelObj.name = SceneObjectNames.DepletionLabel;
        }

        if (troutSpeedInput == null && goldenFishSpeedInput != null)
        {
            troutSpeedInput = CreateScoreInput(TroutSpeedFieldName, goldenFishSpeedInput, new Vector2(-160f, 0f), ScoreSystemSettings.DefaultTroutSpeed.ToString(), allInputs);
        }

        if (bassSpeedInput == null && wormSpawnRateInput != null)
        {
            bassSpeedInput = CreateScoreInput(BassSpeedFieldName, wormSpawnRateInput, BassSpeedInputOffset, ScoreSystemSettings.DefaultBassSpeed.ToString(), allInputs);
        }

        ApplyScoreDebugExactRects();
    }

    private TMP_InputField CreateScoreInput(string objectName, TMP_InputField template, Vector2 offsetFromTemplate, string defaultValue, List<TMP_InputField> allInputs)
    {
        if (template == null)
        {
            return null;
        }

        GameObject inputObject = Instantiate(template.gameObject, template.transform.parent);
        inputObject.name = objectName;

        RectTransform inputRect = inputObject.transform as RectTransform;
        RectTransform templateRect = template.transform as RectTransform;
        if (inputRect != null && templateRect != null)
        {
            inputRect.anchorMin = templateRect.anchorMin;
            inputRect.anchorMax = templateRect.anchorMax;
            inputRect.pivot = templateRect.pivot;
            inputRect.sizeDelta = templateRect.sizeDelta;
            inputRect.anchoredPosition = templateRect.anchoredPosition + offsetFromTemplate;
        }

        TMP_InputField input = inputObject.GetComponent<TMP_InputField>();
        input.onValueChanged.RemoveAllListeners();
        input.text = defaultValue;
        input.textComponent.text = defaultValue;
        allInputs.Add(input);
        return input;
    }

    private GameObject CreateScoreLabel(string text, TMP_InputField anchorInput, Vector2 offsetFromInput)
    {
        if (anchorInput == null || anchorInput.transform.parent.Find(text) != null)
        {
            return null;
        }

        TextMeshProUGUI templateLabel = ScoreUI.GetComponentsInChildren<TextMeshProUGUI>(true)
            .FirstOrDefault(label => NormalizeInputName(label.text) == "Hunger Worm Rate");
        GameObject labelObject = new GameObject(text, typeof(RectTransform), typeof(TextMeshProUGUI));
        labelObject.transform.SetParent(anchorInput.transform.parent, false);

        RectTransform labelRect = labelObject.GetComponent<RectTransform>();
        RectTransform inputRect = anchorInput.transform as RectTransform;
        if (inputRect != null)
        {
            labelRect.anchorMin = inputRect.anchorMin;
            labelRect.anchorMax = inputRect.anchorMax;
            labelRect.pivot = inputRect.pivot;
            labelRect.sizeDelta = new Vector2(180f, 56f);
            labelRect.anchoredPosition = inputRect.anchoredPosition + offsetFromInput;
        }

        TextMeshProUGUI label = labelObject.GetComponent<TextMeshProUGUI>();
        label.text = text;
        label.fontSize = templateLabel != null ? templateLabel.fontSize * 0.78f : 18f;
        label.color = templateLabel != null ? templateLabel.color : Color.cyan;
        label.alignment = TextAlignmentOptions.Left;
        if (templateLabel != null && templateLabel.font != null)
        {
            label.font = templateLabel.font;
        }

        return labelObject;
    }

    private static void ExpandClickableInput(TMP_InputField input)
    {
        if (input == null)
        {
            return;
        }

        RectTransform rectTransform = input.transform as RectTransform;
        if (rectTransform != null)
        {
            rectTransform.sizeDelta = new Vector2(rectTransform.sizeDelta.x + 16f, rectTransform.sizeDelta.y + 8f);
        }
    }

    private static void MoveLabelLeft(TextMeshProUGUI label, float amount)
    {
        RectTransform rectTransform = label.transform as RectTransform;
        if (rectTransform != null)
        {
            rectTransform.anchoredPosition += Vector2.left * amount;
        }
    }

    /// <summary>
    /// Places the boxes this script adds (trout speed, hunger depletion) under their labels.
    /// </summary>
    /// <remarks>
    /// These boxes are copies of other boxes, whose anchors differ, so a fixed anchoredPosition put
    /// the trout box off the page (the client saw an empty space under "Trout Speed"). Positions are
    /// now taken from where the labels actually are on screen, which holds for any anchor setup and
    /// any screen shape. Runs again whenever the page opens, after the canvas has laid out.
    /// </remarks>
    private void ApplyScoreDebugExactRects()
    {
        if (ScoreUI == null)
        {
            return;
        }

        Canvas.ForceUpdateCanvases();
        TextMeshProUGUI[] labels = ScoreUI.GetComponentsInChildren<TextMeshProUGUI>(true);
        TextMeshProUGUI troutLabel = labels.FirstOrDefault(label => NormalizeInputName(label.text) == "Trout Speed");
        TextMeshProUGUI depletionLabel = labels.FirstOrDefault(label => label.name == SceneObjectNames.DepletionLabel);

        // Depletion box (on the golden fish bonus row) gets its label on the label row above it.
        RectTransform depletionInput = hungerDepletionRateInput != null ? hungerDepletionRateInput.transform as RectTransform : null;
        if (depletionLabel != null && depletionInput != null)
        {
            depletionLabel.text = "Hunger\nDepletion Rate";
            depletionLabel.alignment = TextAlignmentOptions.Center;
            depletionLabel.textWrappingMode = TextWrappingModes.NoWrap;
            if (troutLabel != null)
            {
                depletionLabel.fontSize = troutLabel.fontSize * 0.8f;
                depletionLabel.color = troutLabel.color;
            }

            // Sit the label's text just above the box (it is two lines, so centring it on the
            // one-line labels' row would overlap the box).
            Vector3[] boxCorners = new Vector3[4];
            depletionInput.GetWorldCorners(boxCorners);
            float boxTop = boxCorners[1].y;
            float textHeight = depletionLabel.preferredHeight * depletionLabel.rectTransform.lossyScale.y;
            float gap = (boxCorners[1].y - boxCorners[0].y) * 0.15f;
            MoveCenterTo(depletionLabel.rectTransform,
                new Vector3(WorldCenter(depletionInput).x, boxTop + gap + textHeight * 0.5f, 0f));
        }

        // Page 1 (item 21): the "Fisherman" row label sat on the fish headings' line; level it
        // with the fisherman's own white boxes.
        TextMeshProUGUI fishermanLabel = labels.FirstOrDefault(label => NormalizeInputName(label.text) == "Fisherman");
        RectTransform fishermanBox = fishermanWinInput != null ? fishermanWinInput.transform as RectTransform : null;
        if (fishermanLabel != null && fishermanBox != null)
        {
            Vector3 at = WorldCenter(fishermanLabel.rectTransform);
            MoveCenterTo(fishermanLabel.rectTransform, new Vector3(at.x, WorldCenter(fishermanBox).y, 0f));
        }

        LayoutPage2Extras();
    }


    // =====================================================================================
    // Page 2 additions (client feedback 1.20, items 7, 11-14, 17 and the verification list)
    // =====================================================================================

    private sealed class ExtraField
    {
        public string label;
        public TMP_InputField input;
        public TextMeshProUGUI labelText;
        public System.Func<ScoreSystemSettings, string> get;
        public System.Action<ScoreSystemSettings, string> set;
        public Vector2 at; // centre of the box, 1920x1080 screen units from the top-left
    }

    private readonly List<ExtraField> extraFields = new List<ExtraField>();
    private TextMeshProUGUI junkChanceText;
    private TextMeshProUGUI junkHeader;
    private TextMeshProUGUI shopHeader;
    private TextMeshProUGUI shopIntervalLabel;
    private TMP_InputField shopIntervalInput;
    private Button shopUnitButton;
    private TextMeshProUGUI shopUnitText;
    private TextMeshProUGUI shopCountdownLabel;
    private TextMeshProUGUI shopCountdownText;
    private Button shopResetTimerButton;
    private int shopIntervalUnit = 2; // 0 = seconds, 1 = minutes, 2 = hours
    private static readonly string[] ShopUnitNames = { "SEC", "MIN", "HRS" };
    private static readonly double[] ShopUnitSeconds = { 1.0, 60.0, 3600.0 };

    // Left column: the fish and fisherman settings. Right: junk spawning and the shop rotation.
    private const float LeftBoxX = 647f;
    private const float JunkBoxX = 1250f;
    private const float ShopBoxX = 1640f;

    private void CreatePage2Extras(List<TMP_InputField> allInputs)
    {
        if (scoreSecondPage == null || wormSpawnRateInput == null || extraFields.Count > 0)
        {
            return;
        }

        AddExtra("Worms Per Player", "WormsPerPlayer_InputField", new Vector2(LeftBoxX, 330f),
            x => x.wormsPerPlayer, (x, v) => x.wormsPerPlayer = v, allInputs);
        AddExtra("Snagging Escape Timer", "SnagEscapeTimer_InputField", new Vector2(LeftBoxX, 490f),
            x => x.snagEscapeTimer, (x, v) => x.snagEscapeTimer = v, allInputs);
        AddExtra("Base Reeling Speed", "BaseReelSpeed_InputField", new Vector2(LeftBoxX, 570f),
            x => x.baseReelSpeed, (x, v) => x.baseReelSpeed = v, allInputs);
        AddExtra("Right-Click Speed Boost", "ReelBoost_InputField", new Vector2(LeftBoxX, 650f),
            x => x.reelBoost, (x, v) => x.reelBoost = v, allInputs);

        AddExtra("Junk Spawn Interval (sec)", "JunkSpawnInterval_InputField", new Vector2(JunkBoxX, 300f),
            x => x.junkSpawnInterval, (x, v) => x.junkSpawnInterval = v, allInputs);
        AddExtra("Junk Spawn Threshold (/100)", "JunkSpawnThreshold_InputField", new Vector2(JunkBoxX, 385f),
            x => x.junkSpawnThreshold, (x, v) => x.junkSpawnThreshold = v, allInputs);
        AddExtra("Maximum Junk Count", "JunkMaxCount_InputField", new Vector2(JunkBoxX, 555f),
            x => x.junkMaxCount, (x, v) => x.junkMaxCount = v, allInputs);

        junkHeader = CreatePage2Text("Junk Spawning", 46f, TextAlignmentOptions.Center, new Vector2(1060f, 215f), new Vector2(520f, 60f));
        junkChanceText = CreatePage2Text(string.Empty, 34f, TextAlignmentOptions.Center, new Vector2(1060f, 470f), new Vector2(520f, 56f));

        // Shop Rotation: local to this install, for testing the rotation without waiting a day.
        shopHeader = CreatePage2Text("Shop Rotation", 46f, TextAlignmentOptions.Center, new Vector2(1560f, 215f), new Vector2(380f, 60f));
        shopIntervalLabel = CreatePage2Text("Rotation Interval", 34f, TextAlignmentOptions.Center, new Vector2(1560f, 280f), new Vector2(380f, 50f));
        shopIntervalInput = CreateScoreInput("ShopRotationInterval_InputField", wormSpawnRateInput, Vector2.zero, "24", allInputs);
        shopIntervalInput.contentType = TMP_InputField.ContentType.DecimalNumber;
        shopIntervalInput.onEndEdit.AddListener(_ => ApplyShopInterval());
        shopUnitButton = CreatePage2Button("ShopRotationUnit_Button", "HRS", new Vector2(30f, 18f), out shopUnitText, CycleShopUnit);
        shopCountdownLabel = CreatePage2Text("Time Until Next Rotation", 30f, TextAlignmentOptions.Center, new Vector2(1560f, 440f), new Vector2(400f, 50f));
        shopCountdownText = CreatePage2Text("--:--:--", 44f, TextAlignmentOptions.Center, new Vector2(1560f, 495f), new Vector2(380f, 60f));
        shopResetTimerButton = CreatePage2Button("ShopRotationReset_Button", "Reset Timer", new Vector2(95f, 20f), out _, () =>
        {
            SaltShopService.ResetRotationTimer();
        });

        ShowShopInterval();
        shopCountdownText.gameObject.AddComponent<ShopRotationCountdownLabel>();
    }

    // ----- 1.21: page 3 and the settings that changed page -----

    private const float SpeedBoxX = 1050f;
    private const float HungerBoxX = 1560f;

    /// <summary>Settings that existed before 1.21 and moved: box, new label, page and place.</summary>
    private readonly List<ExtraField> movedFields = new List<ExtraField>();

    /// <summary>Page 3 is page 2's empty frame: background, title and back arrow.</summary>
    private void CreateThirdPage()
    {
        if (scoreSecondPage == null || scoreThirdPage != null)
        {
            return;
        }

        scoreThirdPage = Instantiate(scoreSecondPage, scoreSecondPage.transform.parent);
        scoreThirdPage.name = "3rd Panel";
        scoreThirdPage.transform.SetSiblingIndex(scoreSecondPage.transform.GetSiblingIndex() + 1);
        foreach (TMP_InputField input in scoreThirdPage.GetComponentsInChildren<TMP_InputField>(true))
        {
            DestroyImmediate(input.gameObject);
        }
        foreach (TextMeshProUGUI text in scoreThirdPage.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            if (!NormalizeInputName(text.text).Equals("score system", System.StringComparison.OrdinalIgnoreCase))
            {
                DestroyImmediate(text.gameObject);
            }
        }
        scoreThirdPage.SetActive(false);
    }

    /// <summary>The fish row's "Worm" and "Win" headings stood over each other's boxes.</summary>
    private void SwapFishHeadings()
    {
        Transform headings = FindChildByName(ScoreUI.transform, "Headers 2");
        if (headings == null) return;
        foreach (TextMeshProUGUI text in headings.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            string heading = NormalizeInputName(text.text);
            if (heading.Equals("worm", System.StringComparison.OrdinalIgnoreCase)) text.text = "Win";
            else if (heading.Equals("win", System.StringComparison.OrdinalIgnoreCase)) text.text = "Worm";
        }
        foreach (TextMeshProUGUI text in ScoreUI.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            string unit = NormalizeInputName(text.text);
            if (unit.Equals("point", System.StringComparison.OrdinalIgnoreCase)) text.text = "Points";
            else if (unit.Equals("points", System.StringComparison.OrdinalIgnoreCase)) text.text = "Point";
        }
    }

    private void HideLabel(params string[] texts)
    {
        foreach (TextMeshProUGUI label in ScoreUI.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            if (System.Array.IndexOf(texts, NormalizeInputName(label.text)) >= 0) label.gameObject.SetActive(false);
        }
    }

    private void MoveSetting(string label, TMP_InputField input, Transform page, Vector2 at, float size)
    {
        if (input == null || page == null) return;
        input.transform.SetParent(page, false);
        TextMeshProUGUI text = CreatePage2Text(label, size, TextAlignmentOptions.Right, Vector2.zero, new Vector2(430f, 56f));
        text.transform.SetParent(page, true);
        movedFields.Add(new ExtraField { label = label, input = input, labelText = text, at = at });
    }

    /// <summary>
    /// Client, 1.21: the escape timers sit together on page 2, the two worm hunger settings together
    /// on page 1, and all four speeds together on page 3. That frees page 1's bottom right corner
    /// for Reset Player Progress.
    /// </summary>
    private void ArrangeMovedSettings(List<TMP_InputField> allInputs)
    {
        if (scoreSecondPage == null || scoreThirdPage == null || movedFields.Count > 0) return;

        HideLabel("Fish Timer", "Hunger Worm Rate", "Amount", "/100", "Trout Speed", "Golden Fish Speed", "Bass Speed");

        Transform first = ScoreUI.transform;
        MoveSetting("Normal Escape Timer", fishTimerInput, scoreSecondPage.transform, new Vector2(LeftBoxX, 410f), 38f);

        // Page 1. New objects go under the second page's panel in the draw order.
        MoveSetting("Regular Worm Hunger", hungerWormRateInput, first, new Vector2(HungerBoxX, 500f), 36f);
        AddExtra("Hook Worm Hunger", "HookWormHunger_InputField", new Vector2(HungerBoxX, 590f),
            x => x.hookWormHunger, (x, v) => x.hookWormHunger = v, allInputs);
        ExtraField hook = extraFields[extraFields.Count - 1];
        hook.input.transform.SetParent(first, false);
        hook.labelText.transform.SetParent(first, true);
        hook.labelText.fontSizeMax = 36f;
        for (int i = 0; i < 2; i++)
        {
            TextMeshProUGUI outOf = CreatePage2Text("/100", 36f, TextAlignmentOptions.Left, new Vector2(1670f, 500f + 90f * i), new Vector2(100f, 56f));
            outOf.transform.SetParent(first, true);
            outOf.transform.SetSiblingIndex(scoreSecondPage.transform.GetSiblingIndex());
        }
        foreach (Transform t in new[] { hungerWormRateInput.transform, movedFields[1].labelText.transform, hook.input.transform, hook.labelText.transform })
        {
            t.SetSiblingIndex(scoreSecondPage.transform.GetSiblingIndex());
        }

        // Page 3.
        MoveSetting("Goldfish Speed", goldenFishSpeedInput, scoreThirdPage.transform, new Vector2(SpeedBoxX, 330f), 44f);
        MoveSetting("Trout Speed", troutSpeedInput, scoreThirdPage.transform, new Vector2(SpeedBoxX, 430f), 44f);
        MoveSetting("Bass Speed", bassSpeedInput, scoreThirdPage.transform, new Vector2(SpeedBoxX, 530f), 44f);
        AddExtra("Vertical Swimming Speed", "VerticalSwimSpeed_InputField", new Vector2(SpeedBoxX, 630f),
            x => x.verticalSwimSpeed, (x, v) => x.verticalSwimSpeed = v, allInputs);
        ExtraField vertical = extraFields[extraFields.Count - 1];
        vertical.input.transform.SetParent(scoreThirdPage.transform, false);
        vertical.labelText.transform.SetParent(scoreThirdPage.transform, true);
        vertical.labelText.fontSizeMax = 44f;

        resetPlayerButton = CreatePage2Button("ResetPlayerProgress_Button", "Reset Player Progress", new Vector2(110f, 20f), out _,
            () => PlayerProgressReset.OpenSelector(ScoreUI.transform));
        resetPlayerButton.transform.SetParent(first, true);
        resetPlayerButton.transform.SetSiblingIndex(scoreSecondPage.transform.GetSiblingIndex());
        resetPlayerButton.GetComponent<Image>().color = new Color(0.6f, 0.2f, 0.15f, 0.9f);
    }

    private void AddExtra(string label, string objectName, Vector2 at,
        System.Func<ScoreSystemSettings, string> get, System.Action<ScoreSystemSettings, string> set,
        List<TMP_InputField> allInputs)
    {
        TMP_InputField input = CreateScoreInput(objectName, wormSpawnRateInput, Vector2.zero, get(new ScoreSystemSettings()), allInputs);
        if (input == null)
        {
            return;
        }
        input.contentType = TMP_InputField.ContentType.DecimalNumber;
        bool junk = at.x > LeftBoxX + 1f;
        TextMeshProUGUI labelText = CreatePage2Text(label, junk ? 32f : 38f, TextAlignmentOptions.Right, Vector2.zero, new Vector2(430f, 56f));
        extraFields.Add(new ExtraField { label = label, input = input, labelText = labelText, get = get, set = set, at = at });
    }

    /// <summary>A label in the page's own cyan style, a child of page 2.</summary>
    private TextMeshProUGUI CreatePage2Text(string text, float size, TextAlignmentOptions alignment, Vector2 at, Vector2 box)
    {
        TextMeshProUGUI template = ScoreUI.GetComponentsInChildren<TextMeshProUGUI>(true)
            .FirstOrDefault(label => NormalizeInputName(label.text) == "Worm Spawn Rate");
        GameObject go = new GameObject("Debug_" + (string.IsNullOrEmpty(text) ? "Text" : text), typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(scoreSecondPage.transform, false);
        TextMeshProUGUI label = go.GetComponent<TextMeshProUGUI>();
        if (template != null)
        {
            label.font = template.font;
            label.color = template.color;
        }
        label.text = text;
        label.enableAutoSizing = true;
        label.fontSizeMax = size;
        label.fontSizeMin = 14f;
        label.alignment = alignment;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.raycastTarget = false;
        label.rectTransform.sizeDelta = box;
        page2TextPositions[label] = at;
        return label;
    }

    private readonly Dictionary<TextMeshProUGUI, Vector2> page2TextPositions = new Dictionary<TextMeshProUGUI, Vector2>();

    private Button CreatePage2Button(string name, string text, Vector2 size, out TextMeshProUGUI labelOut, UnityEngine.Events.UnityAction onClick)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(scoreSecondPage.transform, false);
        RectTransform rect = (RectTransform)go.transform;
        rect.sizeDelta = size;
        rect.localScale = Vector3.one * 4f; // the same build as the Reset button
        Image image = go.GetComponent<Image>();
        image.color = new Color(0.05f, 0.45f, 0.55f, 0.85f);
        Button button = go.GetComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(onClick);

        GameObject labelObject = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        labelObject.transform.SetParent(go.transform, false);
        RectTransform labelRect = (RectTransform)labelObject.transform;
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = labelRect.offsetMax = Vector2.zero;
        TextMeshProUGUI label = labelObject.GetComponent<TextMeshProUGUI>();
        label.text = text;
        label.alignment = TextAlignmentOptions.Center;
        label.enableAutoSizing = true;
        label.fontSizeMax = 12f;
        label.fontSizeMin = 6f;
        label.color = Color.white;
        TextMeshProUGUI font = ScoreUI.GetComponentsInChildren<TextMeshProUGUI>(true)
            .FirstOrDefault(t => NormalizeInputName(t.text).Equals("score system", System.StringComparison.OrdinalIgnoreCase));
        if (font != null) label.font = font.font;
        labelOut = label;
        return button;
    }

    /// <summary>Screen position (1920x1080, from the top-left) to a world point on this canvas.</summary>
    private Vector3 Page2World(Vector2 at)
    {
        RectTransform root = ScoreUI.transform as RectTransform;
        Canvas canvas = root.GetComponentInParent<Canvas>();
        RectTransform canvasRect = canvas.rootCanvas.transform as RectTransform;
        Vector3[] c = new Vector3[4];
        canvasRect.GetWorldCorners(c); // 0 = bottom-left, 2 = top-right
        float u = at.x / 1920f;
        float v = 1f - at.y / 1080f;
        return new Vector3(Mathf.Lerp(c[0].x, c[2].x, u), Mathf.Lerp(c[0].y, c[2].y, v), 0f);
    }

    private void LayoutPage2Extras()
    {
        if (extraFields.Count == 0 || scoreSecondPage == null)
        {
            return;
        }

        RectTransform template = wormSpawnRateInput.transform as RectTransform;
        TextMeshProUGUI[] labels = ScoreUI.GetComponentsInChildren<TextMeshProUGUI>(true);
        TextMeshProUGUI wormLabel = labels.FirstOrDefault(label => NormalizeInputName(label.text) == "Worm Spawn Rate");
        float boxWidthWorld = WorldSize(template).x;

        // The two settings that were already on this page move up to start the left column.
        PlaceRow(wormSpawnRateInput, wormLabel, new Vector2(LeftBoxX, 250f), boxWidthWorld);
        foreach (ExtraField moved in movedFields)
        {
            MatchSize((RectTransform)moved.input.transform, template);
            PlaceRow(moved.input, moved.labelText, moved.at, boxWidthWorld);
        }
        if (resetPlayerButton != null)
        {
            MoveCenterTo((RectTransform)resetPlayerButton.transform, Page2World(new Vector2(1330f, 862f)));
            resetPlayerButton.gameObject.SetActive(PlayerProgressReset.CanInitiate);
        }

        foreach (ExtraField extra in extraFields)
        {
            RectTransform box = extra.input.transform as RectTransform;
            MatchSize(box, template);
            PlaceRow(extra.input, extra.labelText, extra.at, boxWidthWorld);
        }

        foreach (KeyValuePair<TextMeshProUGUI, Vector2> pair in page2TextPositions)
        {
            if (pair.Value != Vector2.zero)
            {
                MoveCenterTo(pair.Key.rectTransform, Page2World(pair.Value));
            }
        }

        if (shopIntervalInput != null)
        {
            RectTransform box = shopIntervalInput.transform as RectTransform;
            box.sizeDelta = template.sizeDelta;
            MoveCenterTo(box, Page2World(new Vector2(1495f, 350f)));
            MoveCenterTo((RectTransform)shopUnitButton.transform, Page2World(new Vector2(1630f, 350f)));
            MoveCenterTo((RectTransform)shopResetTimerButton.transform, Page2World(new Vector2(1560f, 590f)));
        }
    }

    /// <summary>Box centred at <paramref name="at"/>; its label right-aligned just left of it.</summary>
    private void PlaceRow(TMP_InputField input, TextMeshProUGUI label, Vector2 at, float boxWidthWorld)
    {
        if (input == null)
        {
            return;
        }

        Vector3 boxCenter = Page2World(at);
        MoveCenterTo(input.transform as RectTransform, boxCenter);
        if (label != null)
        {
            label.alignment = TextAlignmentOptions.Right;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            float labelWidthWorld = WorldSize(label.rectTransform).x;
            float gap = boxWidthWorld * 0.25f;
            MoveCenterTo(label.rectTransform, new Vector3(boxCenter.x - boxWidthWorld * 0.5f - gap - labelWidthWorld * 0.5f, boxCenter.y, 0f));
        }
    }

    /// <summary>The same size on screen as the template, whatever scale and size the box's parent has.</summary>
    private static void MatchSize(RectTransform box, RectTransform template)
    {
        box.anchorMin = box.anchorMax = new Vector2(0.5f, 0.5f);
        box.sizeDelta = template.rect.size;
        Vector3 parent = box.parent.lossyScale;
        Vector3 wanted = template.lossyScale;
        box.localScale = new Vector3(wanted.x / parent.x, wanted.y / parent.y, 1f);
    }

    private static Vector2 WorldSize(RectTransform rect)
    {
        Vector3[] c = new Vector3[4];
        rect.GetWorldCorners(c);
        return new Vector2(c[2].x - c[0].x, c[2].y - c[0].y);
    }

    /// <summary>"Junk Spawn Chance": the share of 1-100 rolls at or above the threshold.</summary>
    private void RefreshJunkChanceText()
    {
        if (junkChanceText == null || GS.Instance == null || GS.Instance.scoreSystemSettings == null)
        {
            return;
        }
        junkChanceText.text = "Junk Spawn Chance: " + GS.Instance.scoreSystemSettings.GetJunkSpawnChancePercent() + "%";
    }

    private void CycleShopUnit()
    {
        shopIntervalUnit = (shopIntervalUnit + 1) % ShopUnitNames.Length;
        if (shopUnitText != null) shopUnitText.text = ShopUnitNames[shopIntervalUnit];
        ApplyShopInterval();
    }

    private void ApplyShopInterval()
    {
        if (shopIntervalInput == null)
        {
            return;
        }

        if (!double.TryParse(shopIntervalInput.text.Trim(), out double value) || value <= 0)
        {
            ShowShopInterval();
            return;
        }

        double seconds = System.Math.Max(1.0, value * ShopUnitSeconds[shopIntervalUnit]);
        // 24 hours is the normal shop: store no override at all, so the public rotation is untouched.
        SaltShopService.SetIntervalOverride(System.Math.Abs(seconds - 86400.0) < 0.5 ? 0 : seconds);
    }

    private void ShowShopInterval()
    {
        double seconds = SaltShopService.IntervalSeconds;
        if (seconds % 3600.0 == 0) shopIntervalUnit = 2;
        else if (seconds % 60.0 == 0) shopIntervalUnit = 1;
        else shopIntervalUnit = 0;
        if (shopIntervalInput != null) shopIntervalInput.text = (seconds / ShopUnitSeconds[shopIntervalUnit]).ToString("0.##");
        if (shopUnitText != null) shopUnitText.text = ShopUnitNames[shopIntervalUnit];
    }

    private static Vector3 WorldCenter(RectTransform rectTransform)
    {
        Vector3[] corners = new Vector3[4];
        rectTransform.GetWorldCorners(corners);
        return (corners[0] + corners[2]) * 0.5f;
    }

    /// <summary>Moves a rect so its centre is at the given world x/y, keeping its depth.</summary>
    private static void MoveCenterTo(RectTransform rectTransform, Vector3 worldCenter)
    {
        Vector3 current = WorldCenter(rectTransform);
        Vector3 delta = new Vector3(worldCenter.x - current.x, worldCenter.y - current.y, 0f);
        rectTransform.position += delta;
    }

    private static TMP_InputField FindInput(IEnumerable<TMP_InputField> inputs, string targetName)
    {
        return FindInputs(inputs, targetName).FirstOrDefault();
    }

    private static Transform FindChildByName(Transform root, string targetName)
    {
        if (root == null)
        {
            return null;
        }

        string normalizedTargetName = NormalizeInputName(targetName);
        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
        {
            if (NormalizeInputName(child.name) == normalizedTargetName)
            {
                return child;
            }
        }

        return null;
    }

    private static IEnumerable<TMP_InputField> FindInputs(IEnumerable<TMP_InputField> inputs, string targetName)
    {
        string normalizedTargetName = NormalizeInputName(targetName);
        return inputs.Where(input => NormalizeInputName(input.name) == normalizedTargetName);
    }

    private static string NormalizeInputName(string inputName)
    {
        return string.IsNullOrWhiteSpace(inputName) ? string.Empty : inputName.Trim();
    }

    private static float GetInputXPosition(TMP_InputField input)
    {
        RectTransform rectTransform = input.transform as RectTransform;
        return rectTransform != null ? rectTransform.anchoredPosition.x : 0f;
    }

    private static string ReadInputValue(TMP_InputField input)
    {
        return input == null ? string.Empty : input.text.Trim();
    }

    private static void WriteInputValue(TMP_InputField input, string value)
    {
        if (input == null)
        {
            return;
        }

        string safeValue = value ?? string.Empty;
        if (input.text != safeValue)
        {
            input.text = safeValue;
        }
    }
}


/// <summary>Debug Mode's "Time Until Next Rotation": the same clock The Salty Shop shows.</summary>
public class ShopRotationCountdownLabel : MonoBehaviour
{
    private TextMeshProUGUI label;
    private string last;

    private void Awake()
    {
        label = GetComponent<TextMeshProUGUI>();
    }

    private void Update()
    {
        if (label == null)
        {
            return;
        }
        string text = SaltShopService.FormatCountdown(SaltShopService.TimeUntilNextRotation(System.DateTime.UtcNow));
        if (text != last)
        {
            last = text;
            label.text = text;
        }
    }
}

}
