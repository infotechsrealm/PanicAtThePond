using UnityEngine;
using UnityEngine.UI;
using System.Collections;
using System.Collections.Generic;
using Mirror;
using Photon.Pun;
using TMPro;

using PanicAtThePond.Controllers;
using PanicAtThePond.Gameplay;
using PanicAtThePond.UI;
using PanicAtThePond.Shop;
using PanicAtThePond.Data;
using PanicAtThePond.Utilities;

namespace PanicAtThePond.Managers
{
public class ScoreManager : MonoBehaviourPunCallbacks
{
    public static ScoreManager Instance;

    [Header("UI References")]
    public GameObject winScreensContainer;
    [SerializeField] private GameObject scoreScreen;
    public GameObject winnerScreen;

    [Header("Player Wrappers (ScoreScreen) — Assign Wrapper1 to Wrapper7")]
    public GameObject[] playerWrappers;

    [Header("Winner UI (WinnerScreen)")]
    public TextMeshProUGUI winnerNameText;
    [SerializeField] private TextMeshProUGUI winnerScoreText;

    [Header("Buttons (WinnerScreen)")]
    public Button playAgainBtn;
    [SerializeField] private Button lobbyButton;

    [Header("Dropdown References")]
    public Dropdown gameModeDropdown;

    [Header("Animation Settings")]
    [Tooltip("How long the bar-rise animation plays")]
    public float animationDuration = 4f;

    [Tooltip("Max Y rise (pixels) for the highest scorer — they will go ABOVE this (out of box)")]
    public float maxHeight = 200f;

    [Tooltip("Extra Y the WINNER overshoots past maxHeight (the 'out of box' effect)")]
    public float winnerOvershoot = 80f;

    [Tooltip("Horizontal padding from the left/right edges of the score area")]
    public float horizontalPadding = 110f;

    [Tooltip("Ease curve for the rise animation (leave as default EaseOut if none assigned)")]
    public AnimationCurve riseCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);

    // -----------------------------------------------------------------------
    // Internal state
    // -----------------------------------------------------------------------
    private bool hasSavedCoinsThisRound = false;
    private Vector2[] wrapperStartPositions;

    // -----------------------------------------------------------------------

    private void Awake()
    {
        Instance = this;
        animationDuration = Mathf.Max(animationDuration, 9f);
        CacheWrapperStartPositions();
        HideAllScreens();
    }

    private void Start()
    {
        if (playAgainBtn != null)
        {
            playAgainBtn.onClick.RemoveAllListeners();
            playAgainBtn.onClick.AddListener(OnPlayAgainClicked);
        }
        if (lobbyButton != null)
        {
            lobbyButton.onClick.RemoveAllListeners();
            lobbyButton.onClick.AddListener(OnLobbyClicked);
        }
    }

    // -----------------------------------------------------------------------
    // Screen helpers
    // -----------------------------------------------------------------------

    public void HideAllScreens()
    {
        if (winScreensContainer != null) winScreensContainer.SetActive(false);
        if (scoreScreen != null)        scoreScreen.SetActive(false);
        if (winnerScreen != null)       winnerScreen.SetActive(false);
    }

    // -----------------------------------------------------------------------
    // Score Screen
    // -----------------------------------------------------------------------

    public void ShowScoreScreen(Dictionary<string, int> currentScores)
    {
        EnsureWrapperStartPositions();
        HideAllScreens();
        if (winScreensContainer != null) winScreensContainer.SetActive(true);
        if (scoreScreen != null)         scoreScreen.SetActive(true);

        // Lay the screen out before the first frame draws, and fade it in: it used to pop in at
        // full opacity in the same frame the game over panel vanished, which read as a flicker
        // (client, Dec 11).
        Canvas.ForceUpdateCanvases();
        StartFadeIn();

        if (chestRoutine != null) StopCoroutine(chestRoutine);
        chestRoutine = StartCoroutine(AnimateChests(currentScores));
    }

    /// <summary>Seconds the score screen takes to fade in.</summary>
    public const float FadeInSeconds = 0.45f;

    private Coroutine chestRoutine;
    private Coroutine fadeRoutine;

    // Last laid-out slots, so a match result can pull the winner's chest from where it stands.
    private readonly List<string> slotNames = new List<string>();
    private Vector2[] slotStarts = new Vector2[0];
    private float[] slotRise = new float[0];

