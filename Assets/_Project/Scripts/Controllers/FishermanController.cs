using Mirror;
using Photon.Pun;
using Photon.Realtime;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

using PanicAtThePond.Managers;
using PanicAtThePond.Gameplay;
using PanicAtThePond.UI;
using PanicAtThePond.Shop;
using PanicAtThePond.Data;
using PanicAtThePond.Utilities;

namespace PanicAtThePond.Controllers
{
public class FishermanController : MonoBehaviourPunCallbacks, IPunInstantiateMagicCallback
{

    public static FishermanController Instance;

    public FishermanController_Mirror fishermanController_Mirror;
    [SerializeField] private InputActionReference inputAction;

    [SerializeField] private NetworkTransformUnreliable networkTransformUnreliable;

    [SerializeField] private GameObject hookPrefab;

    [SerializeField] private FishController fishController;


    [Header("Movement")]
    public float moveSpeed;

    [Header("Rod Selection")]
    public Transform leftRod;
    public Transform rightRod;


    [SerializeField] private float meterSpeed = 2f;
    public float maxCastDistance = 10f;

    public int catchadFish = 0;

    [Header("Horizontal Bounds")]
    public float minX = -6.5f;
    [SerializeField] private float maxX = 6.5f;

    public Animator animator;

    [SerializeField] private AudioSource cricketChirping;
    public AudioSource fisherManSounds;
    [SerializeField] private AudioSource boatMoveSound;

    [SerializeField] private AudioClip throwWorm;
    public AudioClip stopBoat;

    [SerializeField] private int catchadeFishID;

    internal GameObject leftHook = null;
    internal GameObject rightHook = null;

    internal Transform currentRod;
    internal Slider castingMeter;
    internal int worms;
    public bool isCasting = false,
                  isCanMove = true,
                  isMoving = false,
                  isFisherMan = false,
                  isCanCast = true,
                  isIdel = false,
                  isRight = false,
                  isLeft = true,
                  meterIncreasing = true;

    private void Awake()
    {
        if (Instance == null)
            Instance = this;

        if (GameManager.Instance != null)
        {
            if (GameManager.Instance.isBG2Active)
            {
                transform.localScale = new Vector3(1f, 1f, 1f);
                transform.position = new Vector3(transform.position.x, 1.6f, transform.position.z);
                maxX = 6f;
            }
            else if (GameManager.Instance.IsLargeFishingBackgroundActive())
            {
                transform.localScale = new Vector3(1f, 1f, 1f);
                transform.position = new Vector3(transform.position.x, 1.7f, transform.position.z);
            }
            else if (GameManager.Instance.IsFishingBackgroundActive())
            {
                transform.localScale = new Vector3(1f, 1f, 1f);
                transform.position = new Vector3(transform.position.x, 1.6f, transform.position.z);
            }
            else
            {
                transform.localScale = new Vector3(1f, 1f, 1f);
            }
        }
    }

