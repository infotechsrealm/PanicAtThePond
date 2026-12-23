using Mirror;
using Photon.Pun;
using Photon.Realtime;
using System.Collections;
using UnityEngine;

using PanicAtThePond.Managers;
using PanicAtThePond.Controllers;
using PanicAtThePond.UI;
using PanicAtThePond.Shop;
using PanicAtThePond.Data;
using PanicAtThePond.Utilities;

namespace PanicAtThePond.Gameplay
{
[RequireComponent(typeof(LineRenderer))]
public class Hook : MonoBehaviourPunCallbacks
{
    public Transform rodTip;

    public Hook_Mirror hook_Mirror;

    [SerializeField] private LineRenderer lineRenderer;
    public float dropSpeed = 3f;
    
    [Header("Rod Tip Offset")]
    public float rodTipOffset = 0.5f; // Distance from rod pivot to tip (adjust based on your rod sprite)
    public float horizontalOffset = 0.1f; // Horizontal offset to make line appear from rod string continuation (right rod and left rod fisherman view)
    public float rightRodHorizontalOffsetFish = 0.1f; // Horizontal offset for right rod from fish view
    public float leftRodHorizontalOffsetFish = 0.1f; // Horizontal offset for left rod from fish view
    public float leftRodVerticalOffset = 0.15f; // Vertical offset for left rod to compensate for negative scale (fish view)
    public float leftRodVerticalOffsetFisherman = 0.05f; // Vertical offset for left rod from fisherman view

    public GameObject wormPrefab;
    public Transform wormParent;
    public GameObject wormInstance;

    internal bool hasWorm = false;
    private bool isReturning = false,isComming = true;

    public bool IsReturning => isReturning;
    public bool IsComing => isComming;
    /// <summary>Current reeling speed (base plus any active boost), for tests and debugging.</summary>
    public float ReelSpeedNow => CurrentReelSpeed();

    public float minDistance = 2f;   // Minimum hook drop distance
    public float maxDistance = 15f;  // Maximum hook drop distance

    public static Hook Instance;

    /// <summary>Width of the fishing line in world units.</summary>
    public const float LineWidth = 0.035f;

    /// <summary>
    /// The hook's pointed tip in hook-local units, measured from Hook.jpg (625 PPU, pivot at the
    /// eye): the top of the point on the left of the bend. Snagging only counts this point.
    /// </summary>
    public static readonly Vector3 TipLocal = new Vector3(-0.232f, -0.298f, 0f);

    /// <summary>How long one right-click reeling boost lasts, in seconds.</summary>
    public const float ReelBoostDuration = 0.35f;

    private Coroutine returnRoutine;
    private float boostUntil;

    /// <summary>Actor number of the player whose fish is fighting on this hook (0 = nobody). Known on
    /// every client; the fisherman must not be able to reel while it is set.</summary>
    private int fightActor;
    /// <summary>LAN only: a snag fight is going on (LAN fights carry no actor number).</summary>
    private bool lanFight;

    /// <summary>True while a fish is fighting on this hook (escape keys or the Spacebar battle).</summary>
    public bool InFight => fightActor != 0 || lanFight;
    public int FightActor => fightActor;

    /// <summary>Seconds an empty hook waits at the rod before it is put away. A snag seen by the fish's
    /// player in the last moment of the reel still reaches the fisherman in time to start the fight.</summary>
    private const float EmptyHookHoldSeconds = 0.3f;

    /// <summary>Gap kept between the deepest cast and the sand.</summary>
    private const float AboveSand = 0.45f;

    /// <summary>World position of the hook's pointed tip.</summary>
    public Vector3 TipWorld => transform.TransformPoint(TipLocal);

    /// <summary>True while the hook is in the water and visible.</summary>
    public bool IsOut => transform.localScale != Vector3.zero;

    /// <summary>True while a fish is hanging on this hook.</summary>
    public bool HasFish => wormParent != null && wormParent.GetComponentInChildren<FishController>() != null;

