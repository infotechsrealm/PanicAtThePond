using Mirror;
using Mirror.Discovery;
using Photon.Pun;
using Photon.Realtime;
using Steamworks;
using System.Collections;
using System.Collections.Generic;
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
public class GameManager : MonoBehaviourPunCallbacks
{
    [Header("Player Setup")]
    public int totalPlayers;
    [SerializeField] private GameObject fishermanPrefab;
    public GameObject FisherMan_Hungerbar;
    [SerializeField] private GameObject fishPrefab;

    [Header("Worm Settings")]
    public int baseWormMultiplier = 3;

    [Header("Fish Spawn Bounds")]
    public Vector2 minBounds = new Vector2(-8f, -4f);
    [SerializeField] private Vector2 maxBounds = new Vector2(8f, 4f);

    [Header("Runtime Info")]
    internal int fishermanWorms;
    [SerializeField] private int maxWorms;
    public List<GameObject> fishes = new List<GameObject>();

    [Header("UI")]
    public Slider castingMeter;
    public static GameManager Instance;
    public GameObject gameOverPanel, WinScreen, WinnerScreen, ScoreScreen;
    public Text gameOverText;

    [Header("Bucket Sprites")]
    public Sprite fullBucket;
    [SerializeField] private Sprite halfBucket;
    public Sprite emptyBucket;

    [Header("UI References")]
    public Image bucketImage;
    [SerializeField] private Text wormCountText;
    public GameObject hungerBar;
    public GameObject fisherManObjects;
    [SerializeField] private GameObject preloderUI;
    public GameObject coverBG;

    public FishController myFish;
    public List<FishController> allFishes = new List<FishController>();
    public Text messageText;

    internal bool fisherManIsSpawned = false;
    internal bool isFisherMan = false;
    internal bool goldWormEatByFish = false;
    internal bool isRoundEnding = false;
    public GameObject sky, water;

    internal bool isRestoringHost = false; // Flag to track if we are waiting for host authority back

    [Header("Random Backgrounds")]
    public Image mainBGImage;
    [SerializeField] private Sprite[] possibleBGSprites;
    public Sprite[] possibleWaterSprites;
    [Tooltip("Animated GIF background (BG. 2.gif). Played only when the BG_2 map (possibleBGSprites[0]) is selected.")]
    public AnimatedBackground bg2AnimatedBackground;

    [Header("Layered pond background (BG_2 map)")]
    [Tooltip("Base, clouds, light rays, plants and surface waves as separate layers, behind the world.")]
    [SerializeField] private GameObject pondBackgroundLayers;
    [Tooltip("The same layer set inside the fish-side sky cover, so a covered surface still shows the pond.")]
    [SerializeField] private GameObject pondSkyCoverLayers;
    [Tooltip("The same layer set inside the fisherman-side water cover.")]
    [SerializeField] private GameObject pondWaterCoverLayers;
    [Tooltip("Old world-space reeds, plants, light beams and lily pads. The layered pond carries its own, so they are hidden on that map. "
        + "Never list gameplay objects here: the Environment/Rocks carry solid colliders and must stay.")]
    [SerializeField] private GameObject[] legacyEnvironmentDecor = new GameObject[0];
    [Tooltip("Full-screen copy of the selected background inside the fish-side sky cover, for maps without the layered pond. "
        + "The cover's own image is transparent, so without this the cover hid nothing on those maps.")]
    [SerializeField] private Image legacySkyCoverImage;
    private Sprite selectedBGSprite;
    private const string FishingBackgroundSpriteName = "background-fishing";
    private const string LargeFishingBackgroundSpriteName = "background-fishing-largemap";
    // Per-map vertical position of the fisherman-side water overlay (RectTransform "Top" field).
    // The LargeMap waterline sits much lower than BG_2's, so the Top edge differs per map.
    private const float Bg2WaterTop = 15.49511f;
    private const float LargeMapWaterTop = 1.999999f;
    private static readonly Vector3 DefaultFishermanSpawnPosition = new Vector3(0f, 1.95f, 0f);
    private static readonly Vector3 FishingBackgroundFishermanSpawnPosition = new Vector3(0f, 1.3f, 0f);
    private static readonly Vector3 LargeFishingBackgroundFishermanSpawnPosition = new Vector3(0f, 1.7f, 0f);
    private static readonly Vector3 FishingBackgroundFishermanScale = Vector3.one;

    /// <summary>
    /// This Play scene is the golden fish tiebreaker. Fixed when the scene loads: the flag on GS is
    /// already set during the tie scene that precedes it, and a golden fish eaten in that old round
    /// must not count as winning the tiebreaker.
    /// </summary>
    public bool IsTiebreakerScene { get; private set; }

    private void Awake()
    {
        IsTiebreakerScene = GS.Instance != null && GS.Instance.isTiebreakerRound;
        Instance = this;
        AssignRandomBackground();

        // The water overlay is fisherman-only: it must never be visible to fish-side players.
        // It starts hidden for everyone and is only turned on for the local fisherman by
        // FishermanController.ApplyVisibilityMode (via SetWaterVisible).
        if (water != null)
            water.SetActive(false);

        if (gameOverPanel != null)
            gameOverPanel.SetActive(false);

        RefreshHostFlag();

        // === STEAM ACHIEVEMENT DEBUG ON START ===
        Debug.Log("========================================");
        Debug.Log("       STEAM ACHIEVEMENT DEBUG LOG      ");
        Debug.Log("========================================");

        Debug.Log("Steam Initialized: " + (SteamManager.Initialized ? "YES ✓" : "NO ✗"));

        string[] allAchievements = { "SOLO_ARTIST", "SURVIVOR", "EARTH_PRAISER", "WHAT_A_SNACK", "FISH_SLAYER", "WE_COME_IN_SWARMS", "GULPER" };

        Debug.Log("\n--- Local Unlocked Achievements ---");
        int unlockedCount = 0;
        foreach (string ach in allAchievements)
        {
            bool unlocked = PlayerPrefs.GetInt("Achievement_" + ach, 0) == 1;
            if (unlocked)
            {
                unlockedCount++;
                Debug.Log($"  ✓ {ach} - UNLOCKED (saved locally)");
            }
        }
        if (unlockedCount == 0) Debug.Log("  (none)");

        Debug.Log($"\n--- Steam Status ---");
        Debug.Log($"  Total unlocked: {unlockedCount}/7");
        Debug.Log($"  Steam connected: {(SteamManager.Initialized ? "YES" : "NO")}");

        if (GS.MayWriteSteamProgress)
        {
            Debug.Log("\n--- Syncing to Steam Data Admin ---");
            foreach (string ach in allAchievements)
            {
                bool unlocked = PlayerPrefs.GetInt("Achievement_" + ach, 0) == 1;
                if (unlocked)
                {
                    SteamUserStats.SetAchievement(ach);
                    Debug.Log($"  → Sent to Steam: {ach}");
                }
            }
            SteamUserStats.StoreStats();
            Debug.Log("\n✓ All unlocked achievements synced to Steam Data Admin!");
        }

        Debug.Log("========================================");
        // ==========================================
    }


    // =====================================================================================
    // Joining a match in progress, reconnecting, and the host leaving (client feedback 1.20,
    // items 1, 2 and 6)
    // =====================================================================================

    /// <summary>
    /// GS.isMasterClient means "this player is the room's host". It used to be copied from Photon's
    /// master role at every round load. The fisherman holds that role, so after a round a client had
    /// won as the fisherman, that client became "the host" for the rest of the session and the real
    /// host lost Play Again, Lobby and the settings (client, 1.21). The room's creator decides it now.
    /// </summary>
    private static void RefreshHostFlag()
    {
        bool known = PhotonNetwork.InRoom && !string.IsNullOrEmpty(MatchSession.HostSid);
        GS.Instance.isMasterClient = known
            ? MatchSession.IsHost(PhotonNetwork.LocalPlayer)
            : PhotonNetwork.IsMasterClient;
    }

    // =====================================================================================
    // Pickups: the master decides (client, 1.21 "authoritative pickup handling")
    // =====================================================================================

    public enum PickupKind { GoldenFish, Worm, Junk }

    /// <summary>Golden fish claims are collected this long and the earliest touch wins, so a client
    /// does not lose to the host just because the host's own claim needs no network trip.</summary>
    private const float GoldenClaimWindow = 0.15f;

    private readonly HashSet<int> claimedPickups = new HashSet<int>();
    private bool goldenFishTaken;
    private int goldenFishWinner = -1;
    private bool goldenClaimOpen;
    private double bestGoldenTime;
    private int bestGoldenFish;
    private Player bestGoldenPlayer;

    /// <summary>A golden fish was eaten this round (known on every client).</summary>
    public bool GoldenFishTaken => goldenFishTaken;

    /// <summary>The local fish touched something: ask the master for it.</summary>
    public void ClaimPickup(PickupKind kind, int pickupViewId, int fishViewId)
    {
        photonView.RPC(nameof(ClaimPickupRPC), RpcTarget.MasterClient, (int)kind, pickupViewId, fishViewId, PhotonNetwork.Time);
        PhotonNetwork.SendAllOutgoingCommands();
    }

    [PunRPC]
    private void ClaimPickupRPC(int kind, int pickupViewId, int fishViewId, double touchedAt, PhotonMessageInfo info)
    {
        if (!PhotonNetwork.IsMasterClient || isRoundEnding) return;

        PhotonView pickup = PhotonView.Find(pickupViewId);
        PhotonView fishView = PhotonView.Find(fishViewId);
        FishController fish = fishView != null ? fishView.GetComponent<FishController>() : null;
        if (pickup == null || fish == null || fish.isDead || info.Sender == null) return;

        switch ((PickupKind)kind)
        {
            case PickupKind.GoldenFish:
                if (goldenFishTaken) return;
                // The touch time is the player's own clock reading: never trust more than half a second.
                double at = System.Math.Max(touchedAt, PhotonNetwork.Time - 0.5);
                if (!goldenClaimOpen || at < bestGoldenTime)
                {
                    bestGoldenTime = at;
                    bestGoldenFish = fishViewId;
                    bestGoldenPlayer = info.Sender;
                }
                if (!goldenClaimOpen)
                {
                    goldenClaimOpen = true;
                    StartCoroutine(SettleGoldenFish(pickupViewId));
                }
                break;

            case PickupKind.Worm:
                if (!claimedPickups.Add(pickupViewId)) return;
                PhotonNetwork.Destroy(pickup.gameObject);
                photonView.RPC(nameof(WormEatenRPC), info.Sender);
                break;

            case PickupKind.Junk:
                JunkManager junk = pickup.GetComponent<JunkManager>();
                if (junk == null || pickup.transform.parent != null || fish.carriedJunk != null) return;
                if (!claimedPickups.Add(pickupViewId)) return;
                junk.CallFreezeObjectRPC();
                fishView.RPC(nameof(FishController.SetJunkInFish), RpcTarget.AllBuffered, pickupViewId);
                break;
        }
        PhotonNetwork.SendAllOutgoingCommands();
    }

    private IEnumerator SettleGoldenFish(int goldenViewId)
    {
        yield return new WaitForSeconds(GoldenClaimWindow);
        goldenClaimOpen = false;

        PhotonView fishView = PhotonView.Find(bestGoldenFish);
        if (goldenFishTaken || isRoundEnding || fishView == null || bestGoldenPlayer == null
            || PhotonNetwork.CurrentRoom.GetPlayer(bestGoldenPlayer.ActorNumber) == null)
        {
            yield break;
        }

        Debug.Log($"[Pickup] The golden fish goes to {bestGoldenPlayer.NickName}.");
        photonView.RPC(nameof(GoldenFishWonRPC), RpcTarget.All, goldenViewId, bestGoldenPlayer.ActorNumber, bestGoldenPlayer.NickName);
        PhotonNetwork.SendAllOutgoingCommands();
    }