    void Start()
    {
        GameManager gameManager = GameManager.Instance;
        Debug.Log("FishermanController Start called");
        gameManager.LoadPreloderOnOff(false);

        fishController = GameManager.Instance.myFish;

        if (GS.Instance.isLan)
        {
            if (GameManager.Instance.isFisherMan)
            {
                // Guard the cosmetic + command calls: a Mirror authority warning or a transient
                // null here must never abort Start(), otherwise the catcher would skip the rest of
                // the fisherman setup (and the preloader-hide / fisherManIsSpawned flag) and hang.
                try
                {
                    string hat = CosmeticRuntimeApplier.GetSelectedFishermanHatName();
                    string hair = CosmeticRuntimeApplier.GetSelectedFishermanHairName();
                    CosmeticRuntimeApplier.ApplyFishermanCosmeticsByName(gameObject, hat, hair);
                    if (fishermanController_Mirror != null)
                    {
                        fishermanController_Mirror.CmdSetCosmetics(hat, hair);
                        fishermanController_Mirror.CmdSetDirection(isLeft);
                    }
                }
                catch (System.Exception e)
                {
                    Debug.LogWarning($"[FishermanController] LAN cosmetic setup failed (continuing): {e.Message}");
                }
            }
        }
        else
        {
            if (GameManager.Instance.isFisherMan && photonView.IsMine)
            {
                string hat = CosmeticRuntimeApplier.GetSelectedFishermanHatName();
                string hair = CosmeticRuntimeApplier.GetSelectedFishermanHairName();
                CosmeticRuntimeApplier.ApplyFishermanCosmeticsByName(gameObject, hat, hair);
                photonView.RPC(nameof(RpcSetFishermanCosmetics), RpcTarget.AllBuffered, hat, hair);
                photonView.RPC(nameof(RpcSetDirection), RpcTarget.Others, isLeft);
            }
        }

        if (gameManager == null)
        {
            Debug.LogError("GameManager instance not found!");
            return;
        }

        // Assign references first before using them

        castingMeter = gameManager.castingMeter;
        worms = gameManager.fishermanWorms;
        if (gameManager.isFisherMan && gameManager.ResumedFishermanCatches >= 0)
        {
            // A fisherman who dropped out and came back keeps the fish he had already caught.
            catchadFish = gameManager.ResumedFishermanCatches;
        }

        if (PhotonNetwork.IsMasterClient || GS.Instance.isLan)
        {
            // Reset casting meter if available
            if (castingMeter != null)
                castingMeter.value = 0;
            else
                Debug.LogWarning("Casting meter reference missing!");

            // Setup fisherman-related visuals and UI
            if (PhotonNetwork.IsMasterClient || GameManager.Instance.isFisherMan)
            {
                gameManager.hungerBar.SetActive(false);
                if (HungerSystem.Instance != null)
                {
                    HungerSystem.Instance.gameObject.SetActive(false);
                    HungerSystem.Instance.canDecrease = false;
                }
                gameManager.fisherManObjects.SetActive(true);
                gameManager.UpdateUI(worms);
            }

            gameManager.LoadPreloderOnOff(false);

            if(GS.Instance.isLan)
            {
                GameManager.Instance.fisherManIsSpawned = true;
                GameManager.Instance.goldWormEatByFish = false;
            }
            else
            {
                gameManager.CallFisherManSpawnedRPC(true);
                GameManager.Instance.goldWormEatByFish = false;
            }


            // Start spawning logic
            

            StartCoroutine(PlayCricketRandomly());

            if(GS.Instance.isLan)
            {
                GameManager.Instance.myFish.fishermanController = this;
                if (JunkSpawner.Instance != null)
                {
                    JunkSpawner.Instance.canSpawn = true;
                    JunkSpawner.Instance.LoadSpawnJunk();
                }
            }
            else
            {
                if (JunkSpawner.Instance != null)
                {
                    JunkSpawner.Instance.canSpawn = true;
                    JunkSpawner.Instance.LoadSpawnJunk();
                }

                if (WormSpawner.Instance != null)
                {
                    WormSpawner.Instance.canSpawn = true;
                    WormSpawner.Instance.LoadSpawnWorm();
                }
                CheckWorms();
            }
        }

        ApplyVisibilityMode(gameManager);

    }

