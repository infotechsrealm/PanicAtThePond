using Mirror;
using Photon.Pun;
using Steamworks;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

using PanicAtThePond.Managers;
using PanicAtThePond.Gameplay;
using PanicAtThePond.UI;
using PanicAtThePond.Shop;
using PanicAtThePond.Data;
using PanicAtThePond.Utilities;

namespace PanicAtThePond.Controllers
{
public class FishController : MonoBehaviourPunCallbacks, IPunInstantiateMagicCallback
{
    public static FishController Instance;  
    private const string FishermanWinGameOverMessage = "Fisherman Win!";


    public FishController_Mirror fishController_Mirror;

    public FishermanController fishermanController;

    [SerializeField]
    internal InputActionReference inputAction;
  
    [Header("Fish Stats")]
    public int hunger = 100;
    public float speed = 5f;

    [SerializeField] private Vector2 minBounds = new Vector2(-8f, -4f);
    public Vector2 maxBounds = new Vector2(8f, 4f);

    [SerializeField] private float floatSpeed = 2f;
    public Transform junkHolder;
    [SerializeField] private int myPlayerID;

    public AudioSource 
           audioSource,
           audioSourceForFishMove;

    [SerializeField] private AudioClip fishEatWarmSound;
    public AudioClip fishCameToSurfaceSound;

    public Animator animator;

    internal float originalScaleX;
    internal float originalScaleY;
    internal float originalScaleZ;
    public bool canMove = true;
    internal bool catchadeFish = false;
    internal GameObject carriedJunk;

    [Header("Floating on Death")]
    public bool isDead = false;
   internal bool isFisherMan= false;
    private Rigidbody2D rb;
    private SpriteRenderer bodyRenderer;
    private BodyExtents bodyExtents;

    [SerializeField] private NetworkIdentity mirrorIdentity;

    public GameObject bubble_Junk,bubblle_Fish;

    internal GameObject bubbleanim;
    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        RefreshOriginalScaleFromTransform();
        rb = GetComponent<Rigidbody2D>();
        bodyRenderer = GetComponent<SpriteRenderer>();
    }

    public void RefreshOriginalScaleFromTransform()
    {
        originalScaleX = transform.localScale.x;
        originalScaleY = transform.localScale.y;
        originalScaleZ = transform.localScale.z;
    }
    void Start()
    {
        int selectedFishSpecies = LocalPlayManager.GetSelectedFishIndex();
        bool isLocalFish = GS.Instance.isLan
            ? mirrorIdentity != null && mirrorIdentity.isLocalPlayer
            : photonView.IsMine;

        if (isLocalFish)
        {
            CosmeticRuntimeApplier.ApplyFishSpeciesByIndex(gameObject, selectedFishSpecies);
        }

        ApplyConfiguredFishSpeed();

        // BG_2 map (possibleBGSprites[0]) has a lower waterline than the other maps, so cap the
        // fish's vertical ceiling at -0.4 (prefab default is 0) to keep them below the surface.
        // Only this background gets the override; every other map keeps its serialized maxBounds.
        if (GameManager.Instance != null && GameManager.Instance.isBG2Active)
        {
            maxBounds = new Vector2(maxBounds.x, -0.4f);
        }

        if (GS.Instance.isLan)
        {
            if (mirrorIdentity != null && mirrorIdentity.isLocalPlayer)
            {
                fishController_Mirror.SetVissiblity_Mirror();
                GameManager.Instance.myFish = this;
                fishController_Mirror.CallAddScore_Mirror(GS.Instance.nickName, 0);
            }
        }
        else
        {
            if (photonView.IsMine)
            {
                string myHat = CosmeticRuntimeApplier.GetSelectedFishHatName();
                CosmeticRuntimeApplier.ApplyFishHatByName(gameObject, myHat);
                photonView.RPC(nameof(RpcSetFishHat), RpcTarget.AllBuffered, myHat);

                GameManager.Instance.myFish = this;
                GameManager.Instance.AddPlayerScore(PhotonNetwork.LocalPlayer.NickName, 0);
            }
        }
        GameManager.Instance.allFishes.Add(this);
    }

    [PunRPC]
    public void RpcSetFishHat(string hatName)
    {
        CosmeticRuntimeApplier.ApplyFishHatByName(gameObject, hatName);
    }

    public void OnPhotonInstantiate(PhotonMessageInfo info)
    {
        object[] data = info.photonView != null ? info.photonView.InstantiationData : null;
        if (data == null || data.Length == 0)
        {
            return;
        }

        string hatName = data[0] as string;
        if (data.Length > 1 && data[1] is int speciesIndex)
        {
            CosmeticRuntimeApplier.ApplyFishSpeciesByIndex(gameObject, speciesIndex);
        }

        CosmeticRuntimeApplier.ApplyFishHatByName(gameObject, hatName);
    }

    private void ApplyConfiguredFishSpeed()
    {
        if (GS.Instance == null || GS.Instance.scoreSystemSettings == null)
        {
            return;
        }

        if (CosmeticRuntimeApplier.IsTroutFish(gameObject))
        {
            speed = GS.Instance.scoreSystemSettings.GetTroutSpeed();
        }
        else if (CosmeticRuntimeApplier.IsBassFish(gameObject))
        {
            speed = GS.Instance.scoreSystemSettings.GetBassSpeed();
        }
    }

    public void SetVissiblity_Mirror()
    {
        GS gsObj = GS.Instance;
        if (gsObj.IsMirrorMasterClient)
        {
            photonView.RPC(nameof(SetVisibility), RpcTarget.All, gsObj.ReflectiveWater, gsObj.DeepWaters, gsObj.MurkyWaters, gsObj.ClearWaters);
        }
    }