    [PunRPC]
    private void GoldenFishWonRPC(int goldenViewId, int winnerActor, string winnerName)
    {
        if (goldenFishTaken) return;
        goldenFishTaken = true;
        goldenFishWinner = winnerActor;

        PhotonView view = PhotonView.Find(goldenViewId);
        GameObject golden = view != null ? view.gameObject : null;
        FishController.HideGoldenFish(golden);

        bool mine = myFish != null && PhotonNetwork.LocalPlayer.ActorNumber == winnerActor;
        Debug.Log($"[Pickup] {winnerName} ate the golden fish{(mine ? " (me)" : string.Empty)}.");
        if (IsTiebreakerScene)
        {
            if (mine) myFish.WinTiebreaker();
            TiebreakerWonRPC(winnerName);
        }
        else if (mine)
        {
            myFish.EatGoldenFish(golden);
        }
    }

    [PunRPC]
    private void WormEatenRPC()
    {
        if (myFish != null && !myFish.isDead) myFish.EatWorm();
    }

    /// <summary>A dropped piece of trash can be picked up again.</summary>
    public void ReleasePickup(int viewId)
    {
        claimedPickups.Remove(viewId);
    }

    /// <summary>The golden fish winner left before the rod reached them: a new golden fish appears.</summary>
    [PunRPC]
    private void ReopenGoldenRoundRPC()
    {
        goldenFishTaken = false;
        goldenFishWinner = -1;
        PreloderOnOff(false);
        if (PhotonNetwork.IsMasterClient && WormSpawner.Instance != null)
        {
            WormSpawner.Instance.canSpawn = true;
            WormSpawner.Instance.SpawnGoldWorm();
        }
    }

    // =====================================================================================
    // Starving in the golden fish scene (client, 1.21): only over when every fish has starved
    // =====================================================================================

    private bool allStarvedReported;

    /// <summary>The round has ended on this player's screen.</summary>
    public bool RoundOver => isRoundEnding || (gameOverPanel != null && gameOverPanel.activeInHierarchy);

    private const string StarvedWaiting = "You starved! The other fish are still playing.";

    /// <summary>The local fish starved before anyone became the fisherman.</summary>
    public void ReportStarvedInGoldenRound()
    {
        if (messageText != null && !goldenFishTaken) messageText.text = StarvedWaiting;
        if (GS.Instance.isLan)
        {
            if (AllFishStarved()) CallShowGameOverRPC(StarvationMessage);
            return;
        }
        photonView.RPC(nameof(CheckAllStarvedRPC), RpcTarget.MasterClient);
        PhotonNetwork.SendAllOutgoingCommands();
    }

    public const string StarvationMessage = "All of You Starved!";

    /// <summary>True when there are fish and none of them is alive.</summary>
    public static bool AllFishStarved()
    {
        int dead = 0;
        foreach (FishController fish in FindObjectsByType<FishController>(FindObjectsSortMode.None))
        {
            if (fish.isFisherMan) continue;
            if (!fish.isDead) return false;
            dead++;
        }
        return dead > 0;
    }

    [PunRPC]
    private void CheckAllStarvedRPC()
    {
        if (!PhotonNetwork.IsMasterClient || allStarvedReported || goldenFishTaken || goldenClaimOpen
            || fisherManIsSpawned || isRoundEnding || IsTiebreakerScene || !AllFishStarved())
        {
            return;
        }

        allStarvedReported = true;
        Debug.Log("[Starve] Every fish has starved - the round is over.");
        CallShowGameOverRPC(StarvationMessage);
    }

    /// <summary>Seconds a fisherman who dropped out has to come back before the fish win the round.</summary>
    public const float FishermanReturnGraceSeconds = 30f;

    /// <summary>The host (room creator), while not master, asks the master to end the match for all.</summary>
    public void RequestReturnAllToLobby()
    {
        if (GS.Instance.isLan || !PhotonNetwork.InRoom)
        {
            return;
        }
        pendingLobbyReturn = true;
        photonView.RPC(nameof(ReturnAllToLobbyRPC), RpcTarget.MasterClient);
        PhotonNetwork.SendAllOutgoingCommands();
    }

    private bool pendingLobbyReturn;

    /// <summary>The host is master again: now take everyone to the lobby (in that order, so the
    /// lobby opens as the host's lobby, with Start and Debug Mode).</summary>
    private void ReturnToLobbyAsMaster()
    {
        pendingLobbyReturn = false;
        MatchSession.OnMasterReturningToLobby();
        PhotonNetwork.LoadLevel("Dash");
        PhotonNetwork.SendAllOutgoingCommands();
    }

    [PunRPC]
    private void ReturnAllToLobbyRPC(PhotonMessageInfo info)
    {
        if (!PhotonNetwork.IsMasterClient || !MatchSession.IsHost(info.Sender))
        {
            return; // only the room's host may send everyone back
        }

        Debug.Log("[Lobby] The host asked to go back to the lobby - handing him the master role.");
        PhotonNetwork.SetMasterClient(info.Sender); // he loads the lobby once he is master
    }

    private Coroutine soloWinRoutine;
    private bool fishermanAbsentHandled;

    /// <summary>The last player in the room wins, unless someone rejoins within the grace period.</summary>
    private IEnumerator SoloWinAfterGrace()
    {
        float deadline = Time.time + FishermanReturnGraceSeconds;
        while (Time.time < deadline)
        {
            if (!PhotonNetwork.InRoom || PhotonNetwork.CurrentRoom.PlayerCount > 1 || isRoundEnding)
            {
                soloWinRoutine = null;
                yield break; // someone came back (or the round ended another way)
            }
            yield return new WaitForSeconds(0.5f);
        }
        soloWinRoutine = null;

        if (absentFishermanRoutine != null || fishermanAbsentHandled || isRoundEnding)
        {
            yield break; // the absent-fisherman countdown settles this round
        }

        Debug.Log("[Leave] Nobody came back - the last player in the round wins.");
        if (fisherManIsSpawned && isFisherMan && FishermanController.Instance != null)
        {
            FishermanController.Instance.CheckWorms();
        }
        else if (myFish != null)
        {
            myFish.WinFish();
        }
    }

    private bool isLateJoiner;
    private bool resumeAsFisherman;
    private bool hostLeftHandled;
    private bool bucketShownForFisherman;
    private Coroutine absentFishermanRoutine;
    private readonly HashSet<string> allocatedSids = new HashSet<string>();
    private readonly HashSet<int> handledEntrants = new HashSet<int>();

    /// <summary>
    /// A player entered the room while the match is running. Counts them in the fisherman's worm
    /// allocation once per identity per round ("Worms Per Player" each), puts them back in the
    /// fisherman's catch count, and gives a returning fisherman his rod back.
    /// </summary>
    private void HandleEntrant(Player player)
    {
        if (GS.Instance == null || GS.Instance.isLan || player == null || player.IsLocal)
        {
            return;
        }

        string sid = MatchSession.SidOf(player);
        if (string.IsNullOrEmpty(sid) || handledEntrants.Contains(player.ActorNumber))
        {
            return; // identity not known yet (OnPlayerPropertiesUpdate brings it), or done already
        }
        handledEntrants.Add(player.ActorNumber);

        bool outThisRound = MatchSession.IsOutThisRound(sid);
        bool newToRound = allocatedSids.Add(sid);
        if (newToRound)
        {
            int extra = WormsPerPlayer;
            fishermanWorms += extra;
            maxWorms += extra;
            if (isFisherMan && FishermanController.Instance != null)
            {
                FishermanController.Instance.worms += extra;
                UpdateUI(FishermanController.Instance.worms);
            }
            Debug.Log($"[Join] {player.NickName} joined mid-round: fisherman gets {extra} more worms (bucket {fishermanWorms}).");

            if (PhotonNetwork.IsMasterClient)
            {
                HashSet<string> published = MatchSession.GetAllocated();
                published.Add(sid);
                MatchSession.SetAllocated(published);
            }
        }
        else
        {
            Debug.Log($"[Join] {player.NickName} reconnected: already counted in this round's worms.");
        }

        if (!outThisRound && sid != MatchSession.Get<string>(MatchSession.FishermanSidKey, null))
        {
            totalPlayers++;
        }

        if (PhotonNetwork.IsMasterClient)
        {
            MatchSession.PublishScores();
        }
    }

    /// <summary>
    /// A player left mid-match. Returns true when that player was the host: the match is over and
    /// every remaining player goes back to the main menu, with no winner and no Worm Bank deposit.
    /// </summary>
    private bool HandleLeaver(Player player)
    {
        if (GS.Instance == null || GS.Instance.isLan || player == null)
        {
            return false;
        }

        handledEntrants.Remove(player.ActorNumber);
        string sid = MatchSession.SidOf(player);

        if (MatchSession.IsHost(player))
        {
            ReturnToMainMenuBecauseHostLeft();
            return true;
        }

        if (PhotonNetwork.IsMasterClient)
        {
            // The starved ones may be the only fish left now.
            Invoke(nameof(CheckAllStarvedRPC), 0.5f);
            if (goldenFishTaken && !IsTiebreakerScene && player.ActorNumber == goldenFishWinner && FishermanController.Instance == null
                && string.IsNullOrEmpty(MatchSession.Get<string>(MatchSession.FishermanSidKey, null)))
            {
                Debug.Log("[Pickup] The golden fish winner left before becoming the fisherman.");
                photonView.RPC(nameof(ReopenGoldenRoundRPC), RpcTarget.All);
            }
        }

        if (ScoreManager.Instance != null)
        {
            ScoreManager.Instance.RemovePlayerChest(player.NickName);
        }

        string fishermanSid = MatchSession.Get<string>(MatchSession.FishermanSidKey, null);
        // The room's fisherman identity, not goldWormEatByFish: that flag is only set on the player who
        // ate the golden fish, so the other players never noticed the fisherman leaving.
        if (!string.IsNullOrEmpty(sid) && sid == fishermanSid)
        {
            Debug.Log("[Leave] The fisherman left the round.");
            WatchForAbsentFisherman();
            return false;
        }

        if (!MatchSession.IsOutThisRound(sid) && totalPlayers > 1)
        {
            totalPlayers--; // a fish still swimming left; the fisherman no longer has to catch them
            // With nobody else left, SoloWinAfterGrace decides after the grace period instead.
            if (isFisherMan && FishermanController.Instance != null && PhotonNetwork.CurrentRoom.PlayerCount > 1)
            {
                FishermanController.Instance.CheckWorms();
            }
        }
        return false;
    }

    /// <summary>Item 6: the host quit or dropped. No winner screen, no waiting: back to the menu.</summary>
    private void ReturnToMainMenuBecauseHostLeft()
    {
        if (hostLeftHandled)
        {
            return;
        }
        hostLeftHandled = true;

        Debug.Log("[Leave] The host left the match - returning to the main menu (no winner, no Worm Bank deposit).");
        GS.Instance.hostLeftMessagePending = true;
        GS.Instance.hostLeftMessage = "The host left the game.";
        if (ScoreManager.Instance != null)
        {
            ScoreManager.Instance.CancelCoinDeposit();
        }
        GS.Instance.ResetGameState();
        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        PhotonNetwork.AutomaticallySyncScene = false;
        PhotonNetwork.LeaveRoom();
        SceneManager.LoadScene("Dash");
    }

    /// <summary>
    /// Master only: the fisherman is not in the room. If he is not back within the grace period
    /// the fish win the round, the same as when the fisherman runs out of worms.
    /// </summary>
    private void WatchForAbsentFisherman()
    {
        if (!PhotonNetwork.IsMasterClient || isFisherMan)
        {
            return;
        }

        string fishermanSid = MatchSession.Get<string>(MatchSession.FishermanSidKey, null);
        if (string.IsNullOrEmpty(fishermanSid) || MatchSession.FindPlayerBySid(fishermanSid) != null)
        {
            return;
        }

        if (absentFishermanRoutine != null)
        {
            StopCoroutine(absentFishermanRoutine);
        }
        absentFishermanRoutine = StartCoroutine(AbsentFishermanCountdown(fishermanSid));
    }