    private void ApplyVisibilityMode(GameManager gameManager)
    {
        if (gameManager == null || GS.Instance == null)
        {
            return;
        }

        // Water overlay is fisherman-only; SetWaterVisible keeps it off for every fish-side client.
        SetWaterVisible(gameManager, false);

        if (gameManager.sky != null)
        {
            gameManager.sky.SetActive(false);
        }

        //Everyone can see everyone.
        if (GS.Instance.ClearWaters)
        {
            if (PhotonNetwork.IsMasterClient || GameManager.Instance.isFisherMan )
            {
                // Enable background 3
                SetWaterVisible(gameManager, false);
            }
            else
            {
                // Non-master setup
                if (gameManager.sky != null)
                    gameManager.sky.SetActive(false);
            }
        }

        //Both sides hidden (blind match).
        if (GS.Instance.DeepWaters)
        {
            if (PhotonNetwork.IsMasterClient || GameManager.Instance.isFisherMan)
            {
                // Enable background 3
                SetWaterVisible(gameManager, true);
            }
            else
            {
                // Non-master setup
                if (gameManager.sky != null)
                    gameManager.sky.SetActive(false);
            }
        }

        //Fish can see the fisherman, but he can’t see them.
        if (GS.Instance.MurkyWaters)
        {


            if (PhotonNetwork.IsMasterClient || GameManager.Instance.isFisherMan)
            {
                // Enable background 3
                SetWaterVisible(gameManager, true);
            }
            else
            {
                // Non-master setup
                if (gameManager.sky != null)
                    gameManager.sky.SetActive(true);
            }
        }

        //Fisherman can see fish, but fish can’t see him.
        if (GS.Instance.ReflectiveWater)
        {
            if (PhotonNetwork.IsMasterClient || GameManager.Instance.isFisherMan)
            {
                // Enable background 3
                SetWaterVisible(gameManager, false);
            }
            else
            {
                // Non-master setup
                if (gameManager.sky != null)
                    gameManager.sky.SetActive(true);
            }
        }
    }

    /// <summary>
    /// Toggles the shared water overlay, but guarantees it can only ever be turned ON for the
    /// player who is the fisherman. On every fish-side client the overlay stays hidden no matter
    /// what the active water visibility mode requests. Passing active=false always hides it.
    /// </summary>
    private void SetWaterVisible(GameManager gameManager, bool active)
    {
        if (gameManager == null || gameManager.water == null)
            return;

        bool isLocalFisherman = GameManager.Instance != null && GameManager.Instance.isFisherMan;
        gameManager.water.SetActive(active && isLocalFisherman);
    }

    IEnumerator PlayCricketRandomly()
    {
        while (true)
        {
            float waitBeforePlay = Random.Range(20f, 30f);
            yield return new WaitForSeconds(waitBeforePlay);

            // Play the sound
            GS.Instance.SetSFXVolume(cricketChirping);

            AudioManager.PlaySource(cricketChirping);

            // Random duration to play the sound (2–5 seconds)
            float playDuration = Random.Range(2f, 5f);
            yield return new WaitForSeconds(playDuration);

            // Stop the sound
            cricketChirping.Pause();
        }
    }

    void Update()
    {
        if (GS.Instance.isLan)
        {
            if (!GameManager.Instance.isFisherMan)
            {
                return;
            }
        }
        else
        {
            if (!PhotonNetwork.IsMasterClient || !isCanCast)
                return;
        }

        if (roundOver)
        {
            return; // caught them all or out of worms: no more casting
        }

        if (isCanMove)
        {
            FisherManMovement();

            // The rod in his hands cannot change while a line is being cast or is in the water.
            if (!isMoving && !isCasting && !LineOut)
                HandleRodSelection();
        }

        FisherManCastingFish();
    }



    private bool roundOver;

    /// <summary>From the moment X/V is let go until the hook exists. The hook only appears after the
    /// casting animation, and in that gap X and V could start more casts: several lines at once.</summary>
    private bool castInProgress;

    /// <summary>One line at a time: true while a cast is on its way or a hook is out.</summary>
    public bool LineOut => castInProgress || leftHook != null || rightHook != null;