    [SerializeField] private AudioSource hookBack;

    //this clips for fisherman
    [SerializeField] private AudioClip fishCatched;
    public AudioClip smallVictory;
    public FishermanController fishermanController;


    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
    }

    void Start()
    {
        if(FishermanController.Instance !=null)
        {
            fishermanController = FishermanController.Instance;
        }

        if (fishermanController != null && fishermanController.fishermanController_Mirror != null)
        {
            fishermanController.fishermanController_Mirror.hook = this;
        }

        if (GS.Instance.isLan)
        {
            transform.localScale = Vector3.zero;
        }

        if (lineRenderer == null)
            lineRenderer = gameObject.AddComponent<LineRenderer>();

        lineRenderer.positionCount = 2;
        // 1.20 fixes, item 15: a little thinner (was 0.05), still clearly visible.
        lineRenderer.startWidth = LineWidth;
        lineRenderer.endWidth = LineWidth;
        lineRenderer.useWorldSpace = true;
        
        // Setup material and color once in Start
        lineRenderer.material = new Material(Shader.Find("Sprites/Default"));
        lineRenderer.startColor = Color.white;
        lineRenderer.endColor = Color.white;
        lineRenderer.sortingOrder = 20; // Ensure the line is drawn above water and other sprites

        foreach (SpriteRenderer spriteRenderer in GetComponentsInChildren<SpriteRenderer>(true))
        {
            spriteRenderer.enabled = true;
            Color color = spriteRenderer.color;
            spriteRenderer.color = new Color(color.r, color.g, color.b, 1f);
            spriteRenderer.sortingOrder = Mathf.Max(spriteRenderer.sortingOrder, 20);
        }
    }

    void Update()
    {
        if (fishermanController == null && FishermanController.Instance != null)
        {
            fishermanController = FishermanController.Instance;
        }

        if (rodTip == null && fishermanController != null)
        {
            // Fallback for clients if RPC hasn't arrived yet
            if (transform.position.x < fishermanController.transform.position.x)
            {
                rodTip = fishermanController.leftRod; 
            }
            else
            {
                rodTip = fishermanController.rightRod;
            }
        }
       

        if (rodTip == null || lineRenderer == null || transform.localScale == Vector3.zero)
        {
            lineRenderer.enabled = false;
            return;
        }


        lineRenderer.enabled = true;

        Vector3 actualRodTipPosition = GetRodTipPosition(rodTip);
        DrawFishingLine(actualRodTipPosition, GetHookLineEndPosition());

        // 1.20 fixes, item 14: a right-click while the hook is already coming up gives a short
        // upward speed boost. Boosts never stack: clicks during an active boost do nothing.
        bool wasReturning = isReturning;
        if (Input.GetMouseButtonDown(1) && wasReturning
            && (GameManager.Instance.isFisherMan || PhotonNetwork.IsMasterClient))
        {
            TryReelBoost();
        }

        if (Input.GetMouseButtonDown(1))
        {
            if (GameManager.Instance.isFisherMan)
            {
                if (!isComming && !isReturning && !InFight && !MiniGameManager.Instance.active && !MashPhaseManager.Instance.active) // 1 = right mouse button
                {
                    LoadReturnToRod_Mirror();
                }
            }
        }

        if (PhotonNetwork.IsMasterClient )
        {
            if (Input.GetMouseButtonDown(1) && !isComming && !isReturning && !InFight && !MiniGameManager.Instance.active && !MashPhaseManager.Instance.active) // 1 = right mouse button
            {
                LoadReturnToRod();
            }
        }
    }

    public void AttachWorm()
    {
        if (wormPrefab != null && !hasWorm && wormParent != null)
        {
            if (GS.Instance.isLan)
            {
                if (hook_Mirror != null)
                {
                    hook_Mirror.CmdSpawnAndAttachWorm();
                }
            }
            else
            {
                wormInstance = PhotonNetwork.Instantiate(wormPrefab.name, wormParent.position, Quaternion.identity).gameObject;
                WormSpawner.Instance.activeWorms.Add(wormInstance);
                int wormID = wormInstance.GetComponent<PhotonView>().ViewID;
                photonView.RPC(nameof(SetupWormRPC), RpcTarget.AllBuffered, wormID);
            }
        }
    }