    private IEnumerator AbsentFishermanCountdown(string fishermanSid)
    {
        float deadline = Time.time + FishermanReturnGraceSeconds;
        while (Time.time < deadline)
        {
            Player back = MatchSession.FindPlayerBySid(fishermanSid);
            if (back != null)
            {
                Debug.Log($"[Leave] The fisherman ({back.NickName}) is back - handing him the rod.");
                PhotonNetwork.SetMasterClient(back);
                absentFishermanRoutine = null;
                yield break;
            }
            if (isRoundEnding || !PhotonNetwork.IsMasterClient)
            {
                absentFishermanRoutine = null;
                yield break;
            }
            yield return new WaitForSeconds(0.5f);
        }

        absentFishermanRoutine = null;
        fishermanAbsentHandled = true;
        Debug.Log("[Leave] The fisherman did not come back - the fish win the round.");
        TriggerRoundEnd("The Fisherman Left!\nFishes Win!");
        WinFish_Mirror();
    }

    /// <summary>
    /// A late joiner who was this round's fisherman: asks to be master again (the fisherman is
    /// always the master) and spawns as the fisherman when that arrives, with the bucket and
    /// catch count he left with.
    /// </summary>
    private bool TryResumeFishermanRole()
    {
        string fishermanSid = MatchSession.Get<string>(MatchSession.FishermanSidKey, null);
        if (string.IsNullOrEmpty(fishermanSid) || fishermanSid != MatchSession.MySid
            || FindAnyObjectByType<FishermanController>() != null)
        {
            return false;
        }

        resumeAsFisherman = true;
        goldWormEatByFish = true;
        if (messageText != null) messageText.text = "Welcome back, Fisherman!";
        LoadPreloderOnOff(true);
        if (PhotonNetwork.IsMasterClient)
        {
            ResumeFishermanNow();
        }
        // Otherwise the master hands the role over (AbsentFishermanCountdown) and
        // OnMasterClientSwitched finishes the job.
        return true;
    }

    private void ResumeFishermanNow()
    {
        resumeAsFisherman = false;
        isFisherMan = true;
        goldWormEatByFish = true;
        fisherManIsSpawned = false;
        maxWorms = MatchSession.Get(MatchSession.FishermanMaxWormsKey, maxWorms);
        fishermanWorms = MatchSession.Get(MatchSession.FishermanWormsKey, fishermanWorms);
        ResumedFishermanCatches = MatchSession.Get(MatchSession.FishermanCaughtKey, 0);
        Debug.Log($"[Join] Resuming as the fisherman: {fishermanWorms}/{maxWorms} worms, {ResumedFishermanCatches} caught.");
        SpawnFisherman();
    }

    /// <summary>Catches a resumed fisherman already had; FishermanController picks it up in Start.</summary>
    public int ResumedFishermanCatches { get; private set; } = -1;

    /// <summary>
    /// Fish-side worm bucket (item 16): a fish sees the fisherman's bucket, in the top right, only
    /// while the water rules show them the fisherman (the sky cover is off).
    /// </summary>
    private void Update()
    {
        if (GS.Instance == null || GS.Instance.isLan || bucketImage == null || isFisherMan || bucketShownForFisherman)
        {
            return;
        }

        bool fishermanInRound = FishermanController.Instance != null && !isRoundEnding;
        bool fishermanVisible = sky == null || !sky.activeInHierarchy;
        bool show = fishermanInRound && fishermanVisible;
        if (bucketImage.gameObject.activeSelf != show)
        {
            bucketImage.gameObject.SetActive(show);
        }
        if (show)
        {
            int left = MatchSession.Get(MatchSession.FishermanWormsKey, 0);
            int size = MatchSession.Get(MatchSession.FishermanMaxWormsKey, 0);
            if (wormCountText != null && wormCountText.text != left.ToString())
            {
                SetBucketSprite(left, size);
            }
        }
    }

    public bool isBG2Active = false;


    private void AssignRandomBackground()
    {
        if (possibleBGSprites != null && possibleBGSprites.Length > 0 &&
            possibleWaterSprites != null && possibleWaterSprites.Length == possibleBGSprites.Length)
        {
            // Every game mode uses the new pond art (client request, Dec 2026). The map used to be
            // rolled per match between BG_2 (the layered pond) and the old LargeMap, so Deep Sea
            // Fishing, with five rounds, showed the old background most often. The roll is kept as a
            // fallback for a scene that has no pond layers.
            int pondIndex = System.Array.FindIndex(possibleBGSprites, s => s != null && s.name.Contains("BG_2"));
            int randomIndex = pondIndex >= 0 && pondBackgroundLayers != null
                ? pondIndex
                : ResolveSynchronizedBackgroundIndex(possibleBGSprites.Length);

            if (mainBGImage != null && possibleBGSprites[randomIndex] != null)
            {
                selectedBGSprite = possibleBGSprites[randomIndex];
                mainBGImage.sprite = selectedBGSprite;

                isBG2Active = selectedBGSprite.name.Contains("BG_2");

                // BG_2 (possibleBGSprites[0]) is now drawn by the layered pond. The baked GIF animation
                // only runs as a fallback if the layers are missing from the scene.
                bool usePondLayers = isBG2Active && pondBackgroundLayers != null;
                if (bg2AnimatedBackground != null)
                {
                    bg2AnimatedBackground.targetImage = mainBGImage;
                    bg2AnimatedBackground.enabled = isBG2Active && !usePondLayers;
                }

                ApplyPondLayers(usePondLayers);

                // Old cloud sprites (clouds_1_5 / clouds_1_0): always hidden. The pond map draws its
                // clouds as one of its own layers, and the LargeMap reference has no clouds.
                Scene activeScene = SceneManager.GetActiveScene();
                foreach (GameObject go in activeScene.GetRootGameObjects())
                {
                    if (go.name == SceneObjectNames.CloudLayerFar || go.name == SceneObjectNames.CloudLayerNear)
                    {
                        go.SetActive(false);
                    }
                }
            }
            
            if (water != null)
            {
                Image waterImg = water.GetComponent<Image>();
                if (waterImg != null && possibleWaterSprites[randomIndex] != null)
                {
                    waterImg.sprite = possibleWaterSprites[randomIndex];
                }

                // Position the water overlay per map. The LargeMap (possibleBGSprites[1]) needs the
                // RectTransform "Top" at ~2 to match the inspector reference; BG_2 keeps its taller
                // Top. Only the Top edge changes (offsetMax.y = -Top); Left/Right/Bottom are kept.
                RectTransform waterRect = water.GetComponent<RectTransform>();
                if (waterRect != null)
                {
                    float waterTop = isBG2Active ? Bg2WaterTop : LargeMapWaterTop;
                    Vector2 waterOffsetMax = waterRect.offsetMax;
                    waterRect.offsetMax = new Vector2(waterOffsetMax.x, -waterTop);
                }
            }
        }
    }

    /// <summary>
    /// Switches between the layered pond and the single-image background.
    /// </summary>
    /// <remarks>
    /// The visibility modes work by laying an opaque cover over the surface (for fish) or the
    /// underwater area (for the fisherman). Those covers used to be crops of the baked background
    /// art, so they must show the pond layers too, or every mode other than Clear Waters would
    /// flash the old background. Each cover therefore carries its own masked copy of the layer set,
    /// and its single-image sprite is switched off while the pond is in use.
    /// </remarks>
    private void ApplyPondLayers(bool usePond)
    {
        if (mainBGImage != null)
        {
            mainBGImage.enabled = !usePond;
        }

        if (pondBackgroundLayers != null)
        {
            pondBackgroundLayers.SetActive(usePond);
            // Fish and the golden fish read their swim area from this rect (surface, sand, sides).
            PondWaterArea.SetBackground(pondBackgroundLayers.transform as RectTransform);
        }
        if (pondSkyCoverLayers != null) pondSkyCoverLayers.SetActive(usePond);
        if (pondWaterCoverLayers != null) pondWaterCoverLayers.SetActive(usePond);
        if (legacyEnvironmentDecor != null)
        {
            foreach (GameObject decor in legacyEnvironmentDecor)
            {
                if (decor != null) decor.SetActive(!usePond);
            }
        }

        SetCoverImageVisible(sky, !usePond);
        SetCoverImageVisible(water, !usePond);

        if (legacySkyCoverImage != null)
        {
            legacySkyCoverImage.gameObject.SetActive(!usePond);
            if (!usePond && mainBGImage != null)
            {
                legacySkyCoverImage.sprite = mainBGImage.sprite;
            }
        }

        // The pond's waterline sits lower than the sky cover's authored edge, and the boat hull rides
        // in between; on this map the fish-side cover reaches down to the waterline so Murky and
        // Reflective water hide the whole boat. Fish stay below it (ceiling -0.4 on this map).
        var skyEdge = sky != null ? sky.GetComponent<CoverEdgeToLine>() : null;
        if (skyEdge != null)
        {
            skyEdge.enabled = usePond;
        }
    }

    private static void SetCoverImageVisible(GameObject cover, bool visible)
    {
        if (cover == null)
        {
            return;
        }

        Image coverImage = cover.GetComponent<Image>();
        if (coverImage != null)
        {
            coverImage.enabled = visible;
        }
    }

    /// <summary>
    /// Picks which entry of possibleBGSprites/possibleWaterSprites this match should use.
    /// Offline (e.g. pressing Play directly in the Editor) it is a genuine per-session random
    /// pick so the map actually changes. In a networked match every client must land on the
    /// SAME index, so it is derived from values that are identical on all clients for the
    /// current match instead of an unsynchronized Random call.
    /// </summary>
    private int ResolveSynchronizedBackgroundIndex(int count)
    {
        if (count <= 1)
        {
            return 0;
        }

        bool inPhotonRoom = GS.Instance != null && !GS.Instance.isLan
            && PhotonNetwork.InRoom && PhotonNetwork.CurrentRoom != null;
        bool inMirrorSession = GS.Instance != null && GS.Instance.isLan
            && (NetworkServer.active || NetworkClient.active);

        // Not networked: there is no other client to stay in sync with, so just roll a fresh
        // random map. Unity seeds its RNG from system entropy each play session, so this varies
        // every time you press Play in the Editor (the old code stayed stuck on index 0).
        if (!inPhotonRoom && !inMirrorSession)
        {
            return Random.Range(0, count);
        }

        // Networked: derive the index deterministically from data that is the same on every
        // client for this match. playAgainCount is incremented once per Play-scene load on all
        // clients, so it matches across the lobby; mixing in a process-stable hash of the Photon
        // room name makes different rooms pick different sequences while both players in the same
        // room still agree. This needs no extra RPC/handshake, so there is no Awake-time race.
        int matchNumber = GS.Instance != null ? GS.Instance.playAgainCount : 0;
        int seed = matchNumber * 7919 + 104729;
        if (inPhotonRoom)
        {
            seed = seed * 31 + StableStringHash(PhotonNetwork.CurrentRoom.Name);
        }

        Random.State previousState = Random.state;
        Random.InitState(seed);
        int index = Random.Range(0, count);
        Random.state = previousState; // leave the global RNG untouched for all other systems
        return index;
    }

    /// <summary>
    /// Deterministic FNV-1a string hash. Unlike string.GetHashCode() this returns the same
    /// value in every process/platform, so both players hash the room name to the same number.
    /// </summary>
    private static int StableStringHash(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return 0;
        }