    void FisherManMovement()
    {
        if (leftHook == null && rightHook == null && !isCasting)
        {
            // float moveInput = Input.GetAxisRaw("Horizontal");
            float moveInput;
            if (GS.Instance.isLan)
            {
                if (GameManager.Instance.isFisherMan)
                {
                    // move = inputAction.action.ReadValue<Vector2>();
                    float horizontal = Input.GetAxis("Horizontal");

                    moveInput = horizontal; //= new Vector2(horizontal, vertical);

                    if (moveInput > 0)
                    {
                        moveInput = 1;
                    }
                    else if (moveInput < 0)
                    {
                        moveInput = -1;
                    }
                }
                else
                {
                    return;
                }
            }
            else
            {
                moveInput = inputAction.action.ReadValue<Vector2>().x;
            }


            Vector3 move = new Vector3(moveInput * moveSpeed * Time.deltaTime, 0, 0);
            transform.position += move;

            // Clamp only X position
            Vector3 clampedPos = transform.position;
            clampedPos.x = Mathf.Clamp(clampedPos.x, minX, maxX);
            transform.position = clampedPos;
            isMoving = false;

            if (moveInput != 0)
            {
                if (!boatMoveSound.isPlaying)
                {
                    GS.Instance.SetSFXVolume(boatMoveSound);
                    AudioManager.PlaySource(boatMoveSound);
                }

                isMoving = true;
                isIdel = false;

                // Drop rod when moving
                currentRod = null;

                // Reset fishing triggers (always do this once)
                ResetTriggerSync("leftOurToPole_l");
                ResetTriggerSync("rightOurToPole_r");

                if (isLeft)
                {
                    // Cancel fishing
                    SetBoolSync("fishing_l", false);

                    // Movement (mutually exclusive)
                    SetBoolSync("moveForward_l", moveInput < 0);
                    SetBoolSync("moveBackward_l", moveInput > 0);
                }
                else if (isRight)
                {
                    SetBoolSync("fishing_r", false);
                    SetBoolSync("moveReverceForward_r", moveInput > 0);
                    SetBoolSync("moveReverceBackward_r", moveInput < 0);
                }
            }
            else
            {
                if (boatMoveSound.isPlaying)
                {
                    AudioManager.StopSource(boatMoveSound);
                    PlaySFX(stopBoat);
                }

                // No movement → reset all movement states
                if (isLeft)
                {
                    SetBoolSync("moveForward_l", false);
                    SetBoolSync("moveBackward_l", false);
                }
                else if (isRight)
                {
                    SetBoolSync("moveReverceForward_r", false);
                    SetBoolSync("moveReverceBackward_r", false);
                }
            }
        }
    }

    void SelectRoad(Transform rod)
    {
        isIdel = true;
        currentRod = rod;
    }

    void HandleRodSelection()
    {
        float moveInputY;
        if (GS.Instance.isLan)
        {
            if (GameManager.Instance.isFisherMan)
            {
                // move = inputAction.action.ReadValue<Vector2>();
                float vertical = Input.GetAxis("Vertical");

                moveInputY = vertical; //= new Vector2(horizontal, vertical);

                if (moveInputY > 0)
                {
                    moveInputY = 1;
                }
                else if (moveInputY < 0)
                {
                    moveInputY = -1;
                }
            }
            else
            {
                return;
            }
        }
        else
        {
            // move = inputAction.action.ReadValue<Vector2>();
            float vertical = Input.GetAxis("Vertical");

            moveInputY = vertical; //= new Vector2(horizontal, vertical);

            if (moveInputY > 0)
            {
                moveInputY = 1;
            }
            else if (moveInputY < 0)
            {
                moveInputY = -1;
            }
        }

        if (moveInputY == 1)
        {
            //Don't Change Line 
            isLeft = true;
            isRight = false;
            SyncDirectionState();

            if (currentRod != leftRod)
            {
                SetBoolSync("idel_r", false);
                SetBoolSync("idel_l", true);
                SetBoolSync("fishing_l", true);
                SetBoolSync("fishing_r", false);
                SetTriggerSync("leftOurToPole_l");
                SelectRoad(leftRod);
            }
        }
        else if (moveInputY == -1)
        {
            //Don't Change Line 
            isLeft = false;
            isRight = true;
            SyncDirectionState();

            if (currentRod != rightRod)
            {
                SetBoolSync("idel_l", false);
                SetBoolSync("idel_r", true);
                SetBoolSync("fishing_l", false);
                SetBoolSync("fishing_r", true);
                SetTriggerSync("rightOurToPole_r");
                SelectRoad(rightRod);
            }
        }
    }
    bool castReleased = false;