    private void StartFadeIn()
    {
        if (winScreensContainer == null) return;
        CanvasGroup group = winScreensContainer.GetComponent<CanvasGroup>();
        if (group == null) group = winScreensContainer.AddComponent<CanvasGroup>();
        if (fadeRoutine != null) StopCoroutine(fadeRoutine);
        fadeRoutine = StartCoroutine(Fade(group));
    }

    private IEnumerator Fade(CanvasGroup group)
    {
        group.alpha = 0f;
        float t = 0f;
        while (t < FadeInSeconds)
        {
            t += Time.deltaTime;
            group.alpha = Mathf.SmoothStep(0f, 1f, t / FadeInSeconds);
            yield return null;
        }

        group.alpha = 1f;
        fadeRoutine = null;
    }

    /// <summary>
    /// Where a chest should sit, as a fraction of its travel (0 = bottom, 1 = the top band).
    /// </summary>
    /// <remarks>
    /// Deep Sea Fishing splits the travel into five equal bands, one per round: the cumulative
    /// leader reaches the band of the round just played and everyone else is in proportion to the
    /// leader's score (client reference image, Dec 11). Quick Cast is a single round, so the leader
    /// reaches the top. Nobody goes past the top here; only a match result pulls a chest off.
    /// </remarks>
    private static float TargetFraction(int score, int leaderScore)
    {
        int totalRounds = GS.Instance != null && GS.Instance.currentGameMode == 2 ? 5 : 1;
        int round = GS.Instance != null ? Mathf.Clamp(GS.Instance.currentRound, 1, totalRounds) : totalRounds;
        float leaderFraction = round / (float)totalRounds;
        return leaderScore > 0 ? Mathf.Clamp01(score / (float)leaderScore) * leaderFraction : 0f;
    }

    private IEnumerator AnimateChests(Dictionary<string, int> scores)
    {
        int leaderScore = 0;
        foreach (var kvp in scores) leaderScore = Mathf.Max(leaderScore, kvp.Value);

        slotNames.Clear();
        foreach (var kvp in scores)
        {
            if (slotNames.Count >= playerWrappers.Length) break;
            slotNames.Add(kvp.Key);
        }

        int slotCount = slotNames.Count;
        slotStarts = CalculateWrapperStartPositions(slotCount);
        slotRise = new float[slotCount];
        float[] fromRise = new float[slotCount];
        int[] fromScore = new int[slotCount];
        int[] toScore = new int[slotCount];

        for (int i = 0; i < slotCount; i++)
        {
            string name = slotNames[i];
            toScore[i] = scores[name];
            // Carry on from where this chest was left last round (Deep Sea Fishing); the first
            // round, and Quick Cast, start at the bottom.
            float fromFraction = GS.Instance != null && GS.Instance.chestHeights.TryGetValue(name, out float f) ? f : 0f;
            fromScore[i] = GS.Instance != null && GS.Instance.chestScores.TryGetValue(name, out int sc) ? sc : 0;
            fromRise[i] = fromFraction * maxHeight;
            slotRise[i] = TargetFraction(toScore[i], leaderScore) * maxHeight;
        }

        // Place every chest at its starting point before anything is drawn.
        for (int i = 0; i < playerWrappers.Length; i++)
        {
            GameObject wrapper = playerWrappers[i];
            if (wrapper == null) continue;
            if (i >= slotCount)
            {
                wrapper.SetActive(false);
                continue;
            }

            ResetWrapperChildOffset(wrapper);
            SetChest(i, fromRise[i], fromScore[i]);
            foreach (TextMeshProUGUI t in wrapper.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                if (t.gameObject.name.Contains(SceneObjectNames.ScoreRowNameLabel)) t.text = slotNames[i];
            }

            wrapper.SetActive(true);
        }

        float elapsed = 0f;
        while (elapsed < animationDuration)
        {
            elapsed += Time.deltaTime;
            float tRaw = Mathf.Clamp01(elapsed / animationDuration);
            float tSmooth = tRaw * tRaw * tRaw * (tRaw * (tRaw * 6f - 15f) + 10f);
            float tEased = riseCurve != null ? riseCurve.Evaluate(tSmooth) : tSmooth;
            for (int i = 0; i < slotCount; i++)
            {
                SetChest(i, Mathf.Lerp(fromRise[i], slotRise[i], tEased),
                    Mathf.RoundToInt(Mathf.Lerp(fromScore[i], toScore[i], tEased)));
            }

            yield return null;
        }

        for (int i = 0; i < slotCount; i++)
        {
            SetChest(i, slotRise[i], toScore[i]);
            if (GS.Instance != null)
            {
                GS.Instance.chestHeights[slotNames[i]] = maxHeight > 0f ? slotRise[i] / maxHeight : 0f;
                GS.Instance.chestScores[slotNames[i]] = toScore[i];
            }
        }

        chestRoutine = null;
        yield return new WaitForSeconds(3f);
        OnScoreScreenComplete();
    }