    [PunRPC]
    public void SetVisibility(bool reflectiveWater, bool deepWaters, bool murkyWaters, bool clearWaters)
    {
        GS gsObj = GS.Instance;

        gsObj.ClearWaters = clearWaters;
        gsObj.MurkyWaters = murkyWaters;
        gsObj.DeepWaters = deepWaters;
        gsObj.ReflectiveWater = reflectiveWater;

        Debug.Log($"[GS] Visibility updated: All={reflectiveWater}, Deep={deepWaters}, Murky={murkyWaters}, Clear={clearWaters}");
    }

    void FixedUpdate()
    {
        if(isFisherMan)
        {
            return;
        }

        if (GS.Instance.isLan)
        {
            if (!mirrorIdentity.isLocalPlayer)
            {
                return;
            }
        }
        else
        {
            if (!photonView.IsMine)
            {
                return;
            }
        }
        

        if (!canMove)
        {
            rb.linearVelocity = Vector2.zero;
            if (audioSourceForFishMove != null && audioSourceForFishMove.isPlaying)
            {
                audioSourceForFishMove.Pause();
            }
            return;
        }


        if (CheckSnagged())
        {
            return;
        }

        Vector2 move;
        if (GS.Instance.isLan)
        {
            if(mirrorIdentity.isLocalPlayer)
            {
                // move = inputAction.action.ReadValue<Vector2>();
                float horizontal = Input.GetAxis("Horizontal");
                float vertical = Input.GetAxis("Vertical");

                 move = new Vector2(horizontal, vertical);
            }
            else
            {
                return;
            }
        }
        else
        {
          //   move = inputAction.action.ReadValue<Vector2>();

            float horizontal = Input.GetAxis("Horizontal");
            float vertical = Input.GetAxis("Vertical");

            move = new Vector2(horizontal, vertical);
        }

        float moveX = move.x;
        float moveY = move.y;

        if (moveX != 0 || moveY != 0)
        {
            if (!animator.GetBool("isMove"))
            {
                animator.SetBool("isMove", true);
            }
        }
        else
        {
            if (animator.GetBool("isMove"))
            {
                animator.SetBool("isMove", false);
            }
        }

        // 1.20 fixes, item 12: straight up or down (W or S with no A/D) is much slower than
        // swimming diagonally or sideways. The speed is Debug Mode's "Vertical Swim Speed".
        bool verticalOnly = Input.GetAxisRaw("Horizontal") == 0f && Input.GetAxisRaw("Vertical") != 0f;
        if (verticalOnly)
        {
            float verticalSpeed = GS.Instance != null && GS.Instance.scoreSystemSettings != null
                ? GS.Instance.scoreSystemSettings.GetVerticalSwimSpeed()
                : ScoreSystemSettings.DefaultVerticalSwimSpeed;
            rb.linearVelocity = new Vector2(moveX * speed, moveY * Mathf.Min(verticalSpeed, speed));
        }
        else
        {
            rb.linearVelocity = new Vector2(moveX, moveY) * speed;
        }

        // Flip fish based on direction
        if (moveX < 0)
            transform.localScale = new Vector3(originalScaleX, originalScaleY, originalScaleZ);
        else if (moveX > 0)
            transform.localScale = new Vector3(-originalScaleX, originalScaleY, originalScaleZ);

        // Clamp position: on the pond map, the whole visible water (surface to sand, screen edge
        // to screen edge); elsewhere the serialized box.
        Vector3 clampedPos = transform.position;
        bodyExtents.Update(bodyRenderer);
        if (!PondWaterArea.TryClamp(ref clampedPos, bodyExtents.HalfWidth, bodyExtents.Above, bodyExtents.Below))
        {
            clampedPos.x = Mathf.Clamp(clampedPos.x, minBounds.x, maxBounds.x);
            clampedPos.y = Mathf.Clamp(clampedPos.y, minBounds.y, maxBounds.y);
        }
        transform.position = clampedPos;

        UpdateSwimSound();

        // Check hunger
        if (!isDead && HungerSystem.Instance != null && HungerSystem.Instance.hungerBar.value <= 0)
        {
            StartCoroutine(FloatToSurface());
        }

    }

    private bool IsMine => GS.Instance != null && (GS.Instance.isLan
        ? mirrorIdentity != null && mirrorIdentity.isLocalPlayer
        : photonView.IsMine);

