using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine.Events;
#if UNITY_EDITOR
using UnityEditor;
#endif

using PanicAtThePond.Managers;
using PanicAtThePond.Controllers;
using PanicAtThePond.Gameplay;
using PanicAtThePond.UI;
using PanicAtThePond.Data;
using PanicAtThePond.Utilities;

namespace PanicAtThePond.Shop
{
public class ShopManager : MonoBehaviour
{
    [Serializable]
    public class CosmeticPreviewRule
    {
        public string CosmeticName;
        public string PreviewSpriteName;
    }

    [Header("Main Shop Buttons")]
    public Button HatButton;
    [SerializeField] private Button RoadButton;
    public Button CheastButton;
    [SerializeField] private Button BackHatButton;
    public Button BackCheastButton;

    [Header("Fish/Fisherman Buttons")]
    public Button FishButtonCosmetic;
    [SerializeField] private Button FisherManButtonCostmetic;
    public Button Close_FishShopUi;
    [SerializeField] private Button Close_FishermanShopUI;
    public Button close_Fish_FishermanCosmeticPanelButton;

    [Header("Shop Panels")]
    public GameObject ShopItemPanel;
    [SerializeField] private GameObject HatItemsPanel;
    public GameObject FishVoyageDiagram;
    [SerializeField] private GameObject cheastPanel;
    public GameObject RoadPanel;
    [SerializeField] private TextMeshProUGUI ShopCoinText;

    [Header("Fish/Fisherman Cosmetic Panels")]
    public GameObject FishFishermanCosmeticPanel;
    [SerializeField] private GameObject FishCosmeticPanel;
    public GameObject FishermanCosmeticPanel;

    [Header("Cosmetic Category Buttons")]
    public Button FishFaceButton;
    [SerializeField] private Button FishermanFaceButton;
    public Button FishermanHatButton;

    [Header("Fisherman Cosmetic Categories")]
    public GameObject FishermanHatObject;
    [SerializeField] private GameObject FishermanHairObject;

    [Header("Cosmetic Item Opacity")]
    public Transform FishCosmeticItemsRoot;
    [SerializeField] private Transform FishermanCosmeticItemsRoot;
    [Range(0f, 1f)] public float SelectedItemOpacity = 1f;
    [Range(0f, 1f)] public float UnselectedItemOpacity = 0.35f;

    [Header("Cosmetic Cell Sprites")]
    public Sprite BoxSelectedSprite;
    [SerializeField] private Sprite BoxUnselectedSprite;

    [Header("Fish/Fisherman Dropdown")]
    public Button FishFishermanDropdownButton;
    [SerializeField] private GameObject FishFishermanDropdownList;
    public Button FishOptionButton;
    [SerializeField] private Button FishermanOptionButton;
    public Transform FishFishermanDropdownArrow;
    [SerializeField] private Text FishFishermanDropdownText;
    public TMP_Text FishFishermanDropdownTMPText;

    [Header("Hat Category Dropdown")]
    public Button HatDropdownButton;
    [SerializeField] private GameObject HatDropdownList;
    public Button HatOptionButton;
    [SerializeField] private Button FishSpeciesOptionButton;
    public Button HairOptionButton;
    [SerializeField] private Button HatHairOptionButton;
    public Transform HatDropdownArrow;
    [SerializeField] private Text HatDropdownText;
    public TMP_Text HatDropdownTMPText;
    public Image DiagramPreviewImage; // Shows "daigram preview.png" in bottom right when Fish Species selected
    public Sprite FishSpeciesMapIcon; // Shown in bottom-right Hat Icon when "Fish Species" is selected (Fish-Map-Icon.png)

    [Header("Display Preview")]
    public GameObject ShopPreviewRoot;
    [SerializeField] private GameObject FishDisplayObject;
    public GameObject[] FishDisplayObjects;
    [SerializeField] private GameObject FishermanDisplayObject;
    public Button DisplayHatButton;
    [SerializeField] private GameObject HatDisplayObject;

    [Header("Dynamic Hat Preview")]
    public bool UseDynamicHatPreviewSprites = true;
    [SerializeField] private string FishPreviewAssetFolder = "Assets/UI/Game UI/Fish preview";
    public string FishermanPreviewAssetFolder = "Assets/UI/Game UI/Fishermna Preview";
    [Header("Fisherman Hair-Coloured Preview Folders (Resources)")]
    public string FishermanRedHairPreviewFolder = "ShopUI/Fisherman Preview";
    [SerializeField] private string FishermanBlackHairPreviewFolder = "ShopUI/Fisherman Preview/Black Hair Hats Preview";
    public List<CosmeticPreviewRule> FishPreviewRules = new List<CosmeticPreviewRule>();
    [SerializeField] private List<CosmeticPreviewRule> FishermanPreviewRules = new List<CosmeticPreviewRule>();

    [Serializable]
    public class HatIconOverride
    {
        public string HatNameSubstring;
        public Vector2 AnchoredPosition;
        public Vector2 SizeDelta;
    }

    [Header("Hat Icon Preview (Bottom Right)")]
    public Vector2 DefaultHatIconAnchoredPosition = new Vector2(-244f, 154f);
    [SerializeField] private Vector2 DefaultHatIconSize = new Vector2(96f, 96f);
    // Fish hat icon: medium-small so the bottom-right preview isn't oversized.
    [SerializeField] private Vector3 HatIconScaleNormal = new Vector3(1.6f, 1.6f, 1f);
    // Fisherman hats: one scale for every hat, since each icon is now the 128x128 shop icon fitted
    // into the same square box (see ApplyHatIconOverride). 2.1 fits the gap between the HAT
    // dropdown and the panel edge; the old 3 let the wider icons run over the dropdown.
    [SerializeField] private Vector3 HatIconScaleFisherman = new Vector3(2.1f, 2.1f, 1f);
    public Vector3 HatIconScaleTurtle = new Vector3(1f, 1f, 1f);
    [Tooltip("Scale of the hair icon in the bottom-right preview (same 155 box as the fisherman hats).")]
    [SerializeField] private Vector3 HairIconScale = new Vector3(1.6f, 1.6f, 1f);

    /// <summary>The Dressing Room's "no cosmetic" sign, shown bottom-right when nothing is worn.</summary>
    private const string NoCosmeticIconResource = "ShopIcons/NoCosmetic";
    [SerializeField] private Vector2 VoyageDiagramAnchoredPosition = new Vector2(-200f, 190f);
    public Vector2 VoyageDiagramSize = new Vector2(1345f, 566f);
    [SerializeField] private Vector3 VoyageDiagramScale = new Vector3(0.1738731f, 0.1738731f, 0.1738731f);

    [Header("Dynamic Hat Overrides")]
    public List<HatIconOverride> DynamicHatOverrides = new List<HatIconOverride>()
    {
        new HatIconOverride { HatNameSubstring = "paper", AnchoredPosition = new Vector2(-110f, 70f), SizeDelta = new Vector2(96f, 96f) },
        new HatIconOverride { HatNameSubstring = "beret", AnchoredPosition = new Vector2(-110f, 70f), SizeDelta = new Vector2(96f, 96f) },
        new HatIconOverride { HatNameSubstring = "hat2", AnchoredPosition = new Vector2(-110f, 70f), SizeDelta = new Vector2(96f, 96f) },
        new HatIconOverride { HatNameSubstring = "hat", AnchoredPosition = new Vector2(-110f, 70f), SizeDelta = new Vector2(96f, 96f) },
        new HatIconOverride { HatNameSubstring = "cap", AnchoredPosition = new Vector2(-110f, 70f), SizeDelta = new Vector2(96f, 96f) },
        new HatIconOverride { HatNameSubstring = "fishing", AnchoredPosition = new Vector2(-110f, 70f), SizeDelta = new Vector2(96f, 96f) },
        new HatIconOverride { HatNameSubstring = "red hair", AnchoredPosition = new Vector2(-110f, 70f), SizeDelta = new Vector2(64f, 64f) },
        new HatIconOverride { HatNameSubstring = "black hair", AnchoredPosition = new Vector2(-110f, 70f), SizeDelta = new Vector2(64f, 64f) }
    };

    [Header("Sal-t Shop")]
    [Tooltip("Width of the 'sal-T shop' sign as a fraction of the screen width. 0 keeps the authored width. " +
             "0.15 fits the sign inside the tank frame with the client's single-line sign art. " +
             "It was 0.22 for the old 720x260 sign; the replacement art is a tighter 69x23 crop, and at " +
             "0.22 it overhung the right edge of the tank.")]
    [SerializeField] private float SaltShopSignScreenWidth = 0.15f;
    public Button SaltShopButton;
    [SerializeField] private GameObject SaltShopPanel;
    public Button SaltShopBackButton;

    /// <summary>Name of the runtime-created padlock overlay on locked cosmetic cells.</summary>
    private const string LockedHatSkullName = PanicAtThePond.Data.SceneObjectNames.LockedHatSkull;

    /// <summary>Fallback aspect for the padlock sprite (lock.png, the iron padlock, is 96x148) if it reports no height.</summary>
    private const float DefaultLockSpriteAspect = 96f / 148f;

    /// <summary>Scales below this are treated as degenerate to avoid divide-by-zero sizing.</summary>
    private const float MinimumUsableScale = 0.0001f;

    [Header("Locked Cosmetic Overlay")]
    [Tooltip("On-screen height of the 'Locked Hat Skull' padlock, in canvas units. Applied " +
             "identically in the Fish and Fisherman cosmetic panels, independent of each cell's " +
             "own rect and scale. The uniform cosmetic slot box is ~163 canvas units tall, so 114 " +
             "is the ~70% the overlay was originally meant to occupy.")]
    [SerializeField] private float lockedSkullCanvasHeight = 114f;

    [Header("Animated Shop GIF")]
    public bool autoAnimateFishingshopGif = true;
    [SerializeField] private Image SaltShopAnimatedImage;
    public string fishingshopFramesResourceFolder = "Fishingshop2Frames";
    [SerializeField] private float fishingshopFramesPerSecond = 10f;

    private bool isFishFishermanDropdownOpen;
    private bool isHatDropdownOpen;
    private bool isFishSelected;
    private bool isFishermanSelected;
    private UIImageFrameAnimator saltShopAnimator;
    private readonly List<Button> fishCosmeticItemButtons = new List<Button>();
    private readonly List<Button> fishermanCosmeticItemButtons = new List<Button>();
    private readonly List<UnityAction> fishCosmeticItemActions = new List<UnityAction>();
    private readonly List<UnityAction> fishermanCosmeticItemActions = new List<UnityAction>();
    private readonly Dictionary<Image, Sprite> displayBaseSprites = new Dictionary<Image, Sprite>();
    private readonly Dictionary<string, Sprite>[] fishPreviewSpritesByCosmetic = new Dictionary<string, Sprite>[2];
    private readonly Dictionary<string, Sprite> fishermanPreviewSpritesByCosmetic = new Dictionary<string, Sprite>();
    private readonly Dictionary<string, Sprite> previewSpritesByName = new Dictionary<string, Sprite>();
    private List<Sprite> orderedFishermanHatPreviewSprites;
    private bool previewMapsBuilt;
    private const string FishermanPreviewHairModePrefKey = "FishermanPreviewHairMode";
    private const string FishermanHairModeRed = "red";
    private const string FishermanHairModeBlack = "black";
    private List<Sprite> redHairHatPreviewSprites;
    private List<Sprite> blackHairHatPreviewSprites;
    private const string FishHatPreviewChildName = "Applied Fish Hat Cosmetic Preview";
    private const string FishDisplayModeHat = "Hats";
    private const string FishDisplayModeSpecies = "Fish Species";
    private const string FishermanDisplayModeHat = "Hats";
    private const string FishermanDisplayModeHair = "Hairstyles";
    private const string FishermanHeadphonePreviewResourcePath = "ShopUI/Fisherman Preview/Fishermna headphone hat";
    private static readonly Color SelectedCellOutlineColor = new Color(0.12f, 0.55f, 1f, 1f);
    private static readonly Vector2 SelectedCellOutlineDistance = new Vector2(3f, -3f);
    private string selectedFishDisplayMode = FishDisplayModeSpecies;
    private string selectedFishermanDisplayMode = FishermanDisplayModeHat;
    private LocalPlayManager shopLocalPlayManager;
    private SaltShopUI saltShopUI;
    // Activation state of every customization page (and shop-background sibling) at the moment the
    // Sal-T shop was opened, so Back / Close can restore it instead of guessing.
    private readonly Dictionary<GameObject, bool> saltShopReturnState = new Dictionary<GameObject, bool>();
    // Ancestors of the shop panel: forced on while the shop is open, restored afterwards.
    private readonly Dictionary<GameObject, bool> saltShopAncestorState = new Dictionary<GameObject, bool>();
    private bool useLegacyHatDropdownLabel;
    private bool isEnteringShop = false;

    // True once the user has engaged fish hats in the current shop visit (opened Hat mode or picked a
    // hat). While true, the Fish Species preview keeps showing the equipped hat — preserved across
    // Hat<->Fish Species switches and species arrow-cycling. Reset to false on every fresh shop open
    // (see LocalPlayManager.OnEnable) so the fish starts PLAIN until the user actually engages a hat.
    private static bool fishHatPreviewActiveThisSession;

    public static void ResetFishHatPreviewSession()
    {
        fishHatPreviewActiveThisSession = false;
    }

    private void Awake()
    {
        ResolvePanelReferences();
        ResolveCloseButton();
        ResolveCosmeticCategoryReferences();
        ResolveCosmeticItemRoots();
        ResolveShopPreviewReferences();
        ResolveFishDisplayObjects();
        ResolvePreviewAssetFolderPaths();
        ConfigureHatDropdownLabels();

        AddButtonListener(HatButton, HatShopUI);
        AddButtonListener(RoadButton, RoadShopUI);
        AddButtonListener(BackHatButton, BackHatPanelUI);
        AddButtonListener(CheastButton, CheastShopUI);
        AddButtonListener(BackCheastButton, BackCheastPanelUI);
        AddButtonListener(FishButtonCosmetic, FishShopUI);
        AddButtonListener(FisherManButtonCostmetic, FishermanShopUI);
        AddButtonListener(Close_FishShopUi, CloseFishShopUI);
        AddButtonListener(Close_FishermanShopUI, CloseFishermanShopUI);
        AddButtonListener(close_Fish_FishermanCosmeticPanelButton, CloseFishFishermanShopUI);
        AddButtonListener(FishFishermanDropdownButton, ToggleFishFishermanDropdown);
        AddButtonListener(FishOptionButton, SelectFishDisplay);
        AddButtonListener(FishermanOptionButton, SelectFishermanDisplay);
        AddButtonListener(DisplayHatButton, SelectHatDisplay);
        AddButtonListener(HatDropdownButton, ToggleHatDropdown);
        AddButtonListener(HatOptionButton, SelectHatOption);
        AddButtonListener(FishSpeciesOptionButton, SelectFishSpeciesOption);
        // Scene wiring: HairOptionButton = "hat Button Fisherman", HatHairOptionButton = "Hair Button Fisherman."
        AddButtonListener(HairOptionButton, SelectHatHairOption);
        AddButtonListener(HatHairOptionButton, SelectHairOption);
        AddButtonListener(FishFaceButton, SelectFishHatCategory);
        AddButtonListener(FishermanFaceButton, SelectFishermanHairCategory);
        AddButtonListener(FishermanHatButton, SelectFishermanHatCategory);
        AddButtonListener(SaltShopButton, OpenSaltShop);
        // Despite the field name, this is wired to "CloseButton (Legacy)" in the Dash scene, so it
        // keeps its close behaviour. The PDF's Back / Close signs are built by SaltShopUI.
        AddButtonListener(SaltShopBackButton, CloseSaltShop);

        RegisterCosmeticItemButtons();
    }

    private void Start()
    {
        isFishSelected = true;
        UpdateDisplayedDropdownOptions();
        
        SetActiveIfNotNull(FishVoyageDiagram, false);
        SetActiveIfNotNull(FishFishermanDropdownList, false);
        SetActiveIfNotNull(HatDropdownList, false);
        SetDisplayControlLabel(selectedFishDisplayMode);
        SetupAnimatedSaltShopGif();
        SetActiveIfNotNull(SaltShopPanel, false);
        StartCoroutine(FetchCoinsForShop());
        LoadDiagramPreviewSprite();
        RefreshBottomRightPreview();
        ApplySaltShopSignSprite();
        UpdateCosmeticLockOverlays();
        CosmeticUnlocks.OnUnlocksChanged += UpdateCosmeticLockOverlays;
    }

    /// <summary>
    /// PDF 1.1.8: the customization screen's shop button now uses the pixel "sal-T shop" sign, and
    /// clicking it opens the Sal-T shop. The sprite lives in Resources/ShopUI/SaltShop; if it is
    /// missing the old art stays.
    ///
    /// The button's rect (132x112) is far squarer than the sign sprite (720x260), so preserveAspect
    /// was letterboxing the sign into the top of an oversized, mostly-empty hit box — it rendered
    /// small and was clickable well below the visible sign. Resize the rect to the sprite's own
    /// aspect at the width the PDF mockup shows (~22% of the screen), so the sign is drawn at the
    /// reference size and the clickable area is exactly the sign.
    /// </summary>
    private void ApplySaltShopSignSprite()
    {
        if (SaltShopButton == null)
        {
            return;
        }

        Sprite signSprite = Resources.Load<Sprite>("ShopUI/SaltShop/salt_shop_sign");
        Image buttonImage = SaltShopButton.image != null
            ? SaltShopButton.image
            : SaltShopButton.GetComponent<Image>();
        if (signSprite == null || buttonImage == null)
        {
            return;
        }

        buttonImage.sprite = signSprite;
        buttonImage.preserveAspect = true;
        ResizeToSpriteAspect((RectTransform)SaltShopButton.transform, signSprite, SaltShopSignScreenWidth);
    }

    /// <summary>
    /// Sets <paramref name="rect"/> to <paramref name="sprite"/>'s aspect ratio, sized so it covers
    /// <paramref name="screenWidthFraction"/> of the canvas width once every parent scale in the
    /// chain is taken into account. Falls back to keeping the authored width when the canvas or the
    /// sprite cannot be measured.
    /// </summary>
    private static void ResizeToSpriteAspect(RectTransform rect, Sprite sprite, float screenWidthFraction)
    {
        if (rect == null || sprite == null || sprite.rect.height <= 0f)
        {
            return;
        }

        float aspect = sprite.rect.width / sprite.rect.height;
        float width = rect.sizeDelta.x;

        Canvas canvas = rect.GetComponentInParent<Canvas>(true);
        if (canvas != null && screenWidthFraction > 0f)
        {
            RectTransform canvasRect = (RectTransform)canvas.rootCanvas.transform;

            // `canvasRect.rect.width` is in CANVAS units (1920 here), so the divisor must be this
            // rect's scale RELATIVE TO THE CANVAS — not its absolute world scale.
            //
            // On a ScreenSpaceOverlay canvas lossyScale is ~1, so using it raw happened to work.
            // This project's canvas is ScreenSpaceCamera, where the canvas transform is scaled to
            // ~0.01 to map 1920px onto ~19.2 world units. Dividing canvas units by that world scale
            // mixed the two spaces and blew the Sal-T sign up to 22809x8236, covering the whole
            // screen with an opaque sprite — the "white shop screen" bug.
            float canvasScale = canvasRect.lossyScale.x;
            float totalScale = rect.lossyScale.x;
            if (canvasScale > 0.0001f)
            {
                totalScale /= canvasScale;
            }

            if (canvasRect.rect.width > 0f && totalScale > 0.0001f)
            {
                width = (canvasRect.rect.width * screenWidthFraction) / totalScale;
            }
        }

        rect.sizeDelta = new Vector2(width, width / aspect);
    }