    void FisherManCastingFish()
    {
        // CAST START
        if (!isCasting && !LineOut && isCanMove && Keyboard.current.xKey.isPressed && Keyboard.current.vKey.isPressed)
        {
            Debug.Log("FisherManCastingFish");

            if (currentRod == null)
            {
                GameManager.Instance.messageText.text =
                    "Please select a rod first using the 'W' & 'S' key.";
                return;
            }

            if (Keyboard.current.xKey.wasPressedThisFrame){GameManager.Instance.messageText.text = " ";}
            if (Keyboard.current.vKey.wasPressedThisFrame){GameManager.Instance.messageText.text = " ";}

            if (leftHook != null || rightHook != null)
            {
                Debug.Log("Rod already has a hook!");
                return;
            }

            isCasting = true;
            castReleased = false; // reset
            StartCoroutine(CastMeterRoutine());
        }

        // CAST RELEASE (ONLY ONCE)
        if (isCasting && !castReleased && (Keyboard.current.xKey.wasReleasedThisFrame || Keyboard.current.vKey.wasReleasedThisFrame))
        {
            castReleased = true;
            LoadReleaseCast();
        }
    }


    IEnumerator CastMeterRoutine()
    {
        while (isCasting)
        {
            if (meterIncreasing)
            {
                castingMeter.value += Time.deltaTime * meterSpeed;
                if (castingMeter.value >= 1f) meterIncreasing = false;
            }
            else
            {
                castingMeter.value -= Time.deltaTime * meterSpeed;
                if (castingMeter.value <= 0f) meterIncreasing = true;
            }
            yield return null;
        }
    }

    public void LoadReleaseCast()
    {
        if (LineOut)
        {
            return;
        }
        castInProgress = true;
        StartCoroutine(ReleaseCast());
    }

    IEnumerator ReleaseCast()
    {
        Debug.Log("ReleaseCast");
        isCasting = false;
        isCanMove = false;

        PlaySFX(throwWorm);

        StopCoroutine(CastMeterRoutine());


        if (currentRod == leftRod)
        {
            SetTriggerSync("casting_l");
        }
        else
        {
            SetTriggerSync("casting_r");
        }

        float timeout = 2.0f;
        bool hasStartedCasting = false;

        // First, wait until the casting animation actually starts
        while (timeout > 0f)
        {
            var clips = animator.GetCurrentAnimatorClipInfo(0);
            for (int i = 0; i < clips.Length; i++)
            {
                if (clips[i].clip.name.ToLowerInvariant().Contains("cast"))
                {
                    hasStartedCasting = true;
                    break;
                }
            }
            if (hasStartedCasting) break;

            timeout -= Time.deltaTime;
            yield return null;
        }

        // Next, wait until the casting animation fully finishes and the fishing state begins
        while (timeout > 0f && hasStartedCasting)
        {
            var clips = animator.GetCurrentAnimatorClipInfo(0);
            bool isCasting = false;
            bool isFishing = false;

            for (int i = 0; i < clips.Length; i++)
            {
                string clipName = clips[i].clip.name.ToLowerInvariant();
                if (clipName.Contains("cast")) isCasting = true;
                if (clipName.Contains("fishing")) isFishing = true;
            }

            if (isFishing && !isCasting)
            {
                break;
            }

            timeout -= Time.deltaTime;
            yield return null;
        }
        
        // Extra tiny delay to ensure the line spawn looks perfect with the rod's resting position
        yield return new WaitForSeconds(0.1f);

        Hook hook;
        hook = null;


        if (GS.Instance.isLan)
        {
            hook = fishermanController_Mirror.hook;
            if (hook.hook_Mirror != null)
            {
                hook.hook_Mirror.RpcSetJunkRod(currentRod.position);
            }
            hook.TryToSetJunkRod(currentRod.position);
            float castDistance = castingMeter.value * maxCastDistance;
            fishermanController_Mirror.hook.LaunchDownWithDistance(castDistance, currentRod);
        }
        else
        {
            hook = PhotonNetwork.Instantiate(hookPrefab.name, currentRod.position, Quaternion.identity).GetComponent<Hook>();
            int hookID = hook.GetComponent<PhotonView>().ViewID;
            hook.AttachWorm();
            float castDistance = castingMeter.value * maxCastDistance;
            hook.LaunchDownWithDistance(castDistance, currentRod);
        }


        if (hook != null)
        {
            if (currentRod == leftRod)
            {
                leftHook = hook.gameObject;
            }
            else
            {
                rightHook = hook.gameObject;
            }

            if (worms > 0)
            {
                worms--;
                GameManager.Instance.UpdateUI(worms);
            }
            if (GS.Instance != null && GameManager.Instance.isFisherMan)
            {
                GS.Instance.currentRoundWormsUsed++;
            }

            castingMeter.value = 0;
        }
        else
        {
            Debug.Log("Hook is null");
        }
        castInProgress = false;

    }