    private void Update()
    {
        // Read in Update: a key press can fall between two physics steps and be missed there.
        // Not during a fight - Space is the battle key then - and not in the pause menu.
        if (carriedJunk == null || isFisherMan || isDead || !canMove || !IsMine || FightInProgress)
        {
            return;
        }

        if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Q))
        {
            DropCarriedJunk();
        }
    }

    /// <summary>Lets go of the trash in this fish's mouth; it sinks back to the bottom.</summary>
    public void DropCarriedJunk()
    {
        if (carriedJunk == null)
        {
            return;
        }

        if (GS.Instance.isLan)
        {
            fishController_Mirror.TryLeaveJunk(carriedJunk.GetComponent<NetworkIdentity>());
        }
        else
        {
            photonView.RPC(nameof(LeaveJunk), RpcTarget.AllBuffered, carriedJunk.GetComponent<PhotonView>().ViewID);
            PhotonNetwork.SendAllOutgoingCommands();
        }
        carriedJunk = null;
    }

    // ---------- snagging (1.20 fixes, item 13) ----------

    private Hook[] snagHooks = new Hook[0];
    private float nextSnagHookScan;
    private readonly System.Collections.Generic.Dictionary<Hook, Vector3> lastHookTips = new System.Collections.Generic.Dictionary<Hook, Vector3>();

    /// <summary>Upward speed (units/s) a hook's tip needs before it can snag.</summary>
    private const float SnagMinRiseSpeed = 0.5f;

    /// <summary>
    /// Owner side: the pointed tip of a hook that is being reeled UP touched any part of this
    /// fish's body (tail included). A still or sinking hook never snags; a fish swimming into a
    /// still hook is not snagged. The fish then goes into the usual hooked fight and escape
    /// minigame, with Debug Mode's "Snagging Escape Timer" instead of the normal timer.
    /// </summary>
    // Client, Dec 21 (items 9, 11): the hook this fish last fought is ignored until it has left the
    // water - after an escape it reels up straight through the fish and snagged it again and again.
    private Hook foughtHook;
    private float snagImmuneUntil;
    private readonly System.Collections.Generic.Dictionary<Hook, float> hookRise = new System.Collections.Generic.Dictionary<Hook, float>();

    /// <summary>True when this hook's point has been moving up (being reeled) in the last frames.</summary>
    private bool IsHookRising(Hook hook)
    {
        return hook != null && hookRise.TryGetValue(hook, out float rise) && rise >= SnagMinRiseSpeed;
    }

    /// <summary>The rising hook nearest to a point, or null (for a worm that was just let go).</summary>
    private Hook RisingHookNear(Vector3 point, float within)
    {
        Hook best = null;
        float bestDistance = within;
        foreach (Hook hook in snagHooks)
        {
            if (hook == null || !IsHookRising(hook)) continue;
            float d = Vector2.Distance(hook.TipWorld, point);
            if (d < bestDistance) { bestDistance = d; best = hook; }
        }
        return best;
    }

    /// <summary>The hook this fish is fighting on (or the last one).</summary>
    private Hook FightHook => foughtHook != null ? foughtHook : Hook.Instance;

    /// <summary>True once this fish was caught and hung on the hook.</summary>
    private bool onHook;

    /// <summary>
    /// Ends a fight that cannot go on (the hook is gone, or another fish has it) and lets this fish
    /// swim again. Nobody wins or loses anything.
    /// </summary>
    public void ReleaseFromHook(string reason)
    {
        if (isDead || onHook)
        {
            return;
        }

        Debug.Log($"[Hook] Fish released: {reason}.");
        catchadeFish = false;
        canMove = true;
        animator.SetBool("isFight", false);
        if (MiniGameManager.Instance != null) MiniGameManager.Instance.Cancel();
        if (MashPhaseManager.Instance != null) MashPhaseManager.Instance.Cancel();
        if (HungerSystem.Instance != null) HungerSystem.Instance.canDecrease = true;
        OnFightEnded();
    }

    /// <summary>
    /// A hook was removed. Only a fish that was actually caught and hung on it goes with it. A fish
    /// that is still fighting used to be removed here too: a trout snagged near the surface
    /// disappeared together with the hook (client, 1.21).
    /// </summary>
    public void OnHookGone(Hook hook)
    {
        if (!catchadeFish || !ReferenceEquals(hook, foughtHook))
        {
            return;
        }

        if (onHook)
        {
            DestroyCatchFish();
        }
        else
        {
            ReleaseFromHook("the hook left the water");
        }
    }

    /// <summary>Reel the hook in after the fight. Safe when the hook is already gone.</summary>
    public void SendHookBack()
    {
        Hook hook = FightHook;
        if (hook != null) hook.CallRpcToReturnRod();
    }

    /// <summary>Called when a fight ends (escaped or not): no new snag for a moment.</summary>
    public void OnFightEnded()
    {
        snagImmuneUntil = Time.time + 2f;
    }

    private bool FightInProgress =>
        catchadeFish
        || (MiniGameManager.Instance != null && MiniGameManager.Instance.active)
        || (MashPhaseManager.Instance != null && MashPhaseManager.Instance.active);

    private bool CheckSnagged()
    {
        if (foughtHook != null && !foughtHook.IsOut)
        {
            foughtHook = null; // that hook is out of the water: it can snag us again on its next cast
        }

        if (isFisherMan || isDead || catchadeFish || FishermanController.Instance == null
            || (MiniGameManager.Instance != null && MiniGameManager.Instance.active)
            || (MashPhaseManager.Instance != null && MashPhaseManager.Instance.active))
        {
            lastHookTips.Clear();
            return false;
        }

        if (Time.time >= nextSnagHookScan)
        {
            snagHooks = FindObjectsByType<Hook>(FindObjectsSortMode.None);
            nextSnagHookScan = Time.time + 0.25f;
        }

        foreach (Hook hook in snagHooks)
        {
            if (hook == null || !hook.IsOut || hook.HasFish || hook.InFight)
            {
                if (hook != null) lastHookTips.Remove(hook);
                continue;
            }

            Vector3 tip = hook.TipWorld;
            bool had = lastHookTips.TryGetValue(hook, out Vector3 previousTip);
            lastHookTips[hook] = tip;
            if (!had)
            {
                continue;
            }

            float rise = (tip.y - previousTip.y) / Mathf.Max(Time.fixedDeltaTime, 0.0001f);
            hookRise[hook] = rise;
            if (rise < SnagMinRiseSpeed || hook == foughtHook || Time.time < snagImmuneUntil || !BodyContains(tip))
            {
                continue;
            }

            Snag(hook);
            return true;
        }
        return false;
    }

    /// <summary>True when the world point is on this fish's drawn body (an opaque pixel of the
    /// current frame). Falls back to the frame's opaque box if the sheet is not readable.</summary>
    private bool BodyContains(Vector3 worldPoint)
    {
        SpriteRenderer body = bodyRenderer != null ? bodyRenderer : GetComponent<SpriteRenderer>();
        Sprite sprite = body != null ? body.sprite : null;
        if (sprite == null)
        {
            return false;
        }

        Vector3 local = body.transform.InverseTransformPoint(worldPoint);
        float px = local.x * sprite.pixelsPerUnit + sprite.pivot.x - sprite.textureRectOffset.x;
        float py = local.y * sprite.pixelsPerUnit + sprite.pivot.y - sprite.textureRectOffset.y;
        Rect r = sprite.textureRect;
        if (px < 0f || py < 0f || px >= r.width || py >= r.height)
        {
            return false;
        }

        Texture2D texture = sprite.texture;
        if (texture != null && texture.isReadable)
        {
            return texture.GetPixel((int)(r.x + px), (int)(r.y + py)).a > 0.3f;
        }
        return true;
    }

    private void Snag(Hook hook)
    {
        if (FightInProgress)
        {
            return;
        }

        Debug.Log("[Snag] Snagged by the rising hook.");
        foughtHook = hook;
        catchadeFish = true;
        canMove = false;
        rb.linearVelocity = Vector2.zero;
        animator.SetBool("isFight", true);
        animator.SetBool("isMove", false);
        if (audioSourceForFishMove != null && audioSourceForFishMove.isPlaying)
        {
            audioSourceForFishMove.Pause();
        }

        if (GS.Instance.isLan)
        {
            fishController_Mirror.SnagStopHook();
        }
        else
        {
            hook.photonView.RPC(nameof(Hook.BeginFightRPC), RpcTarget.All, PhotonNetwork.LocalPlayer.ActorNumber, true, hook.TipWorld);
            PhotonNetwork.SendAllOutgoingCommands();
        }

        if (FishermanController.Instance != null)
        {
            FishermanController.Instance.OnFightAnimation(true);
        }

        float snagSeconds = GS.Instance != null && GS.Instance.scoreSystemSettings != null
            ? GS.Instance.scoreSystemSettings.GetSnagEscapeTimer()
            : ScoreSystemSettings.DefaultSnagEscapeTimer;
        MiniGameManager.Instance.StartMiniGame(snagSeconds);
    }

    // ---------- drawing order by size (client, Dec 21, item 5) ----------

    /// <summary>Body sorting order per species: the bigger fish (bass) draws in front of the trout.
    /// Hats and other parts keep their offset from the body. Junk is 0, the fisherman's water
    /// overlay 10, so both species stay between them.</summary>
    public const int TroutSortingOrder = 1;
    public const int BassSortingOrder = 4; // hat at 6: above a trout AND its hat (3)

    private void LateUpdate()
    {
        SpriteRenderer body = bodyRenderer != null ? bodyRenderer : GetComponent<SpriteRenderer>();
        if (body == null)
        {
            return;
        }

        int wanted = CosmeticRuntimeApplier.IsTroutFish(gameObject) ? TroutSortingOrder : BassSortingOrder;
        int delta = wanted - body.sortingOrder;
        if (delta == 0)
        {
            return;
        }

        foreach (SpriteRenderer r in GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (r.GetComponentInParent<JunkManager>() != null) continue; // carried junk keeps its own order
            r.sortingOrder += delta;
        }
    }

    /// <summary>Swim sound loudness relative to the SFX volume setting.</summary>
    public const float SwimSoundVolume = 0.3f;

    private Vector3 lastSwimSoundPosition;
    private bool hasSwimSoundPosition;

    /// <summary>
    /// 1.20 fixes, item 24: the swim sound follows real movement, not key presses. It starts when
    /// the fish actually moves, pauses the moment it stops (including pushing against the edge of
    /// the water, where the keys are held but the fish goes nowhere), resumes from where it paused,
    /// and loops seamlessly.
    /// </summary>
    private void UpdateSwimSound()
    {
        if (audioSourceForFishMove == null)
        {
            return;
        }

        Vector3 position = transform.position;
        float moved = hasSwimSoundPosition ? (position - lastSwimSoundPosition).magnitude : 0f;
        lastSwimSoundPosition = position;
        hasSwimSoundPosition = true;

        bool moving = canMove && !isDead && moved / Mathf.Max(Time.fixedDeltaTime, 0.0001f) > 0.25f;
        audioSourceForFishMove.loop = true;

        if (moving)
        {
            if (!audioSourceForFishMove.isPlaying)
            {
                // Client, Dec 21 (item 14): "make sure it's fairly quiet" - a third of the SFX volume.
                audioSourceForFishMove.volume = PlayerPrefs.GetFloat("SFXVolume", 1f) * SwimSoundVolume;
                if (audioSourceForFishMove.time > 0f)
                {
                    audioSourceForFishMove.UnPause();
                }
                else
                {
                    AudioManager.PlaySource(audioSourceForFishMove);
                }
            }
        }
        else if (audioSourceForFishMove.isPlaying)
        {
            audioSourceForFishMove.Pause();
        }
    }

    private IEnumerator FloatToSurface()
    {
        

        animator.SetBool("isFight", false);
        animator.SetBool("isDead", true);

        canMove = false;
        isDead = true;
        ApplyHungerDeathVisibleState();

        if (GS.Instance.isLan)
        {
            fishController_Mirror.SetDeadFish_Mirror(GetComponent<NetworkIdentity>());
        }
        else
        {
            photonView.RPC(nameof(ApplyHungerDeathVisibleStateRPC), RpcTarget.AllBuffered);
            GameManager.Instance.CallLessPlayerCountRPC();
            MatchSession.MarkMeOutThisRound(); // rejoining this round would not bring the fish back
        }


        rb.linearVelocity = Vector2.zero;
        transform.GetComponent<PolygonCollider2D>().enabled = false;

        if (carriedJunk != null)
        {
            int viewId = GS.Instance.isLan ? 0 : carriedJunk.GetComponent<PhotonView>().ViewID;
            if (GS.Instance.isLan)
            {
                fishController_Mirror.TryLeaveJunk(carriedJunk.GetComponent<NetworkIdentity>());
                carriedJunk = null;
            }
            else
            {
                photonView.RPC(nameof(LeaveJunk), RpcTarget.AllBuffered, viewId);
            }
        }

        float targetY = maxBounds.y; // Surface
        if (PondWaterArea.TryGetFrame(out _, out _, out float pondSurface))
        {
            bodyExtents.Update(bodyRenderer);
            targetY = pondSurface - bodyExtents.Above;
        }
        HungerSystem.Instance.canDecrease = false;

        while (transform.position.y < targetY)
        {
            transform.position += Vector3.up * floatSpeed * Time.deltaTime;
            yield return null;
        }

        PlaySFX(fishCameToSurfaceSound);

        transform.position = new Vector3(transform.position.x, targetY, transform.position.z);

        if (GameManager.Instance != null && GameManager.Instance.gameOverText != null)
        {
            if (!IsFishermanRoundActive())
            {
                // Golden fish scene: one starved fish does not end the round, the others play on.
                // Only when every fish has starved is it "All of You Starved!" (client, 1.21).
                GameManager.Instance.ReportStarvedInGoldenRound();
                yield break;
            }

            string gameOverMessage = FishermanWinGameOverMessage;

            if (gameOverMessage == FishermanWinGameOverMessage)
            {
                GameManager.Instance.CallFishermanWinAnimationRPC();
            }

            GameManager.Instance.CallShowGameOverRPC(gameOverMessage);
        }

    }

    private static bool IsFishermanRoundActive()
    {
        GameManager gameManager = GameManager.Instance;
        return gameManager != null
            && (gameManager.fisherManIsSpawned || gameManager.isFisherMan);
    }

    [PunRPC]
    public void ApplyHungerDeathVisibleStateRPC()
    {
        ApplyHungerDeathVisibleState();
    }

    public void ApplyHungerDeathVisibleState()
    {
        isDead = true;
        canMove = false;

        if (animator != null)
        {
            animator.SetBool("isFight", false);
            animator.SetBool("isMove", false);
            animator.SetBool("isDead", true);
        }

        PolygonCollider2D fishCollider = GetComponent<PolygonCollider2D>();
        if (fishCollider != null)
        {
            fishCollider.enabled = false;
        }

        ForceDeadFishVisible();
    }

    public void ForceDeadFishVisible()
    {
        transform.localScale = new Vector3(
            Mathf.Approximately(originalScaleX, 0f) ? 1f : originalScaleX,
            Mathf.Approximately(originalScaleY, 0f) ? 1f : originalScaleY,
            Mathf.Approximately(originalScaleZ, 0f) ? 1f : originalScaleZ);

        foreach (SpriteRenderer spriteRenderer in GetComponentsInChildren<SpriteRenderer>(true))
        {
            spriteRenderer.enabled = true;
            Color color = spriteRenderer.color;
            spriteRenderer.color = new Color(color.r, color.g, color.b, 1f);
            spriteRenderer.sortingLayerID = 0;
            spriteRenderer.sortingOrder = Mathf.Max(spriteRenderer.sortingOrder, 1000);
        }
    }

    //when Fish is Die and User press space key.
    [PunRPC]
    public void LeaveJunk(int junkId)
    {
        carriedJunk = null;
        PhotonView junkView = PhotonView.Find(junkId);
        if (junkView == null) return;
        GameManager.Instance?.ReleasePickup(junkId);
        junkView.GetComponent<JunkManager>().LeaveByFish();
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (photonView.IsMine || mirrorIdentity.isLocalPlayer)
        {
            if (audioSourceForFishMove.isPlaying)
            {
                GS.Instance.SetSFXVolume(audioSourceForFishMove);
                audioSourceForFishMove.Pause();
            }

            if (other.CompareTag("HookWorm"))
            {
                // Only one fight at a time (the minigame used to start twice).
                if (FightInProgress)
                {
                    return;
                }

                // A rising hook is a snag, never a bite: the fish did not go and eat the bait.
                Hook bitHook = other.GetComponentInParent<Hook>();
                Hook rising = bitHook != null && IsHookRising(bitHook) ? bitHook : RisingHookNear(other.transform.position, 1.2f);
                if (rising != null)
                {
                    if (rising != foughtHook && !rising.InFight && Time.time >= snagImmuneUntil) Snag(rising);
                    return;
                }
                if (bitHook != null && (bitHook == foughtHook || Time.time < snagImmuneUntil))
                {
                    return; // the hook we just escaped from
                }
                if (bitHook != null && bitHook.InFight)
                {
                    return; // another fish is fighting on this hook
                }
                foughtHook = bitHook;

                PlaySFX(fishEatWarmSound);
                animator.SetTrigger("isEat");

                if (GS.Instance.isLan)
                {
                    other.gameObject.GetComponent<PolygonCollider2D>().enabled = false;
                    fishController_Mirror.Destroy_Mirror(other.gameObject);
                    if (carriedJunk != null)
                    {
                        DropJunkToHook_mirror();
                        return;
                    }
                }
                else
                {
                    photonView.RPC(nameof(SetFishAsFishermanRPC), RpcTarget.All, other.GetComponent<PhotonView>().ViewID, false);
                    photonView.RPC(nameof(DestroyWormRPC), RpcTarget.All, other.GetComponent<PhotonView>().ViewID);
                    PhotonNetwork.SendAllOutgoingCommands();
                    if (carriedJunk != null)
                    {
                        DropJunkToHook();
                        return;
                    }

                    if (bitHook != null)
                    {
                        bitHook.photonView.RPC(nameof(Hook.BeginFightRPC), RpcTarget.All, PhotonNetwork.LocalPlayer.ActorNumber, false, Vector3.zero);
                        PhotonNetwork.SendAllOutgoingCommands();
                    }
                }

               

                animator.SetBool("isFight", true);
                animator.SetBool("isMove", false);
                catchadeFish = true;
                canMove = false;
                if (FishermanController.Instance != null)
                {
                    FishermanController.Instance.OnFightAnimation(true);
                   // FishermanController.Instance.EnsureFishermanRenderersVisible();
                  //  FishermanController.Instance.EnsureRodChildVisible();
                }
                MiniGameManager.Instance.StartMiniGame();

            }

            if (!GS.Instance.isLan)
            {
                // Online, the master decides who gets a golden fish, a worm or a piece of trash, so
                // every player sees the same result (client, 1.21).
                TryClaim(other);
                return;
            }

            if (other.gameObject.name.Contains(SceneObjectNames.GoldenFish)
                && GameManager.Instance != null && GameManager.Instance.IsTiebreakerScene)
            {
                // Tiebreaker round: eating the golden fish wins the match outright.
                animator.SetTrigger("isEat");
                PlaySFX(fishEatWarmSound);
                other.gameObject.transform.localScale = Vector3.zero;
                other.gameObject.GetComponent<PolygonCollider2D>().enabled = false;
                canMove = false;
                rb.linearVelocity = Vector2.zero;
                string winner = GS.Instance.isLan ? GS.Instance.nickName : PhotonNetwork.LocalPlayer.NickName;
                GameManager.Instance.ClaimTiebreakerWin(winner);
                return;
            }

            if (other.gameObject.name.Contains(SceneObjectNames.GoldenFish))
            {
                EatGoldenFish(other.gameObject);
            }
            
            // A fish with trash in its mouth cannot eat a free-swimming worm.
            if (other.CompareTag("Worm") && carriedJunk == null)
            {
                EatWormOnLan(other);
            }

            if (other.CompareTag("Junk") && carriedJunk == null && !catchadeFish)
            {
                Debug.Log("collide with junk");

                animator.SetTrigger("isEat");
                JunkManager junk = other.GetComponent<JunkManager>();
                carriedJunk = junk.gameObject;

                Debug.Log("is master Client = " + GS.Instance.IsMirrorMasterClient);
                junk.CallFreezeObjectRPC();
                fishController_Mirror.TryPickupJunk(carriedJunk.GetComponent<NetworkIdentity>());
            }
        }
    }

    /// <summary>A worm this fish is already touching when it drops its trash can be eaten at once.</summary>
    private void OnTriggerStay2D(Collider2D other)
    {
        if (GS.Instance == null || !other.CompareTag("Worm"))
        {
            return;
        }
        if (GS.Instance.isLan)
        {
            if (fishController_Mirror.isOwned && carriedJunk == null && !isDead && !isFisherMan && !onHook && canMove
                && other.GetComponentInParent<Hook>() == null)
            {
                EatWormOnLan(other);
            }
            return;
        }
        if (photonView.IsMine) TryClaim(other);
    }

    private void EatWormOnLan(Collider2D worm)
    {
        worm.enabled = false; // the host removes it a moment later; it must not count twice until then
        fishController_Mirror.Destroy_Mirror(worm.gameObject);
        EatWorm();
    }

    // ---------- pickups, decided by the master (client, 1.21) ----------

    /// <summary>Things this fish has asked the master for, and until when it waits for the answer.</summary>
    private readonly System.Collections.Generic.Dictionary<int, float> pendingClaims = new System.Collections.Generic.Dictionary<int, float>();
    private const float ClaimTimeout = 1.5f;

    private void TryClaim(Collider2D other)
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || isDead || isFisherMan || gm.isFisherMan || onHook)
        {
            return;
        }

        bool golden = other.gameObject.name.Contains(SceneObjectNames.GoldenFish);
        bool worm = other.CompareTag("Worm") && carriedJunk == null;
        bool junk = other.CompareTag("Junk") && carriedJunk == null && !catchadeFish;
        if (!golden && !worm && !junk)
        {
            return;
        }

        PhotonView view = other.GetComponentInParent<PhotonView>();
        if (view == null || (pendingClaims.TryGetValue(view.ViewID, out float until) && Time.time < until))
        {
            return;
        }

        pendingClaims[view.ViewID] = Time.time + ClaimTimeout;
        if (!worm || !catchadeFish) animator.SetTrigger("isEat");
        gm.ClaimPickup(golden ? GameManager.PickupKind.GoldenFish : worm ? GameManager.PickupKind.Worm : GameManager.PickupKind.Junk,
            view.ViewID, photonView.ViewID);
    }

    /// <summary>The master gave this fish the worm.</summary>
    public void EatWorm()
    {
        PlaySFX(fishEatWarmSound);
        if (GS.Instance.isLan) animator.SetTrigger("isEat");
        CollectCoin();

        string myName = MyName();
        int wormPoints = GS.Instance.scoreSystemSettings != null ? GS.Instance.scoreSystemSettings.GetFishEatWormPoints() : 1;
        GameManager.Instance.AddPlayerScore(myName, wormPoints);

        if (!GS.Instance.wormsEatenThisRound.ContainsKey(myName)) GS.Instance.wormsEatenThisRound[myName] = 0;
        GS.Instance.wormsEatenThisRound[myName]++;
        if (GS.Instance.wormsEatenThisRound[myName] >= 30) GameManager.Instance.UnlockAchievement("GULPER");

        HungerSystem.Instance.AddHunger(GS.Instance.scoreSystemSettings != null
            ? GS.Instance.scoreSystemSettings.GetHungerWormRateAmount()
            : ScoreSystemSettings.DefaultHungerWormRateAmount);
    }

    /// <summary>The master gave this fish the golden fish: it becomes the fisherman.</summary>
    public void EatGoldenFish(GameObject golden)
    {
        GameManager.Instance.UnlockAchievement("WHAT_A_SNACK");
        int bonus = GS.Instance.scoreSystemSettings != null ? GS.Instance.scoreSystemSettings.GetGoldenFishBonusPoints() : 0;
        if (bonus > 0)
        {
            GameManager.Instance.AddPlayerScore(MyName(), bonus);
        }

        animator.SetTrigger("isEat");
        GameManager.Instance.isFisherMan = true;
        PlaySFX(fishEatWarmSound);
        GameManager.Instance.goldWormEatByFish = true;
        HideGoldenFish(golden);
        StartCoroutine(GenerateFisherMan(golden));
    }

    /// <summary>Tiebreaker: this fish got the golden fish first and wins the match.</summary>
    public void WinTiebreaker()
    {
        animator.SetTrigger("isEat");
        PlaySFX(fishEatWarmSound);
        canMove = false;
        rb.linearVelocity = Vector2.zero;
    }

    public static void HideGoldenFish(GameObject golden)
    {
        if (golden == null) return;
        golden.transform.localScale = Vector3.zero;
        Collider2D hitbox = golden.GetComponent<Collider2D>();
        if (hitbox != null) hitbox.enabled = false;
        foreach (Renderer r in golden.GetComponentsInChildren<Renderer>()) r.enabled = false;
    }

    private static string MyName()
    {
        if (GS.Instance != null && GS.Instance.isLan) return GS.Instance.nickName;
        return PhotonNetwork.InRoom ? PhotonNetwork.LocalPlayer.NickName : "Player";
    }

    /// <summary>The master gave this fish the piece of trash (runs on every client).</summary>
    [PunRPC]
    public void SetJunkInFish(int viewId)
    {
        PhotonView junkView = PhotonView.Find(viewId);
        if (junkView == null) return;
        carriedJunk = junkView.gameObject;
        carriedJunk.GetComponent<PolygonCollider2D>().enabled = false;
        carriedJunk.transform.SetParent(junkHolder);
        carriedJunk.transform.localPosition = Vector3.zero;
    }

    IEnumerator GenerateFisherMan(GameObject other)
    {
        yield return new WaitForSeconds(0.25f);

        if (GS.Instance.isLan)
        {
            Debug.Log("GenerateFisherMan");
            fishController_Mirror.Destroy_Mirror(other);
            fishController_Mirror.CallHideFish_Mirror();
            isFisherMan = true;
            GameManager.Instance.LoadSpawnFisherman();
        }
        else
        {
            if (PhotonNetwork.IsMasterClient)
            {
                WormSpawner.Instance.DestroyAllWorms();
                if (other != null) PhotonNetwork.Destroy(other.gameObject);
                photonView.RPC(nameof(ResetFishHungerForRoleTransitionRPC), RpcTarget.All);
                GameManager.Instance.LoadSpawnFisherman();
                PhotonNetwork.Destroy(gameObject);
            }
            else
            {
                photonView.RPC(nameof(LoadDestroyAllWormsRPC), RpcTarget.MasterClient);
                if (other != null) photonView.RPC(nameof(DestroyWormRPC), RpcTarget.MasterClient, other.GetComponent<PhotonView>().ViewID);
                photonView.RPC(nameof(ResetFishHungerForRoleTransitionRPC), RpcTarget.All);
                GameManager.Instance.LoadGetIdAndChangeHost();
                PhotonNetwork.Destroy(gameObject);
            }
        }
    }

    [PunRPC]
    private void ResetFishHungerForRoleTransitionRPC()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.ResetFishHungerForRoleTransition();
        }
    }

    [PunRPC]
    public void SetFishAsFishermanRPC(int viewID, bool result)
    {
        PhotonView pv = PhotonView.Find(viewID);
        if (pv != null) pv.gameObject.GetComponent<PolygonCollider2D>().enabled = result;
    }

    [PunRPC]
    public void LoadDestroyAllWormsRPC()
    {
        WormSpawner.Instance.DestroyAllWorms();
    }
    [PunRPC]
    void DestroyWormRPC(int viewID)
    {
        PhotonView pv = PhotonView.Find(viewID);
        if (pv != null)
        {
            if (PhotonNetwork.IsMasterClient)
                PhotonNetwork.Destroy(pv.gameObject);
        }
    }

    void DropJunkToHook()
    {
        Hook hook = FightHook;

        if (hook != null)
        {
            HungerSystem.Instance.AddHunger(HungerSystem.HookWormAmount);
            int viewId = hook.GetComponent<PhotonView>().ViewID;
            photonView.RPC(nameof(SetJunkInHook), RpcTarget.All, viewId);
            PhotonNetwork.SendAllOutgoingCommands();
            hook.CallRpcToReturnRod();
        }
    }

    void DropJunkToHook_mirror()
    {
        Hook hook = Hook.Instance;

        if (hook != null)
        {
            HungerSystem.Instance.AddHunger(HungerSystem.HookWormAmount);

            fishController_Mirror.SetJunkInHook_Mirror(carriedJunk.GetComponent<NetworkIdentity>(), hook.GetComponent<NetworkIdentity>());
        }
    }

    [PunRPC]
    void SetJunkInHook(int viewId)
    {
       
        PhotonView hookView = PhotonView.Find(viewId);
        if (hookView == null || carriedJunk == null) return;
        Hook hook = hookView.GetComponent<Hook>();
      /*  Vector2 pos = new Vector2(hook.rodTip.position.x, 0.6f);
        bubbleanim = Instantiate(bubble_Junk);
        bubbleanim.transform.position = pos;
*/
        carriedJunk.GetComponent<PolygonCollider2D>().enabled = false;
        carriedJunk.transform.SetParent(hook.wormParent);
        carriedJunk.transform.localPosition = Vector3.zero;
        carriedJunk = null;
    }


    //When Fish Loss in MashPhase.
    public void PutFishInHook()
    {
        if (GS.Instance.isLan)
        {
            NetworkIdentity fishViewID = GameManager.Instance.myFish.GetComponent<NetworkIdentity>();
            NetworkIdentity hookViewID = Hook.Instance.GetComponent<NetworkIdentity>();
            fishController_Mirror.PutFishInHook_Mirror(fishViewID, hookViewID);
        }
        else
        {
            Hook hook = FightHook;
            if (hook == null)
            {
                ReleaseFromHook("no hook to be caught on");
                return;
            }
            int fishViewID = GameManager.Instance.myFish.GetComponent<PhotonView>().ViewID;
            int hookViewID = hook.GetComponent<PhotonView>().ViewID;
            photonView.RPC(nameof(PutFishInHookRPC), RpcTarget.All, fishViewID, hookViewID);
            PhotonNetwork.SendAllOutgoingCommands();
        }

        if (photonView.IsMine || mirrorIdentity.isLocalPlayer)
        {
            if (!GS.Instance.isLan)
            {
                MatchSession.MarkMeOutThisRound(); // caught: a reconnect this round only watches
            }

            if (GameManager.Instance != null && GameManager.Instance.gameOverText != null)
            {
                GameManager.Instance.ShowGameOver("You lose!");
                canMove = false;
                isDead = true;
                HungerSystem.Instance.canDecrease = false;
            }
        }
    }


    [PunRPC]
    public void PutFishInHookRPC(int fishId, int hookId)
    {
        //Do not Change Linr.
        PhotonView fishView = PhotonView.Find(fishId);
        PhotonView hookView = PhotonView.Find(hookId);
        if (fishView == null || hookView == null) return;
        GameObject fish = fishView.gameObject;
        NetworkMotion motion = fish.GetComponent<NetworkMotion>();
        if (motion != null) motion.enabled = false; // it hangs on the hook now
        FishController caught = fish.GetComponent<FishController>();
        if (caught != null) caught.onHook = true;
        Hook hook = hookView.GetComponent<Hook>();
        Transform fishParent = hook.wormParent;
        fish.transform.GetComponent<PolygonCollider2D>().enabled = false;
        fish.transform.SetParent(fishParent);
        fish.transform.eulerAngles = new Vector3(0f, 0f, -90f);
        fish.transform.localPosition = Vector3.zero;
        if (catchadeFish)
        {
            hook.CallRpcToReturnRod();
        }
        PhotonNetwork.SendAllOutgoingCommands();
    }



    //call this function in GameManager
    public void CallWinFishRPC()
    {
        if (GS.Instance.isLan)
        {
            if (transform.localScale == Vector3.zero)
            {
                fishController_Mirror.TryWinFish();
            }
        }
        else
        {
            photonView.RPC(nameof(WinFish), RpcTarget.Others);
        }
    }

    //call this function in GameManager
    public void CallAllWinFishRPC()
    {
        photonView.RPC(nameof(WinFish), RpcTarget.All);
    }

    [PunRPC]
    public void WinFish()
    {
        if (photonView.IsMine && !isDead)
        {
            GameManager.Instance.ShowGameOver("You win!");
            canMove = false;
            HungerSystem.Instance.canDecrease = false;
            GetComponent<PolygonCollider2D>().enabled = false;
            isDead = true;
            animator.SetBool("isJoyful", true);
        }
    }

    public void WinFish_mirror()
    {
        if (!isDead)
        {
            GameManager.Instance.ShowGameOver("You win!");
            canMove = false;
            HungerSystem.Instance.canDecrease = false;
            GetComponent<PolygonCollider2D>().enabled = false;
            isDead = true;
            animator.SetBool("isJoyful", true);
        }
    }

    //When Hook is Destroy Call This Function
    public void DestroyCatchFish()
    {
        if (catchadeFish)
        {
            if (photonView.IsMine)
            {
                PhotonNetwork.Destroy(gameObject);
            }
        }
    }
    void PlaySFX(AudioClip playClip)
    {
        audioSource.clip = playClip;
        GS.Instance.SetSFXVolume(audioSource);
        AudioManager.PlaySource(audioSource);
    }

    //When Game is paused Fish movement is stoped and Fad it.
    public void CallGamePauseRPC(bool isPause)
    {
        int fishViewID = GameManager.Instance.myFish.GetComponent<PhotonView>().ViewID;
        photonView.RPC(nameof(GamePause), RpcTarget.AllBuffered, isPause, fishViewID);
        PhotonNetwork.SendAllOutgoingCommands();
    }

    [PunRPC]
    public void GamePause(bool isPause, int fishID)
    {
        int thisFishID = GetComponent<PhotonView>().ViewID;

        if (thisFishID == fishID)
        {
            if (isPause)
            {
                transform.GetComponent<PolygonCollider2D>().enabled = false;
                var sr = GetComponent<SpriteRenderer>();
                sr.color = new Color(sr.color.r, sr.color.g, sr.color.b, 0.5f);
                canMove = false;
            }
            else
            {
                transform.GetComponent<PolygonCollider2D>().enabled = true;
                var sr = GetComponent<SpriteRenderer>();
                sr.color = new Color(sr.color.r, sr.color.g, sr.color.b, 1f);
                canMove = true;
            }
        }
    }

   

    private void OnApplicationQuit()
    {
        if (!GS.Instance.isLan)
        {
            // Leaving is counted by GameManager.HandleLeaver on every client (it also covers
            // crashes and dropped connections, which never reach OnApplicationQuit).
        }
    }

    private int CoinCount = 0;
    private int MaxCoins = 2;

    public void CollectCoin()
    {
        if (GS.MayWriteSteamProgress)
        {
            // Update coin stats
            SteamUserStats.GetStat("LEVEL_01_COIN_COUNT", out CoinCount);
            CoinCount++;
            SteamUserStats.SetStat("LEVEL_01_COIN_COUNT", CoinCount);
            SteamUserStats.StoreStats();

            // Check achievement condition
            if (CoinCount >= MaxCoins)
            {
                SteamUserStats.GetAchievement("LEVEL_01_ALL_COINS", out bool achievementCompleted);

                if (!achievementCompleted)
                {
                    SteamUserStats.SetAchievement("LEVEL_01_ALL_COINS");
                    SteamUserStats.StoreStats();
                }
            }
        }
    }

    public void DestroyThisGameobject()
    {
        NetworkServer.Destroy(gameObject);
    }

}

}