    /// <summary>
    /// PDF 1.1.8 "new skull": overlays the skull padlock on every customization hat cell whose
    /// hat is priced in shop_config.json and not yet unlocked. Locked hats cannot be equipped.
    /// </summary>
    private void UpdateCosmeticLockOverlays()
    {
        UpdateCosmeticLockOverlays(fishCosmeticItemButtons);
        UpdateCosmeticLockOverlays(fishermanCosmeticItemButtons);
    }

    private void UpdateCosmeticLockOverlays(List<Button> buttons)
    {
        if (buttons == null)
        {
            return;
        }

        Sprite lockSprite = Resources.Load<Sprite>("ShopUI/SaltShop/lock");
        for (int i = 0; i < buttons.Count; i++)
        {
            Button button = buttons[i];
            if (button == null)
            {
                continue;
            }

            Sprite sprite = GetButtonSprite(button);
            bool locked = sprite != null && IsHatLockedInShop(sprite.name);

            Transform existing = button.transform.Find(LockedHatSkullName);
            if (locked)
            {
                if (existing == null && lockSprite != null)
                {
                    GameObject overlayGo = new GameObject(LockedHatSkullName, typeof(RectTransform));
                    RectTransform newRect = (RectTransform)overlayGo.transform;
                    newRect.SetParent(button.transform, false);
                    newRect.anchorMin = new Vector2(0.5f, 0.5f);
                    newRect.anchorMax = new Vector2(0.5f, 0.5f);
                    newRect.anchoredPosition = Vector2.zero;
                    newRect.localScale = Vector3.one;
                    Image overlayImage = overlayGo.AddComponent<Image>();
                    overlayImage.sprite = lockSprite;
                    overlayImage.preserveAspect = true;
                    overlayImage.raycastTarget = false;
                    newRect.SetAsLastSibling();
                    existing = newRect;
                }

                // Re-applied every refresh, not just on creation: overlays spawned before this ran
                // would otherwise keep whatever size they were first given.
                ApplyLockedSkullSize(existing as RectTransform, lockSprite);
            }
            else if (existing != null)
            {
                Destroy(existing.gameObject);
            }
        }
    }

    /// <summary>
    /// Sizes the locked-hat skull so it renders at the same on-screen height in every cosmetic
    /// cell, in both the Fish and Fisherman panels.
    ///
    /// <para>This has to divide out the parent cell's scale. The cosmetic cells are hand-authored
    /// and carry wildly different — and <b>non-uniform</b> — local scales (roughly 0.47x to 2.5x,
    /// with x != y). The previous implementation sized the overlay from the cell's own rect, so it
    /// inherited that scale: skulls rendered anywhere from ~56 to ~172 canvas units tall and were
    /// stretched differently in each cell. Compensating per-axis fixes both the size and the
    /// distortion.</para>
    /// </summary>
    /// <param name="overlayRect">The skull overlay's RectTransform. Ignored when null.</param>
    /// <param name="lockSprite">The padlock sprite, used for its aspect ratio. Ignored when null.</param>
    private void ApplyLockedSkullSize(RectTransform overlayRect, Sprite lockSprite)
    {
        if (overlayRect == null || lockSprite == null)
        {
            return;
        }

        Transform parent = overlayRect.parent;
        if (parent == null)
        {
            return;
        }

        Canvas canvas = overlayRect.GetComponentInParent<Canvas>();
        Transform canvasTransform = canvas != null ? canvas.rootCanvas.transform : null;
        Vector3 canvasScale = canvasTransform != null ? canvasTransform.lossyScale : Vector3.one;
        Vector3 parentScale = parent.lossyScale;

        // Cancel any rotation the cell carries. 'cosmeteic Orange hat' sits at -32.58 degrees while
        // every other cell is 0, which tilted only that cell's padlock. Matching the canvas's world
        // rotation keeps the skull upright no matter how the cell beneath it is oriented.
        overlayRect.rotation = canvasTransform != null ? canvasTransform.rotation : Quaternion.identity;

        // The cell's scale expressed in canvas units. Dividing by it makes the rendered size depend
        // only on lockedSkullCanvasHeight, never on the cell.
        float ratioX = SafeScaleRatio(parentScale.x, canvasScale.x);
        float ratioY = SafeScaleRatio(parentScale.y, canvasScale.y);

        float aspect = lockSprite.rect.height > 0f
            ? lockSprite.rect.width / lockSprite.rect.height
            : DefaultLockSpriteAspect;

        float height = Mathf.Max(1f, lockedSkullCanvasHeight);
        overlayRect.localScale = Vector3.one;
        overlayRect.sizeDelta = new Vector2(height * aspect / ratioX, height / ratioY);
    }

    /// <summary>
    /// Returns <paramref name="scale"/> relative to <paramref name="reference"/>, guarding against
    /// the degenerate zero/near-zero scales that would otherwise produce an infinite sizeDelta.
    /// </summary>
    private static float SafeScaleRatio(float scale, float reference)
    {
        if (Mathf.Abs(reference) < MinimumUsableScale)
        {
            return 1f;
        }

        float ratio = scale / reference;
        return Mathf.Abs(ratio) < MinimumUsableScale ? 1f : ratio;
    }

    private static bool IsHatLockedInShop(string hatId)
    {
        ShopConfig config = ShopConfig.Load();
        if (config == null)
        {
            return false; // without a config nothing is treated as purchasable/locked
        }

        ShopConfig.HatEntry entry = config.FindHat(hatId);
        return entry != null && !entry.unlockedByDefault && !CosmeticUnlocks.IsUnlocked(hatId);
    }

    private void OnDestroy()
    {
        CosmeticUnlocks.OnUnlocksChanged -= UpdateCosmeticLockOverlays;
        RemoveButtonListener(HatButton, HatShopUI);
        RemoveButtonListener(RoadButton, RoadShopUI);
        RemoveButtonListener(BackHatButton, BackHatPanelUI);
        RemoveButtonListener(CheastButton, CheastShopUI);
        RemoveButtonListener(BackCheastButton, BackCheastPanelUI);
        RemoveButtonListener(FishButtonCosmetic, FishShopUI);
        RemoveButtonListener(FisherManButtonCostmetic, FishermanShopUI);
        RemoveButtonListener(Close_FishShopUi, CloseFishShopUI);
        RemoveButtonListener(Close_FishermanShopUI, CloseFishermanShopUI);
        RemoveButtonListener(close_Fish_FishermanCosmeticPanelButton, CloseFishFishermanShopUI);
        RemoveButtonListener(FishFishermanDropdownButton, ToggleFishFishermanDropdown);
        RemoveButtonListener(FishOptionButton, SelectFishDisplay);
        RemoveButtonListener(FishermanOptionButton, SelectFishermanDisplay);
        RemoveButtonListener(DisplayHatButton, SelectHatDisplay);
        RemoveButtonListener(HatDropdownButton, ToggleHatDropdown);
        RemoveButtonListener(HatOptionButton, SelectHatOption);
        RemoveButtonListener(FishSpeciesOptionButton, SelectFishSpeciesOption);
        RemoveButtonListener(HairOptionButton, SelectHatHairOption);
        RemoveButtonListener(HatHairOptionButton, SelectHairOption);
        RemoveButtonListener(FishFaceButton, SelectFishHatCategory);
        RemoveButtonListener(FishermanFaceButton, SelectFishermanHairCategory);
        RemoveButtonListener(FishermanHatButton, SelectFishermanHatCategory);
        RemoveButtonListener(SaltShopButton, OpenSaltShop);
        RemoveButtonListener(SaltShopBackButton, CloseSaltShop);
        RemoveCosmeticItemButtonListeners(fishCosmeticItemButtons, fishCosmeticItemActions);
        RemoveCosmeticItemButtonListeners(fishermanCosmeticItemButtons, fishermanCosmeticItemActions);
    }

    private IEnumerator FetchCoinsForShop()
    {
        if (PlayFabManager.Instance == null || ShopCoinText == null)
        {
            yield break;
        }

        while (!PlayFabManager.Instance.IsLoggedIn)
        {
            yield return null;
        }

        PlayFabManager.Instance.GetCurrency(amount =>
        {
            ShopCoinText.text = amount.ToString();
        });
    }

    public void HatShopUI()
    {
        OpenShopItemPanel();
        SetActiveIfNotNull(HatItemsPanel, true);
        SetActiveIfNotNull(FishVoyageDiagram, false);
        SetActiveIfNotNull(cheastPanel, false);
        SetActiveIfNotNull(RoadPanel, false);
        SetActiveIfNotNull(FishFishermanCosmeticPanel, true);
        SetActiveIfNotNull(FishCosmeticPanel, false);
        SetActiveIfNotNull(FishermanCosmeticPanel, false);
    }

    public void RoadShopUI()
    {
        OpenShopItemPanel();
        SetActiveIfNotNull(HatItemsPanel, false);
        SetActiveIfNotNull(FishVoyageDiagram, true);
        SetActiveIfNotNull(RoadPanel, true);
        SetActiveIfNotNull(cheastPanel, false);
        CloseFishFishermanShopUI();
    }

    public void CheastShopUI()
    {
        OpenShopItemPanel();
        SetActiveIfNotNull(HatItemsPanel, false);
        SetActiveIfNotNull(FishVoyageDiagram, false);
        SetActiveIfNotNull(RoadPanel, false);
        SetActiveIfNotNull(cheastPanel, true);
        CloseFishFishermanShopUI();
    }

    public void FishShopUI()
    {
        OpenShopItemPanel();
        SetActiveIfNotNull(HatItemsPanel, false);
        SetActiveIfNotNull(cheastPanel, false);
        SetActiveIfNotNull(RoadPanel, false);
        SetActiveIfNotNull(FishFishermanCosmeticPanel, true);
        SetActiveIfNotNull(FishCosmeticPanel, true);
        SetActiveIfNotNull(FishermanCosmeticPanel, false);
        SelectFishDisplay();
    }

    public void FishermanShopUI()
    {
        OpenShopItemPanel();
        SetActiveIfNotNull(HatItemsPanel, false);
        SetActiveIfNotNull(FishVoyageDiagram, false);
        SetActiveIfNotNull(cheastPanel, false);
        SetActiveIfNotNull(RoadPanel, false);
        SetActiveIfNotNull(FishFishermanCosmeticPanel, true);
        SetActiveIfNotNull(FishCosmeticPanel, false);
        SetActiveIfNotNull(FishermanCosmeticPanel, true);
        SelectFishermanDisplay();
    }

    public void fishermanShopUI()
    {
        FishermanShopUI();
    }

    public void BackHatPanelUI()
    {
        SetActiveIfNotNull(HatItemsPanel, false);
        SetActiveIfNotNull(ShopItemPanel, false);
        SetActiveIfNotNull(FishVoyageDiagram, false);
        SetActiveIfNotNull(RoadPanel, false);
        CloseFishFishermanShopUI();
    }

    public void BackCheastPanelUI()
    {
        SetActiveIfNotNull(cheastPanel, false);
    }

    public void CloseFishShopUI()
    {
        SetActiveIfNotNull(FishCosmeticPanel, false);
    }

    public void CloseFishermanShopUI()
    {
        SetActiveIfNotNull(FishermanCosmeticPanel, false);
        SetActiveIfNotNull(FishermanHairObject, false);
        SetActiveIfNotNull(FishermanHatObject, false);
    }

    public void CloseFishFishermanShopUI()
    {
        isFishSelected = false;
        isFishermanSelected = false;
        SetActiveIfNotNull(FishFishermanCosmeticPanel, false);
        SetActiveIfNotNull(FishCosmeticPanel, false);
        SetActiveIfNotNull(FishermanCosmeticPanel, false);
        SetActiveIfNotNull(FishermanHairObject, false);
        SetActiveIfNotNull(FishermanHatObject, false);
        CloseFishFishermanDropdown();
        CloseHatDropdown();
        SetActiveIfNotNull(ShopItemPanel, false);
    }

    public void CloseFish_FishermanShopUI()
    {
        CloseFishFishermanShopUI();
    }

    public void ToggleFishFishermanDropdown()
    {
        SetFishFishermanDropdownOpen(!isFishFishermanDropdownOpen);
    }

    public void ToggleHatDropdown()
    {
        UpdateDisplayedDropdownOptions();
        SetHatDropdownOpen(!isHatDropdownOpen);
    }

    public void SelectFishDisplay()
    {
        EnsureShopPreviewRootActive();
        isFishSelected = true;
        isFishermanSelected = false;
        SetDisplayMode("Fish", true, false, IsFishHatModeSelected());
        ClearFishermanHatFromDisplay();
        HideFishVoyageDiagramPreview();
        UpdateDisplayedDropdownOptions();
        ApplySelectedFishDisplayMode();
        CloseFishFishermanDropdown();
    }

    public void SelectFishermanDisplay()
    {
        EnsureShopPreviewRootActive();
        isFishermanSelected = true;
        isFishSelected = false;
        SetDisplayMode("Fisherman", false, true, IsFishermanHatModeSelected());
        ClearFishHatFromDisplay();
        HideFishVoyageDiagramPreview();
        UpdateDisplayedDropdownOptions();
        ApplySelectedFishermanDisplayMode();
        CloseFishFishermanDropdown();
    }

    public void SelectHatDisplay()
    {
        CloseFishFishermanDropdown();
        CloseHatDropdown();
    }

    public void SelectFishermanHairCategory()
    {
        isFishermanSelected = true;
        isFishSelected = false;
        selectedFishermanDisplayMode = FishermanDisplayModeHair;
        SetActiveIfNotNull(FishermanHairObject, true);
        SetActiveIfNotNull(FishermanHatObject, false);
        SetActiveIfNotNull(FishermanCosmeticPanel, true);
        SetActiveIfNotNull(FishCosmeticPanel, false);
        CloseHatDropdown();
        ApplySelectedFishermanDisplayMode();
        ResetAllCosmeticSelections();
    }

    public void SelectFishermanHatCategory()
    {
        isFishermanSelected = true;
        isFishSelected = false;
        selectedFishermanDisplayMode = FishermanDisplayModeHat;
        SetActiveIfNotNull(FishermanHatObject, true);
        SetActiveIfNotNull(FishermanHairObject, false);
        SetActiveIfNotNull(FishermanCosmeticPanel, true);
        SetActiveIfNotNull(FishCosmeticPanel, false);
        CloseHatDropdown();
        ApplySelectedFishermanDisplayMode();
        ResetAllCosmeticSelections();
    }

    public void SelectFishHatCategory()
    {
        fishHatPreviewActiveThisSession = true;
        isFishSelected = true;
        isFishermanSelected = false;
        selectedFishDisplayMode = FishDisplayModeHat;
        SetActiveIfNotNull(FishCosmeticPanel, true);
        SetActiveIfNotNull(FishermanCosmeticPanel, false);
        CloseHatDropdown();
        ApplySelectedFishDisplayMode();
        ResetAllCosmeticSelections();
    }

    public void HideFishFishermanDisplay()
    {
        SetDisplayMode(string.Empty, false, false, false);
    }

    private void ResetAllCosmeticSelections()
    {
        ShopCosmeticSelector[] selectors = FindObjectsByType<ShopCosmeticSelector>(
            FindObjectsInactive.Include);
        foreach (var selector in selectors)
        {
            selector.ResetSelection();
        }
    }

    public void OpenSaltShop()
    {
        // NOTE: deliberately does NOT call OpenShopItemPanel() any more. That method force-resets the
        // player's chosen fish to Bass (PlayerPrefs SelectedFish = 0) as part of *entering* the
        // customization screen; running it again on the way into the Sal-T shop silently threw away
        // the player's fish selection. CaptureSaltShopReturnState/HideCustomizationPagesForSaltShop
        // switch the shop's ancestors on instead, without touching the player's selections.
        CaptureSaltShopReturnState();
        HideCustomizationPagesForSaltShop();

        SetActiveIfNotNull(SaltShopPanel, true);
        CloseFishFishermanDropdown();
        CloseHatDropdown();
        PlaySaltShopGif();
        OpenSaltShopStoreFront();
    }

    /// <summary>
    /// Records the exact on/off state of everything the Sal-T shop is about to disturb, so Back can
    /// put the player back on the page they came from (PDF 1.1.8: "Back sign - This will take them
    /// back to the last page"). Back used to just force the Fish/Fisherman cosmetic panel on,
    /// regardless of where the shop had actually been opened from.
    ///
    /// It walks from the shop background up to the Canvas and, at every level, records and hides
    /// each sibling that is NOT on the path down to the shop. The Sal-T sign lives on a different
    /// Canvas-level screen ("Shop") from the shop background ("ShopItemsPanel"), so without this the
    /// customization screen stayed switched on and its buttons drew on top of the shop art.
    /// Ancestors themselves are recorded too and forced on, because the shop cannot show while one
    /// of its parents is off.
    /// </summary>
    private void CaptureSaltShopReturnState()
    {
        if (SaltShopPanel == null)
        {
            return;
        }

        // Re-entering while already open must not overwrite the saved state with the state the shop
        // itself put the UI into — that would make Back restore the shop instead of the last page.
        if (saltShopReturnState.Count > 0 || saltShopAncestorState.Count > 0)
        {
            return;
        }

        saltShopReturnState.Clear();
        saltShopAncestorState.Clear();

        // Deliberately scoped: only the pages that actually sit on top of the shop are touched.
        // (An earlier version walked every level up to the Canvas and hid all its children, which is
        // far too broad — it can switch off unrelated screens and managers.)

        // 1. Sibling pages of the shop background inside ShopItemsPanel.
        Transform shopParent = SaltShopPanel.transform.parent;
        if (shopParent != null)
        {
            for (int i = 0; i < shopParent.childCount; i++)
            {
                GameObject sibling = shopParent.GetChild(i).gameObject;
                if (sibling != SaltShopPanel && !saltShopReturnState.ContainsKey(sibling))
                {
                    saltShopReturnState.Add(sibling, sibling.activeSelf);
                }
            }

            // ShopItemsPanel is the shop's parent — it has to be on for the shop to render.
            saltShopAncestorState[shopParent.gameObject] = shopParent.gameObject.activeSelf;
        }

        // 2. The customization screen that hosts the Sal-T sign. It is a separate Canvas-level
        //    screen, so leaving it on drew its buttons over the shop art.
        GameObject customizationScreen = GetCustomizationScreenRoot();
        if (customizationScreen != null && customizationScreen != SaltShopPanel &&
            !saltShopReturnState.ContainsKey(customizationScreen))
        {
            saltShopReturnState.Add(customizationScreen, customizationScreen.activeSelf);
        }

        // 3. The legacy close button is a CHILD of the shop background, so the sibling sweep above
        //    never reaches it — it is the orange box that kept showing under the new "back" sign.
        //    SaltShopUI draws the real Back / Close signs, so this one is redundant.
        if (SaltShopBackButton != null)
        {
            GameObject legacy = SaltShopBackButton.gameObject;
            if (!saltShopReturnState.ContainsKey(legacy))
            {
                saltShopReturnState.Add(legacy, legacy.activeSelf);
            }
        }
    }

    private void HideCustomizationPagesForSaltShop()
    {
        foreach (KeyValuePair<GameObject, bool> entry in saltShopReturnState)
        {
            SetActiveIfNotNull(entry.Key, false);
        }
        foreach (KeyValuePair<GameObject, bool> entry in saltShopAncestorState)
        {
            SetActiveIfNotNull(entry.Key, true);
        }
    }

    private void RestoreSaltShopReturnState()
    {
        foreach (KeyValuePair<GameObject, bool> entry in saltShopReturnState)
        {
            SetActiveIfNotNull(entry.Key, entry.Value);
        }
        foreach (KeyValuePair<GameObject, bool> entry in saltShopAncestorState)
        {
            SetActiveIfNotNull(entry.Key, entry.Value);
        }
        saltShopReturnState.Clear();
        saltShopAncestorState.Clear();
    }