    [PunRPC]
    void SetupWormRPC(int wormID)
    {
        PhotonView wormView = PhotonView.Find(wormID);

        if (wormView != null)
        {
            Transform worm = wormView.transform;
            worm.SetParent(wormParent.transform, false);
            worm.localPosition = Vector3.zero;
            worm.localScale = Vector3.one * WormSpawner.WormScale;
            hasWorm = true;
        }
    }

    public void LaunchDownWithDistance(float distance, Transform _rodip)
    {
        rodTip = _rodip;

        // Snap the hook's X to the actual rod tip X so the line drops perfectly straight down
        Vector3 alignedPos = transform.position;
        alignedPos.x = GetRodTipPosition(rodTip).x;
        transform.position = alignedPos;

        // Sync which rod was used to all clients
        if (fishermanController != null && photonView != null && PhotonNetwork.IsConnected)
        {
            bool isLeft = (_rodip == fishermanController.leftRod);
            photonView.RPC(nameof(SyncRodTipRPC), RpcTarget.AllBuffered, isLeft);
        }

        // LAN: sync rod tip to all clients via Mirror so LineRenderer draws correctly
        if (GS.Instance.isLan && hook_Mirror != null)
        {
            NetworkIdentity rodIdentity = _rodip != null ? _rodip.GetComponent<NetworkIdentity>() : null;
            hook_Mirror.CmdSetRodTip(rodIdentity);
        }

        distance = Mathf.Clamp(distance, minDistance, maxDistance);
        StartCoroutine(MoveDown(distance));
    }

    [PunRPC]
    public void SyncRodTipRPC(bool isLeft)
    {
        if (FishermanController.Instance != null)
        {
            rodTip = isLeft ? FishermanController.Instance.leftRod : FishermanController.Instance.rightRod;
        }
    }
    private IEnumerator MoveDown(float distance)
    {
        Vector3 target = transform.position + Vector3.down * distance;
        if (PondWaterArea.IsAvailable)
        {
            // The deepest cast stops a little above the sandbank.
            target.y = Mathf.Max(target.y, PondWaterArea.SandTopAt(target.x) + AboveSand);
        }
        while (Vector3.Distance(transform.position, target) > 0.05f)
        {
            transform.position = Vector3.MoveTowards(transform.position, target, dropSpeed * Time.deltaTime);
            yield return null;
        }

        if (wormInstance == null)
        {
            isComming = false; // the bait is gone already; the hook can still be reeled in
            yield break;
        }

        if (GS.Instance.isLan)
        {
            GameManager.Instance.myFish.fishController_Mirror.EnableWormCollider(wormInstance.GetComponent<NetworkIdentity>());
        }
        else
        {
            PhotonView wormPV = wormInstance.GetComponent<PhotonView>();
            photonView.RPC(nameof(EnableWormColliderRPC), RpcTarget.AllBuffered, wormPV.ViewID, true);
        }

        isComming = false;
    }

    [PunRPC]
    void EnableWormColliderRPC(int wormID,bool enable)
    {
        PhotonView wormView = PhotonView.Find(wormID);
        if (wormView != null)
        {
            PolygonCollider2D col = wormView.GetComponent<PolygonCollider2D>();
            if (col != null)
                col.enabled = enable;
        }
    }

    public void CallRpcToReturnRod()
    {
        photonView.RPC(nameof(LoadReturnToRod), RpcTarget.MasterClient);
    }

    /// <summary>The fight is over (or junk was hung on the hook): the hook comes up.</summary>
    [PunRPC]
    public void LoadReturnToRod()
    {
        fightActor = 0;
        if (!GS.Instance.isLan && PhotonNetwork.InRoom)
        {
            photonView.RPC(nameof(EndFightRPC), RpcTarget.Others);
        }
        StartReturn();
    }