        unchecked
        {
            uint hash = 2166136261u;
            for (int i = 0; i < value.Length; i++)
            {
                hash ^= value[i];
                hash *= 16777619u;
            }
            return (int)hash;
        }
    }

    public bool IsFishingBackgroundActive()
    {
        Sprite currentBGSprite = selectedBGSprite != null ? selectedBGSprite : (mainBGImage != null ? mainBGImage.sprite : null);
        return currentBGSprite != null && currentBGSprite.name.ToLowerInvariant().Contains(FishingBackgroundSpriteName);
    }

    public bool IsLargeFishingBackgroundActive()
    {
        Sprite currentBGSprite = selectedBGSprite != null ? selectedBGSprite : (mainBGImage != null ? mainBGImage.sprite : null);
        return currentBGSprite != null && currentBGSprite.name.ToLowerInvariant().Contains(LargeFishingBackgroundSpriteName);
    }

    public static Vector3 GetFishermanSpawnPosition(bool useFishingBackground, bool useLargeFishingBackground)
    {
        if (GameManager.Instance != null && GameManager.Instance.isBG2Active)
        {
            return new Vector3(0f, 1.6f, 0f);
        }

        if (useLargeFishingBackground)
        {
            return LargeFishingBackgroundFishermanSpawnPosition;
        }

        return useFishingBackground ? FishingBackgroundFishermanSpawnPosition : DefaultFishermanSpawnPosition;
    }

    public static void ApplyFishermanMapTransform(GameObject fisherman, bool useFishingBackground, bool useLargeFishingBackground)
    {
        if (fisherman == null)
        {
            return;
        }

        fisherman.transform.localScale = Vector3.one;
    }

    void Start()
    {
        if (GS.Instance.isLan)
        {
            // LAN mode: spawn immediately
            SpawnPlayer();
            Invoke(nameof(setFishermanWormCounts), 2f);
        }
        else
        {
            // Photon mode: wait for network to be ready before spawning
            // Also check if we need to reload scene (Photon doesn't support reloading same scene on clients)
            if (PhotonNetwork.InRoom && !PhotonNetwork.IsMasterClient)
            {
                // Client: Check if scene is actually loaded correctly
                // If we're in Play scene but don't have a fish, we might need to spawn
                StartCoroutine(SpawnPlayerWhenReady());
            }
            else if (PhotonNetwork.IsMasterClient)
            {
                // Host: Always spawn
                StartCoroutine(SpawnPlayerWhenReady());
            }
            else
            {
                // Not in room yet, wait a bit
                StartCoroutine(SpawnPlayerWhenReady());
            }
        }
    }

    /// <summary>
    /// Coroutine to wait for Photon to be ready before spawning players
    /// This ensures proper synchronization when scene loads via PhotonNetwork.LoadLevel
    /// </summary>
    private IEnumerator SpawnPlayerWhenReady()
    {
        Debug.Log($"[SpawnPlayerWhenReady] Starting coroutine - IsMasterClient: {PhotonNetwork.IsMasterClient}, InRoom: {PhotonNetwork.InRoom}, Scene: {SceneManager.GetActiveScene().name}");
        
        // Wait for Photon to be in a room and message queue to be running
        // This is critical when loading scenes via PhotonNetwork.LoadLevel
        int maxWaitTime = 10; // Increased wait time for scene reload
        float elapsed = 0f;
        
        // First, wait for scene to be fully loaded
        while (SceneManager.GetActiveScene().name != "Play" && elapsed < maxWaitTime)
        {
            elapsed += Time.deltaTime;
            yield return null;
        }
        
        if (SceneManager.GetActiveScene().name != "Play")
        {
            Debug.LogError($"❌ Scene not loaded after {maxWaitTime}s. Current scene: {SceneManager.GetActiveScene().name}");
            yield break;
        }
        
        Debug.Log($"[SpawnPlayerWhenReady] Scene loaded. Waiting for Photon network...");
        elapsed = 0f;
        
        // Now wait for Photon network to be ready
        while (elapsed < maxWaitTime)
        {
            bool inRoom = PhotonNetwork.InRoom;
            bool messageQueueRunning = PhotonNetwork.IsMessageQueueRunning;
            bool isConnected = PhotonNetwork.IsConnected;
            int playerCount = PhotonNetwork.InRoom ? PhotonNetwork.CurrentRoom.PlayerCount : 0;
            
            // Check all conditions
            if (inRoom && messageQueueRunning && isConnected && playerCount > 0)
            {
                // Additional delay to ensure everything is synchronized
                yield return new WaitForSeconds(0.3f);
                
                // Double-check conditions after delay
                if (PhotonNetwork.InRoom && PhotonNetwork.IsMessageQueueRunning && PhotonNetwork.CurrentRoom.PlayerCount > 0)
                {
                    // Joined a match already in progress: MatchSessionCallbacks restored the match
                    // state at the join (this scene was loaded before the join finished).
                    if (GS.Instance.joinedMidMatch)
                    {
                        GS.Instance.joinedMidMatch = false;
                        isLateJoiner = true;
                        IsTiebreakerScene = GS.Instance.isTiebreakerRound;
                        RefreshHostFlag();
                        Debug.Log("[Join] This player joined a running match.");
                    }

                    NetworkMotion.ApplyRates();
                    Debug.Log($"✅ Photon is ready - Spawning player. PlayerCount: {PhotonNetwork.CurrentRoom.PlayerCount}, IsMasterClient: {PhotonNetwork.IsMasterClient}");
                    SpawnPlayer();
                    Invoke(nameof(setFishermanWormCounts), 2f);
                    yield break;
                }
            }
            
            // Log status every second
            if (Mathf.FloorToInt(elapsed) != Mathf.FloorToInt(elapsed - Time.deltaTime))
            {
                Debug.Log($"[SpawnPlayerWhenReady] Waiting... ({elapsed:F1}s) InRoom: {inRoom}, MessageQueue: {messageQueueRunning}, Connected: {isConnected}, Players: {playerCount}");
            }
            
            elapsed += Time.deltaTime;
            yield return null;
        }
        
        // Fallback: spawn anyway if we've waited too long
        Debug.LogWarning($"⚠️ Photon ready timeout after {maxWaitTime}s - Attempting spawn anyway");
        Debug.Log($"Final state - InRoom: {PhotonNetwork.InRoom}, MessageQueue: {PhotonNetwork.IsMessageQueueRunning}, Connected: {PhotonNetwork.IsConnected}, Players: {(PhotonNetwork.InRoom ? PhotonNetwork.CurrentRoom.PlayerCount : 0)}");
        
        if (PhotonNetwork.InRoom && PhotonNetwork.CurrentRoom.PlayerCount > 0)
        {
            Debug.Log("⚠️ Spawning player despite timeout");
            SpawnPlayer();
            Invoke(nameof(setFishermanWormCounts), 2f);
        }
        else
        {
            Debug.LogError("❌ Cannot spawn player - Not in a room or no players!");
        }
    }

    public void UpdateUI(int currunt_Warms)
    {
        bucketImage.gameObject.SetActive(true);
        bucketShownForFisherman = true;

        PublishFishermanState(currunt_Warms);
        SetBucketSprite(currunt_Warms, maxWorms);
    }

    /// <summary>
    /// Fisherman only: puts the bucket and catch count in the room, so the fish can show the
    /// bucket (item 16) and a fisherman who drops out can pick up where he left off (item 2).
    /// </summary>
    public void PublishFishermanState(int wormsLeft)
    {
        if (GS.Instance.isLan || !PhotonNetwork.InRoom || !isFisherMan)
        {
            return;
        }

        MatchSession.Set(new ExitGames.Client.Photon.Hashtable
        {
            [MatchSession.FishermanWormsKey] = wormsLeft,
            [MatchSession.FishermanMaxWormsKey] = maxWorms,
            [MatchSession.FishermanCaughtKey] = FishermanController.Instance != null ? FishermanController.Instance.catchadFish : 0
        });
    }

    private void SetBucketSprite(int currunt_Warms, int bucketSize)
    {
        // Text
        wormCountText.text = currunt_Warms.ToString();

        // Percentage
        float percentage = bucketSize > 0 ? (float)currunt_Warms / bucketSize : 0f;
        if (percentage >= 0.5f)
        {
            bucketImage.sprite = fullBucket;
        }
        else if (percentage > 0.25f)
        {
            bucketImage.sprite = halfBucket;
        }
        else
        {
            bucketImage.sprite = emptyBucket;
        }
    }

    void SpawnPlayer()
    {
        Debug.Log("GS.Instance.isLan = > " + GS.Instance.isLan);

        if (GS.Instance.isLan)
        {
            foreach (var conn in NetworkServer.connections.Values)
            {
                if (conn.identity == null)
                {
                    float x = Random.Range(minBounds.x, maxBounds.x);
                    float y = Random.Range(minBounds.y, maxBounds.y);
                    Vector3 spawnPos = new Vector3(x, y, 0);
                    // Per-player cosmetics (PDF 1.1.8): never spawn the HOST's selected fish
                    // prefab/scale for other players. Every connection gets the registered base
                    // Fish prefab; each owning client then pushes its own species/hat via
                    // FishController_Mirror.CmdSetFishSpecies / CmdSetHat (OnStartLocalPlayer),
                    // which re-skins and re-scales that fish for everyone.
                    GameObject fish = Instantiate(fishPrefab, spawnPos, Quaternion.identity);
                    fishes.Add(fish);
                    NetworkServer.AddPlayerForConnection(conn, fish);
                }
            }
        }
        else
        {
            // Rejoining the round you were caught or starved in: watch until the next round.
            if (MatchSession.IsOutThisRound(MatchSession.MySid))
            {
                Debug.Log("Rejoined a round this player is already out of: watching until the next round.");
                if (messageText != null) messageText.text = "You're out this round. You'll be back in the next one!";
                return;
            }

            // The fisherman dropped out and came back: take the rod again instead of a fish.
            if (isLateJoiner && TryResumeFishermanRole())
            {
                return;
            }

            // Tiebreaker round: only the tied players have a fish; everyone else watches.
            if (IsTiebreakerSpectator())
            {
                Debug.Log("Tiebreaker round: not one of the tied players, watching.");
                ShowTiebreakerBanner();
                return;
            }

            // Photon: each client instantiates its OWN fish, so resolving the locally selected
            // prefab here is per-player already.
            GameObject selectedFishPrefab = ResolveSelectedFishPrefab();

            float x = Random.Range(minBounds.x, maxBounds.x);
            float y = Random.Range(minBounds.y, maxBounds.y);
            Vector3 spawnPos = new Vector3(x, y, 0);
            object[] fishSpawnData =
            {
                CosmeticRuntimeApplier.GetSelectedFishHatName(),
                LocalPlayManager.GetSelectedFishIndex()
            };
            GameObject fish = PhotonNetwork.Instantiate(selectedFishPrefab.name, spawnPos, Quaternion.identity, 0, fishSpawnData);
            ApplySelectedFishTransform(fish);
            fishes.Add(fish);
            Debug.Log("Fish Spawned: " + fishes.Count);
            ShowTiebreakerBanner();
        }
    }

    private void ShowTiebreakerBanner()
    {
        if (!IsTiebreakerScene || messageText == null) return;
        messageText.text = IsTiebreakerSpectator()
            ? "Tiebreaker! Watch who catches the golden fish."
            : "Tiebreaker! Catch the golden fish to win!";
    }

    private GameObject ResolveSelectedFishPrefab()
    {
        string selectedFishPrefabName = LocalPlayManager.GetSelectedFishPrefabName();
        GameObject selectedFishPrefab = Resources.Load<GameObject>(selectedFishPrefabName);
        if (selectedFishPrefab != null)
        {
            return selectedFishPrefab;
        }

        Debug.LogWarning($"Selected fish prefab '{selectedFishPrefabName}' was not found in Resources. Falling back to default fish prefab.");
        return fishPrefab;
    }

    private void ApplySelectedFishTransform(GameObject fish)
    {
        if (fish == null)
        {
            return;
        }

        float selectedFishScale = LocalPlayManager.GetSelectedFishScale();
        fish.transform.localScale = Vector3.one * selectedFishScale;

        FishController fishController = fish.GetComponent<FishController>();
        if (fishController != null)
        {
            fishController.RefreshOriginalScaleFromTransform();
        }
    }

    public void setFishermanWormCounts()
    {
        if (GS.Instance.isLan)
        {
            if (GS.Instance.IsMirrorMasterClient)
            {
                GS.Instance.totlePlayers = totalPlayers = NetworkServer.connections.Count;
                Debug.Log("totlePlayer = " + GS.Instance.totlePlayers);
            }
            else
            {
                // Not allFishes.Count: Mirror can spawn a fish twice while the scene loads, and the
                // destroyed one stayed in the list. A joined player then counted one player too many,
                // got too many worms and, as the fisherman, could never catch "everyone".
                allFishes.RemoveAll(fish => fish == null);
                GS.Instance.totlePlayers = totalPlayers = allFishes.Count;
                Debug.Log("totlePlayer = " + GS.Instance.totlePlayers);
            }

            int fishCount = totalPlayers - 1;
            fishermanWorms = fishCount * WormsPerPlayer;
            maxWorms = fishermanWorms;
            Debug.Log("Fisherman Worms: " + fishermanWorms);
        }
        else
        {
            PhotonNetwork.AutomaticallySyncScene = true;

            // Everyone in the room now is counted in this round's allocation; players who join
            // later are added once each by OnPlayerEnteredRoom (item 2: rejoining never adds worms
            // twice). Players already out of this round (a rejoiner who was caught) do not count.
            allocatedSids.Clear();
            int counted = 0;
            foreach (Player p in PhotonNetwork.PlayerList)
            {
                string sid = MatchSession.SidOf(p);
                if (!string.IsNullOrEmpty(sid)) allocatedSids.Add(sid);
                if (!MatchSession.IsOutThisRound(sid)) counted++;
            }
            if (PhotonNetwork.IsMasterClient)
            {
                HashSet<string> published = MatchSession.GetAllocated();
                published.UnionWith(allocatedSids);
                MatchSession.SetAllocated(published);
            }

            totalPlayers = Mathf.Max(counted, 1);
            int fishCount = PhotonNetwork.CurrentRoom.PlayerCount - 1;
            fishermanWorms = fishCount * WormsPerPlayer;
            maxWorms = fishermanWorms;
            Debug.Log("Fisherman Worms: " + fishermanWorms + " (" + WormsPerPlayer + " per player)");
        }
    }

    /// <summary>Worms the fisherman gets for each fish player (Debug Mode "Worms Per Player").</summary>
    public int WormsPerPlayer => GS.Instance != null && GS.Instance.scoreSystemSettings != null
        ? GS.Instance.scoreSystemSettings.GetWormsPerPlayer()
        : baseWormMultiplier;

    public void LoadSpawnFisherman()
    {
        ResetFishHungerForRoleTransition();
        LoadPreloderOnOff(true);
        Invoke(nameof(SpawnFisherman), 0f);

        if (GS.Instance != null && GS.Instance.isLan)
        {
            // LAN safety net: the Loading overlay (preloderUI) is normally hidden by
            // FishermanController.Start() once the networked fisherman replicates back to this
            // (catching) client. If that spawn/Start is delayed or aborts on the catcher, the player
            // would otherwise be stuck on the Loading overlay forever (it covers the whole screen, so
            // even a correctly-spawned fisherman looks like "nothing appeared"). Guarantee it hides.
            StopCoroutine(nameof(HideFishermanPreloaderWhenReady));
            StartCoroutine(HideFishermanPreloaderWhenReady());
        }
    }

    private IEnumerator HideFishermanPreloaderWhenReady()
    {
        const float timeout = 8f;
        float elapsed = 0f;

        while (elapsed < timeout && !fisherManIsSpawned && FishermanController.Instance == null)
        {
            elapsed += Time.deltaTime;
            yield return null;
        }

        // Whether the fisherman arrived or we hit the timeout, never leave the catcher stuck on Loading.
        PreloderOnOff(false);
    }

    public void ResetFishHungerForRoleTransition()
    {
        if (HungerSystem.Instance != null)
        {
            HungerSystem.Instance.ResetHungerToFull(true);
        }
    }

    public void SpawnFisherman()
    {
        if (GS.Instance.isLan)
        {
            myFish.GetComponent<FishController_Mirror>().RequestSpawnFisherman(
                CosmeticRuntimeApplier.GetSelectedFishermanHatName(),
                CosmeticRuntimeApplier.GetSelectedFishermanHairName(),
                IsFishingBackgroundActive(),
                IsLargeFishingBackgroundActive());
        }
        else
        {
            photonView.RPC(nameof(FisherManSpawned), RpcTarget.All, true);
            MatchSession.Set(new ExitGames.Client.Photon.Hashtable { [MatchSession.FishermanSidKey] = MatchSession.MySid });
            object[] fishermanSpawnData =
            {
                CosmeticRuntimeApplier.GetSelectedFishermanHatName(),
                CosmeticRuntimeApplier.GetSelectedFishermanHairName()
            };
            bool useFishingBackground = IsFishingBackgroundActive();
            bool useLargeFishingBackground = IsLargeFishingBackgroundActive();
            GameObject fisherman = PhotonNetwork.Instantiate(fishermanPrefab.name, GetFishermanSpawnPosition(useFishingBackground, useLargeFishingBackground), Quaternion.identity, 0, fishermanSpawnData);
            ApplyFishermanMapTransform(fisherman, useFishingBackground, useLargeFishingBackground);
            FisherMan_Hungerbar.SetActive(false);
        }
    }

    public void ShowGameOver(string message)
    {
        Debug.Log("Game Over: " + message);
        if (messageText != null && messageText.text == StarvedWaiting) messageText.text = string.Empty;

        int mode = GS.Instance != null ? GS.Instance.currentGameMode : 0;
        bool isQuickSurvivalist = mode == 0;
        bool isQuickCast = mode == 1;
        bool isDeepSeaFishing = mode == 2;

        // Every fish starved before anyone ate the golden fish: nobody won this round.
        bool starvedInGoldenRound = !goldWormEatByFish
            && !string.IsNullOrEmpty(message)
            && message.Contains("Starve");

        if (WormSpawner.Instance != null && WormSpawner.Instance.canSpawn)
        {
            WormSpawner.Instance.canSpawn = false;
        }

        // A round ends once. Every fish that starves reports it, so with two starving fish this
        // ran twice: two score screens, two transitions, and Deep Sea Fishing skipped a round
        // (2 -> 4 in a 5-round test). Reset with the round (ResetGameStateLocal / scene reload).
        if ((isQuickCast || isDeepSeaFishing) && isRoundEnding)
        {
            return;
        }

        if (isQuickCast || isDeepSeaFishing)
        {
            isRoundEnding = true;
        }

        // Quick Survivalist, and Quick Cast when everyone starved in the golden fish round: the
        // game ends on the plain Game Over panel (message, Play Again / Lobby for the host,
        // "Waiting on host" for everyone else). No score screen, no winner, no tiebreaker.
        if (isQuickSurvivalist || (isQuickCast && starvedInGoldenRound))
        {
            ShowGameOverPanel(message, withHostButtons: true);
            return;
        }

        if (isDeepSeaFishing && starvedInGoldenRound)
        {
            // Deep Sea Fishing keeps going: show the message, then the round's scores, then the
            // next round (HandleEndOfRoundTransition). This used to send everyone to the lobby.
            StartCoroutine(StarvedRoundThenScores(message));
            return;
        }

        if (isQuickCast || isDeepSeaFishing)
        {
            if (WinScreen != null) WinScreen.SetActive(true);
            if (isDeepSeaFishing && ScoreScreen != null) ScoreScreen.SetActive(false);

            CalculateEndOfRoundBonuses(message);
            ShowScoreScreenNow();
        }
    }

    /// <summary>Seconds the "All of You Starved!" message shows before Deep Sea Fishing moves on.</summary>
    private const float StarvedMessageSeconds = 3f;

    private IEnumerator StarvedRoundThenScores(string message)
    {
        ShowGameOverPanel(message, withHostButtons: false);
        yield return new WaitForSeconds(StarvedMessageSeconds);

        // Cross-fade: the score screen fades in over the message, and only then does the message
        // panel go. Switching one off and the other on in the same frame flickered (client, Dec 11).
        CalculateEndOfRoundBonuses(message);
        ShowScoreScreenNow();
        yield return new WaitForSeconds(ScoreManager.FadeInSeconds);
        if (gameOverPanel != null) gameOverPanel.SetActive(false);
    }

    private void ShowGameOverPanel(string message, bool withHostButtons)
    {
        if (gameOverPanel == null)
        {
            Debug.LogWarning("Game Over panel is not assigned");
            return;
        }

        gameOverPanel.SetActive(true);
        if (gameOverText != null)
        {
            gameOverText.text = message;
        }

        if (GameOver.Instance == null)
        {
            return;
        }

        if (withHostButtons)
        {
            GameOver.Instance.ShowWithButtons();
        }
        else
        {
            GameOver.Instance.ShowMessageOnly();
        }
    }

    public void CallShowGameOverRPC(string message)
    {
        if (GS.Instance.isLan)
        {
            if (myFish != null && myFish.fishController_Mirror != null)
            {
                myFish.fishController_Mirror.CallShowGameOver_Mirror(message);
            }
            else if (FishermanController.Instance != null && FishermanController.Instance.fishermanController_Mirror != null)
            {
                FishermanController.Instance.fishermanController_Mirror.CallShowGameOver_Mirror(message);
            }
        }
        else
        {
            photonView.RPC(nameof(ShowGameOverRPC), RpcTarget.All, message);
        }
    }

    public void CallFishermanWinAnimationRPC()
    {
        if (GS.Instance != null && GS.Instance.isLan)
        {
            PlayFishermanWinAnimationRPC();
            return;
        }

        photonView.RPC(nameof(PlayFishermanWinAnimationRPC), RpcTarget.All);
    }

    [PunRPC]
    public void PlayFishermanWinAnimationRPC()
    {
        if (FishermanController.Instance != null)
        {
            FishermanController.Instance.PlayWinAnimation();
        }
    }

    [PunRPC]
    public void ShowGameOverRPC(string message)
    {
        ShowGameOver(message);
    }

    public void TriggerRoundEnd(string message)
    {
         if (GS.Instance == null) return;
         if (GS.Instance.currentGameMode == 0) return; // Quick survivalist uses normal game over

         if (GS.Instance.isLan)
         {
             if (myFish != null && myFish.fishController_Mirror != null)
             {
                 myFish.fishController_Mirror.CallTriggerRoundEnd_Mirror(message);
             }
             else if (FishermanController.Instance != null && FishermanController.Instance.fishermanController_Mirror != null)
             {
                 FishermanController.Instance.fishermanController_Mirror.CallTriggerRoundEnd_Mirror(message);
             }
         }
         else
         {
             photonView.RPC(nameof(EndRoundRPC), RpcTarget.All, message);
         }
    }

    [PunRPC]
    public void EndRoundRPC(string message)
    {
         if (GS.Instance == null || GS.Instance.currentGameMode == 0) return;
         if (isRoundEnding) return;
         isRoundEnding = true;
         
         // Shut down regular Game Over panel if it's active so it doesn't overlap
         if (gameOverPanel != null) gameOverPanel.SetActive(false);
         
         CalculateEndOfRoundBonuses(message);
         ShowScoreScreenNow();
    }

    private IEnumerator ShowScoreScreenDelayed()
    {
        yield return null;
        ShowScoreScreenNow();
    }

    private void ShowScoreScreenNow()
    {
        if (ScoreManager.Instance != null && GS.Instance != null)
        {
            ScoreManager.Instance.ShowScoreScreen(MatchSession.PresentScores());
        }
    }

    /// <summary>
    /// Runs on each player when their score screen finishes. Decides what comes next: the next
    /// Deep Sea Fishing round, the winner screen, or the tiebreaker.
    /// </summary>
    /// <remarks>
    /// Online (Photon) only the master client decides, then tells everyone. It used to be decided
    /// by whichever player's score screen finished first: that player reloaded the round for
    /// everybody and only their own round counter went up, so the counters drifted apart (seen in
    /// a 5-round test: the client was a round behind by round 4), and a player whose screen was
    /// cut short by the reload never ran the tie check, so the tiebreaker showed on one side only.
    /// LAN (Mirror) keeps the per-player behaviour it had.
    /// </remarks>
    private bool roundTransitionDone;

    public void HandleEndOfRoundTransition()
    {
        if (GS.Instance == null) return;

        // Once per round, whatever triggered the score screen.
        if (roundTransitionDone) return;
        roundTransitionDone = true;

        bool online = !GS.Instance.isLan && PhotonNetwork.InRoom;
        if (online && !PhotonNetwork.IsMasterClient)
        {
            return; // the master client decides for everyone
        }

        if (GS.Instance.currentGameMode == 2 && GS.Instance.currentRound < 5)
        {
            int nextRound = GS.Instance.currentRound + 1;
            if (online)
            {
                photonView.RPC(nameof(SetRoundRPC), RpcTarget.All, nextRound);
            }
            else
            {
                GS.Instance.currentRound = nextRound;
            }

            ProcessRestart(); // reloads the Play scene for everyone
            return;
        }

        if (GS.Instance.currentGameMode == 1 || GS.Instance.currentGameMode == 2)
        {
            DecideMatchResult(out bool tie, out string winnerName, out int winnerScore);
            if (online)
            {
                photonView.RPC(nameof(ShowMatchResultRPC), RpcTarget.All, tie, winnerName, winnerScore);
            }
            else
            {
                ShowMatchResultRPC(tie, winnerName, winnerScore);
            }
        }
    }

    [PunRPC]
    private void SetRoundRPC(int round)
    {
        if (GS.Instance != null) GS.Instance.currentRound = round;
    }

    /// <summary>
    /// The highest score wins. Two or more players sharing the highest score is a tie. Quick Cast
    /// checks this after its one round; Deep Sea Fishing only after round five.
    /// </summary>
    private void DecideMatchResult(out bool tie, out string winnerName, out int winnerScore)
    {
        winnerName = "No One";
        winnerScore = -1;
        int playersOnTop = 0;

        foreach (var kvp in MatchSession.PresentScores())
        {
            if (kvp.Value > winnerScore)
            {
                winnerScore = kvp.Value;
                winnerName = kvp.Key;
                playersOnTop = 1;
            }
            else if (kvp.Value == winnerScore)
            {
                playersOnTop++;
            }
        }

        tie = playersOnTop > 1;
    }

    /// <summary>
    /// Shows the match result on this player: the winner's chest is pulled off the score screen,
    /// then the winner screen. A tie for first starts the golden fish tiebreaker instead.
    /// </summary>
    [PunRPC]
    private void ShowMatchResultRPC(bool tie, string winnerName, int winnerScore)
    {
        if (tie)
        {
            List<string> tied = new List<string>();
            int top = winnerScore;
            foreach (var kvp in MatchSession.PresentScores())
            {
                if (kvp.Value == top) tied.Add(kvp.Key);
            }

            BeginTiebreaker(tied.ToArray());
            return;
        }

        if (ScoreManager.Instance != null)
        {
            ScoreManager.Instance.ShowMatchWinner(winnerName, winnerScore);
        }
    }

    // ------------------------------------------------------------------ tiebreaker

    /// <summary>Seconds the "A TIE... Mhmmm." scene shows before the tiebreaker round loads.</summary>
    public const float TieSceneSeconds = 4f;

    /// <summary>
    /// A tie for first after the last round (Quick Cast's only round, Deep Sea Fishing's fifth):
    /// play the tie scene with the original golden fish art, then a golden fish round in which only
    /// the tied players have a fish. Whoever eats the golden fish wins the match.
    /// </summary>
    /// <remarks>
    /// This used to show the tie scene and send everyone back to the lobby with no winner (client,
    /// Dec 11). LAN games keep that old ending: the tiebreaker round is built on Photon RPCs.
    /// </remarks>
    private void BeginTiebreaker(string[] tiedPlayers)
    {
        if (GS.Instance.isLan)
        {
            GS.Instance.ReturnToLobbyWithPendingTiePreloder();
            return;
        }

        GS.Instance.isTiebreakerRound = true;
        GS.Instance.tiebreakerPlayers.Clear();
        GS.Instance.tiebreakerPlayers.AddRange(tiedPlayers);
        Debug.Log($"Tiebreaker between: {string.Join(", ", tiedPlayers)}");
        StartCoroutine(TieSceneThenTiebreakerRound());
    }

    private IEnumerator TieSceneThenTiebreakerRound()
    {
        GameObject tieScene = null;
        Canvas canvas = ScoreManager.Instance != null ? ScoreManager.Instance.GetComponentInParent<Canvas>() : null;
        if (canvas == null && gameOverPanel != null) canvas = gameOverPanel.GetComponentInParent<Canvas>();
        if (GS.Instance.tiePreloder != null && canvas != null)
        {
            tieScene = Instantiate(GS.Instance.tiePreloder, canvas.rootCanvas.transform, false);
            tieScene.transform.SetAsLastSibling();
        }

        yield return new WaitForSeconds(TieSceneSeconds);

        // The master client reloads Play for everyone; the round number and scores stay as they are.
        if (PhotonNetwork.InRoom && PhotonNetwork.IsMasterClient)
        {
            ProcessRestart();
        }
    }

    /// <summary>True in the tiebreaker round for a player who is not in it (they watch).</summary>
    public static bool IsTiebreakerSpectator()
    {
        if (GS.Instance == null || !GS.Instance.isTiebreakerRound) return false;
        string me = GS.Instance.isLan ? GS.Instance.nickName : PhotonNetwork.LocalPlayer.NickName;
        return !GS.Instance.tiebreakerPlayers.Contains(me);
    }

    private bool tiebreakerDecided;

    /// <summary>The local player's fish ate the golden fish in the tiebreaker round.</summary>
    public void ClaimTiebreakerWin(string playerName)
    {
        if (GS.Instance.isLan)
        {
            TiebreakerWonRPC(playerName);
            return;
        }

        photonView.RPC(nameof(TiebreakerWonRPC), RpcTarget.All, playerName);
    }

    [PunRPC]
    private void TiebreakerWonRPC(string winnerName)
    {
        // Two fish can reach the golden fish in the same instant: the first claim wins.
        if (tiebreakerDecided) return;
        tiebreakerDecided = true;

        GS.Instance.isTiebreakerRound = false;
        GS.Instance.tiebreakerPlayers.Clear();
        if (messageText != null) messageText.text = " ";
        if (WormSpawner.Instance != null) WormSpawner.Instance.StopSpawning();

        int score = GS.Instance.playerScores.TryGetValue(winnerName, out int v) ? v : 0;
        Debug.Log($"Tiebreaker won by {winnerName} ({score})");
        if (ScoreManager.Instance != null)
        {
            ScoreManager.Instance.ShowMatchWinner(winnerName, score);
        }
    }

    // ------------------------------------------------------------------ new match

    /// <summary>
    /// Play Again: a whole new match. Round 1, scores and chests cleared on every player, then the
    /// Play scene reloads. (Play Again used to keep the round number and scores, so a new Deep Sea
    /// Fishing match began at round 5 and ended after one round.)
    /// </summary>
    public void StartNewMatch()
    {
        if (!GS.Instance.isLan && PhotonNetwork.InRoom)
        {
            photonView.RPC(nameof(NewMatchRPC), RpcTarget.All);
            PhotonNetwork.SendAllOutgoingCommands();
        }
        else
        {
            NewMatchRPC();
        }

        ProcessRestart();
    }

    [PunRPC]
    private void NewMatchRPC()
    {
        GS.Instance.ResetMatchProgress();
    }

    private IEnumerator ReturnToLobbyDelayed()
    {
         yield return new WaitForSeconds(5f);
         if (GameOver.Instance != null)
         {
             GameOver.Instance.Lobby();
         }
    }

    public void CalculateEndOfRoundBonuses(string message)
    {
        if (GS.Instance == null) return;

        ScoreSystemSettings settings = GS.Instance.scoreSystemSettings;
        int fishermanWinPoints = settings != null ? settings.GetFishermanWinPoints() : 15;
        int fishermanBucketWormPoints = settings != null ? settings.GetFishermanBucketWormPoints() : 1;
        int fishWinPoints = settings != null ? settings.GetFishWinPoints() : 10;
        int fishSurvivePoints = settings != null ? settings.GetFishSurvivePoints() : 5;

        bool fishermanWon = message.Contains("Fisherman Win");
        bool fishesWon = message.Contains("Fishes Win") || message.Contains("You win");

        string myName = "Player";
        if (GS.Instance.isLan) {
            myName = GS.Instance.nickName;
        }
        else if (PhotonNetwork.InRoom) {
            myName = PhotonNetwork.LocalPlayer.NickName;
        }

        bool isFullLobby = totalPlayers >= 6; 
        int totalOriginalFish = totalPlayers - 1;
        int aliveFishCount = 0;

        foreach (var fish in allFishes)
        {
             if (fish != null && !fish.isDead) aliveFishCount++;
        }

        if (fishermanWon)
        {
            if (isFisherMan) 
            {
                if (GS.Instance.currentGameMode == 0)
                {
                    gameOverPanel.SetActive(true);
                }
                AddPlayerScore(myName, fishermanWinPoints);
                if (fishermanWorms > 0)
                {
                    AddPlayerScore(myName, fishermanWorms * fishermanBucketWormPoints);
                }
                
                
                if (isFullLobby && FishermanController.Instance != null && FishermanController.Instance.catchadFish >= 6) UnlockAchievement("FISH_SLAYER");
                if (isFullLobby && GS.Instance.currentRoundWormsUsed <= 6) UnlockAchievement("EARTH_PRAISER");
            }
        }
        else if (fishesWon)
        {
            if (!isFisherMan && myFish != null) 
            {
                AddPlayerScore(myName, fishWinPoints);

                if (!myFish.isDead) 
                {
                    AddPlayerScore(myName, fishSurvivePoints);
                    
                    if (isFullLobby && aliveFishCount == totalOriginalFish) UnlockAchievement("WE_COME_IN_SWARMS");
                    if (GS.Instance.currentGameMode == 2 && GS.Instance.hooksEscaped.ContainsKey(myName) && GS.Instance.hooksEscaped[myName] >= 15) UnlockAchievement("SURVIVOR");
                    if (GS.Instance.currentGameMode == 1 && aliveFishCount == 1) UnlockAchievement("SOLO_ARTIST");
                }
            }
        }
    }

    [PunRPC]
    public void AddPlayerScoreRPC(string playerName, int amount)
    {
        if (GS.Instance == null) return;
        if (!GS.Instance.playerScores.ContainsKey(playerName))
            GS.Instance.playerScores[playerName] = 0;
            
        GS.Instance.playerScores[playerName] += amount;

        // Keep the room's copy current so a player who reconnects gets their coins back.
        if (!GS.Instance.isLan && PhotonNetwork.IsMasterClient)
        {
            MatchSession.PublishScores();
        }
    }

    public void AddPlayerScore(string playerName, int amount)
    {
        if (GS.Instance == null) return;

        if (GS.Instance.isLan)
        {
             if (!isFisherMan && myFish != null && myFish.fishController_Mirror != null)
             {
                  myFish.fishController_Mirror.CallAddScore_Mirror(playerName, amount);
             }
             else if (isFisherMan && FishermanController.Instance != null && FishermanController.Instance.fishermanController_Mirror != null)
             {
                  FishermanController.Instance.fishermanController_Mirror.CallAddScore_Mirror(playerName, amount);
             }
        }
        else
        {
             photonView.RPC(nameof(AddPlayerScoreRPC), RpcTarget.All, playerName, amount);
        }
    }

    public void UnlockAchievement(string achievementId)
    {
         if (GS.Instance != null)
         {
             GS.Instance.UnlockAchievementAndSyncToSteam(achievementId);
             return;
         }

         bool alreadyUnlocked = PlayerPrefs.GetInt("Achievement_" + achievementId, 0) == 1;
         PlayerPrefs.SetInt("Achievement_" + achievementId, 1);
         PlayerPrefs.Save();
         Debug.LogWarning($"[GameManager] GS.Instance is null. Achievement saved locally only: {achievementId}. AlreadyUnlocked={alreadyUnlocked}");
    }

    /// <summary>
    /// ResetGameState_RPC - Called via RPC on all clients to reset game state
    /// IMPORTANT: This method is called on GameManager, not GameOver!
    /// </summary>
    [PunRPC]
    public void ResetGameState_RPC()
    {
        Debug.Log("=== RESETTING GAME STATE (RPC on GameManager) ===");
        ResetGameStateLocal();
    }

    /// <summary>
    /// ResetGameStateLocal - Core reset logic executed locally and via RPC
    /// </summary>
    public void ResetGameStateLocal()
    {
        Debug.Log("=== RESETTING GAME STATE ===");

        // 1. Hide game over panel and reset UI
        if (Instance != null && Instance.gameOverPanel != null)
        {
            Instance.gameOverPanel.SetActive(false);
            Debug.Log("✅ Game over panel hidden");
        }

        // 2. Reset GameManager singleton state
        if (Instance != null)
        {
            // Clear all spawned objects lists
            Instance.fishes.Clear();
            Instance.allFishes.Clear();

            // Reset game state flags
            Instance.fisherManIsSpawned = false;
            Instance.isFisherMan = false;
            Instance.goldWormEatByFish = false;
            Instance.fishermanWorms = 0;
            Instance.isRoundEnding = false;
            Instance.roundTransitionDone = false;

            Debug.Log("✅ GameManager state reset");
        }
        
        if (GS.Instance != null)
        {
            GS.Instance.currentRoundWormsUsed = 0;
            GS.Instance.wormsEatenThisRound.Clear();
        }

        // 3. Reset ScoreManager/PlayFab coins lock
        if (ScoreManager.Instance != null)
        {
            ScoreManager.Instance.ResetCoinSaveFlag();
        }

        // 3. Reset FishController singleton
        if (FishController.Instance != null)
        {
            FishController.Instance.isDead = false;
            FishController.Instance.canMove = true;
            FishController.Instance.catchadeFish = false;
            FishController.Instance.isFisherMan = false;
            FishController.Instance.hunger = 100;
            Debug.Log("✅ FishController state reset");
        }

        // 4. Reset FishermanController singleton
        if (FishermanController.Instance != null)
        {
            FishermanController.Instance.catchadFish = 0;
            FishermanController.Instance.isCanCast = true;
            Debug.Log("✅ FishermanController state reset");
        }

        // 5. Reset HungerSystem
        if (HungerSystem.Instance != null)
        {
            HungerSystem.Instance.canDecrease = true;
            if (HungerSystem.Instance.hungerBar != null)
            {
                HungerSystem.Instance.hungerBar.value = 100f;
            }
            Debug.Log("✅ HungerSystem reset");
        }

        // 6. Reset MashPhaseManager
        if (MashPhaseManager.Instance != null)
        {
            MashPhaseManager.Instance.active = false;
            if (MashPhaseManager.Instance.mashPanel != null)
            {
                MashPhaseManager.Instance.mashPanel.SetActive(false);
            }
            Debug.Log("✅ MashPhaseManager reset");
        }

        // 7. Reset spawners
        if (WormSpawner.Instance != null)
        {
            WormSpawner.Instance.canSpawn = true;
            Debug.Log("✅ WormSpawner reset");
        }

        if (JunkSpawner.Instance != null)
        {
            JunkSpawner.Instance.canSpawn = true;
            Debug.Log("✅ JunkSpawner reset");
        }

        // 8. Destroy all networked objects (fish, worms, junk, fisherman)
        if (GS.Instance.isLan)
        {
            Debug.Log("✅ Mirror will clean up networked objects on scene change");
        }
        else
        {
            // For Photon: Only destroy objects we own, or let scene load handle cleanup
            // When PhotonNetwork.LoadLevel is called, it will automatically clean up all networked objects
            // But we'll try to clean up what we can to avoid errors
            
            FishController[] allFish = UnityEngine.Object.FindObjectsByType<FishController>();
            int destroyedCount = 0;
            foreach (FishController fish in allFish)
            {
                if (fish != null && fish.gameObject != null)
                {
                    PhotonView pv = fish.GetComponent<PhotonView>();
                    // Only our own: everyone runs this reset (ResetGameState_RPC), so each fish is
                    // removed by its owner. The master client may not destroy another player's
                    // object while that player is still in the room; trying logged "Failed to
                    // 'network-remove' GameObject" errors on every round change.
                    if (pv != null && pv.IsMine)
                    {
                        try
                        {
                            PhotonNetwork.Destroy(fish.gameObject);
                            destroyedCount++;
                        }
                        catch (System.Exception e)
                        {
                            Debug.LogWarning($"Could not destroy fish: {e.Message}");
                        }
                    }
                }
            }
            Debug.Log($"✅ Destroyed {destroyedCount} fish objects (scene load will clean up the rest)");

            WormManager[] allWorms = UnityEngine.Object.FindObjectsByType<WormManager>();
            int destroyedWorms = 0;
            foreach (WormManager worm in allWorms)
            {
                if (worm != null && worm.gameObject != null)
                {
                    PhotonView pv = worm.GetComponent<PhotonView>();
                    // Only destroy if we own it or if master client
                    if (pv != null && (pv.IsMine || PhotonNetwork.IsMasterClient))
                    {
                        try
                        {
                            PhotonNetwork.Destroy(worm.gameObject);
                            destroyedWorms++;
                        }
                        catch (System.Exception e)
                        {
                            Debug.LogWarning($"Could not destroy worm: {e.Message}");
                        }
                    }
                }
            }
            Debug.Log($"✅ Destroyed {destroyedWorms} worm objects (scene load will clean up the rest)");

            JunkManager[] allJunk = UnityEngine.Object.FindObjectsByType<JunkManager>();
            int destroyedJunk = 0;
            foreach (JunkManager junk in allJunk)
            {
                if (junk != null && junk.gameObject != null)
                {
                    PhotonView pv = junk.GetComponent<PhotonView>();
                    // Only destroy if we own it or if master client
                    if (pv != null && (pv.IsMine || PhotonNetwork.IsMasterClient))
                    {
                        try
                        {
                            PhotonNetwork.Destroy(junk.gameObject);
                            destroyedJunk++;
                        }
                        catch (System.Exception e)
                        {
                            Debug.LogWarning($"Could not destroy junk: {e.Message}");
                        }
                    }
                }
            }
            Debug.Log($"✅ Destroyed {destroyedJunk} junk objects (scene load will clean up the rest)");

            FishermanController[] allFishermen = UnityEngine.Object.FindObjectsByType<FishermanController>();
            int destroyedFishermen = 0;
            foreach (FishermanController fisherman in allFishermen)
            {
                if (fisherman != null && fisherman.gameObject != null)
                {
                    PhotonView pv = fisherman.GetComponent<PhotonView>();
                    // Only destroy if we own it or if master client
                    if (pv != null && (pv.IsMine || PhotonNetwork.IsMasterClient))
                    {
                        try
                        {
                            PhotonNetwork.Destroy(fisherman.gameObject);
                            destroyedFishermen++;
                        }
                        catch (System.Exception e)
                        {
                            Debug.LogWarning($"Could not destroy fisherman: {e.Message}");
                        }
                    }
                }
            }
            Debug.Log($"✅ Destroyed {destroyedFishermen} fisherman objects (scene load will clean up the rest)");
        }

        Debug.Log("=== GAME STATE RESET COMPLETE ===");
    }

    private static bool isLobbyButtonPressed = false;

    public static void SetLobbyButtonPressed(bool value)
    {
        isLobbyButtonPressed = value;
    }

    public void RestartGame()
    {
        Debug.Log("=== RestartGame() CALLED ===");
        Debug.Log($"Stack trace: {System.Environment.StackTrace}");
        Debug.Log($"isLobbyButtonPressed flag: {isLobbyButtonPressed}");

        if (isLobbyButtonPressed)
        {
            Debug.LogWarning("⚠️ RestartGame() called but Lobby button was pressed - Skipping disconnect!");
            Debug.LogWarning("⚠️ Lobby button should handle scene loading without disconnecting");
            isLobbyButtonPressed = false;
            return;
        }

        if (GameOver.Instance != null && SceneManager.GetActiveScene().name == "Play")
        {
            string stackTrace = System.Environment.StackTrace;
            if (stackTrace.Contains("Button.Press") || stackTrace.Contains("Button.OnPointerClick"))
            {
                Debug.LogWarning("⚠️ RestartGame() called from button click - This might be the Lobby button!");
                Debug.LogWarning("⚠️ Lobby button should call GameOver.Lobby() instead of RestartGame()");
                Debug.LogWarning("⚠️ Skipping disconnect - Lobby button should handle this differently");
                return;
            }
        }

        StartCoroutine(RestartAfterDisconnect());
    }

    IEnumerator RestartAfterDisconnect()
    {
        Debug.Log("=== RestartAfterDisconnect() STARTED ===");
        Debug.Log($"isLan: {GS.Instance.isLan}");
        Debug.Log($"InRoom: {PhotonNetwork.InRoom}");
        Debug.Log($"IsConnected: {PhotonNetwork.IsConnected}");

        if (GS.Instance.isLan)
        {
            Debug.Log("LAN Mode - ForceDisconnect()");
            ForceDisconnect();
        }
        else
        {
            Debug.Log("Photon Mode - Disconnecting...");
            PhotonNetwork.Disconnect();
            yield return new WaitUntil(() => PhotonNetwork.IsConnected == false);
            Debug.Log("Disconnected from Photon");
        }

        Debug.Log("Loading Dash scene...");
        SceneManager.LoadScene("Dash");
    }

    public void ForceDisconnect()
    {
        if (NetworkServer.active && NetworkClient.isConnected)
        {
            NetworkManager.singleton.StopHost();
            Debug.Log("Stopped Host");
        }
        else if (NetworkServer.active)
        {
            NetworkManager.singleton.StopServer();
            Debug.Log("Stopped Server");
        }
        else if (NetworkClient.isConnected)
        {
            NetworkManager.singleton.StopClient();
            Debug.Log("Stopped Client");
        }
    }

    public IEnumerator RestartAfterLeftRoom()
    {
        PhotonNetwork.LeaveRoom();
        yield return new WaitUntil(() => PhotonNetwork.InRoom == false);
        SceneManager.LoadScene("Dash");
    }

    public void LoadGetIdAndChangeHost()
    {
        LoadPreloderOnOff(true);
        Invoke(nameof(GetIdAndChangeHost), 4f);
    }

    public void GetIdAndChangeHost()
    {
        int myId = PhotonNetwork.LocalPlayer.ActorNumber;
        Debug.Log("✅ My Client ID = " + myId);
        photonView.RPC(nameof(ChangeHostById), RpcTarget.MasterClient, myId);
    }

    [PunRPC]
    public void RequestHostBack(int originalHostId)
    {
        Debug.Log($"RequestHostBack called for ID: {originalHostId}");
        if (!PhotonNetwork.IsMasterClient)
        {
            return;
        }

        Player targetPlayer = null;
        foreach (Player p in PhotonNetwork.PlayerList)
        {
            if (p.ActorNumber == originalHostId)
            {
                targetPlayer = p;
                break;
            }
        }

        if (targetPlayer != null)
        {
            Debug.Log($"Reverting Master Client to original host: {targetPlayer.NickName} (ID: {originalHostId})");
            PhotonNetwork.SetMasterClient(targetPlayer);
        }
        else
        {
            Debug.LogError($"Could not find original host with ID: {originalHostId}");
        }
    }

    public void ProcessRestart()
    {
        Debug.Log("=== ProcessRestart() CALLED ===");

        if (GS.Instance.isLan)
        {
            if (GS.Instance.IsMirrorMasterClient)
            {
                // Also reset locally on host
                ResetGameStateLocal();
                Debug.Log("✅ Loading Play scene with all players in room via Mirror");
                
                // Force all clients to load the new scene
                CustomNetworkManager.Instence.LoadPlaySceneForAll();
            }
        }
        else if (PhotonNetwork.InRoom && HandRestartToHost())
        {
            return;
        }
        else if (PhotonNetwork.InRoom)
        {
            // Call RPC on GameManager's PhotonView to reset all clients
            photonView.RPC(nameof(ResetGameState_RPC), RpcTarget.All);

            // Also reset locally on host
            ResetGameStateLocal();

            Debug.Log("✅ Loading Play scene with all players in room");

            // Wait for RPC to be sent and processed before loading scene
            PhotonNetwork.SendAllOutgoingCommands();

            // Start coroutine to load scene
            StartCoroutine(LoadPlaySceneAfterDelayCoroutine());
        }
        else
        {
            Debug.LogError("❌ Cannot play again - not in a room!");
        }
    }

    private bool restartHandedToMe;

    /// <summary>
    /// The master role moves to the fisherman during a round. Before the next round loads it goes
    /// back to the room's host, who then does the reload. Without this a client who had been the
    /// fisherman kept running the room in the next round (worms, golden fish, junk).
    /// </summary>
    private bool HandRestartToHost()
    {
        if (!PhotonNetwork.IsMasterClient || MatchSession.IsHost(PhotonNetwork.LocalPlayer)) return false;
        Player host = MatchSession.FindPlayerBySid(MatchSession.HostSid);
        if (host == null) return false;

        Debug.Log($"[Host] Giving the master role back to the host ({host.NickName}) for the next round.");
        photonView.RPC(nameof(RestartHandedToHostRPC), host);
        PhotonNetwork.SendAllOutgoingCommands();
        PhotonNetwork.SetMasterClient(host);
        return true;
    }

    [PunRPC]
    private void RestartHandedToHostRPC()
    {
        if (PhotonNetwork.IsMasterClient) ProcessRestart();
        else restartHandedToMe = true; // OnMasterClientSwitched carries on
    }

    [PunRPC]
    public void ChangeHostById(int clientId)
    {
        if (!PhotonNetwork.IsMasterClient)
        {
            Debug.LogWarning("❌ Only current MasterClient can change host!");
            return;
        }

        Player targetPlayer = null;
        foreach (Player p in PhotonNetwork.PlayerList)
        {
            if (p.ActorNumber == clientId)
            {
                targetPlayer = p;
                break;
            }
        }

        if (targetPlayer != null)
        {
            PhotonNetwork.SetMasterClient(targetPlayer);
            Debug.Log("✅ Host changed to Player with ID: " + clientId);
        }
        else
        {
            Debug.LogWarning("❌ Client ID not found: " + clientId);
        }
    }

    public override void OnMasterClientSwitched(Player newMasterClient)
    {
        Debug.Log("👑 New Master is: " + newMasterClient.NickName + " (ID: " + newMasterClient.ActorNumber + ")");
        
        if (PhotonNetwork.IsMasterClient)
        {
            // This client is now the master client
            Debug.Log("I am now the Master Client!");

            if (restartHandedToMe)
            {
                restartHandedToMe = false;
                ProcessRestart();
                return;
            }

            // Check if we were waiting for host restoration
            if (isRestoringHost)
            {
                Debug.Log("✅ Host authority restored! Proceeding with restart.");
                isRestoringHost = false;
                StartNewMatch();
                return;
            }

            if (GameOver.Instance != null)
            {
                GameOver.Instance.UpdateButtonVisibility();
            }

            if (pendingLobbyReturn)
            {
                ReturnToLobbyAsMaster();
                return;
            }

            if (resumeAsFisherman)
            {
                ResumeFishermanNow();
                return;
            }

            if (goldWormEatByFish)
            {
                if (!fisherManIsSpawned)
                {
                    SpawnFisherman();
                }
            }

            // The fisherman (the old master) left: give him time to come back, then the fish win.
            WatchForAbsentFisherman();
        }
        else
        {
            // This client is no longer the master client (host migration occurred)
            // This is normal when a client becomes the fisherman - do NOT trigger game over
            // The original host should continue playing as a fish
            Debug.Log("⚠️ No longer master client - Host migration occurred. Continuing to play as fish.");
            
            // Update button visibility if game over panel exists
            if (GameOver.Instance != null)
            {
                GameOver.Instance.UpdateButtonVisibility();
            }
        }
    }

    public override void OnPlayerEnteredRoom(Player newPlayer)
    {
        Debug.Log("OnPlayerEnteredRoom Called");
        NetworkMotion.ApplyRates();
        HandleEntrant(newPlayer);
        UpdateTablesUI();
    }

    public override void OnPlayerPropertiesUpdate(Player targetPlayer, ExitGames.Client.Photon.Hashtable changedProps)
    {
        // A player whose identity arrived after they entered (joined without it set).
        if (changedProps != null && changedProps.ContainsKey(MatchSession.SidKey))
        {
            HandleEntrant(targetPlayer);
        }
    }

    public override void OnPlayerLeftRoom(Player otherPlayer)
    {
        Debug.Log("❌ Player Left Room: " + otherPlayer.NickName + " | ID: " + otherPlayer.ActorNumber + " | current Player = " + PhotonNetwork.CurrentRoom.PlayerCount);

        NetworkMotion.ApplyRates();
        if (HandleLeaver(otherPlayer))
        {
            return; // the host left: everyone is going back to the main menu
        }

        if (PhotonNetwork.IsMasterClient && PhotonNetwork.CurrentRoom.PlayerCount <= 1)
        {
            // Alone in the round. The other player may only have dropped (they can rejoin now), so
            // wait the same grace period before declaring the lone player the winner.
            if (soloWinRoutine != null) StopCoroutine(soloWinRoutine);
            soloWinRoutine = StartCoroutine(SoloWinAfterGrace());
        }

        UpdateTablesUI();
    }

    public void UpdateTablesUI()
    {
        if (PlayerTableManager.Instance != null)
        {
            PlayerTableManager.Instance.UpdatePlayerTable();
        }
    }

    public void LoadPreloderOnOff(bool res)
    {
        if (GS.Instance.isLan)
        {
            PreloderOnOff(res);
        }
        else
        {
            photonView.RPC(nameof(PreloderOnOff), RpcTarget.All, res);
        }
    }

    [PunRPC]
    public void PreloderOnOff(bool res)
    {
        preloderUI.SetActive(res);
    }

    public void CallFisherManSpawnedRPC(bool res)
    {
        photonView.RPC(nameof(FisherManSpawned), RpcTarget.All, res);
    }

    [PunRPC]
    public void FisherManSpawned(bool res)
    {
        fisherManIsSpawned = res;
    }

    public void CallCoverBGDisableRPC()
    {
        photonView.RPC(nameof(CoverBGDisable), RpcTarget.All);
    }

    [PunRPC]
    public void CoverBGDisable()
    {
        coverBG.SetActive(false);
    }

    public void CallLessPlayerCountRPC()
    {
        if (!GS.Instance.isLan)
        {
            // Everyone: whoever becomes the fisherman later must know this fish needs no catching.
            photonView.RPC(nameof(LessPlayerCount), RpcTarget.All);
            PhotonNetwork.SendAllOutgoingCommands();
        }
    }

    [PunRPC]
    public void LessPlayerCount()
    {
        totalPlayers--;

        if (goldWormEatByFish) return; // Prevent game over trigger during host migration

        if (PhotonNetwork.IsMasterClient)
        {
            if (FishermanController.Instance != null)
                FishermanController.Instance.CheckWorms();
        }
    }

    public void LessPlayerCount_Mirror()
    {
        totalPlayers--;

        if (goldWormEatByFish) return; // Prevent game over trigger during host migration

        if (GS.Instance.isLan)
        {
            if (myFish.isFisherMan)
            {
                FishermanController.Instance.CheckWorms();
            }
        }
        else
        {
            if (PhotonNetwork.IsMasterClient)
            {
                FishermanController.Instance.CheckWorms();
            }
        }
    }

    public void WinFish_Mirror()
    {
        if (GS.Instance.isLan)
        {
            for (int i = 0; i < allFishes.Count; i++)
            {
                allFishes[i].CallWinFishRPC();
            }
        }
        else
        {
            // Broadcast to ALL clients (including master) that fishes have won
            // This is more reliable than iterating through the list which might be desynced
            photonView.RPC(nameof(ReceiveFishWinRPC), RpcTarget.All);
        }
    }

    [PunRPC]
    public void ReceiveFishWinRPC()
    {
        Debug.Log("ReceiveFishWinRPC called");
        
        // If I am a fish and not the fisherman, I trigger my win state
        if (myFish != null && !isFisherMan)
        {
            Debug.Log("Triggering local win for fish");
            myFish.WinFish_mirror();
        }
        else if (isFisherMan) 
        {
            // If I am the fisherman, this confirms the loss (though it might be redundant if already handled)
             Debug.Log("ReceiveFishWinRPC received by Fisherman - Logic handled in FishermanController");
        }
    }

    /// <summary>
    /// LoadPlaySceneAfterDelayCoroutine - Coroutine to wait for RPC processing before loading scene
    /// This is called from GameOver to avoid issues when GameOver GameObject becomes inactive
    /// </summary>
    public IEnumerator LoadPlaySceneAfterDelayCoroutine()
    {
        // Wait a bit longer to ensure RPC is fully processed on all clients
        yield return new WaitForSeconds(0.2f);
        
        // Double-check we're still in room before loading
        if (PhotonNetwork.InRoom && PhotonNetwork.IsConnected)
        {
            Debug.Log("Loading Play scene...");
            
            // Send RPC to all clients (including master) to ensure they reload the scene
            // Photon doesn't support reloading same scene on clients, so we need to force it via RPC
            MatchSession.OnMasterLoadingPlay();
            if (photonView != null)
            {
                // Use RPC to ensure ALL clients (including master) reload the scene
                // This works around Photon's limitation with reloading the same scene
                photonView.RPC(nameof(ReloadScene_RPC), RpcTarget.All);
            }
            else
            {
                Debug.LogError("❌ Cannot send ReloadScene RPC - PhotonView is null!");
                // Fallback: just load on master
                PhotonNetwork.LoadLevel("Play");
            }
        }
        else
        {
            Debug.LogError("❌ Cannot load Play scene - Not in room or disconnected!");
        }
    }
    
    /// <summary>
    /// RPC to force all clients (including master) to reload the Play scene
    /// This is needed because Photon doesn't support reloading the same scene on clients
    /// By using RPC, we ensure all clients reload, not just the master
    /// </summary>
    [PunRPC]
    private void ReloadScene_RPC()
    {
        Debug.Log($"ReloadScene_RPC received - Reloading Play scene. IsMasterClient: {PhotonNetwork.IsMasterClient}");
        if (PhotonNetwork.InRoom)
        {
            // Force reload by loading the scene again
            // This ensures all clients reload, not just the master
            PhotonNetwork.LoadLevel("Play");
        }
        else
        {
            Debug.LogError("❌ Cannot reload scene - Not in room!");
        }
    }
}

}