    /// <summary>
    /// Attaches/refreshes the JSON-driven store front (rotation items, prices, buy popup) on top
    /// of the Sal-T shop background. Content comes from SaltShopClientState (server payload).
    /// </summary>
    private void OpenSaltShopStoreFront()
    {
        if (SaltShopPanel == null)
        {
            return;
        }

        if (saltShopUI == null)
        {
            saltShopUI = SaltShopPanel.GetComponent<SaltShopUI>();
            if (saltShopUI == null)
            {
                saltShopUI = SaltShopPanel.AddComponent<SaltShopUI>();
            }
        }

        saltShopUI.Open(this);
    }

    /// <summary>
    /// PDF 1.1.8: "Back sign - This will take them back to the last page." Restores the exact
    /// customization-screen page the player opened the Sal-T shop from.
    /// </summary>
    public void BackFromSaltShop()
    {
        SetActiveIfNotNull(SaltShopPanel, false);
        RestoreSaltShopReturnState();
    }

    /// <summary>
    /// PDF 1.1.8: "Close Sign - Will take them back to the lobby." Leaves the shop entirely, so the
    /// customization pages are put back in their pre-shop state rather than left half-open behind
    /// the closed shop root.
    /// </summary>
    public void CloseSaltShop()
    {
        SetActiveIfNotNull(SaltShopPanel, false);
        // Put everything back first so nothing is left half-open behind the closed shop, then shut
        // the whole customization flow down so the player lands on the lobby rather than on the page
        // they happened to come from.
        RestoreSaltShopReturnState();
        CloseFishFishermanShopUI();
        SetActiveIfNotNull(ShopItemPanel, false);
        SetActiveIfNotNull(GetCustomizationScreenRoot(), false);
    }

    /// <summary>
    /// The Canvas-level screen that hosts the "sal-T shop" sign (named "Shop" in the Dash scene).
    /// Closing it is what actually returns the player to the lobby.
    /// </summary>
    private GameObject GetCustomizationScreenRoot()
    {
        if (SaltShopButton == null)
        {
            return null;
        }

        Canvas canvas = SaltShopButton.GetComponentInParent<Canvas>(true);
        Transform canvasTransform = canvas != null ? canvas.rootCanvas.transform : null;
        if (canvasTransform == null)
        {
            return null;
        }

        Transform node = SaltShopButton.transform;
        while (node != null && node.parent != null && node.parent != canvasTransform)
        {
            node = node.parent;
        }
        return node != null && node.parent == canvasTransform ? node.gameObject : null;
    }

    private void OpenShopItemPanel()
    {
        isEnteringShop = true;
        SetActiveIfNotNull(ShopItemPanel, true);
        EnsureShopPreviewRootActive();

        // Always show Fish 1 (bass) when entering the shop
        PlayerPrefs.SetInt(LocalPlayManager.SelectedFishPrefKey, 0);
        LocalPlayManager.SetRuntimeSelectedFishIndex(0);
        PlayerPrefs.Save();

        selectedFishDisplayMode = FishDisplayModeSpecies;
        SelectFishDisplay();
        ForceShopEntryBassPreview();

        StartCoroutine(ClearFishHatAfterDelay());
    }

    private System.Collections.IEnumerator ClearFishHatAfterDelay()
    {
        yield return null; // Wait for LocalPlayManager.OnEnable to finish
        if (shopLocalPlayManager != null)
        {
            shopLocalPlayManager.RestoreOriginalFishSprites();
        }

        ForceShopEntryBassPreview();
        isEnteringShop = false;
    }

    private void ForceShopEntryBassPreview()
    {
        ResolveFishDisplayObjects();
        PlayerPrefs.SetInt(LocalPlayManager.SelectedFishPrefKey, 0);
        LocalPlayManager.SetRuntimeSelectedFishIndex(0);
        PlayerPrefs.Save();
        if (shopLocalPlayManager != null)
        {
            shopLocalPlayManager.ApplyFishSelectionFromShop(0);
        }

        if (FishDisplayObjects != null && FishDisplayObjects.Length > 0)
        {
            for (int i = 0; i < FishDisplayObjects.Length; i++)
            {
                SetActiveIfNotNull(FishDisplayObjects[i], i == 0);
                ClearFishHatFromDisplayObject(FishDisplayObjects[i]);
            }
        }
        else
        {
            ClearFishHatFromDisplayObject(FishDisplayObject);
        }

        // Force Fish 1's Image component to exactly "ShopUI/Fish preview/bass"
        if (FishDisplayObjects != null && FishDisplayObjects.Length > 0)
        {
            TrySetFishDisplaySprite(FishDisplayObjects[0], "ShopUI/Fish preview/bass");
        }
        else
        {
            TrySetFishDisplaySprite(FishDisplayObject, "ShopUI/Fish preview/bass");
        }
    }

    private void EnsureShopPreviewRootActive()
    {
        SetActiveIfNotNull(ShopPreviewRoot, true);
    }

    private void ResolveShopPreviewReferences()
    {
        if (ShopPreviewRoot == null)
        {
            ShopPreviewRoot = FindGameObjectByNames(transform.root, "Shop");
        }

        if (ShopPreviewRoot != null && shopLocalPlayManager == null)
        {
            shopLocalPlayManager = ShopPreviewRoot.GetComponent<LocalPlayManager>();
        }

        // Mark the shop-preview instance so Fish 1 starts plain on shop entry; later refreshes
        // can show the saved fish-hat composite while browsing Fish Species.
        if (shopLocalPlayManager != null)
        {
            shopLocalPlayManager.IsShopPreview = true;
        }

        if (FishermanDisplayObject == null && ShopPreviewRoot != null)
        {
            FishermanDisplayObject = FindGameObjectByNames(
                ShopPreviewRoot.transform,
                "FisherMan yellow hat",
                "Fisherman yellow hat",
                "Fisherman Display",
                "FishermanDisplay");
        }
    }

    private void ConfigureHatDropdownLabels()
    {
        useLegacyHatDropdownLabel = HatDropdownTMPText == null && HatDropdownText != null;

        if (HatDropdownTMPText != null && HatDropdownText != null)
        {
            HatDropdownText.gameObject.SetActive(false);
            useLegacyHatDropdownLabel = false;
        }
    }

    private void SetDisplayMode(string label, bool showFish, bool showFisherman, bool showHat)
    {
        SetFishDisplayVisible(showFish && !showFisherman);
        if (showFisherman)
        {
            ShowFishermanDisplayOnly();
        }
        else
        {
            SetActiveIfNotNull(FishermanDisplayObject, false);
        }
        SetActiveIfNotNull(HatDisplayObject, true);
        SetDropdownLabel(label);
        CloseFishFishermanDropdown();
    }

    private void ShowFishermanDisplayOnly()
    {
        SetFishDisplayVisible(false);
        SetActiveIfNotNull(FishermanDisplayObject, true);
    }

    private void ApplySelectedFishDisplayMode()
    {
        SetDisplayControlLabel(selectedFishDisplayMode);
        bool showSpecies = IsFishSpeciesModeSelected();
        SetActiveIfNotNull(HatDisplayObject, true);

        if (showSpecies)
        {
            RefreshSelectedFishDisplay();
            ShowFishVoyageDiagramPreview();
            return;
        }

        ApplySavedFishHatToDisplay();
        RefreshBottomRightPreview();
    }

    private void ApplySelectedFishermanDisplayMode()
    {
        SetActiveIfNotNull(FishVoyageDiagram, false);
        SetDisplayControlLabel(selectedFishermanDisplayMode);
        SetActiveIfNotNull(HatDisplayObject, true);

        if (IsFishermanHatModeSelected())
        {
            SetActiveIfNotNull(FishermanHatObject, true);
            SetActiveIfNotNull(FishermanHairObject, false);
            SetActiveIfNotNull(FishermanCosmeticPanel, true);
            SetActiveIfNotNull(FishCosmeticPanel, false);
        }
        else
        {
            SetActiveIfNotNull(FishermanHairObject, true);
            SetActiveIfNotNull(FishermanHatObject, false);
            SetActiveIfNotNull(FishermanCosmeticPanel, true);
            SetActiveIfNotNull(FishCosmeticPanel, false);
        }

        if (IsFishermanHatModeSelected())
        {
            ShowCurrentFishermanPreview();
        }
        else
        {
            // Hair mode: show the current hair colour (full-body preview + hair icon bottom-right).
            ShowFishermanHairColorPreview(IsBlackHairModeSelected());
        }
    }

    private void ApplySavedFishermanDisplayModeSprite()
    {
        Sprite selectedSprite = IsFishermanHatModeSelected()
            ? CosmeticRuntimeApplier.GetSelectedFishermanHat()
            : CosmeticRuntimeApplier.GetSelectedFishermanHair();

        if (selectedSprite == null)
        {
            if (IsFishermanHatModeSelected() && TryShowDefaultFishermanHatPreview())
            {
                return;
            }

            ClearFishermanHatFromDisplay();
            return;
        }

        ApplySelectedFishermanHatToDisplay(selectedSprite);
    }

    private bool TryShowDefaultFishermanHatPreview()
    {
        List<Sprite> previewSprites = GetOrderedFishermanHatPreviewSprites();
        if (previewSprites.Count == 0 || FishermanDisplayObject == null)
        {
            return false;
        }

        Image fishermanImage = FishermanDisplayObject.GetComponent<Image>();
        if (fishermanImage == null)
        {
            return false;
        }

        fishermanImage.sprite = previewSprites[0];
        fishermanImage.preserveAspect = true;
        RefreshBottomRightPreview();
        return true;
    }

    private void RefreshSelectedFishDisplay()
    {
        ResolveFishDisplayObjects();
        if (FishDisplayObjects != null && FishDisplayObjects.Length > 0)
        {
            int selectedFish = Mathf.Clamp(LocalPlayManager.GetSelectedFishIndex(), 0, FishDisplayObjects.Length - 1);
            for (int i = 0; i < FishDisplayObjects.Length; i++)
            {
                bool isSelected = i == selectedFish;
                SetActiveIfNotNull(FishDisplayObjects[i], isSelected);
                if (isSelected)
                {
                    ApplyFishSpeciesPreview(FishDisplayObjects[i], i);
                }
            }
        }
    }

    private void ApplyFishSpeciesPreview(GameObject fishDisplay, int fishDisplayIndex)
    {
        if (fishDisplay == null)
        {
            return;
        }

        // Once the user has engaged a fish hat this shop visit, the species preview keeps showing the
        // equipped hat (preserved across Hat<->Fish Species switches and species cycling). Until then
        // — i.e. right after a fresh shop open — the fish shows its PLAIN species sprite.
        Sprite equippedHat = fishHatPreviewActiveThisSession
            ? CosmeticRuntimeApplier.GetSelectedFishHat()
            : null;

        if (equippedHat != null)
        {
            ApplySelectedFishHatToDisplayObject(fishDisplay, equippedHat);
            return;
        }

        string plainSpeciesPath = fishDisplayIndex == 1
            ? "ShopUI/Fish preview/trout"
            : "ShopUI/Fish preview/bass";

        if (TrySetFishDisplaySprite(fishDisplay, plainSpeciesPath))
        {
            ClearFishHatPreviewChild(fishDisplay.GetComponent<RectTransform>());
            return;
        }

        ClearFishHatFromDisplayObject(fishDisplay);
    }

    private bool IsFishHatModeSelected()
    {
        return selectedFishDisplayMode == FishDisplayModeHat;
    }

    private bool IsFishSpeciesModeSelected()
    {
        return selectedFishDisplayMode == FishDisplayModeSpecies;
    }

    private bool IsFishermanHatModeSelected()
    {
        return selectedFishermanDisplayMode == FishermanDisplayModeHat;
    }

    private void HideFishermanDisplayPreview()
    {
        if (FishermanDisplayObject == null || !FishermanDisplayObject.activeSelf)
        {
            return;
        }

        ClearFishermanHatFromDisplay();
        SetActiveIfNotNull(FishermanDisplayObject, false);
    }

    private void SetFishDisplayVisible(bool visible)
    {
        ResolveFishDisplayObjects();

        SetActiveIfNotNull(FishDisplayObject, visible);

        if (FishDisplayObjects != null && FishDisplayObjects.Length > 0)
        {
            int selectedFish = LocalPlayManager.GetSelectedFishIndex();
            for (int i = 0; i < FishDisplayObjects.Length; i++)
            {
                SetActiveIfNotNull(FishDisplayObjects[i], visible && (i == selectedFish));
            }
        }
    }

    private void ResolveFishDisplayObjects()
    {
        if (FishDisplayObject == null && ShopPreviewRoot != null)
        {
            FishDisplayObject = FindGameObjectByNames(ShopPreviewRoot.transform, "Fish 1", "Fish1", "Fish");
        }

        if (FishDisplayObjects != null && FishDisplayObjects.Length > 1)
        {
            return;
        }

        Transform displayRoot = FishDisplayObject != null ? FishDisplayObject.transform.parent : null;
        if (displayRoot == null && ShopPreviewRoot != null)
        {
            displayRoot = ShopPreviewRoot.transform;
        }

        if (displayRoot == null)
        {
            return;
        }

        GameObject fishOne = FishDisplayObject != null
            ? FishDisplayObject
            : FindGameObjectByNames(displayRoot, "Fish 1", "Fish1", "Fish");
        GameObject fishTwo = FindGameObjectByNames(displayRoot, "Fish 2", "Fish2");
        if (fishOne == null && fishTwo == null)
        {
            return;
        }

        if (fishTwo != null)
        {
            FishDisplayObjects = new GameObject[]
            {
                fishOne != null ? fishOne : fishTwo,
                fishTwo
            };
        }
        else if (fishOne != null)
        {
            FishDisplayObjects = new GameObject[] { fishOne };
        }
    }

    private void SetFishFishermanDropdownOpen(bool open)
    {
        isFishFishermanDropdownOpen = open;
        SetActiveIfNotNull(FishFishermanDropdownList, open);

        if (FishFishermanDropdownArrow != null)
        {
            Vector3 angles = FishFishermanDropdownArrow.localEulerAngles;
            angles.z = open ? 180f : 0f;
            FishFishermanDropdownArrow.localEulerAngles = angles;
        }
    }

    private void CloseFishFishermanDropdown()
    {
        SetFishFishermanDropdownOpen(false);
        CloseHatDropdown();
    }

    private void CloseHatDropdown()
    {
        SetHatDropdownOpen(false);
    }

    private void SetHatDropdownOpen(bool open)
    {
        isHatDropdownOpen = open;
        SetActiveIfNotNull(HatDropdownList, open);

        if (HatDropdownArrow != null)
        {
            Vector3 angles = HatDropdownArrow.localEulerAngles;
            angles.z = open ? 180f : 0f;
            HatDropdownArrow.localEulerAngles = angles;
        }
    }

    // Duplicate of line 337 - removed

    public void SelectHatOption()
    {
        if (isFishermanSelected)
        {
            return;
        }

        // Hat and Fish Species are fish-only options, so choosing one means the fish is selected.
        isFishSelected = true;
        fishHatPreviewActiveThisSession = true;
        selectedFishDisplayMode = FishDisplayModeHat;
        CloseHatDropdown();
        SetHatDropdownLabel(FishDisplayModeHat);
        SetDisplayControlLabel(FishDisplayModeHat);
        SetActiveIfNotNull(FishCosmeticPanel, true);
        ApplySelectedFishDisplayMode();
    }

    public void SelectFishSpeciesOption()
    {
        if (isFishermanSelected)
        {
            return;
        }

        EnsureShopPreviewRootActive();
        isFishSelected = true;
        selectedFishDisplayMode = FishDisplayModeSpecies;
        CloseHatDropdown();
        SetHatDropdownLabel(FishDisplayModeSpecies);
        SetDisplayControlLabel(FishDisplayModeSpecies);
        ApplySelectedFishDisplayMode();
    }

    public void SelectHairOption()
    {
        if (!isFishermanSelected)
        {
            return;
        }

        selectedFishermanDisplayMode = FishermanDisplayModeHair;
        CloseHatDropdown();
        SetHatDropdownLabel(FishermanDisplayModeHair);
        SetDisplayControlLabel(FishermanDisplayModeHair);
        SetActiveIfNotNull(FishVoyageDiagram, false);
        SetActiveIfNotNull(FishermanHairObject, true);
        SetActiveIfNotNull(FishermanHatObject, false);
        SetActiveIfNotNull(FishermanCosmeticPanel, true);
        SetActiveIfNotNull(FishCosmeticPanel, false);
        SetActiveIfNotNull(HatDisplayObject, true);
        // The Hair option always starts on red hair; the next arrow then cycles to black (Req 1).
        ShowFishermanHairColorPreview(false);
    }

    public void SelectHatHairOption()
    {
        if (!isFishermanSelected)
        {
            return;
        }

        selectedFishermanDisplayMode = FishermanDisplayModeHat;
        CloseHatDropdown();
        SetHatDropdownLabel(FishermanDisplayModeHat);
        SetDisplayControlLabel(FishermanDisplayModeHat);
        ApplySelectedFishermanDisplayMode();
    }

    // Duplicate removed - kept only at line 619

    private void SetHatDropdownLabel(string label)
    {
        if (useLegacyHatDropdownLabel)
        {
            if (HatDropdownText != null)
            {
                HatDropdownText.text = label;
            }
        }
        else if (HatDropdownTMPText != null)
        {
            HatDropdownTMPText.text = label;
        }
        else if (HatDropdownText != null)
        {
            HatDropdownText.text = label;
        }
    }

    private void ShowFishVoyageDiagramPreview()
    {
        Image previewImage = GetBottomRightPreviewImage();
        if (previewImage != null)
        {
            // Fish Species mode shows the Fish-Map-Icon in the bottom-right Hat Icon (Req 5).
            if (FishSpeciesMapIcon != null)
            {
                previewImage.sprite = FishSpeciesMapIcon;
                previewImage.preserveAspect = true;
            }
            else
            {
                // Always reload — hat mode may have swapped this image to a hat icon sprite.
                LoadDiagramPreviewSprite();
            }

            previewImage.enabled = true;
            previewImage.gameObject.SetActive(true);
            previewImage.transform.SetAsLastSibling();
            previewImage.transform.localScale = VoyageDiagramScale;
            RectTransform rt = previewImage.GetComponent<RectTransform>();
            if (rt != null)
            {
                ConfigureBottomRightPreviewRect(rt);
                rt.anchoredPosition = new Vector2(-200f, 190f);
                rt.sizeDelta = VoyageDiagramSize;
            }
        }

        if (HatDisplayObject != null && HatDisplayObject != previewImage?.gameObject)
        {
            HatDisplayObject.SetActive(true);
        }
    }

    private void HideFishVoyageDiagramPreview()
    {
        Image previewImage = GetBottomRightPreviewImage();
        if (previewImage != null)
        {
            previewImage.sprite = null;
            previewImage.enabled = false;
            previewImage.gameObject.SetActive(false);
        }
    }

    private Image GetBottomRightPreviewImage()
    {
        return DiagramPreviewImage;
    }

    private bool IsHatIconPreviewMode()
    {
        if (isFishSelected && IsFishHatModeSelected())
        {
            return true;
        }

        if (isFishermanSelected)
        {
            return true;
        }

        return false;
    }

    private void RefreshBottomRightPreview()
    {
        if (IsFishSpeciesModeSelected() && isFishSelected)
        {
            ShowFishVoyageDiagramPreview();
            return;
        }

        if (IsHatIconPreviewMode())
        {
            ShowCurrentHatIconPreview();
            return;
        }

        HideBottomRightPreview();
    }