    [PunRPC]
    private void EndFightRPC()
    {
        fightActor = 0;
    }

    /// <summary>
    /// A fish bit or was snagged. Sent to everyone; the first fish the master hears from keeps the
    /// hook, and a second fish on the same hook is let go again.
    /// </summary>
    [PunRPC]
    public void BeginFightRPC(int actor, bool snagged, Vector3 snaggedTipAt)
    {
        if (fightActor != 0 && fightActor != actor)
        {
            if (PhotonNetwork.IsMasterClient)
            {
                Player late = PhotonNetwork.CurrentRoom.GetPlayer(actor);
                if (late != null) photonView.RPC(nameof(FightRejectedRPC), late, fightActor);
            }
            return;
        }

        fightActor = actor;
        if (PhotonNetwork.IsMasterClient)
        {
            StopReelingForSnag(snagged ? snaggedTipAt : (Vector3?)null);
        }
    }

    [PunRPC]
    private void FightRejectedRPC(int actorOnHook)
    {
        fightActor = actorOnHook;
        FishController fish = GameManager.Instance != null ? GameManager.Instance.myFish : null;
        if (fish != null) fish.ReleaseFromHook("another fish is already on this hook");
    }

    /// <summary>The player fighting on this hook left: nobody would ever end the fight.</summary>
    public override void OnPlayerLeftRoom(Player otherPlayer)
    {
        if (!PhotonNetwork.IsMasterClient || otherPlayer == null || fightActor != otherPlayer.ActorNumber)
        {
            return;
        }

        Debug.Log("[Hook] The player on the hook left - reeling in.");
        if (MashPhaseManager.Instance != null && MashPhaseManager.Instance.active)
        {
            MashPhaseManager.Instance.EndForLeaver();
        }
        if (fishermanController != null) fishermanController.OnFightAnimation(false);
        LoadReturnToRod();
    }

    public void LoadReturnToRod_Mirror()
    {
        StartReturn();
    }

    private void StartReturn()
    {
        lanFight = false;
        if (isReturning)
        {
            return;
        }
        returnRoutine = StartCoroutine(ReturnToRod());
    }

    /// <summary>Starts a boost unless one is already running (they never stack or extend).</summary>
    public void TryReelBoost()
    {
        if (!isReturning || Time.time < boostUntil)
        {
            return;
        }
        boostUntil = Time.time + ReelBoostDuration;
    }

    /// <summary>Upward reeling speed right now: Debug Mode's base speed, plus the boost if active.</summary>
    private float CurrentReelSpeed()
    {
        ScoreSystemSettings settings = GS.Instance != null ? GS.Instance.scoreSystemSettings : null;
        float baseSpeed = settings != null ? settings.GetBaseReelSpeed() : ScoreSystemSettings.DefaultBaseReelSpeed;
        float boost = settings != null ? settings.GetReelBoost() : ScoreSystemSettings.DefaultReelBoost;
        return baseSpeed + (Time.time < boostUntil ? boost : 0f);
    }

    /// <summary>
    /// 1.20 fixes, item 13: a fish was snagged by the rising hook. The hook stops where it is and
    /// the fight starts, exactly as if the fish had bitten.
    /// </summary>
    /// <param name="snaggedTipAt">Where the fish's side saw the point touch it. The reel keeps
    /// running until this message arrives, so the hook is pulled back to that spot: otherwise it
    /// stops a little above the fish it snagged.</param>
    public void StopReelingForSnag(Vector3? snaggedTipAt = null)
    {
        if (GS.Instance.isLan) lanFight = true;
        if (!isReturning)
        {
            return;
        }

        if (returnRoutine != null)
        {
            StopCoroutine(returnRoutine);
            returnRoutine = null;
        }
        isReturning = false;
        boostUntil = 0f;
        if (hookBack != null) hookBack.Stop();
        if (snaggedTipAt.HasValue)
        {
            transform.position += snaggedTipAt.Value - TipWorld;
        }

        if (fishermanController != null)
        {
            fishermanController.OnFishGoatAnimation(false);
            fishermanController.OnCryingAnimation(false);
            fishermanController.OnFightAnimation(true);
        }
        Debug.Log("[Hook] Snagged a fish - reeling stopped for the fight.");
    }