   /* [PunRPC]
    void SetupHookRodRPC(int hookID, Vector3 curruntRod)
    {
        PhotonView hookView = PhotonView.Find(hookID);

        if (hookView != null)
        {
            Hook hook = hookView.GetComponent<Hook>();
            if (hook != null)
            {
                hook.rodTip = curruntRod;
            }

        }
    }*/

    public void ClearHookReference(GameObject hook)
    {
        if (hook == leftHook) leftHook = null;
        if (hook == rightHook) rightHook = null;
    }



    // Check worms and print lose message
    public void CheckWorms()
    {
        Debug.Log("catchadFish = " + catchadFish + " GameManager.instance.totalPlayers = " + GameManager.Instance.totalPlayers);
        if (catchadFish >= (GameManager.Instance.totalPlayers - 1))
        {
            if (GameManager.Instance != null && GameManager.Instance.gameOverText != null)
            {
                PlayWinAnimation();

                Debug.Log("Fisherman Win!");

                if (GS.Instance.isLan)
                {
                    if (GameManager.Instance.myFish.isFisherMan)
                    {
                        GameManager.Instance.ShowGameOver("Fisherman Win!");
                        GameManager.Instance.TriggerRoundEnd("Fisherman Win!");
                    }

                    if(GS.Instance.IsMirrorMasterClient)
                    {
                        WormSpawner.Instance.EnableWormDaceAnimation();
                    }
                }
                else
                {
                    GameManager.Instance.CallCoverBGDisableRPC();
                    WormSpawner.Instance.EnableWormDaceAnimation();
                    GameManager.Instance.ShowGameOver("Fisherman Win!");
                    GameManager.Instance.TriggerRoundEnd("Fisherman Win!");
                    if (!GS.Instance.isMasterClient)
                    {
                        CallSetOldMaster();
                    }
                }
            }
            WormSpawner.Instance.canSpawn = isCanMove = false;
            roundOver = true;

            // Optional: stop all fishing actions
            leftHook = null;
            rightHook = null;
            isCasting = false;
            return;
        }


        //When Worm is over fisher man is loss and fishes are wins
        // His last worm still counts while it is in the water: a player leaving (or starving) during that
        // cast must not end the round under a fish that is fighting on the hook.
        if (worms <= 0 && !LineOut)
        {
            roundOver = true;
            if (GameManager.Instance != null && GameManager.Instance.gameOverText != null)
            {
                OnCryingAnimation(true);
                GameManager.Instance.ShowGameOver("Fisherman Lose!\nFishes Win!");
                GameManager.Instance.TriggerRoundEnd("Fisherman Lose!\nFishes Win!");
            }

            WormSpawner.Instance.canSpawn = isCanMove = false;

            GameManager.Instance.WinFish_Mirror();

            // Optional: stop all fishing actions
            leftHook = null;
            rightHook = null;
            isCasting = false;

        }
    }