    private void ShowCurrentHatIconPreview()
    {
        Image previewImage = GetBottomRightPreviewImage();
        if (previewImage == null)
        {
            return;
        }

        Sprite hatIcon = null;
        if (isFishermanSelected)
        {
            hatIcon = IsFishermanHatModeSelected()
                ? CosmeticRuntimeApplier.GetSelectedFishermanHat()
                : CosmeticRuntimeApplier.GetSelectedFishermanHair();
        }
        else
        {
            hatIcon = CosmeticRuntimeApplier.GetSelectedFishHat();
        }

        if (hatIcon == null)
        {
            ShowNoCosmeticPreview(previewImage);
            return;
        }

        // The shop icon when the hat has one (fish hats); the hat's own sprite stays the selection.
        previewImage.sprite = CosmeticRuntimeApplier.GetShopIcon(hatIcon);
        previewImage.preserveAspect = true;
        previewImage.enabled = true;
        previewImage.gameObject.SetActive(true);
        previewImage.transform.SetAsLastSibling();

        ApplyHatIconOverride(previewImage, hatIcon);

        if (HatDisplayObject != null)
        {
            HatDisplayObject.SetActive(true);
            Image hatImg = HatDisplayObject.GetComponent<Image>();
            if (hatImg != null)
            {
                hatImg.sprite = CosmeticRuntimeApplier.GetShopIcon(hatIcon);
            }
        }


        previewImage.transform.localScale = GetHatIconScale(hatIcon);
    }

    /// <summary>
    /// Position of the 155-unit preview box, pivoted bottom-right, that puts a box drawn at
    /// <paramref name="scale"/> on the same centre as a fisherman hat (box at (-105, 15) drawn at
    /// <see cref="HatIconScaleFisherman"/>). The box scales from its bottom-right corner, so a
    /// smaller icon left at the hat position slid down and right off the frame.
    /// </summary>
    private Vector2 PreviewPositionCenteredLikeHats(float scale)
    {
        const float box = 155f;
        float shift = box * 0.5f * (HatIconScaleFisherman.x - scale);
        return new Vector2(-105f - shift, 15f + shift);
    }

    /// <summary>
    /// Bottom-right preview when no hat (or hair) is worn: the Dressing Room's "none" sign, so the
    /// corner reads as "nothing equipped" instead of going blank.
    /// </summary>
    private void ShowNoCosmeticPreview(Image previewImage)
    {
        Sprite none = Resources.Load<Sprite>(NoCosmeticIconResource);
        if (previewImage == null || none == null)
        {
            HideBottomRightPreview();
            return;
        }

        RectTransform rt = previewImage.rectTransform;
        if (ShopPreviewRoot != null && rt.parent != ShopPreviewRoot.transform)
        {
            rt.SetParent(ShopPreviewRoot.transform, false);
        }

        rt.anchorMin = new Vector2(1f, 0f);
        rt.anchorMax = new Vector2(1f, 0f);
        rt.pivot = new Vector2(1f, 0f);
        rt.sizeDelta = new Vector2(155f, 155f);
        rt.localScale = Vector3.one;
        rt.anchoredPosition = PreviewPositionCenteredLikeHats(1f);

        previewImage.sprite = none;
        previewImage.preserveAspect = true;
        previewImage.enabled = true;
        previewImage.gameObject.SetActive(true);
        previewImage.transform.SetAsLastSibling();
    }

    private Vector3 GetHatIconScale(Sprite hatIcon)
    {
        string n = hatIcon != null ? hatIcon.name.ToLowerInvariant() : string.Empty;
        
        if (n.Contains("fish-map-icon") || n.Contains("map-icon") || n.Contains("fish map icon"))
        {
            return VoyageDiagramScale;
        }
        
        // Turtle and Ranger used to be small cut-outs with their own scale. They are now the same
        // 128x128 icon as every other fisherman hat, so they share the fisherman scale below.
        if ((n.Contains("turtle") || n.Contains("ranger") || n.Contains("renger"))
            && !(isFishermanSelected && IsFishermanHatModeSelected()))
        {
            return HatIconScaleTurtle;
        }

        // The hair icons are the artist's 128x128 tiles now, like the hats. The old per-colour
        // scales (2x red, 1x black in a 500 box) were tuned to small cut-outs and drew the new
        // hair about twice the size of a hat.
        if (n.Contains("hair"))
        {
            return HairIconScale;
        }

        // Fisherman hats keep their original scale; only fish hats are shrunk to medium-small.
        if (isFishermanSelected && IsFishermanHatModeSelected())
        {
            return HatIconScaleFisherman;
        }

        return HatIconScaleNormal;
    }

    public void ForceUpdateHatIconPreview(Sprite hatIcon)
    {
        Image previewImage = GetBottomRightPreviewImage();
        if (previewImage == null) return;

        if (hatIcon == null)
        {
            ShowNoCosmeticPreview(previewImage);
            return;
        }

        // The shop icon when the hat has one (fish hats); the hat's own sprite stays the selection.
        previewImage.sprite = CosmeticRuntimeApplier.GetShopIcon(hatIcon);
        previewImage.preserveAspect = true;
        previewImage.enabled = true;
        previewImage.gameObject.SetActive(true);
        previewImage.transform.SetAsLastSibling();

        ApplyHatIconOverride(previewImage, hatIcon);

        if (HatDisplayObject != null)
        {
            HatDisplayObject.SetActive(true);
            Image hatImg = HatDisplayObject.GetComponent<Image>();
            if (hatImg != null)
            {
                hatImg.sprite = CosmeticRuntimeApplier.GetShopIcon(hatIcon);
            }
        }

        previewImage.transform.localScale = GetHatIconScale(hatIcon);
    }

    private void HideBottomRightPreview()
    {
        HideFishVoyageDiagramPreview();
    }

    private void ApplyHatIconOverride(Image previewImage, Sprite hatIcon)
    {
        if (previewImage == null || hatIcon == null) return;

        RectTransform rt = previewImage.GetComponent<RectTransform>();
        if (rt == null) return;

        string name = hatIcon.name.ToLowerInvariant();

        if (ShopPreviewRoot != null && rt.parent != ShopPreviewRoot.transform)
        {
            rt.SetParent(ShopPreviewRoot.transform, false);
        }

        if (name.Contains("fish-map-icon") || name.Contains("map-icon") || name.Contains("fish map icon"))
        {
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = new Vector2(-200f, 190f);
            rt.sizeDelta = VoyageDiagramSize;
            return;
        }

        if (!isFishermanSelected)
        {
            // Fish Hat Cosmetic (1st reference)
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = new Vector2(-200f, 190f);
            rt.sizeDelta = new Vector2(100f, 566f);
        }
        else
        {
            // Hats and hair share one box: every icon is the artist's 128x128 tile.
            {
                // Every fisherman hat icon is now the artist's 128x128 shop icon, drawn on the same
                // canvas, so one box fits them all. The per-hat sizes that stood here were tuned to
                // the old cropped icons and made the new ones overflow or shrink to a sliver.
                rt.anchorMin = new Vector2(1f, 0f);
                rt.anchorMax = new Vector2(1f, 0f);
                rt.pivot = new Vector2(1f, 0f);
                // The hair tile's art sits lower in its 128 px canvas than a hat's, so it is lifted
                // to line up with where the hats draw.
                rt.anchoredPosition = name.Contains("hair")
                    ? PreviewPositionCenteredLikeHats(HairIconScale.x) + new Vector2(0f, 40f)
                    : new Vector2(-105f, 15f);
                rt.sizeDelta = new Vector2(155f, 155f);
                previewImage.preserveAspect = true;
            }
        }
    }

    private Vector2 FitSizeToSpriteAspect(Sprite sprite, Vector2 maxBox)
    {
        if (sprite == null || sprite.rect.height <= 0f || sprite.rect.width <= 0f)
        {
            return maxBox;
        }

        float aspect = sprite.rect.width / sprite.rect.height;

        // Fit the sprite inside maxBox while preserving its aspect ratio.
        float height = maxBox.y;
        float width = height * aspect;
        if (width > maxBox.x)
        {
            width = maxBox.x;
            height = width / aspect;
        }

        return new Vector2(width, height);
    }

    private void ConfigureBottomRightPreviewRect(RectTransform rt)
    {
        if (rt == null)
        {
            return;
        }

        if (ShopPreviewRoot != null && rt.parent != ShopPreviewRoot.transform)
        {
            rt.SetParent(ShopPreviewRoot.transform, false);
        }

        Vector2 bottomRight = new Vector2(1f, 0f);
        rt.anchorMin = bottomRight;
        rt.anchorMax = bottomRight;
        rt.pivot = bottomRight;
    }

    private void LoadDiagramPreviewSprite()
    {
        if (DiagramPreviewImage == null)
        {
            return;
        }

        Sprite diagramSprite = Resources.Load<Sprite>("ShopUI/daigram preview");
        if (diagramSprite == null)
        {
            diagramSprite = Resources.Load<Sprite>("ShopUI/daigram preview_0");
        }

        if (diagramSprite == null)
        {
            diagramSprite = Resources.Load<Sprite>("ShopUI/diagram preview");
        }

        if (diagramSprite == null)
        {
            Sprite[] sprites = Resources.LoadAll<Sprite>("ShopUI/daigram preview");
            if (sprites != null && sprites.Length > 0)
            {
                diagramSprite = sprites[0];
            }
        }

        if (diagramSprite == null)
        {
            Sprite[] sprites = Resources.LoadAll<Sprite>("ShopUI");
            for (int i = 0; i < sprites.Length; i++)
            {
                string spriteName = NormalizeSpriteName(sprites[i].name);
                if (spriteName.Contains("diagram") || spriteName.Contains("daigram") || spriteName.Contains("voyage"))
                {
                    diagramSprite = sprites[i];
                    break;
                }
            }
        }

        if (diagramSprite != null)
        {
            DiagramPreviewImage.sprite = diagramSprite;
            DiagramPreviewImage.SetNativeSize();
            DiagramPreviewImage.preserveAspect = true;
        }
    }

    private void UpdateDisplayedDropdownOptions()
    {
        // Leaving a Dressing Room clears both flags while the shop page keeps showing the same fish
        // or fisherman. With neither set every option was hidden, so the dropdown opened as an empty
        // white box that nothing could be picked from. Recover the flag from what is on screen.
        if (!isFishSelected && !isFishermanSelected)
        {
            RestoreSelectionFlagsFromDisplay();
        }

        if (isFishermanSelected)
        {
            // Hide fish-only options; show fisherman Hat + Hair (last two buttons in the dropdown list).
            SetActiveIfNotNull(HatOptionButton?.gameObject, false);
            SetActiveIfNotNull(FishSpeciesOptionButton?.gameObject, false);
            SetActiveIfNotNull(HairOptionButton?.gameObject, true);
            SetActiveIfNotNull(HatHairOptionButton?.gameObject, true);
        }
        else if (isFishSelected)
        {
            SetActiveIfNotNull(HatOptionButton?.gameObject, true);
            SetActiveIfNotNull(FishSpeciesOptionButton?.gameObject, true);
            SetActiveIfNotNull(HairOptionButton?.gameObject, false);
            SetActiveIfNotNull(HatHairOptionButton?.gameObject, false);
        }
        else
        {
            SetActiveIfNotNull(HatOptionButton?.gameObject, false);
            SetActiveIfNotNull(FishSpeciesOptionButton?.gameObject, false);
            SetActiveIfNotNull(HairOptionButton?.gameObject, false);
            SetActiveIfNotNull(HatHairOptionButton?.gameObject, false);
        }
    }

    private void SetDropdownLabel(string label)
    {
        if (FishFishermanDropdownText != null)
        {
            FishFishermanDropdownText.text = label;
        }

        if (FishFishermanDropdownTMPText != null)
        {
            FishFishermanDropdownTMPText.text = label;
        }
    }

    private void SetDisplayControlLabel(string label)
    {
        if (string.IsNullOrEmpty(label))
        {
            return;
        }

        SetHatDropdownLabel(label);
    }

    private void SetupAnimatedSaltShopGif()
    {
        if (!autoAnimateFishingshopGif || SaltShopPanel == null)
        {
            return;
        }

        if (SaltShopAnimatedImage == null)
        {
            SaltShopAnimatedImage = FindAnimatedShopImage(SaltShopPanel.transform);
        }

        if (SaltShopAnimatedImage == null)
        {
            return;
        }

        saltShopAnimator = SaltShopAnimatedImage.GetComponent<UIImageFrameAnimator>();
        if (saltShopAnimator == null)
        {
            saltShopAnimator = SaltShopAnimatedImage.gameObject.AddComponent<UIImageFrameAnimator>();
        }

        saltShopAnimator.resourcesFolder = fishingshopFramesResourceFolder;
        saltShopAnimator.framesPerSecond = fishingshopFramesPerSecond;
        saltShopAnimator.loop = true;
        saltShopAnimator.playOnEnable = true;
    }

    private void PlaySaltShopGif()
    {
        if (!autoAnimateFishingshopGif)
        {
            return;
        }

        if (saltShopAnimator == null)
        {
            SetupAnimatedSaltShopGif();
        }

        if (saltShopAnimator != null)
        {
            saltShopAnimator.Play();
        }
    }

    private void ResolveCloseButton()
    {
        if (Close_FishShopUi == null && FishCosmeticPanel != null)
        {
            Close_FishShopUi = FindButtonByNames(FishCosmeticPanel.transform, "x", "X", "Close", "Close Button", "CloseButton");
        }

        if (Close_FishermanShopUI == null && FishermanCosmeticPanel != null)
        {
            Close_FishermanShopUI = FindButtonByNames(FishermanCosmeticPanel.transform, "x", "X", "Close", "Close Button", "CloseButton");
        }

        if (close_Fish_FishermanCosmeticPanelButton == null)
        {
            Transform root = FishFishermanCosmeticPanel != null ? FishFishermanCosmeticPanel.transform : transform.root;
            close_Fish_FishermanCosmeticPanelButton = FindButtonByNames(root, "Close", "Close Button", "CloseButton", "X", "x", "Back");
        }
    }

    private void ResolvePanelReferences()
    {
        Transform root = transform.root;

        if (FishFishermanCosmeticPanel == null)
        {
            FishFishermanCosmeticPanel = FindGameObjectByNames(
                root,
                "Fish/Fisherman Cosmetic Panel",
                "Fish Fisherman Cosmetic Panel",
                "FishFishermanCosmeticPanel");
        }

        if (FishCosmeticPanel == null)
        {
            FishCosmeticPanel = FindGameObjectByNames(root, "Fish Cosmetic", "Fish Cosmetic Panel", "FishCosmeticPanel");
        }

        if (FishermanCosmeticPanel == null)
        {
            FishermanCosmeticPanel = FindGameObjectByNames(
                root,
                "Fisherman Cosmetic",
                "FisherMan Cosmetic",
                "Fisherman Cosmetic Panel",
                "FishermanCosmeticPanel");
        }
    }

    private void ResolveCosmeticCategoryReferences()
    {
        Transform root = FishFishermanCosmeticPanel != null ? FishFishermanCosmeticPanel.transform : transform.root;

        if (FishFaceButton == null)
        {
            FishFaceButton = FindButtonByNames(root, "FishButton", "Fish Button");
        }

        if (FishermanFaceButton == null)
        {
            FishermanFaceButton = FindButtonByNames(root, "FishermanButton", "FisherMan Button", "Fisherman Button");
        }

        if (FishermanHatButton == null)
        {
            FishermanHatButton = FindButtonByNames(root, "hatButton", "HatButton", "Hat Button");
        }

        Transform fishermanItemsRoot = FishermanCosmeticPanel != null ? FishermanCosmeticPanel.transform : root;

        if (FishermanHatObject == null)
        {
            FishermanHatObject = FindGameObjectByNames(fishermanItemsRoot, "hat", "Hat");
        }

        if (FishermanHairObject == null)
        {
            FishermanHairObject = FindGameObjectByNames(fishermanItemsRoot, "hair", "Hair");
        }
    }

    private void ResolveCosmeticItemRoots()
    {
        if (FishCosmeticItemsRoot == null)
        {
            GameObject fishItemsRoot = FishCosmeticPanel != null
                ? FindGameObjectByNames(FishCosmeticPanel.transform, "fish Cosmetics", "Fish Cosmetics", "FishCosmetics")
                : FindGameObjectByNames(transform.root, "fish Cosmetics", "Fish Cosmetics", "FishCosmetics");
            FishCosmeticItemsRoot = fishItemsRoot != null ? fishItemsRoot.transform : null;
        }

        if (FishermanCosmeticItemsRoot == null)
        {
            GameObject fishermanItemsRoot = FishermanCosmeticPanel != null
                ? FindGameObjectByNames(FishermanCosmeticPanel.transform, "fisherman Cosmetics", "Fisherman Cosmetics", "FishermanCosmetics")
                : FindGameObjectByNames(transform.root, "fisherman Cosmetics", "Fisherman Cosmetics", "FishermanCosmetics");
            FishermanCosmeticItemsRoot = fishermanItemsRoot != null ? fishermanItemsRoot.transform : null;
        }
    }

    private void ResolvePreviewAssetFolderPaths()
    {
        if (string.IsNullOrEmpty(FishPreviewAssetFolder))
        {
            FishPreviewAssetFolder = "Assets/UI/Game UI/Fish preview";
        }

        if (string.IsNullOrEmpty(FishermanPreviewAssetFolder)
            || NormalizeSpriteName(FishermanPreviewAssetFolder) == NormalizeSpriteName("Assets/UI/Game UI"))
        {
            FishermanPreviewAssetFolder = "Assets/Resources/ShopUI/Fisherman Preview";
        }
    }

    private void RegisterCosmeticItemButtons()
    {
        RegisterCosmeticItemButtons(FishCosmeticItemsRoot, fishCosmeticItemButtons, fishCosmeticItemActions, false);
        RegisterCosmeticItemButtons(FishermanCosmeticItemsRoot, fishermanCosmeticItemButtons, fishermanCosmeticItemActions, true);

        ApplyItemOpacity(fishCosmeticItemButtons, null);
        ApplyItemOpacity(fishermanCosmeticItemButtons, null);
    }

    private void RegisterCosmeticItemButtons(Transform root, List<Button> buttons, List<UnityAction> actions, bool isFishermanCosmetic)
    {
        buttons.Clear();
        actions.Clear();

        if (root == null)
        {
            return;
        }

        Button[] foundButtons = root.GetComponentsInChildren<Button>(true);
        for (int i = 0; i < foundButtons.Length; i++)
        {
            Button button = foundButtons[i];
            if (button == null || IsCloseButton(button))
            {
                continue;
            }

            MakeButtonClickable(button);
            buttons.Add(button);
            UnityAction action = () => SelectCosmeticItem(buttons, button, isFishermanCosmetic);
            actions.Add(action);
            button.onClick.RemoveListener(action);
            button.onClick.AddListener(action);
        }

        Image[] images = root.GetComponentsInChildren<Image>(true);
        for (int i = 0; i < images.Length; i++)
        {
            Image image = images[i];
            if (!IsCosmeticItemImage(image) && !IsClearCosmeticItemImage(root, image))
            {
                continue;
            }

            Button button = image.GetComponent<Button>();
            if (button == null)
            {
                button = image.gameObject.AddComponent<Button>();
            }

            if (buttons.Contains(button))
            {
                continue;
            }

            MakeButtonClickable(button);
            buttons.Add(button);
            UnityAction action = () => SelectCosmeticItem(buttons, button, isFishermanCosmetic);
            actions.Add(action);
            button.onClick.RemoveListener(action);
            button.onClick.AddListener(action);
        }
    }