    private void SetChest(int slot, float rise, int shownScore)
    {
        GameObject wrapper = playerWrappers[slot];
        RectTransform wrapperRT = GetWrapperRect(wrapper);
        if (wrapperRT != null && slot < slotStarts.Length)
        {
            wrapperRT.anchoredPosition = new Vector2(slotStarts[slot].x, slotStarts[slot].y + rise);
        }

        foreach (TextMeshProUGUI tx in wrapper.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            if (tx.gameObject.name.Contains(SceneObjectNames.ScoreRowScoreLabel)) tx.text = shownScore.ToString();
        }
    }

    /// <summary>
    /// The end of the match: show the chests (already up, or as they were left), pull only the
    /// winner's chest up off the screen, then the winner screen. Everyone else's chest stays.
    /// </summary>
    public void ShowMatchWinner(string winnerName, int winnerScore)
    {
        if (chestRoutine != null)
        {
            // This player's chests were still rising: finish them where they were heading.
            StopCoroutine(chestRoutine);
            chestRoutine = null;
            for (int i = 0; i < slotNames.Count; i++) SetChest(i, slotRise[i], GS.Instance.playerScores.TryGetValue(slotNames[i], out int v) ? v : 0);
        }

        StartCoroutine(PullWinnerOffThenShowWinner(winnerName, winnerScore));
    }

    /// <summary>Seconds the winner's chest takes to leave the screen.</summary>
    public const float PullOffSeconds = 1.8f;