    public void CallSetOldMaster()
    {
        photonView.RPC(nameof(SetOldMaster), RpcTarget.All);
    }


    public void SetTriggerSync(string triggerName)
    {
        if (animator != null) animator.SetTrigger(triggerName);
        if (GS.Instance.isLan)
        {
            if (fishermanController_Mirror != null) fishermanController_Mirror.CallSetTrigger_Mirror(triggerName);
        }
        else
        {
            if (PhotonNetwork.InRoom) photonView.RPC(nameof(RpcSetTrigger), RpcTarget.Others, triggerName);
        }
    }

    [PunRPC]
    public void RpcSetTrigger(string triggerName)
    {
        if (animator != null) animator.SetTrigger(triggerName);
    }

    public void ResetTriggerSync(string triggerName)
    {
        if (animator != null) animator.ResetTrigger(triggerName);
        if (GS.Instance.isLan)
        {
            if (fishermanController_Mirror != null) fishermanController_Mirror.CallResetTrigger_Mirror(triggerName);
        }
        else
        {
            if (PhotonNetwork.InRoom) photonView.RPC(nameof(RpcResetTrigger), RpcTarget.Others, triggerName);
        }
    }

    [PunRPC]
    public void RpcResetTrigger(string triggerName)
    {
        if (animator != null) animator.ResetTrigger(triggerName);
    }

    /// <summary>
    /// Last value actually put on the wire for each animator bool, so an unchanged value is not
    /// re-sent.
    /// </summary>
    /// <remarks>
    /// <see cref="FisherManMovement"/> calls <see cref="SetBoolSync"/> from <c>Update</c> every
    /// frame — its "no movement" branch resets each movement bool unconditionally. Sending on every
    /// call meant an *idle* fisherman emitted roughly 120 RPCs a second: a two-player test run
    /// measured 18,259 of them in about 90 seconds, which is well past Photon's per-room message
    /// budget and shows up as lag and disconnects rather than as an error.
    ///
    /// Only the network send is gated. <c>animator.SetBool</c> still runs every call — it is local
    /// and cheap, and skipping it could desync the local animator from the cache.
    ///
    /// Nothing is lost by not re-sending: the RPC targets <c>RpcTarget.Others</c> and is not
    /// buffered, so a repeat carried no information a late joiner could have used.
    /// </remarks>
    private readonly Dictionary<string, bool> lastSentBools = new Dictionary<string, bool>();

    public void SetBoolSync(string boolName, bool value)
    {
        if (animator != null) animator.SetBool(boolName, value);

        if (lastSentBools.TryGetValue(boolName, out bool previous) && previous == value)
        {
            return;
        }

        lastSentBools[boolName] = value;

        if (GS.Instance.isLan)
        {
            if (fishermanController_Mirror != null) fishermanController_Mirror.CallSetBool_Mirror(boolName, value);
        }
        else
        {
            if (PhotonNetwork.InRoom) photonView.RPC(nameof(RpcSetBool), RpcTarget.Others, boolName, value);
        }
    }

    [PunRPC]
    public void RpcSetBool(string boolName, bool value)
    {
        if (animator != null) animator.SetBool(boolName, value);
    }

    /// <summary>
    /// Syncs the fisherman's facing direction (isLeft/isRight) to all remote clients
    /// so that hat cosmetics display on the correct side.
    /// </summary>
    public void SyncDirectionState()
    {
        if (GS.Instance.isLan)
        {
            if (fishermanController_Mirror != null)
                fishermanController_Mirror.CmdSetDirection(isLeft);
        }
        else
        {
            if (PhotonNetwork.InRoom)
                photonView.RPC(nameof(RpcSetDirection), RpcTarget.Others, isLeft);
        }
    }

    [PunRPC]
    public void RpcSetDirection(bool syncedIsLeft)
    {
        isLeft = syncedIsLeft;
        isRight = !syncedIsLeft;
    }