    private void SelectCosmeticItem(List<Button> buttons, Button selectedButton, bool isFishermanCosmetic)
    {
        if (selectedButton == null)
        {
            return;
        }

        // Hats still locked in the Sal-T shop can't be equipped — the cell shows the skull padlock.
        Sprite candidateSprite = GetButtonSprite(selectedButton);
        if (candidateSprite != null && IsHatLockedInShop(candidateSprite.name))
        {
            Debug.Log($"[ShopManager] '{candidateSprite.name}' is locked — buy it in the Sal-T shop first.");
            return;
        }

        // Use hierarchy-based routing so fish hats can never be written into fisherman selection (and
        // vice versa).
        //
        // When a button matches NEITHER root this used to fall through and keep whatever
        // isFishermanCosmetic held from the previous click. That stale flag is how a fisherman hat
        // ended up saved as the fish hat (SelectedFishHatCosmetic = FisherMan_Hat_-Default_-_Fishing_Hat
        // in a real save), leaving the fish with no hat at all. Fall back to the sprite's own
        // category instead of guessing from history.
        bool belongsToFishCosmetics = IsButtonInFishCosmetics(selectedButton);
        bool belongsToFishermanCosmetics = IsButtonInFishermanCosmetics(selectedButton);
        if (belongsToFishCosmetics && !belongsToFishermanCosmetics)
        {
            isFishermanCosmetic = false;
        }
        else if (belongsToFishermanCosmetics)
        {
            isFishermanCosmetic = true;
        }
        else if (candidateSprite != null)
        {
            isFishermanCosmetic = IsFishermanCategoryCosmetic(candidateSprite.name);
            Debug.LogWarning("[ShopManager] Cosmetic button '" + selectedButton.name
                + "' is under neither the fish nor the fisherman cosmetics root; routed '"
                + candidateSprite.name + "' by category as "
                + (isFishermanCosmetic ? "FISHERMAN" : "FISH") + ". Check the scene hierarchy.");
        }
        else
        {
            Debug.LogWarning("[ShopManager] Cosmetic button '" + selectedButton.name
                + "' has no sprite and is under neither cosmetics root — ignoring the click rather "
                + "than writing it to whichever slot was used last.");
            return;
        }

        // Keep the active-display flags in sync so the arrow cycling routes to the right character
        // and never falls through to the LocalPlayManager fish-hat fallback (Reqs 1, 2, 4).
        if (isFishermanCosmetic)
        {
            isFishermanSelected = true;
            isFishSelected = false;
        }
        else
        {
            isFishSelected = true;
            isFishermanSelected = false;
        }

        ApplyItemOpacity(buttons, selectedButton);

        if (!isFishermanCosmetic && IsClearFishCosmeticButton(selectedButton))
        {
            fishHatPreviewActiveThisSession = true;
            CosmeticRuntimeApplier.SelectFishHat(null);
            ClearFishHatFromDisplay();
            RefreshBottomRightPreview();
            return;
        }

        if (isFishermanCosmetic && IsClearFishermanCosmeticButton(selectedButton))
        {
            selectedFishermanDisplayMode = FishermanDisplayModeHat;
            SetDisplayControlLabel(selectedFishermanDisplayMode);
            CosmeticRuntimeApplier.SelectFishermanHat(null);
            ClearFishermanHatFromDisplay();
            RefreshBottomRightPreview();
            return;
        }

        Sprite selectedSprite = GetButtonSprite(selectedButton);
        if (selectedSprite == null)
        {
            return;
        }

        if (!isFishermanCosmetic)
        {
            fishHatPreviewActiveThisSession = true;
            selectedFishDisplayMode = FishDisplayModeHat;
            SetDisplayControlLabel(selectedFishDisplayMode);
            SetActiveIfNotNull(FishVoyageDiagram, false);
            CosmeticRuntimeApplier.SelectFishHat(selectedSprite);
            ApplySelectedFishHatToDisplay(selectedSprite);
            RefreshBottomRightPreview();
            return;
        }

        if (FishermanHairObject != null && selectedButton.transform.IsChildOf(FishermanHairObject.transform))
        {
            selectedFishermanDisplayMode = FishermanDisplayModeHair;
            SetDisplayControlLabel(selectedFishermanDisplayMode);
            // Show the chosen hair colour (full-body preview + hair icon) and persist it for hat cycling.
            ShowFishermanHairColorPreview(selectedSprite.name.ToLowerInvariant().Contains("black"));
        }
        else
        {
            selectedFishermanDisplayMode = FishermanDisplayModeHat;
            SetDisplayControlLabel(selectedFishermanDisplayMode);
            CosmeticRuntimeApplier.SelectFishermanHat(selectedSprite);
            ApplySelectedFishermanHatToDisplayForHairMode(selectedSprite);
            RefreshBottomRightPreview();
        }
    }

    /// <summary>
    /// Category of a cosmetic by id, from <c>shop_config.json</c>. Used as the routing fallback when
    /// a button sits outside both cosmetics roots, so a click is never filed by stale state.
    /// </summary>
    private static bool IsFishermanCategoryCosmetic(string spriteName)
    {
        if (string.IsNullOrEmpty(spriteName))
        {
            return false;
        }

        ShopConfig config = ShopConfig.Load();
        if (config != null && config.hats != null)
        {
            for (int i = 0; i < config.hats.Count; i++)
            {
                ShopConfig.HatEntry entry = config.hats[i];
                if (entry != null && NormalizeSpriteName(entry.id) == NormalizeSpriteName(spriteName))
                {
                    return entry.category == "fisherman_hat";
                }
            }
        }

        string normalized = NormalizeSpriteName(spriteName);
        return normalized.StartsWith("fisherman") || normalized.Contains("turtlehat");
    }

    private bool IsButtonInFishCosmetics(Button button)
    {
        if (button == null || FishCosmeticItemsRoot == null)
        {
            return false;
        }

        return button.transform.IsChildOf(FishCosmeticItemsRoot);
    }

    private bool IsButtonInFishermanCosmetics(Button button)
    {
        if (button == null)
        {
            return false;
        }

        if (FishermanHatObject != null && button.transform.IsChildOf(FishermanHatObject.transform))
        {
            return true;
        }

        if (FishermanHairObject != null && button.transform.IsChildOf(FishermanHairObject.transform))
        {
            return true;
        }

        return FishermanCosmeticItemsRoot != null && button.transform.IsChildOf(FishermanCosmeticItemsRoot);
    }

    private void ApplySavedFishHatToDisplay()
    {
        Sprite selectedSprite = CosmeticRuntimeApplier.GetSelectedFishHat();
        if (selectedSprite == null)
        {
            ClearFishHatFromDisplay();
            return;
        }

        ApplySelectedFishHatToDisplay(selectedSprite);
    }

    private void ApplySelectedFishHatToDisplay(Sprite selectedSprite)
    {
        if (selectedSprite == null)
        {
            return;
        }

        ResolveFishDisplayObjects();

        if (FishDisplayObjects != null && FishDisplayObjects.Length > 0)
        {
            for (int i = 0; i < FishDisplayObjects.Length; i++)
            {
                if (FishDisplayObjects[i] != null)
                {
                    ApplySelectedFishHatToDisplayObject(FishDisplayObjects[i], selectedSprite);
                }
            }

            return;
        }

        if (FishDisplayObject != null)
        {
            ApplySelectedFishHatToDisplayObject(FishDisplayObject, selectedSprite);
        }
    }

    private void ClearFishHatFromDisplay()
    {
        ResolveFishDisplayObjects();

        if (FishDisplayObjects != null && FishDisplayObjects.Length > 0)
        {
            for (int i = 0; i < FishDisplayObjects.Length; i++)
            {
                ClearFishHatFromDisplayObject(FishDisplayObjects[i]);
            }

            return;
        }

        ClearFishHatFromDisplayObject(FishDisplayObject);
    }

    private void ClearFishHatFromDisplayObject(GameObject fishDisplay)
    {
        if (fishDisplay == null)
        {
            return;
        }

        if (fishDisplay.GetComponent<SpriteRenderer>() != null)
        {
            CosmeticRuntimeApplier.RemoveFishHat(fishDisplay);
            return;
        }

        RectTransform fishRect = fishDisplay.GetComponent<RectTransform>();
        UnityEngine.UI.Image fishImage = fishDisplay.GetComponent<UnityEngine.UI.Image>();
        if (fishImage != null)
        {
            RestoreDisplayBaseSprite(fishImage);
        }

        if (fishRect == null)
        {
            return;
        }

        Transform previewTransform = fishRect.Find(FishHatPreviewChildName);
        if (previewTransform == null)
        {
            return;
        }

        if (Application.isPlaying)
        {
            Destroy(previewTransform.gameObject);
        }
        else
        {
            DestroyImmediate(previewTransform.gameObject);
        }
    }