    private IEnumerator ReturnToRod()
    {
        if (!isReturning && PhotonNetwork.IsMasterClient || !isReturning && GameManager.Instance.isFisherMan)
        {
            GS.Instance.SetSFXVolume(hookBack);
            AudioManager.PlaySource(hookBack);
            isReturning = true;
            Vector3 target = GetRodTipPosition(rodTip);

            // Detach worm from hook so it stays in scene
                    hasWorm = false;
            if (wormInstance != null)
            {
                if (GS.Instance.isLan)
                {
                    GameManager.Instance.myFish.fishController_Mirror.DropWorm(wormInstance.GetComponent<NetworkIdentity>());
                }
                else
                {
                    PhotonView wormPV = wormInstance.GetComponent<PhotonView>();
                    photonView.RPC(nameof(DropWormRpc), RpcTarget.AllBuffered, wormPV.ViewID);
                    wormInstance.transform.parent = null; // worm ko hook se alag kar do
                    wormInstance = null; // reference clear
                }
            }

            if (wormParent.GetComponentInChildren<JunkManager>() != null)
            {
                fishermanController.OnCryingAnimation(true);
            }
            else
            {
                fishermanController.OnFishGoatAnimation(true);
            }

            FishController[] fishes = GetComponentsInChildren<FishController>();

            while (Vector3.Distance(transform.position, target) > 0.05f)
            {
               
                transform.position = Vector3.MoveTowards(transform.position, target, CurrentReelSpeed() * Time.deltaTime);
                yield return null;
            }

            if (!GS.Instance.isLan && wormParent.childCount == 0)
            {
                yield return new WaitForSeconds(EmptyHookHoldSeconds); // a late snag stops this coroutine
            }

            fishermanController.OnFishGoatAnimation(false);
            fishermanController.OnCryingAnimation(false);
            fishermanController.OnFightAnimation(false);

            // Ensure fisherman is fully visible after hook returns (fixes only-hook-visible bug)
            SpriteRenderer[] fishermanRenderers = fishermanController.GetComponentsInChildren<SpriteRenderer>(true);
            for (int i = 0; i < fishermanRenderers.Length; i++)
            {
                SpriteRenderer sr = fishermanRenderers[i];
                if (sr != null)
                {
                    sr.enabled = true;
                    Color c = sr.color;
                    sr.color = new Color(c.r, c.g, c.b, 1f);
                }
            }

            if (wormParent.childCount != 0)
            {
                fishermanController.PlaySFX(fishCatched);
                if (wormParent.GetChild(0).GetComponent<FishController>())
                {
                    fishermanController.PlaySFX(smallVictory);
                }
            }
         
            isReturning = false;
            returnRoutine = null;

            transform.localScale = Vector3.zero;
            fishermanController.isCanMove = true;
            fishermanController.isCanCast = true;


            fishermanController.OnReeling();
            if (GameManager.Instance.isFisherMan)
            {
                fishermanController.ClearHookReference(this.gameObject);
                fishermanController.CheckWorms();
            }

            foreach (FishController f in fishes)
            {
                f.transform.localScale = Vector3.zero;
            }

            if(GS.Instance.isLan)
            {
                if (GameManager.Instance.myFish.isFisherMan)
                {
                    if (wormParent.childCount > 0)   
                    {
                        Transform child = wormParent.GetChild(0);
                        string tag = child.tag;

                        Debug.Log("wormParent.GetChild(0).tag = " + tag);

                        if (tag == "Fish")
                        {
                            GameManager.Instance.myFish.fishController_Mirror
                                .DisableFish_Mirror(child.GetComponent<NetworkIdentity>());
                        }
                        else if (tag == "Junk")
                        {
                            GameManager.Instance.myFish.fishController_Mirror
                                .Destroy_Mirror(child.gameObject);
                        }
                    }
                    else
                    {
                        Debug.Log("wormParent EMPTY hai — koi child nahi!");
                    }
                }
            }
            else
            {
                PhotonNetwork.Destroy(gameObject);
            }
        }
    }