    [PunRPC]
    public void SetOldMaster()
    {
        if(GS.Instance.isMasterClient)
        {
            int myId = PhotonNetwork.LocalPlayer.ActorNumber;
            Debug.Log("✅ My Client ID = " + myId);
            photonView.RPC(nameof(ChangeHostById), RpcTarget.MasterClient, myId);
        }
    }

    public void GetIdAndChangeHost()
    {
        int myId = PhotonNetwork.LocalPlayer.ActorNumber;
        Debug.Log("✅ My Client ID = " + myId);

        photonView.RPC(nameof(ChangeHostById), RpcTarget.MasterClient, myId);
    }


    [PunRPC]
    public void ChangeHostById(int clientId)
    {
        if (!PhotonNetwork.IsMasterClient)
        {
            Debug.LogWarning("❌ Sirf current MasterClient hi host change kar sakta hai!");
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
            Debug.Log("✅ Host changed to Player with ID: " + clientId);
            PhotonNetwork.SetMasterClient(targetPlayer);
        }
        else
        {
            Debug.LogWarning("❌ Client ID not found: " + clientId);
        }
    }

    public void OnFishGoatAnimation(bool res)
    {
        if (isRight)
        {
            Debug.Log("OnFishGoatAnimation called =" + res);
            SetBoolSync("fishGotFacing_r", res);
        }
        else if (isLeft)
        {
            Debug.Log("OnFishGoatAnimation called =" + res);
            SetBoolSync("fishGotFacing_l", res);
        }
    }
    public void OnCryingAnimation(bool res)
    {
        if (isRight)
        {
            SetBoolSync("isCrying_r", res);
        }
        else if (isLeft)
        {
            SetBoolSync("isCrying_l", res);
        }
    }

    public void PlayWinAnimation()
    {
        isCanMove = false;
        isCanCast = false;
        isCasting = false;

        SetBoolSync("isCrying_r", false);
        SetBoolSync("isCrying_l", false);
        SetBoolSync("isFighting_r", false);
        SetBoolSync("isFighting_l", false);
        SetBoolSync("fishing_r", false);
        SetBoolSync("fishing_l", false);
        SetBoolSync("idel_r", false);
        SetBoolSync("idel_l", false);
        SetBoolSync("moveForward_l", false);
        SetBoolSync("moveBackward_l", false);
        SetBoolSync("moveReverceForward_r", false);
        SetBoolSync("moveReverceBackward_r", false);

        if (isRight)
        {
            SetBoolSync("isWin_r", true);
        }
        else
        {
            SetBoolSync("isWin_l", true);
        }
    }

    public void OnFightAnimation(bool res)
    {
        Debug.Log("OnFightAnimation called =" + res);
        if (isRight)
        {
            SetBoolSync("isFighting_r", res);
        }
        else if (isLeft)
        {
            SetBoolSync("isFighting_l", res);
        }
    }

    [PunRPC]
    public void RpcSetFishermanCosmetics(string hatName, string hairName)
    {
        CosmeticRuntimeApplier.ApplyFishermanCosmeticsByName(gameObject, hatName, hairName);
    }

    public void OnPhotonInstantiate(PhotonMessageInfo info)
    {
        object[] data = info.photonView != null ? info.photonView.InstantiationData : null;
        if (data == null || data.Length == 0)
        {
            return;
        }

        string hatName = data[0] as string;
        string hairName = data.Length > 1 ? data[1] as string : string.Empty;
        CosmeticRuntimeApplier.ApplyFishermanCosmeticsByName(gameObject, hatName, hairName);
    }

    internal void OnReeling()
    {
        if (isRight)
        {
            SetTriggerSync("isReeling_r");
        }
        else if (isLeft)
        {
            SetTriggerSync("isReeling_l");
        }
    }

    internal void PlaySFX(AudioClip playClip)
    {
        fisherManSounds.clip = playClip;
        GS.Instance.SetSFXVolume(fisherManSounds);
        AudioManager.PlaySource(fisherManSounds);
    }

  
}

}