    private void ApplySelectedFishHatToDisplayObject(GameObject fishDisplay, Sprite selectedSprite)
    {
        if (fishDisplay == null || selectedSprite == null)
        {
            return;
        }

        if (fishDisplay.GetComponent<SpriteRenderer>() != null)
        {
            CosmeticRuntimeApplier.ApplyFishHatByName(fishDisplay, selectedSprite.name);
            return;
        }

        RectTransform fishRect = fishDisplay.GetComponent<RectTransform>();
        Image fishImage = fishDisplay.GetComponent<Image>();
        if (fishRect == null || fishImage == null)
        {
            return;
        }

        CacheDisplayBaseSprite(fishImage);

        if (UseDynamicHatPreviewSprites && TryApplyCompositePreviewSprite(fishImage, selectedSprite, GetFishDisplayIndex(fishDisplay), false))
        {
            ClearFishHatPreviewChild(fishRect);
            return;
        }

        Transform previewTransform = fishRect.Find(FishHatPreviewChildName);
        if (previewTransform == null)
        {
            GameObject previewObject = new GameObject(FishHatPreviewChildName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            previewTransform = previewObject.transform;
            previewTransform.SetParent(fishRect, false);
        }

        RectTransform previewRect = previewTransform as RectTransform;
        Image previewImage = previewTransform.GetComponent<Image>();
        previewImage.sprite = selectedSprite;
        previewImage.raycastTarget = false;
        previewImage.preserveAspect = true;

        previewRect.anchorMin = new Vector2(0.5f, 0.5f);
        previewRect.anchorMax = new Vector2(0.5f, 0.5f);
        previewRect.pivot = new Vector2(0.5f, 0.5f);
        previewRect.anchoredPosition = GetFishHatPreviewPosition(selectedSprite);
        previewRect.localEulerAngles = new Vector3(0f, 0f, GetFishHatPreviewRotation(selectedSprite));
        previewRect.sizeDelta = GetFishHatPreviewSize(selectedSprite);
        previewRect.SetAsLastSibling();
    }

    private void ClearFishHatPreviewChild(RectTransform fishRect)
    {
        Transform previewTransform = fishRect != null ? fishRect.Find(FishHatPreviewChildName) : null;
        if (previewTransform == null)
        {
            return;
        }

        if (Application.isPlaying)
        {
            Destroy(previewTransform.gameObject);
        }
        else
        {
            DestroyImmediate(previewTransform.gameObject);
        }
    }

    private Sprite GetCompositePreviewSprite(Sprite selectedSprite, int fishDisplayIndex, bool isFisherman)
    {
        if (selectedSprite == null)
        {
            return null;
        }

        BuildPreviewMapsIfNeeded();

        string cosmeticKey = NormalizeSpriteName(selectedSprite);
        Sprite previewSprite = ResolvePreviewSpriteFromRules(
            isFisherman ? FishermanPreviewRules : FishPreviewRules,
            cosmeticKey);

        if (previewSprite == null)
        {
            if (isFisherman)
            {
                fishermanPreviewSpritesByCosmetic.TryGetValue(cosmeticKey, out previewSprite);
                if (previewSprite == null)
                {
                    previewSprite = ResolveFishermanHatPreviewSprite(selectedSprite);
                }
            }
            else
            {
                int index = Mathf.Clamp(fishDisplayIndex, 0, fishPreviewSpritesByCosmetic.Length - 1);
                Dictionary<string, Sprite> fishMap = fishPreviewSpritesByCosmetic[index];
                if (fishMap != null)
                {
                    fishMap.TryGetValue(cosmeticKey, out previewSprite);
                }
            }
        }

        return previewSprite;
    }

    private bool TryApplyCompositePreviewSprite(Image targetImage, Sprite selectedSprite, int fishDisplayIndex, bool isFisherman)
    {
        if (targetImage == null || selectedSprite == null)
        {
            return false;
        }

        Sprite previewSprite = GetCompositePreviewSprite(selectedSprite, fishDisplayIndex, isFisherman);
        if (previewSprite == null)
        {
            return false;
        }

        targetImage.sprite = previewSprite;
        targetImage.preserveAspect = true;
        return true;
    }

    private Sprite ResolveFishermanHatPreviewSprite(Sprite cosmeticSprite)
    {
        if (cosmeticSprite == null)
        {
            return null;
        }

        string hatKey = GetFishermanCosmeticHatKey(cosmeticSprite.name);
        if (hatKey == "headphone")
        {
            Sprite headphonePreview = Resources.Load<Sprite>(FishermanHeadphonePreviewResourcePath);
            if (headphonePreview != null)
            {
                RegisterPreviewSprite(headphonePreview);
                return headphonePreview;
            }
        }

        Dictionary<string, Sprite> previewSpritesByHat = GetFishermanPreviewSpritesByHat();
        return ResolveFishermanPreviewSprite(cosmeticSprite, previewSpritesByHat);
    }

    private Sprite ResolvePreviewSpriteFromRules(List<CosmeticPreviewRule> rules, string cosmeticKey)
    {
        if (rules == null || string.IsNullOrEmpty(cosmeticKey))
        {
            return null;
        }

        for (int i = 0; i < rules.Count; i++)
        {
            CosmeticPreviewRule rule = rules[i];
            if (rule == null || NormalizeSpriteName(rule.CosmeticName) != cosmeticKey)
            {
                continue;
            }

            Sprite sprite = GetPreviewSpriteByName(rule.PreviewSpriteName);
            if (sprite != null)
            {
                return sprite;
            }
        }

        return null;
    }

    private Sprite GetPreviewSpriteByName(string spriteName)
    {
        BuildPreviewMapsIfNeeded();
        previewSpritesByName.TryGetValue(NormalizeSpriteName(spriteName), out Sprite sprite);
        return sprite;
    }

    private void ApplySavedFishermanHatToDisplay()
    {
        Sprite selectedHat = CosmeticRuntimeApplier.GetSelectedFishermanHat();
        Sprite selectedHair = CosmeticRuntimeApplier.GetSelectedFishermanHair();
        if (selectedHair != null)
        {
            ApplySelectedFishermanHatToDisplay(selectedHair);
            return;
        }

        if (selectedHat == null)
        {
            ClearFishermanHatFromDisplay();
            return;
        }

        ApplySelectedFishermanHatToDisplay(selectedHat);
    }

    private void ApplySelectedFishermanHatToDisplay(Sprite selectedSprite)
    {
        if (selectedSprite == null || FishermanDisplayObject == null)
        {
            return;
        }

        if (FishermanDisplayObject.GetComponent<SpriteRenderer>() != null)
        {
            CosmeticRuntimeApplier.ApplyFishermanCosmeticsByName(FishermanDisplayObject, selectedSprite.name, null);
            return;
        }

        Image fishermanImage = FishermanDisplayObject.GetComponent<Image>();
        if (fishermanImage == null)
        {
            return;
        }

        CacheDisplayBaseSprite(fishermanImage);

        bool isHairSelection = FishermanHairObject != null
            && selectedFishermanDisplayMode == FishermanDisplayModeHair;

        if (isHairSelection)
        {
            if (selectedSprite != null && (selectedSprite.name.ToLowerInvariant().Contains("black") || selectedSprite.name.ToLowerInvariant().Contains("winning")))
            {
                if (!ApplyFishermanBlackHairPreview(fishermanImage))
                {
                    RestoreDisplayBaseSprite(fishermanImage);
                }
                return;
            }

            if (!TryApplyCompositePreviewSprite(fishermanImage, selectedSprite, 0, true))
            {
                if (selectedSprite != null && selectedSprite.name.ToLowerInvariant().Contains("red"))
                {
                    ApplyFishermanRedHairPreview(fishermanImage);
                }
                else
                {
                    // Fallback for missing preview sprites
                    RestoreDisplayBaseSprite(fishermanImage);
                }
            }

            return;
        }

        if (selectedSprite != null && (selectedSprite.name.ToLowerInvariant().Contains("black") || selectedSprite.name.ToLowerInvariant().Contains("winning")))
        {
            if (!ApplyFishermanBlackHairPreview(fishermanImage))
            {
                RestoreDisplayBaseSprite(fishermanImage);
            }
            return;
        }

        if (selectedSprite != null && selectedSprite.name.ToLowerInvariant().Contains("red"))
        {
            if (!ApplyFishermanRedHairPreview(fishermanImage))
            {
                RestoreDisplayBaseSprite(fishermanImage);
            }
            return;
        }

        if (selectedSprite != null && GetFishermanCosmeticHatKey(selectedSprite.name).Contains("yellow"))
        {
            if (!ApplyFishermanYellowHatPreview(fishermanImage))
            {
                RestoreDisplayBaseSprite(fishermanImage);
            }
            return;
        }

        Sprite previewSprite = GetCompositePreviewSprite(selectedSprite, 0, true);
        if (previewSprite != null)
        {
            fishermanImage.sprite = previewSprite;
            fishermanImage.preserveAspect = true;
        }
        else
        {
            RestoreDisplayBaseSprite(fishermanImage);
        }
    }

    private void ClearFishermanHatFromDisplay()
    {
        if (FishermanDisplayObject == null)
        {
            return;
        }

        Image fishermanImage = FishermanDisplayObject.GetComponent<Image>();
        if (!ApplyFishermanRedHairPreview(fishermanImage))
        {
            RestoreDisplayBaseSprite(fishermanImage);
        }
    }

    private bool ApplyFishermanRedHairPreview(Image fishermanImage)
    {
        if (fishermanImage == null)
        {
            return false;
        }

        // Direct load from the exact sprite path to avoid normalization issues
        Sprite redHairSprite = Resources.Load<Sprite>("ShopUI/Fisherman Preview/Fisherman Red hair");
        if (redHairSprite == null)
        {
            redHairSprite = Resources.Load<Sprite>("ShopUI/Fisherman Preview/image-removebg-preview");
        }
        if (redHairSprite == null)
        {
            redHairSprite = Resources.Load<Sprite>("ShopUI/Fisherman Preview/fisherman_red_hair");
        }

        if (redHairSprite == null)
        {
            return false;
        }

        fishermanImage.sprite = redHairSprite;
        fishermanImage.preserveAspect = true;
        return true;
    }

    private bool ApplyFishermanBlackHairPreview(Image fishermanImage)
    {
        if (fishermanImage == null) return false;

        // Direct load from the exact sprite path to avoid normalization issues.
        // The bare "no hat" black-hair preview lives in the Black Hair Hats Preview subfolder.
        Sprite blackHairSprite = Resources.Load<Sprite>("ShopUI/Fisherman Preview/Black Hair Hats Preview/black hair");
        if (blackHairSprite == null)
        {
            blackHairSprite = Resources.Load<Sprite>("ShopUI/Fisherman Preview/Fisherman Black hair");
        }
        if (blackHairSprite == null)
        {
            blackHairSprite = Resources.Load<Sprite>("ShopUI/Fisherman Preview/Winning 1_0");
        }

        if (blackHairSprite != null)
        {
            fishermanImage.sprite = blackHairSprite;
            fishermanImage.preserveAspect = true;
            return true;
        }
        return false;
    }

    private bool ApplyFishermanYellowHatPreview(Image fishermanImage)
    {
        if (fishermanImage == null) return false;
        // Direct load from the exact sprite path to avoid normalization issues
        Sprite yellowHatSprite = Resources.Load<Sprite>("ShopUI/Fisherman Preview/Fisherman Yellow hat");
        if (yellowHatSprite != null)
        {
            fishermanImage.sprite = yellowHatSprite;
            fishermanImage.preserveAspect = true;
            return true;
        }
        return false;
    }

    private void BuildPreviewMapsIfNeeded()
    {
        if (previewMapsBuilt)
        {
            return;
        }

        previewMapsBuilt = true;
        fishPreviewSpritesByCosmetic[0] = BuildFishPreviewMap(false);
        fishPreviewSpritesByCosmetic[1] = BuildFishPreviewMap(true);
        BuildFishermanPreviewMap();
    }

    private Dictionary<string, Sprite> BuildFishPreviewMap(bool useTroutPreview)
    {
        Dictionary<string, Sprite> map = new Dictionary<string, Sprite>();
        List<Button> cosmeticButtons = GetOrderedCosmeticButtons(fishCosmeticItemButtons, FishCosmeticItemsRoot, null);
        Dictionary<string, Sprite> previewSpritesByHat = GetFishPreviewSpritesByHat(useTroutPreview);

        for (int i = 0; i < cosmeticButtons.Count; i++)
        {
            Sprite cosmeticSprite = GetButtonSprite(cosmeticButtons[i]);
            if (cosmeticSprite == null)
            {
                continue;
            }

            Sprite previewSprite = ResolveFishPreviewSprite(cosmeticSprite, previewSpritesByHat);
            if (previewSprite != null)
            {
                map[NormalizeSpriteName(cosmeticSprite)] = previewSprite;
            }
        }

        return map;
    }

    private void BuildFishermanPreviewMap()
    {
        fishermanPreviewSpritesByCosmetic.Clear();
        List<Button> cosmeticButtons = GetOrderedCosmeticButtons(fishermanCosmeticItemButtons, FishermanCosmeticItemsRoot, FishermanHatObject);
        List<Button> hairButtons = GetOrderedCosmeticButtons(fishermanCosmeticItemButtons, FishermanCosmeticItemsRoot, FishermanHairObject);
        Dictionary<string, Sprite> previewSpritesByHat = GetFishermanPreviewSpritesByHat();

        AddFishermanPreviewMappings(cosmeticButtons, previewSpritesByHat);
        AddFishermanPreviewMappings(hairButtons, previewSpritesByHat);
    }

    private void AddFishermanPreviewMappings(List<Button> cosmeticButtons, Dictionary<string, Sprite> previewSpritesByHat)
    {
        if (cosmeticButtons == null || previewSpritesByHat == null)
        {
            return;
        }

        for (int i = 0; i < cosmeticButtons.Count; i++)
        {
            Sprite cosmeticSprite = GetButtonSprite(cosmeticButtons[i]);
            if (cosmeticSprite == null)
            {
                continue;
            }

            Sprite previewSprite = ResolveFishermanPreviewSprite(cosmeticSprite, previewSpritesByHat);
            if (previewSprite != null)
            {
                fishermanPreviewSpritesByCosmetic[NormalizeSpriteName(cosmeticSprite)] = previewSprite;
            }
        }
    }

    private List<Button> GetOrderedCosmeticButtons(List<Button> sourceButtons, Transform itemRoot, GameObject requiredParent)
    {
        List<Button> orderedButtons = new List<Button>();
        if (sourceButtons == null)
        {
            return orderedButtons;
        }

        for (int i = 0; i < sourceButtons.Count; i++)
        {
            Button button = sourceButtons[i];
            if (button == null || IsClearFishCosmeticButton(button))
            {
                continue;
            }

            if (requiredParent != null && !button.transform.IsChildOf(requiredParent.transform))
            {
                continue;
            }

            if (itemRoot != null && !button.transform.IsChildOf(itemRoot))
            {
                continue;
            }

            if (GetButtonSprite(button) != null)
            {
                orderedButtons.Add(button);
            }
        }

        orderedButtons.Sort((a, b) => GetHierarchySortKey(a.transform).CompareTo(GetHierarchySortKey(b.transform)));
        return orderedButtons;
    }

    private static string GetHierarchySortKey(Transform transform)
    {
        if (transform == null)
        {
            return string.Empty;
        }

        List<int> indices = new List<int>();
        Transform current = transform;
        while (current != null)
        {
            indices.Add(current.GetSiblingIndex());
            current = current.parent;
        }

        indices.Reverse();
        return string.Join(".", indices.ConvertAll(index => index.ToString("D4")).ToArray());
    }

    private Dictionary<string, Sprite> GetFishPreviewSpritesByHat(bool useTroutPreview)
    {
        Dictionary<string, Sprite> spritesByHat = new Dictionary<string, Sprite>();
        List<Sprite> sprites = LoadPreviewSpritesFromFolder(FishPreviewAssetFolder, useTroutPreview ? "Trout" : "Fish");
        for (int i = 0; i < sprites.Count; i++)
        {
            Sprite sprite = sprites[i];
            if (sprite == null)
            {
                continue;
            }

            RegisterPreviewSprite(sprite);
            string hatKey = GetFishPreviewHatKey(sprite.name);
            if (!string.IsNullOrEmpty(hatKey) && !spritesByHat.ContainsKey(hatKey))
            {
                spritesByHat.Add(hatKey, sprite);
            }
        }

        return spritesByHat;
    }

    private Sprite ResolveFishPreviewSprite(Sprite cosmeticSprite, Dictionary<string, Sprite> previewSpritesByHat)
    {
        if (cosmeticSprite == null || previewSpritesByHat == null)
        {
            return null;
        }

        string hatKey = GetFishCosmeticHatKey(cosmeticSprite.name);
        if (!string.IsNullOrEmpty(hatKey) && previewSpritesByHat.TryGetValue(hatKey, out Sprite previewSprite))
        {
            return previewSprite;
        }

        return null;
    }

    private Dictionary<string, Sprite> GetFishermanPreviewSpritesByHat()
    {
        Dictionary<string, Sprite> spritesByHat = new Dictionary<string, Sprite>();
        List<Sprite> sprites = LoadPreviewSpritesFromFolder(FishermanPreviewAssetFolder, string.Empty);
        for (int i = 0; i < sprites.Count; i++)
        {
            Sprite sprite = sprites[i];
            if (sprite == null)
            {
                continue;
            }

            RegisterPreviewSprite(sprite);
            string hatKey = GetFishermanPreviewHatKey(sprite.name);
            if (!string.IsNullOrEmpty(hatKey) && !spritesByHat.ContainsKey(hatKey))
            {
                spritesByHat.Add(hatKey, sprite);
            }
        }

        return spritesByHat;
    }

    private Sprite ResolveFishermanPreviewSprite(Sprite cosmeticSprite, Dictionary<string, Sprite> previewSpritesByHat)
    {
        if (cosmeticSprite == null || previewSpritesByHat == null)
        {
            return null;
        }

        string hatKey = GetFishermanCosmeticHatKey(cosmeticSprite.name);
        if (!string.IsNullOrEmpty(hatKey) && previewSpritesByHat.TryGetValue(hatKey, out Sprite previewSprite))
        {
            return previewSprite;
        }

        return null;
    }

    private List<Sprite> FindScenePreviewSprites(string prefix)
    {
        List<Sprite> sprites = new List<Sprite>();
        string normalizedPrefix = NormalizeSpriteName(prefix);
        Image[] images = transform.root.GetComponentsInChildren<Image>(true);
        for (int i = 0; i < images.Length; i++)
        {
            Image image = images[i];
            Sprite sprite = image != null ? image.sprite : null;
            if (sprite == null)
            {
                continue;
            }

            string imageName = NormalizeSpriteName(image.name);
            string spriteName = NormalizeSpriteName(sprite);
            if (IsNumberedPreviewName(imageName, normalizedPrefix) || IsNumberedPreviewName(spriteName, normalizedPrefix))
            {
                sprites.Add(sprite);
            }
        }

        return sprites;
    }

    private List<Sprite> LoadPreviewSpritesFromAsset(string assetPath)
    {
        List<Sprite> sprites = new List<Sprite>();
#if UNITY_EDITOR
        if (!string.IsNullOrEmpty(assetPath))
        {
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            for (int i = 0; i < assets.Length; i++)
            {
                if (assets[i] is Sprite sprite)
                {
                    sprites.Add(sprite);
                    RegisterPreviewSprite(sprite);
                }
            }
        }
#endif
        return sprites;
    }

    private List<Sprite> LoadPreviewSpritesFromFolder(string folderPath, string filePrefix)
    {
        List<Sprite> sprites = new List<Sprite>();
        
        string resourcePath = "";
        if (!string.IsNullOrEmpty(folderPath) && folderPath.ToLowerInvariant().Contains("fisherman"))
        {
            resourcePath = "ShopUI/Fisherman Preview";
        }
        else
        {
            resourcePath = "ShopUI/Fish preview";
        }

        Sprite[] loadedSprites = Resources.LoadAll<Sprite>(resourcePath);
        if (loadedSprites != null)
        {
            string normalizedPrefix = NormalizeSpriteName(filePrefix);
            for (int i = 0; i < loadedSprites.Length; i++)
            {
                Sprite sprite = loadedSprites[i];
                if (sprite == null) continue;

                if (string.IsNullOrEmpty(normalizedPrefix) || NormalizeSpriteName(sprite.name).StartsWith(normalizedPrefix))
                {
                    sprites.Add(sprite);
                }
            }
        }
        
        return sprites;
    }


    private static string GetFishCosmeticHatKey(string cosmeticName)
    {
        string name = NormalizeSpriteName(cosmeticName);
        if (string.IsNullOrEmpty(name))
        {
            return string.Empty;
        }

        if (name.Contains("paperboat") || name.Contains("boat"))
        {
            return "boat";
        }

        if (name.Contains("cap"))
        {
            return "cap";
        }

        if (name.Contains("beret") || name.Contains("polish"))
        {
            return "polish";
        }

        if (name.Contains("default") || name.Contains("fishing"))
        {
            return "yellow";
        }

        if (name.Contains("hat2") || name.Contains("black") || name.Contains("top"))
        {
            return "black";
        }

        if (name == "hat" || name.Contains("orange"))
        {
            return "orange";
        }

        return string.Empty;
    }

    private static string GetFishPreviewHatKey(string previewName)
    {
        string name = NormalizeSpriteName(previewName);
        if (string.IsNullOrEmpty(name))
        {
            return string.Empty;
        }

        if (name.Contains("boat"))
        {
            return "boat";
        }

        if (name.Contains("cap"))
        {
            return "cap";
        }

        if (name.Contains("polish"))
        {
            return "polish";
        }

        if (name.Contains("yellow"))
        {
            return "yellow";
        }

        if (name.Contains("black"))
        {
            return "black";
        }

        if (name.Contains("orange"))
        {
            return "orange";
        }

        return string.Empty;
    }

    private static string GetFishermanCosmeticHatKey(string cosmeticName)
    {
        string name = NormalizeSpriteName(cosmeticName);
        if (string.IsNullOrEmpty(name))
        {
            return string.Empty;
        }

        if (name.Contains("redhair"))
        {
            return "redhair";
        }

        if (name.Contains("bluecap"))
        {
            return "bluecap";
        }

        if (name.Contains("chef") || name.Contains("white"))
        {
            return "white";
        }

        if (name.Contains("fishhat") || name.Contains("frog"))
        {
            return "frog";
        }

        if (name.Contains("turtle"))
        {
            return "turtle";
        }

        if (name.Contains("ranger"))
        {
            return "green";
        }

        if (name.Contains("redcap"))
        {
            return "red";
        }

        if (name.Contains("headphone") || name.Contains("headphones") || name.Contains("soda"))
        {
            return "headphone";
        }

        if (name.Contains("default") || name.Contains("fishing"))
        {
            return "yellow";
        }

        return string.Empty;
    }

    private static string GetFishermanPreviewHatKey(string previewName)
    {
        string name = NormalizeSpriteName(previewName);
        if (string.IsNullOrEmpty(name))
        {
            return string.Empty;
        }

        if (name.Contains("redhair"))
        {
            return "redhair";
        }

        if (name.Contains("bluecap"))
        {
            return "bluecap";
        }

        if (name.Contains("white"))
        {
            return "white";
        }

        if (name.Contains("griin"))
        {
            return "frog";
        }

        if (name.Contains("turtle"))
        {
            return "turtle";
        }

        if (name.Contains("green"))
        {
            return "green";
        }

        if (name.Contains("headphone") || name.Contains("headphones") || name.Contains("fishermnaheadphone") || name.Contains("soda"))
        {
            return "headphone";
        }

        if (name.Contains("redhat"))
        {
            return "red";
        }

        if (name.Contains("yellow"))
        {
            return "yellow";
        }

        return string.Empty;
    }

    private void RegisterPreviewSprite(Sprite sprite)
    {
        if (sprite == null)
        {
            return;
        }

        string key = NormalizeSpriteName(sprite);
        if (!previewSpritesByName.ContainsKey(key))
        {
            previewSpritesByName.Add(key, sprite);
        }
    }

    private static bool IsCharacterBasePreviewSprite(Sprite sprite)
    {
        if (sprite == null)
        {
            return true;
        }

        return sprite.rect.height > sprite.rect.width * 1.5f;
    }

    private static bool IsNumberedPreviewName(string normalizedName, string normalizedPrefix)
    {
        if (string.IsNullOrEmpty(normalizedName) || string.IsNullOrEmpty(normalizedPrefix))
        {
            return false;
        }

        if (!normalizedName.StartsWith(normalizedPrefix) || normalizedName.Length <= normalizedPrefix.Length)
        {
            return false;
        }

        char next = normalizedName[normalizedPrefix.Length];
        return next >= '0' && next <= '9';
    }

    private void CacheDisplayBaseSprite(Image image)
    {
        if (image != null && !displayBaseSprites.ContainsKey(image))
        {
            displayBaseSprites.Add(image, image.sprite);
        }
    }

    private void SetDisplayBaseSprite(Image image, Sprite sprite)
    {
        if (image == null || sprite == null)
        {
            return;
        }

        displayBaseSprites[image] = sprite;
    }

    private bool TrySetFishDisplaySprite(GameObject fishDisplay, string resourcePath)
    {
        Sprite sprite = Resources.Load<Sprite>(resourcePath);
        if (fishDisplay == null || sprite == null)
        {
            return false;
        }

        SpriteRenderer spriteRenderer = fishDisplay.GetComponent<SpriteRenderer>();
        if (spriteRenderer != null)
        {
            spriteRenderer.sprite = sprite;
            return true;
        }

        Image image = fishDisplay.GetComponent<Image>();
        if (image == null)
        {
            return false;
        }

        image.sprite = sprite;
        image.preserveAspect = true;
        SetDisplayBaseSprite(image, sprite);
        return true;
    }

    private void RestoreDisplayBaseSprite(Image image)
    {
        if (image == null)
        {
            return;
        }

        if (displayBaseSprites.TryGetValue(image, out Sprite baseSprite))
        {
            image.sprite = baseSprite;
            image.preserveAspect = true;
        }
    }

    private static Vector2 GetFishHatPreviewPosition(Sprite selectedSprite)
    {
        string name = NormalizeSpriteName(selectedSprite);
        switch (name)
        {
            case "beret": return new Vector2(-16f, 29f);
            case "fishermanhatdefaultfishinghat": return new Vector2(-8f, 29f);
            case "hat2": return new Vector2(-18f, 30f);
            case "cap": return new Vector2(-18f, 25f);
            case "paperboat": return new Vector2(-7f, 31f);
            default: return new Vector2(0f, 29f);
        }
    }

    private static Vector2 GetFishHatPreviewSize(Sprite selectedSprite)
    {
        string name = NormalizeSpriteName(selectedSprite);
        switch (name)
        {
            case "beret": return new Vector2(58f, 36f);
            case "fishermanhatdefaultfishinghat": return new Vector2(58f, 42f);
            case "paperboat": return new Vector2(52f, 34f);
            default: return new Vector2(54f, 38f);
        }
    }

    private static float GetFishHatPreviewRotation(Sprite selectedSprite)
    {
        string name = NormalizeSpriteName(selectedSprite);
        switch (name)
        {
            case "beret": return -8f;
            case "cap": return -15f;
            case "paperboat": return -15f;
            case "hat2": return 5f;
            default: return 0f;
        }
    }

    private static Sprite GetButtonSprite(Button button)
    {
        if (button == null)
        {
            return null;
        }

        Image[] images = button.GetComponentsInChildren<Image>(true);
        for (int i = 0; i < images.Length; i++)
        {
            Image image = images[i];
            if (image == null || image.sprite == null || IsCellBackgroundImage(image, button))
            {
                continue;
            }

            return image.sprite;
        }

        Image directImage = button.GetComponent<Image>();
        return directImage != null && directImage.sprite != null && !IsCellBackgroundImage(directImage, button)
            ? directImage.sprite
            : null;
    }

    private static bool IsCellBackgroundImage(Image image, Button ownerButton)
    {
        if (image == null || image.sprite == null)
        {
            return true;
        }

        string imageName = NormalizeSpriteName(image.name);
        string spriteName = NormalizeSpriteName(image.sprite);
        if (spriteName.Contains("boxselected")
            || spriteName.Contains("boxunselected")
            || spriteName.Contains("background")
            || spriteName.Contains("bacground")
            || spriteName.Contains("button")
            || spriteName == "uisprite")
        {
            return true;
        }

        if (image.transform == ownerButton.transform)
        {
            return imageName.Contains("cell") || imageName.Contains("slot") || imageName.Contains("box");
        }

        return false;
    }

    /// <summary>Sets isFishSelected / isFishermanSelected from whichever display is showing.</summary>
    private void RestoreSelectionFlagsFromDisplay()
    {
        ResolveFishDisplayObjects();
        bool fishShowing = FishDisplayObject != null && FishDisplayObject.activeInHierarchy;
        if (!fishShowing && FishDisplayObjects != null)
        {
            foreach (GameObject display in FishDisplayObjects)
            {
                if (display != null && display.activeInHierarchy)
                {
                    fishShowing = true;
                    break;
                }
            }
        }

        // Same as clicking that entry in the Display dropdown, so the flags, the Display label, the
        // HAT/HAIR options and the bottom-right preview all agree with the character on screen.
        // Setting only the flags left "DISPLAY: FISHERMAN" over a fish.
        if (fishShowing)
        {
            SelectFishDisplay();
        }
        else if (FishermanDisplayObject != null && FishermanDisplayObject.activeInHierarchy)
        {
            SelectFishermanDisplay();
        }
    }

    /// <summary>
    /// Re-syncs the shop page the moment it is back on screen with neither character selected —
    /// i.e. right after leaving a Dressing Room — instead of waiting for the next dropdown click.
    /// </summary>
    private void LateUpdate()
    {
        if (isFishSelected || isFishermanSelected)
        {
            return;
        }

        if (ShopPreviewRoot == null || !ShopPreviewRoot.activeInHierarchy
            || (ShopItemPanel != null && ShopItemPanel.activeInHierarchy)
            || (SaltShopPanel != null && SaltShopPanel.activeInHierarchy))
        {
            return;
        }

        RestoreSelectionFlagsFromDisplay();
    }

    private bool IsFishDisplayVisible()
    {
        if (!isFishSelected)
        {
            return false;
        }

        ResolveFishDisplayObjects();

        if (FishDisplayObjects != null && FishDisplayObjects.Length > 0)
        {
            for (int i = 0; i < FishDisplayObjects.Length; i++)
            {
                if (FishDisplayObjects[i] != null && FishDisplayObjects[i].activeInHierarchy)
                {
                    return true;
                }
            }

            return false;
        }

        return FishDisplayObject != null && FishDisplayObject.activeInHierarchy;
    }

    private bool IsFishermanDisplayVisible()
    {
        return isFishermanSelected
            && FishermanDisplayObject != null
            && FishermanDisplayObject.activeInHierarchy;
    }

    private int GetFishDisplayIndex(GameObject fishDisplay)
    {
        ResolveFishDisplayObjects();

        if (FishDisplayObjects == null || fishDisplay == null)
        {
            return 0;
        }

        for (int i = 0; i < FishDisplayObjects.Length; i++)
        {
            if (FishDisplayObjects[i] == fishDisplay)
            {
                return i;
            }
        }

        return 0;
    }

    private bool IsClearFishCosmeticButton(Button button)
    {
        if (button == null)
        {
            return false;
        }

        string buttonName = button.name.ToLowerInvariant();
        if (buttonName.Contains("clear") || buttonName.Contains("none") || buttonName.Contains("empty") || buttonName.Contains("x icon"))
        {
            return true;
        }

        return FishCosmeticItemsRoot != null
            && button.transform.parent == FishCosmeticItemsRoot
            && button.transform.GetSiblingIndex() == 0;
    }

    private bool IsClearFishermanCosmeticButton(Button button)
    {
        if (button == null)
        {
            return false;
        }

        string buttonName = button.name.ToLowerInvariant();
        if (buttonName.Contains("clear") || buttonName.Contains("none") || buttonName.Contains("empty") || buttonName.Contains("x icon"))
        {
            return true;
        }

        if (FishermanHatObject != null
            && button.transform.parent == FishermanHatObject.transform
            && button.transform.GetSiblingIndex() == 0)
        {
            return true;
        }

        return FishermanCosmeticItemsRoot != null
            && button.transform.parent == FishermanCosmeticItemsRoot
            && button.transform.GetSiblingIndex() == 0;
    }

    private static void RemoveCosmeticItemButtonListeners(List<Button> buttons, List<UnityAction> actions)
    {
        int count = Mathf.Min(buttons.Count, actions.Count);
        for (int i = 0; i < count; i++)
        {
            if (buttons[i] != null && actions[i] != null)
            {
                buttons[i].onClick.RemoveListener(actions[i]);
            }
        }
    }

    private void ApplyItemOpacity(List<Button> buttons, Button selectedButton)
    {
        for (int i = 0; i < buttons.Count; i++)
        {
            Button button = buttons[i];
            if (button == null)
            {
                continue;
            }

            float alpha = selectedButton != null && button == selectedButton ? SelectedItemOpacity : UnselectedItemOpacity;
            SetGraphicAlpha(button.gameObject, alpha);
            SetSelectedCellOutline(button, selectedButton != null && button == selectedButton);
        }
    }

    private void SetSelectedCellOutline(Button button, bool selected)
    {
        if (button == null || BoxSelectedSprite == null || BoxUnselectedSprite == null)
        {
            return;
        }

        Image targetImage = FindSelectionOutlineGraphic(button) as Image;
        if (targetImage != null)
        {
            Sprite previousSprite = targetImage.sprite;
            Sprite newSprite = selected ? BoxSelectedSprite : BoxUnselectedSprite;

            if (selected)
            {
                BringBoxAboveOtherBoxes(targetImage.transform);
            }

            if (previousSprite != newSprite)
            {
                targetImage.sprite = newSprite;
                targetImage.preserveAspect = false;

                string targetName = targetImage.gameObject.name;
                string newSpriteName = newSprite.name;

                if (selected)
                {
                    Debug.Log($"[ShopManager] Selected cosmetic: '{button.name}'. Changed element image '{targetName}' to '{newSpriteName}' (BoxSelected).");
                }
                else
                {
                    Debug.Log($"[ShopManager] Unselected cosmetic: '{button.name}'. Reassigned element image '{targetName}' to '{newSpriteName}' (BoxUnselected).");
                }
            }
        }
    }

    /// <summary>
    /// Draws the selected box after every other box. The grid's boxes overlap their neighbours by a
    /// few pixels, so a box drawn earlier had its blue bottom (and right) edge covered by the row
    /// below. Only boxes are passed: the close and page buttons that share the parent stay on top.
    /// </summary>
    private void BringBoxAboveOtherBoxes(Transform box)
    {
        Transform parent = box != null ? box.parent : null;
        if (parent == null)
        {
            return;
        }

        int lastBoxIndex = -1;
        for (int i = 0; i < parent.childCount; i++)
        {
            Image image = parent.GetChild(i).GetComponent<Image>();
            if (image != null && (image.sprite == BoxSelectedSprite || image.sprite == BoxUnselectedSprite))
            {
                lastBoxIndex = i;
            }
        }

        if (lastBoxIndex > box.GetSiblingIndex())
        {
            box.SetSiblingIndex(lastBoxIndex);
        }
    }

    private static Graphic FindSelectionOutlineGraphic(Button button)
    {
        if (button == null)
        {
            return null;
        }

        Transform current = button.transform;
        for (int i = 0; current != null && i < 4; i++)
        {
            Image image = current.GetComponent<Image>();
            if (image != null && (IsCellBackgroundImage(image, button) || IsNamedCellContainer(current)))
            {
                return image;
            }

            current = current.parent;
        }

        return button.targetGraphic != null ? button.targetGraphic : button.GetComponent<Graphic>();
    }

    private static bool IsNamedCellContainer(Transform transform)
    {
        if (transform == null)
        {
            return false;
        }

        string name = NormalizeSpriteName(transform.name);
        return name.Contains("cell") || name.Contains("slot") || name.Contains("box");
    }

    private static void SetGraphicAlpha(GameObject root, float alpha)
    {
        if (root == null)
        {
            return;
        }

        Graphic[] graphics = root.GetComponentsInChildren<Graphic>(true);
        for (int i = 0; i < graphics.Length; i++)
        {
            Graphic graphic = graphics[i];
            if (graphic == null)
            {
                continue;
            }

            Color color = graphic.color;
            color.a = alpha;
            graphic.color = color;
        }
    }

    private static bool IsCloseButton(Button button)
    {
        string name = button.name.ToLowerInvariant();
        return name.Contains("close") || name == "x" || name.Contains("back");
    }

    private static bool IsCosmeticItemImage(Image image)
    {
        if (image == null || image.sprite == null)
        {
            return false;
        }

        string name = image.name.ToLowerInvariant();
        if (name.Contains("close") || name == "x" || name.Contains("button") || name.Contains("background"))
        {
            return false;
        }

        return name.Contains("cosmeteic") || name.Contains("cosmetic") || name.Contains("hat") || name.Contains("hair");
    }

    private static bool IsClearCosmeticItemImage(Transform root, Image image)
    {
        if (root == null || image == null)
        {
            return false;
        }

        string name = image.name.ToLowerInvariant();
        if (name.Contains("clear") || name.Contains("none") || name.Contains("empty") || name.Contains("x icon"))
        {
            return true;
        }

        return image.transform.parent == root && image.transform.GetSiblingIndex() == 0;
    }

    private static string NormalizeSpriteName(Sprite sprite)
    {
        if (sprite == null)
        {
            return string.Empty;
        }

        string name = sprite.name.ToLowerInvariant();
        if (name.EndsWith("_0"))
        {
            name = name.Substring(0, name.Length - 2);
        }

        return name
            .Replace("_", string.Empty)
            .Replace("-", string.Empty)
            .Replace(" ", string.Empty);
    }

    private static string NormalizeSpriteName(string spriteName)
    {
        if (string.IsNullOrEmpty(spriteName))
        {
            return string.Empty;
        }

        string name = spriteName.ToLowerInvariant();
        if (name.EndsWith("_0"))
        {
            name = name.Substring(0, name.Length - 2);
        }

        return name
            .Replace("_", string.Empty)
            .Replace("-", string.Empty)
            .Replace(" ", string.Empty);
    }

    private static int GetSpriteNumericSuffix(string spriteName)
    {
        if (string.IsNullOrEmpty(spriteName))
        {
            return 0;
        }

        int value = 0;
        int multiplier = 1;
        bool foundDigit = false;

        for (int i = spriteName.Length - 1; i >= 0; i--)
        {
            char c = spriteName[i];
            if (c < '0' || c > '9')
            {
                break;
            }

            foundDigit = true;
            value += (c - '0') * multiplier;
            multiplier *= 10;
        }

        return foundDigit ? value : 0;
    }

    private static Image FindAnimatedShopImage(Transform root)
    {
        if (root == null)
        {
            return null;
        }

        Image[] images = root.GetComponentsInChildren<Image>(true);
        for (int i = 0; i < images.Length; i++)
        {
            Image image = images[i];
            if (image != null && image.sprite != null && image.sprite.name.StartsWith("Fishingshop2"))
            {
                return image;
            }
        }

        return images.Length > 0 ? images[0] : null;
    }

    private static void MakeButtonClickable(Button button)
    {
        button.interactable = true;

        Graphic targetGraphic = button.targetGraphic;
        if (targetGraphic == null)
        {
            targetGraphic = button.GetComponent<Graphic>();
            button.targetGraphic = targetGraphic;
        }

        if (targetGraphic != null)
        {
            targetGraphic.raycastTarget = true;
        }

        Graphic[] graphics = button.GetComponentsInChildren<Graphic>(true);
        for (int i = 0; i < graphics.Length; i++)
        {
            if (graphics[i] != null)
            {
                graphics[i].raycastTarget = true;
            }
        }
    }

    private static GameObject FindGameObjectByNames(Transform root, params string[] names)
    {
        if (root == null)
        {
            return null;
        }

        for (int i = 0; i < names.Length; i++)
        {
            Transform match = FindChildByName(root, names[i]);
            if (match != null)
            {
                return match.gameObject;
            }
        }

        return null;
    }

    private static Button FindButtonByNames(Transform root, params string[] names)
    {
        if (root == null)
        {
            return null;
        }

        for (int i = 0; i < names.Length; i++)
        {
            Transform match = FindChildByName(root, names[i]);
            if (match == null)
            {
                continue;
            }

            Button button = match.GetComponent<Button>();
            if (button != null)
            {
                return button;
            }
        }

        return null;
    }

    private static Transform FindChildByName(Transform root, string childName)
    {
        if (root == null)
        {
            return null;
        }

        if (root.name == childName)
        {
            return root;
        }

        for (int i = 0; i < root.childCount; i++)
        {
            Transform match = FindChildByName(root.GetChild(i), childName);
            if (match != null)
            {
                return match;
            }
        }

        return null;
    }

    private static void AddButtonListener(Button button, UnityEngine.Events.UnityAction action)
    {
        if (button == null)
        {
            return;
        }

        button.onClick.RemoveListener(action);
        button.onClick.AddListener(action);
    }

    private static void RemoveButtonListener(Button button, UnityEngine.Events.UnityAction action)
    {
        if (button != null)
        {
            button.onClick.RemoveListener(action);
        }
    }

    private static void SetActiveIfNotNull(GameObject target, bool active)
    {
        if (target != null)
        {
            target.SetActive(active);
        }
    }

    public bool CycleActiveDisplaySelection(int direction, LocalPlayManager localPlay)
    {
        if (!IsShopOpen())
        {
            return false;
        }

        LocalPlayManager playManager = localPlay != null ? localPlay : shopLocalPlayManager;

        // Closing the Dressing Room clears both flags while the shop page keeps showing the same
        // fish or fisherman. With neither set, every branch below refused to act (the fish
        // fallbacks themselves require isFishSelected), so after a wardrobe visit the arrows could
        // no longer change the fish's hat or species. Recover the flag from what is on screen.
        if (!isFishSelected && !isFishermanSelected)
        {
            RestoreSelectionFlagsFromDisplay();
        }

        // Route by the active selection flag first so fisherman cycling never falls through
        // to the LocalPlayManager fish-hat fallback (Req 4).
        if (isFishermanSelected)
        {
            EnsureShopPreviewRootActive();
            ShowFishermanDisplayOnly();
            if (selectedFishermanDisplayMode == FishermanDisplayModeHair)
            {
                CycleFishermanHairColor(direction);
            }
            else
            {
                CycleFishermanPreview(direction);
            }
            return true;
        }

        if (isFishSelected)
        {
            if (IsFishSpeciesModeSelected())
            {
                CycleFishSpecies(direction, playManager);
            }
            else
            {
                CycleFishHat(direction, playManager);
            }

            return true;
        }

        // Fallback to visibility-based detection when neither flag is set.
        if (IsFishDisplayVisible() && IsFishSpeciesModeSelected())
        {
            CycleFishSpecies(direction, playManager);
            return true;
        }

        if (IsFishDisplayVisible() && IsFishHatModeSelected())
        {
            CycleFishHat(direction, playManager);
            return true;
        }

        // Direct visibility check (not gated on isFishermanSelected) so a visible fisherman
        // preview always cycles fisherman content rather than falling through to fish cycling.
        if (FishermanDisplayObject != null && FishermanDisplayObject.activeInHierarchy)
        {
            if (selectedFishermanDisplayMode == FishermanDisplayModeHair)
            {
                CycleFishermanHairColor(direction);
            }
            else
            {
                CycleFishermanPreview(direction);
            }
            return true;
        }

        return false;
    }

    public bool IsShopOpen()
    {
        if (ShopItemPanel != null && ShopItemPanel.activeSelf)
        {
            return true;
        }

        if (FishFishermanCosmeticPanel != null && FishFishermanCosmeticPanel.activeSelf)
        {
            return true;
        }

        return ShopPreviewRoot != null && ShopPreviewRoot.activeSelf;
    }

    public bool IsCyclingSpecies()
    {
        if (ShopItemPanel != null && ShopItemPanel.activeSelf)
        {
            if (IsFishDisplayVisible() && IsFishSpeciesModeSelected())
            {
                return true;
            }
        }
        return false;
    }

    private List<Button> GetActiveCosmeticButtons(bool isFisherman)
    {
        List<Button> result = new List<Button>();
        List<Button> source = isFisherman ? fishermanCosmeticItemButtons : fishCosmeticItemButtons;
        
        if (!isFisherman)
        {
            for (int i = 0; i < source.Count; i++)
            {
                Button btn = source[i];
                if (btn != null)
                {
                    bool isClear = IsClearFishCosmeticButton(btn);
                    bool hasSprite = GetButtonSprite(btn) != null;
                    if (isClear || hasSprite)
                    {
                        result.Add(btn);
                    }
                }
            }
        }
        else
        {
            GameObject requiredParent = (selectedFishermanDisplayMode == FishermanDisplayModeHat)
                ? FishermanHatObject
                : FishermanHairObject;
            
            for (int i = 0; i < source.Count; i++)
            {
                Button btn = source[i];
                if (btn != null)
                {
                    if (requiredParent == null || btn.transform.IsChildOf(requiredParent.transform))
                    {
                        bool isClear = IsClearFishermanCosmeticButton(btn);
                        bool hasSprite = GetButtonSprite(btn) != null;
                        if (isClear || hasSprite)
                        {
                            result.Add(btn);
                        }
                    }
                }
            }
        }
        
        // Sort the buttons based on their hierarchy order so they cycle in the exact visual grid order!
        result.Sort((a, b) => GetHierarchySortKey(a.transform).CompareTo(GetHierarchySortKey(b.transform)));
        return result;
    }

    private int GetSelectedButtonIndex(List<Button> activeButtons, bool isFisherman)
    {
        Sprite selectedSprite = null;
        if (!isFisherman)
        {
            selectedSprite = CosmeticRuntimeApplier.GetSelectedFishHat();
        }
        else
        {
            selectedSprite = (selectedFishermanDisplayMode == FishermanDisplayModeHat)
                ? CosmeticRuntimeApplier.GetSelectedFishermanHat()
                : CosmeticRuntimeApplier.GetSelectedFishermanHair();
        }

        for (int i = 0; i < activeButtons.Count; i++)
        {
            Button btn = activeButtons[i];
            if (selectedSprite == null)
            {
                if (isFisherman ? IsClearFishermanCosmeticButton(btn) : IsClearFishCosmeticButton(btn))
                {
                    return i;
                }
            }
            else
            {
                // By name, not by reference: a fish wardrobe cell shows the artist's shop icon
                // (ShopIcons/FishHats/cap) while the selection holds the worn sprite (ShopUI/cap).
                // Both carry the hat id as their name; comparing references never matched, so the
                // arrows restarted from the first cell on every press.
                Sprite cellSprite = GetButtonSprite(btn);
                if (cellSprite == selectedSprite
                    || (cellSprite != null && cellSprite.name == selectedSprite.name))
                {
                    return i;
                }
            }
        }
        return 0;
    }

    public void CycleFishHat(int direction, LocalPlayManager localPlay)
    {
        List<Button> activeButtons = GetActiveCosmeticButtons(false);
        if (activeButtons.Count == 0)
        {
            return;
        }

        // Step past hats the fish cannot wear yet (still locked in the Sal-T shop). Taking just the
        // next cell parked the arrows on the first locked hat for good: the selection refused it, so
        // every press recomputed the same "next" cell and the player could never reach a hat again.
        int count = activeButtons.Count;
        int index = GetSelectedButtonIndex(activeButtons, false);
        for (int step = 0; step < count; step++)
        {
            index = (index + direction + count) % count;
            Button btn = activeButtons[index];
            if (IsFishHatCellSelectable(btn))
            {
                SelectCosmeticItem(fishCosmeticItemButtons, btn, false);
                return;
            }
        }
    }

    /// <summary>True when choosing this fish wardrobe cell would actually change the fish's hat.</summary>
    private bool IsFishHatCellSelectable(Button btn)
    {
        if (IsClearFishCosmeticButton(btn))
        {
            return true;
        }

        Sprite sprite = GetButtonSprite(btn);
        return sprite != null
            && !IsHatLockedInShop(sprite.name)
            && CosmeticRuntimeApplier.IsWearableByFish(sprite.name);
    }

    public void CycleFishSpecies(int direction, LocalPlayManager localPlay)
    {
        EnsureShopPreviewRootActive();
        ResolveFishDisplayObjects();

        if (FishDisplayObjects == null || FishDisplayObjects.Length == 0)
        {
            return;
        }

        int currentFish = Mathf.Clamp(LocalPlayManager.GetSelectedFishIndex(), 0, FishDisplayObjects.Length - 1);
        int fishCount = FishDisplayObjects.Length;
        for (int step = 0; step < fishCount; step++)
        {
            int candidate = (currentFish + direction + fishCount) % fishCount;
            if (IsFishSpeciesUnlocked(candidate, localPlay))
            {
                if (candidate == currentFish)
                {
                    break;
                }

                currentFish = candidate;
                PlayerPrefs.SetInt(LocalPlayManager.SelectedFishPrefKey, currentFish);
                LocalPlayManager.SetRuntimeSelectedFishIndex(currentFish);
                PlayerPrefs.Save();
                SyncLocalPlayFishSelection(currentFish, localPlay);
                RefreshSelectedFishDisplay();
                return;
            }

            currentFish = candidate;
        }
    }

    private static bool IsFishSpeciesUnlocked(int fishIndex, LocalPlayManager localPlay)
    {
        if (fishIndex <= 0)
        {
            return true;
        }

        if (fishIndex == 1)
        {
            return PlayerPrefs.GetInt(LocalPlayManager.TroutUnlockedPrefKey, 0) == 1;
        }

        return false;
    }

    private void SyncLocalPlayFishSelection(int fishIndex, LocalPlayManager localPlay)
    {
        if (localPlay == null)
        {
            return;
        }

        localPlay.ApplyFishSelectionFromShop(fishIndex);
    }

    // Both fisherman cycling entry points cycle the hair-coloured hat preview set
    // (red hair -> "Fisherman Preview" folder, black hair -> "Black Hair Hats Preview" folder).
    public void CycleFishermanHat(int direction)
    {
        CycleFishermanPreview(direction);
    }

    public void CycleFishermanHair(int direction)
    {
        CycleFishermanPreview(direction);
    }

    // ---- Fisherman hair-coloured hat preview cycling (Reqs 1-4, 6) ----

    private void CycleFishermanPreview(int direction)
    {
        EnsureShopPreviewRootActive();
        ShowFishermanDisplayOnly();

        if (FishermanDisplayObject != null && FishermanDisplayObject.GetComponent<FishermanRigPreview>() != null)
        {
            CycleFishermanSelection(direction);
            return;
        }

        List<Sprite> previews = GetActiveFishermanHairHatPreviews();
        if (previews.Count == 0)
        {
            return;
        }

        int currentIndex = GetCurrentFishermanPreviewIndex(previews);
        int nextIndex;
        if (currentIndex < 0)
        {
            nextIndex = direction >= 0 ? 0 : previews.Count - 1;
        }
        else
        {
            nextIndex = (currentIndex + direction + previews.Count) % previews.Count;
        }

        Sprite preview = previews[nextIndex];
        ShowFishermanPreviewSprite(preview);
        ApplyFishermanCosmeticFromPreview(preview);
    }

    /// <summary>
    /// Arrow cycling for the rig-drawn display: steps the real selection, and the display follows it.
    /// </summary>
    /// <remarks>
    /// Hat mode walks the wardrobe's hat cells in grid order, "no hat" first, so every hat in the
    /// wardrobe (the Gold Cap included) is reachable and the order matches what the player sees.
    /// Hats still locked in the Sal-T shop are skipped: the old picture cycle equipped them, which
    /// handed out unpaid hats. Hair mode toggles the two hair colours.
    /// </remarks>
    private void CycleFishermanSelection(int direction)
    {
        int step = direction >= 0 ? 1 : -1;

        // Same flags a wardrobe click sets: the bottom-right icon picks its layout from them, and
        // without this it used the fish layout and covered the HAT dropdown.
        isFishermanSelected = true;
        isFishSelected = false;

        if (!IsFishermanHatModeSelected())
        {
            bool black = CosmeticRuntimeApplier.GetSelectedFishermanHair() != null
                && CosmeticRuntimeApplier.GetSelectedFishermanHair().name.ToLowerInvariant().Contains("black");
            ShowFishermanHairColorPreview(!black);
            return;
        }

        List<Button> hatButtons = GetFishermanHatCosmeticButtons();
        var choices = new List<Sprite> { null };
        var choiceButtons = new List<Button> { null };
        foreach (Button button in hatButtons)
        {
            if (IsClearFishermanCosmeticButton(button))
            {
                choiceButtons[0] = button;
                continue;
            }

            Sprite sprite = GetButtonSprite(button);
            if (sprite != null && !IsHatLockedInShop(sprite.name))
            {
                choices.Add(sprite);
                choiceButtons.Add(button);
            }
        }

        Sprite current = CosmeticRuntimeApplier.GetSelectedFishermanHat();
        string currentKey = current != null ? NormalizeSpriteName(current) : null;
        int index = 0;
        for (int i = 1; i < choices.Count; i++)
        {
            if (NormalizeSpriteName(choices[i]) == currentKey)
            {
                index = i;
                break;
            }
        }

        int next = (index + step + choices.Count) % choices.Count;
        Sprite chosen = choices[next];
        CosmeticRuntimeApplier.SelectFishermanHat(chosen);
        selectedFishermanDisplayMode = FishermanDisplayModeHat;
        ForceUpdateHatIconPreview(chosen);
        ApplyItemOpacity(hatButtons, choiceButtons[next]);
        RefreshBottomRightPreview();
    }

    private int GetCurrentFishermanPreviewIndex(List<Sprite> previews)
    {
        if (FishermanDisplayObject == null || previews == null)
        {
            return -1;
        }

        Image image = FishermanDisplayObject.GetComponent<Image>();
        if (image == null || image.sprite == null)
        {
            return -1;
        }

        string currentKey = NormalizeSpriteName(image.sprite);
        for (int i = 0; i < previews.Count; i++)
        {
            if (NormalizeSpriteName(previews[i]) == currentKey)
            {
                return i;
            }
        }

        return -1;
    }

    private void ShowFishermanPreviewSprite(Sprite preview)
    {
        if (preview == null || FishermanDisplayObject == null)
        {
            return;
        }

        ShowFishermanDisplayOnly();
        Image image = FishermanDisplayObject.GetComponent<Image>();
        if (image != null)
        {
            CacheDisplayBaseSprite(image);
            image.sprite = preview;
            image.preserveAspect = true;
        }
    }

    // Maps the currently displayed preview back to its hat cosmetic icon, persists the
    // selection and refreshes the bottom-right Hat Icon (Req 6).
    private void ApplyFishermanCosmeticFromPreview(Sprite preview)
    {
        if (preview == null)
        {
            return;
        }

        Sprite cosmeticSprite = ResolveFishermanHatCosmeticFromPreview(preview);
        CosmeticRuntimeApplier.SelectFishermanHat(cosmeticSprite);
        selectedFishermanDisplayMode = FishermanDisplayModeHat;

        ForceUpdateHatIconPreview(cosmeticSprite);

        List<Button> hatButtons = GetFishermanHatCosmeticButtons();
        Button matching = FindCosmeticButtonForSprite(hatButtons, cosmeticSprite);
        if (matching != null)
        {
            ApplyItemOpacity(hatButtons, matching);
        }
    }

    private List<Sprite> GetActiveFishermanHairHatPreviews()
    {
        return IsBlackHairModeSelected() ? GetBlackHairHatPreviews() : GetRedHairHatPreviews();
    }

    private bool IsBlackHairModeSelected()
    {
        return GetFishermanPreviewHairMode() == FishermanHairModeBlack;
    }

    private string GetFishermanPreviewHairMode()
    {
        // A currently selected hair cosmetic wins; otherwise fall back to the persisted mode.
        Sprite hair = CosmeticRuntimeApplier.GetSelectedFishermanHair();
        if (hair != null)
        {
            return hair.name.ToLowerInvariant().Contains("black") ? FishermanHairModeBlack : FishermanHairModeRed;
        }

        return PlayerPrefs.GetString(FishermanPreviewHairModePrefKey, FishermanHairModeRed) == FishermanHairModeBlack
            ? FishermanHairModeBlack
            : FishermanHairModeRed;
    }

    private void SetFishermanPreviewHairMode(string mode)
    {
        string normalized = mode == FishermanHairModeBlack ? FishermanHairModeBlack : FishermanHairModeRed;
        PlayerPrefs.SetString(FishermanPreviewHairModePrefKey, normalized);
        PlayerPrefs.Save();
    }

    private List<Sprite> GetRedHairHatPreviews()
    {
        if (redHairHatPreviewSprites != null)
        {
            return redHairHatPreviewSprites;
        }

        redHairHatPreviewSprites = new List<Sprite>();
        Sprite[] loaded = Resources.LoadAll<Sprite>(FishermanRedHairPreviewFolder);
        if (loaded != null)
        {
            for (int i = 0; i < loaded.Length; i++)
            {
                Sprite sprite = loaded[i];
                // Resources.LoadAll is recursive: exclude the black-hair subfolder + the root black-hair preview.
                if (sprite == null || sprite.name.ToLowerInvariant().Contains("black"))
                {
                    continue;
                }

                redHairHatPreviewSprites.Add(sprite);
            }
        }

        redHairHatPreviewSprites.Sort((a, b) => string.Compare(a.name, b.name, StringComparison.OrdinalIgnoreCase));
        return redHairHatPreviewSprites;
    }

    private List<Sprite> GetBlackHairHatPreviews()
    {
        if (blackHairHatPreviewSprites != null)
        {
            return blackHairHatPreviewSprites;
        }

        blackHairHatPreviewSprites = new List<Sprite>();
        Sprite[] loaded = Resources.LoadAll<Sprite>(FishermanBlackHairPreviewFolder);
        if (loaded != null)
        {
            for (int i = 0; i < loaded.Length; i++)
            {
                if (loaded[i] != null)
                {
                    blackHairHatPreviewSprites.Add(loaded[i]);
                }
            }
        }

        blackHairHatPreviewSprites.Sort((a, b) => string.Compare(a.name, b.name, StringComparison.OrdinalIgnoreCase));
        return blackHairHatPreviewSprites;
    }

    private List<Button> GetFishermanHatCosmeticButtons()
    {
        List<Button> result = new List<Button>();
        for (int i = 0; i < fishermanCosmeticItemButtons.Count; i++)
        {
            Button btn = fishermanCosmeticItemButtons[i];
            if (btn == null)
            {
                continue;
            }

            if (FishermanHatObject != null)
            {
                if (!btn.transform.IsChildOf(FishermanHatObject.transform))
                {
                    continue;
                }
            }
            else if (!IsButtonInFishermanCosmetics(btn))
            {
                continue;
            }

            if (IsClearFishermanCosmeticButton(btn) || GetButtonSprite(btn) != null)
            {
                result.Add(btn);
            }
        }

        result.Sort((a, b) => GetHierarchySortKey(a.transform).CompareTo(GetHierarchySortKey(b.transform)));
        return result;
    }

    private Sprite ResolveFishermanHatCosmeticFromPreview(Sprite preview)
    {
        if (preview == null)
        {
            return null;
        }

        string previewKey = GetUnifiedFishermanHatKey(preview.name);
        if (string.IsNullOrEmpty(previewKey))
        {
            return null; // hair-only / no-hat preview
        }

        List<Button> hatButtons = GetFishermanHatCosmeticButtons();
        for (int i = 0; i < hatButtons.Count; i++)
        {
            Sprite cosmetic = GetButtonSprite(hatButtons[i]);
            if (cosmetic != null && GetUnifiedFishermanHatKey(cosmetic.name) == previewKey)
            {
                return cosmetic;
            }
        }

        return null;
    }

    private Sprite ResolveFishermanPreviewForCosmetic(Sprite cosmetic)
    {
        if (cosmetic == null)
        {
            return null;
        }

        string cosmeticKey = GetUnifiedFishermanHatKey(cosmetic.name);
        if (string.IsNullOrEmpty(cosmeticKey))
        {
            return null;
        }

        List<Sprite> previews = GetActiveFishermanHairHatPreviews();
        for (int i = 0; i < previews.Count; i++)
        {
            if (GetUnifiedFishermanHatKey(previews[i].name) == cosmeticKey)
            {
                return previews[i];
            }
        }

        return null;
    }

    // Shows the preview for a freshly selected fisherman hat cosmetic, respecting the current hair colour.
    private void ApplySelectedFishermanHatToDisplayForHairMode(Sprite cosmetic)
    {
        Sprite preview = ResolveFishermanPreviewForCosmetic(cosmetic);
        if (preview != null)
        {
            ShowFishermanPreviewSprite(preview);
            return;
        }

        ApplySelectedFishermanHatToDisplay(cosmetic);
    }

    // ---- Hair-colour cycling (Hair dropdown option): red <-> black ----

    // Next/prev in Hair mode toggles between the two hair colours (Reqs 1 & 2).
    private void CycleFishermanHairColor(int direction)
    {
        EnsureShopPreviewRootActive();
        ShowFishermanDisplayOnly();
        ShowFishermanHairColorPreview(!IsBlackHairModeSelected());
    }

    // Shows a hair colour: full-body hair preview on the cycling image + hair tuft icon bottom-right,
    // and persists the colour so the Hat option later cycles the matching preview folder.
    private void ShowFishermanHairColorPreview(bool black)
    {
        selectedFishermanDisplayMode = FishermanDisplayModeHair;
        ShowFishermanDisplayOnly();

        // Persisted colour drives which hat-preview folder the Hat option cycles (Reqs 2 & 3).
        SetFishermanPreviewHairMode(black ? FishermanHairModeBlack : FishermanHairModeRed);

        Sprite hairSprite = GetFishermanHairCosmeticSprite(black);
        CosmeticRuntimeApplier.SelectFishermanHair(hairSprite);

        Image image = FishermanDisplayObject != null ? FishermanDisplayObject.GetComponent<Image>() : null;
        if (image != null)
        {
            CacheDisplayBaseSprite(image);
            bool shown = black ? ApplyFishermanBlackHairPreview(image) : ApplyFishermanRedHairPreview(image);
            if (!shown)
            {
                RestoreDisplayBaseSprite(image);
            }
        }

        if (hairSprite != null)
        {
            ForceUpdateHatIconPreview(hairSprite);
        }
        else
        {
            RefreshBottomRightPreview();
        }
    }

    private Sprite GetFishermanHairCosmeticSprite(bool black)
    {
        return Resources.Load<Sprite>(black ? "ShopUI/Black_Hair" : "ShopUI/Red_Hair");
    }

    // Shows whatever fisherman preview matches the saved selection / current hair colour (shop entry).
    private void ShowCurrentFishermanPreview()
    {
        Sprite selectedHat = CosmeticRuntimeApplier.GetSelectedFishermanHat();
        if (selectedHat != null)
        {
            Sprite preview = ResolveFishermanPreviewForCosmetic(selectedHat);
            if (preview != null)
            {
                ShowFishermanPreviewSprite(preview);
                RefreshBottomRightPreview();
                return;
            }
        }

        Sprite basePreview = GetFishermanBaseHairPreview();
        if (basePreview != null)
        {
            ShowFishermanPreviewSprite(basePreview);
            // Sync the bottom-right Hat Icon to the shown preview's hat (null hat -> hidden).
            ApplyFishermanCosmeticFromPreview(basePreview);
            return;
        }

        RefreshBottomRightPreview();
    }

    private Sprite GetFishermanBaseHairPreview()
    {
        List<Sprite> previews = GetActiveFishermanHairHatPreviews();
        if (previews.Count == 0)
        {
            return null;
        }

        if (!IsBlackHairModeSelected())
        {
            // Red hair has a dedicated "no hat" preview ("Fisherman Red hair").
            for (int i = 0; i < previews.Count; i++)
            {
                string name = previews[i].name.ToLowerInvariant();
                if (string.IsNullOrEmpty(GetUnifiedFishermanHatKey(name)) && name.Contains("hair"))
                {
                    return previews[i];
                }
            }
        }

        return previews[0];
    }

    // Canonical hat-type key shared by hat cosmetics, red-hair previews and black-hair previews.
    // The cosmetic *sprite* file names are the source of truth (e.g. "FisherMan_Hat_-Soda_Hat",
    // "FisherMan_Hat_-Fish_Hat", "FisherMan_Hat_-Chef_Hat"), NOT the grid GameObject labels.
    //   Default/Fishing -> yellow   TurtleHat -> turtle      Ranger_Hat   -> ranger (red:"Green hat",  black:"Ranger hat")
    //   Blue_Cap -> bluecap         Red_Cap -> redcap        Fish_Hat     -> fish   (red:"griin hat",  black:"green frog")
    //   Chef_Hat -> chef            Soda_Hat -> soda         (red:"white hat"/black:"white soda")  (red/black:"headphone"/"headfon")
    private static string GetUnifiedFishermanHatKey(string rawName)
    {
        if (string.IsNullOrEmpty(rawName))
        {
            return string.Empty;
        }

        // Strip the character/prefix words first so "fisherman" never trips the "fish" hat check, etc.
        string n = rawName.ToLowerInvariant()
            .Replace("fishermna", " ")
            .Replace("fisherman", " ")
            .Replace("fishaerman", " ")
            .Replace("cosmeteic", " ")
            .Replace("black hair", " ")
            .Replace("blackhair", " ")
            .Replace("_", " ")
            .Replace("-", " ");

        if (n.Contains("turtle")) return "turtle";
        if (n.Contains("chef") || n.Contains("white")) return "chef";                 // white/chef bucket hat
        if (n.Contains("headphone") || n.Contains("headfon")) return "soda";          // "Soda_Hat" sprite == headphones
        if (n.Contains("soda")) return "soda";
        if (n.Contains("blu")) return "bluecap";                                      // "blue cap" / "Blu cap"
        if (n.Contains("yellow") || n.Contains("default") || n.Contains("fishing") || n.Contains("winning")) return "yellow";
        if (n.Contains("frog") || n.Contains("griin") || n.Contains("fish")) return "fish"; // green frog / fish hat
        if (n.Contains("ranger") || n.Contains("green")) return "ranger";             // green bucket / ranger hat
        if (n.Contains("red") && !n.Contains("hair")) return "redcap";                // "red cap" / "red hat"
        return string.Empty;
    }

    private List<Sprite> GetOrderedFishermanHatPreviewSprites()
    {
        if (orderedFishermanHatPreviewSprites != null)
        {
            return orderedFishermanHatPreviewSprites;
        }

        orderedFishermanHatPreviewSprites = new List<Sprite>();
        List<Sprite> loadedSprites = LoadPreviewSpritesFromFolder(FishermanPreviewAssetFolder, string.Empty);
        for (int i = 0; i < loadedSprites.Count; i++)
        {
            Sprite sprite = loadedSprites[i];
            if (sprite == null || IsFishermanHairPreviewSprite(sprite))
            {
                continue;
            }

            orderedFishermanHatPreviewSprites.Add(sprite);
        }

        orderedFishermanHatPreviewSprites.Sort((a, b) =>
            string.Compare(a.name, b.name, StringComparison.OrdinalIgnoreCase));
        return orderedFishermanHatPreviewSprites;
    }

    private static bool IsFishermanHairPreviewSprite(Sprite sprite)
    {
        if (sprite == null)
        {
            return false;
        }

        string name = NormalizeSpriteName(sprite.name);
        return name.Contains("redhair") || (name.Contains("red") && name.Contains("hair") && !name.Contains("hat"));
    }

    private bool TryCycleFishermanHatPreviewSprites(int direction)
    {
        if (FishermanDisplayObject == null)
        {
            return false;
        }

        Image fishermanImage = FishermanDisplayObject.GetComponent<Image>();
        if (fishermanImage == null)
        {
            return false;
        }

        List<Sprite> previewSprites = GetOrderedFishermanHatPreviewSprites();
        if (previewSprites.Count == 0)
        {
            return false;
        }

        int currentIndex = 0;
        Sprite currentSprite = fishermanImage.sprite;
        if (currentSprite != null)
        {
            string currentKey = NormalizeSpriteName(currentSprite);
            for (int i = 0; i < previewSprites.Count; i++)
            {
                if (NormalizeSpriteName(previewSprites[i]) == currentKey)
                {
                    currentIndex = i;
                    break;
                }
            }
        }

        int nextIndex = (currentIndex + direction + previewSprites.Count) % previewSprites.Count;
        Sprite nextPreview = previewSprites[nextIndex];
        if (nextPreview == null)
        {
            return false;
        }

        fishermanImage.sprite = nextPreview;
        fishermanImage.preserveAspect = true;

        Sprite cosmeticSprite = FindFishermanCosmeticSpriteForPreview(nextPreview);
        if (cosmeticSprite != null)
        {
            CosmeticRuntimeApplier.SelectFishermanHat(cosmeticSprite);
            List<Button> hatButtons = GetActiveCosmeticButtons(false);
            ApplyItemOpacity(hatButtons, FindCosmeticButtonForSprite(hatButtons, cosmeticSprite));
        }
        else
        {
            CosmeticRuntimeApplier.SelectFishermanHat(null);
        }

        RefreshBottomRightPreview();
        return true;
    }

    private Sprite FindFishermanCosmeticSpriteForPreview(Sprite previewSprite)
    {
        if (previewSprite == null)
        {
            return null;
        }

        BuildPreviewMapsIfNeeded();
        string previewKey = NormalizeSpriteName(previewSprite);

        foreach (KeyValuePair<string, Sprite> entry in fishermanPreviewSpritesByCosmetic)
        {
            if (entry.Value != null && NormalizeSpriteName(entry.Value) == previewKey)
            {
                return GetSpriteByNormalizedName(entry.Key);
            }
        }

        List<CosmeticPreviewRule> rules = FishermanPreviewRules;
        if (rules != null)
        {
            for (int i = 0; i < rules.Count; i++)
            {
                CosmeticPreviewRule rule = rules[i];
                if (rule == null || NormalizeSpriteName(rule.PreviewSpriteName) != previewKey)
                {
                    continue;
                }

                Sprite cosmeticSprite = GetSpriteByNormalizedName(rule.CosmeticName);
                if (cosmeticSprite != null)
                {
                    return cosmeticSprite;
                }
            }
        }

        return null;
    }

    private Sprite GetSpriteByNormalizedName(string normalizedName)
    {
        List<Button> buttons = fishermanCosmeticItemButtons;
        for (int i = 0; i < buttons.Count; i++)
        {
            Sprite sprite = GetButtonSprite(buttons[i]);
            if (sprite != null && NormalizeSpriteName(sprite) == NormalizeSpriteName(normalizedName))
            {
                return sprite;
            }
        }

        return null;
    }

    private static Button FindCosmeticButtonForSprite(List<Button> buttons, Sprite sprite)
    {
        if (buttons == null || sprite == null)
        {
            return null;
        }

        for (int i = 0; i < buttons.Count; i++)
        {
            Button button = buttons[i];
            if (button != null && GetButtonSprite(button) == sprite)
            {
                return button;
            }
        }

        return null;
    }
}

}