    [PunRPC]
    void DropWormRpc(int wormID)
    {
        PhotonView wormView = PhotonView.Find(wormID);
        if (wormView != null)
        {
            Transform col = wormView.GetComponent<Transform>();
            col.tag = "Worm";

            if (col != null)
                col.parent = null; 
        }
    }

    // ✅ Updated to avoid obsolete warning
    void OnDestroy()
    {
        if (!gameObject.scene.isLoaded || GameManager.Instance == null)
        {
            return; // the scene is going away: nothing was caught and nothing was used up
        }

        if (PhotonNetwork.IsMasterClient)
        {
            // Use the cached reference (set in Awake/Update) and fall back to the singleton.
            // Avoids a scene-wide search, and is deterministic where FindFirstObjectByType was not.
            FishermanController fc = fishermanController != null
                ? fishermanController
                : FishermanController.Instance;
            if (fc != null)
            {
                fc.ClearHookReference(this.gameObject);
                fc.CheckWorms();
            }
        }
        else
        {
            FishController myFish = GameManager.Instance.myFish;
            if (myFish != null)
            {
                myFish.OnHookGone(this);
            }
        }
    }

    public void TryToSetJunkRod(Vector3 curruntRod)
    {
        Debug.Log("TryToSetJunkRod called");
        transform.position = curruntRod;
        transform.localScale = Vector3.one;
        NetworkIdentity hookIDidentity = GetComponent<NetworkIdentity>();
        AttachWorm();
    }
    
    private SpriteRenderer rodsLayer;

    private Vector3 GetRodTipPosition(Transform rod)
    {
        if (rod == null) return Vector3.zero;

        // The v2 rig draws the rod in use on its FM_Rods layer, frame by frame. Start the line at
        // that frame's measured tip so it stays on the tip through every animation; fall back to the
        // old fixed offsets only when this rod isn't the one drawn (e.g. a second hook still out).
        if (fishermanController != null)
        {
            if (rodsLayer == null)
            {
                Transform layer = fishermanController.transform.Find("FM_Rods");
                rodsLayer = layer != null ? layer.GetComponent<SpriteRenderer>() : null;
            }

            if (FishermanRodTips.TryGetWorldTip(rodsLayer, rod == fishermanController.leftRod, out Vector3 drawnTip))
            {
                return drawnTip;
            }
        }

        Vector3 tipPos = rod.position;

        if (fishermanController != null)
        {
            bool isFisherman = false;
            if (GameManager.Instance != null) isFisherman = GameManager.Instance.isFisherMan;
            
            if (rod == fishermanController.rightRod)
            {
                float hOffset = isFisherman ? horizontalOffset : rightRodHorizontalOffsetFish;
                tipPos.x += hOffset;
            }
            else if (rod == fishermanController.leftRod)
            {
                float hOffset = isFisherman ? -horizontalOffset : -leftRodHorizontalOffsetFish;
                float vOffset = isFisherman ? leftRodVerticalOffsetFisherman : leftRodVerticalOffset;
                tipPos.x += hOffset;
                tipPos.y += vOffset;
            }
        }

        return tipPos;
    }

    private Vector3 GetHookLineEndPosition()
    {
        // The hook sprite's pivot is its eye, where the line ties on. (It used to end 0.15 above
        // it, leaving a visible gap between the line and the hook.)
        return transform.position;
    }

    private void DrawFishingLine(Vector3 rodLineStart, Vector3 hookPosition)
    {
        lineRenderer.positionCount = 2;
        lineRenderer.SetPosition(0, rodLineStart);
        lineRenderer.SetPosition(1, hookPosition);
    }

}

}