    private IEnumerator PullWinnerOffThenShowWinner(string winnerName, int winnerScore)
    {
        bool screenUp = scoreScreen != null && scoreScreen.activeInHierarchy && slotNames.Count > 0;
        if (!screenUp)
        {
            // Coming back from the tiebreaker: lay the chests out where they were left.
            ShowChestsAsLeft();
            yield return new WaitForSeconds(FadeInSeconds + 1f);
        }

        int slot = slotNames.IndexOf(winnerName);
        if (slot >= 0)
        {
            RectTransform rt = GetWrapperRect(playerWrappers[slot]);
            RectTransform area = rt != null ? rt.parent as RectTransform : null;
            float offscreen = slotRise[slot] + (area != null ? area.rect.height : 1000f) + maxHeight * 2f;
            float from = slotRise[slot];
            float t = 0f;
            while (t < PullOffSeconds)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / PullOffSeconds);
                SetChest(slot, Mathf.Lerp(from, offscreen, k * k), winnerScore);
                yield return null;
            }
        }

        yield return new WaitForSeconds(1f);
        ShowWinnerScreen(winnerName, winnerScore);
    }

    /// <summary>The score screen with every chest where the last score screen left it, no animation.</summary>
    private void ShowChestsAsLeft()
    {
        EnsureWrapperStartPositions();
        HideAllScreens();
        if (winScreensContainer != null) winScreensContainer.SetActive(true);
        if (scoreScreen != null) scoreScreen.SetActive(true);
        Canvas.ForceUpdateCanvases();
        StartFadeIn();

        slotNames.Clear();
        foreach (var kvp in GS.Instance.playerScores)
        {
            if (slotNames.Count >= playerWrappers.Length) break;
            slotNames.Add(kvp.Key);
        }

        slotStarts = CalculateWrapperStartPositions(slotNames.Count);
        slotRise = new float[slotNames.Count];
        for (int i = 0; i < playerWrappers.Length; i++)
        {
            GameObject wrapper = playerWrappers[i];
            if (wrapper == null) continue;
            if (i >= slotNames.Count) { wrapper.SetActive(false); continue; }
            string name = slotNames[i];
            slotRise[i] = (GS.Instance.chestHeights.TryGetValue(name, out float f) ? f : 0f) * maxHeight;
            ResetWrapperChildOffset(wrapper);
            SetChest(i, slotRise[i], GS.Instance.playerScores[name]);
            foreach (TextMeshProUGUI t in wrapper.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                if (t.gameObject.name.Contains(SceneObjectNames.ScoreRowNameLabel)) t.text = name;
            }

            wrapper.SetActive(true);
        }
    }

    /// <summary>
    /// Returns the RectTransform of the Wrapper object that physically rises.
    /// </summary>
    private RectTransform GetWrapperRect(GameObject wrapper)
    {
        return wrapper != null ? wrapper.GetComponent<RectTransform>() : null;
    }

    private void CacheWrapperStartPositions()
    {
        if (playerWrappers == null)
        {
            wrapperStartPositions = null;
            return;
        }

        wrapperStartPositions = new Vector2[playerWrappers.Length];
        for (int i = 0; i < playerWrappers.Length; i++)
        {
            RectTransform wrapperRT = GetWrapperRect(playerWrappers[i]);
            wrapperStartPositions[i] = wrapperRT != null ? wrapperRT.anchoredPosition : Vector2.zero;
        }
    }

    private void EnsureWrapperStartPositions()
    {
        if (wrapperStartPositions == null || wrapperStartPositions.Length != playerWrappers.Length)
        {
            CacheWrapperStartPositions();
        }

        ReleaseLayoutGroup();
    }

    /// <summary>
    /// The chests' parent (PlayersScores) has a HorizontalLayoutGroup that snaps every chest back to
    /// its row whenever the layout rebuilds. This script places the chests itself, so the group is
    /// switched off once their resting positions are cached. With it on, a chest placed once (one
    /// that is not being animated) jumped back to the bottom, and the chests visibly snapped as the
    /// screen came up -- the "repositioning" the client saw as a flicker.
    /// </summary>
    private void ReleaseLayoutGroup()
    {
        if (playerWrappers == null || playerWrappers.Length == 0 || playerWrappers[0] == null) return;
        HorizontalLayoutGroup group = playerWrappers[0].transform.parent != null
            ? playerWrappers[0].transform.parent.GetComponent<HorizontalLayoutGroup>()
            : null;
        if (group != null && group.enabled)
        {
            group.enabled = false;
        }
    }

    private Vector2 GetWrapperStartPosition(int index, RectTransform wrapperRT)
    {
        if (wrapperStartPositions != null && index >= 0 && index < wrapperStartPositions.Length)
        {
            return wrapperStartPositions[index];
        }

        return wrapperRT != null ? wrapperRT.anchoredPosition : Vector2.zero;
    }

    private Vector2[] CalculateWrapperStartPositions(int slotCount)
    {
        Vector2[] positions = new Vector2[slotCount];
        if (slotCount <= 0)
        {
            return positions;
        }

        RectTransform firstWrapperRT = slotCount > 0 ? GetWrapperRect(playerWrappers[0]) : null;
        RectTransform layoutRect = firstWrapperRT != null ? firstWrapperRT.parent as RectTransform : null;
        float width = layoutRect != null && layoutRect.rect.width > 0f ? layoutRect.rect.width : 900f;
        bool usesCenteredAnchors = firstWrapperRT != null && Mathf.Approximately(firstWrapperRT.anchorMin.x, 0.5f) && Mathf.Approximately(firstWrapperRT.anchorMax.x, 0.5f);
        float leftX = usesCenteredAnchors ? horizontalPadding - (width * 0.5f) : horizontalPadding;
        float rightX = usesCenteredAnchors ? (width * 0.5f) - horizontalPadding : Mathf.Max(leftX, width - horizontalPadding);

        for (int i = 0; i < slotCount; i++)
        {
            RectTransform wrapperRT = GetWrapperRect(playerWrappers[i]);
            Vector2 basePosition = GetWrapperStartPosition(i, wrapperRT);
            float x = slotCount == 1
                ? (usesCenteredAnchors ? 0f : width * 0.5f)
                : Mathf.Lerp(leftX, rightX, i / (float)(slotCount - 1));

            positions[i] = new Vector2(x, basePosition.y);
        }

        return positions;
    }

    private void ResetWrapperChildOffset(GameObject wrapper)
    {
        if (wrapper == null || wrapper.transform.childCount == 0)
        {
            return;
        }

        RectTransform childRT = wrapper.transform.GetChild(0).GetComponent<RectTransform>();
        if (childRT != null)
        {
            childRT.anchoredPosition = new Vector2(childRT.anchoredPosition.x, 0f);
        }
    }

    private void OnScoreScreenComplete()
    {
        if (GameManager.Instance != null)
            GameManager.Instance.HandleEndOfRoundTransition();
    }

    // -----------------------------------------------------------------------
    // Winner Screen
    // -----------------------------------------------------------------------

    public void ShowWinnerScreen(string winnerName, int winnerScore)
    {
        HideAllScreens();

        if (winScreensContainer != null) winScreensContainer.SetActive(true);
        if (winnerScreen != null)        winnerScreen.SetActive(true);

        if (winnerNameText  != null) winnerNameText.text  = winnerName;
        if (winnerScoreText != null) winnerScoreText.text = winnerScore.ToString();

        // Show host-only buttons
        bool isHost = false;
        if (GS.Instance != null)
            isHost = GS.Instance.isLan ? GS.Instance.IsMirrorMasterClient : GS.Instance.isMasterClient;

        if (playAgainBtn != null) playAgainBtn.gameObject.SetActive(isHost);
        if (lobbyButton  != null) lobbyButton.gameObject.SetActive(isHost);

        // The match ended normally and a winner was declared: this is the one moment a player's
        // match Worm Coins go into their permanent Worm Bank (client feedback 1.20, item 1). Each
        // player deposits their OWN match coins. It used to deposit the winner's score into every
        // player's bank.
        int myCoins = GetMyMatchCoins();
        if (GS.Instance != null)
            GS.Instance.wormCoins += myCoins;

        SaveWormCoinsToPlayFab(myCoins);
    }

    /// <summary>This player's match Worm Coins (their score this match).</summary>
    public static int GetMyMatchCoins()
    {
        if (GS.Instance == null)
        {
            return 0;
        }

        string myName = GS.Instance.isLan
            ? GS.Instance.nickName
            : (PhotonNetwork.LocalPlayer != null ? PhotonNetwork.LocalPlayer.NickName : GS.Instance.nickName);
        return !string.IsNullOrEmpty(myName) && GS.Instance.playerScores.TryGetValue(myName, out int coins) ? coins : 0;
    }

    /// <summary>The match was interrupted (host left): nothing may be deposited for it.</summary>
    public void CancelCoinDeposit()
    {
        hasSavedCoinsThisRound = true;
    }

    // -----------------------------------------------------------------------
    // Buttons
    // -----------------------------------------------------------------------

    public void OnPlayAgainClicked()
    {
        Debug.Log("ScoreManager: OnPlayAgainClicked");

        if (GameManager.Instance != null)
            GameManager.Instance.StartNewMatch();
    }

    public void OnLobbyClicked()
    {
        Debug.Log("ScoreManager: OnLobbyClicked");

        if (GS.Instance != null)
        {
            bool isHost = GS.Instance.isLan ? GS.Instance.IsMirrorMasterClient : GS.Instance.isMasterClient;
            GS.Instance.dropDownChangeAvalable = isHost;
            
            if (!isHost && gameModeDropdown != null)
            {
                gameModeDropdown.interactable = false;
            }
        }

        if (GS.Instance.isLan)
        {
            if (Mirror.NetworkServer.active)
                Mirror.NetworkManager.singleton.ServerChangeScene("Dash");
        }
        else
        {
            if (PhotonNetwork.InRoom)
                MatchSession.OnMasterReturningToLobby();
                PhotonNetwork.LoadLevel("Dash");
        }
    }

    // -----------------------------------------------------------------------
    // PlayFab
    // -----------------------------------------------------------------------

    public void SaveWormCoinsToPlayFab(int coinsToAdd)
    {
        if (hasSavedCoinsThisRound) return;
        hasSavedCoinsThisRound = true;

        Debug.Log($"ScoreManager: SaveWormCoinsToPlayFab — adding {coinsToAdd} coins.");
        if (PlayFabManager.Instance != null && coinsToAdd > 0)
            PlayFabManager.Instance.AddCurrency(coinsToAdd);
    }

    public void ResetCoinSaveFlag()
    {
        hasSavedCoinsThisRound = false;
    }
}

}