using Steamworks;
using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using TMPro;

using PanicAtThePond.Managers;
using PanicAtThePond.Controllers;
using PanicAtThePond.Gameplay;
using PanicAtThePond.UI;
using PanicAtThePond.Data;
using PanicAtThePond.Utilities;

namespace PanicAtThePond.Shop
{
public class LocalPlayManager : MonoBehaviour
{
    public Button backButton,BuyButton,BuyPanelBackButton;
    public GameObject[] Fish_Sprite,BuyFishInfoText;
    public Image SecondFish,LockImg;
    public Button Left_BTN,Right_BTN;
    [SerializeField] private GameObject[] InfoText;
    public GameObject LockItem,BuyPanel;
    [SerializeField] private GameObject FishermanDisplayObject;
    public GameObject fishermanYellowHat;

    // Set by ShopManager on the shop-preview instance. Marks this LocalPlayManager as the shop preview.
    [HideInInspector] public bool IsShopPreview;

    [Header("Fish Voyage Diagram")]
    public Color lockedDiagramFishColor = new Color(0.14150941f, 0.13950692f, 0.13950692f, 1f);
    [SerializeField] private Color unlockedDiagramFishColor = Color.white;

    private int Next_Fish;
    private Sprite[] originalFishSprites;
    private static bool hasRuntimeSelectedFish;
    private static int runtimeSelectedFishIndex;

    [Header("Hat Dropdown UI")]
    public Button HatButton;
    [SerializeField] private GameObject DD_List_HatButton;
    public Button FishOptionButton;
    [SerializeField] private Button FishSpeciesOptionButton;
    public TMP_Text HatButtonText;
    [SerializeField] private Text HatButtonLegacyText;

    private enum CyclingMode
    {
        FishHats,
        FishSpecies
    }
    private CyclingMode currentCyclingMode = CyclingMode.FishSpecies;

    public const string SelectedFishPrefKey = "SelectedFish";
    public const string TroutUnlockedPrefKey = "FishUnlocked_Trout";
    public const string SelectedFishPrefabPrefKey = "SelectedFishPrefab";
    public const string DefaultFishPrefabName = "Fish";
    public const string TroutFishPrefabName = "Fish 2";

    private static readonly string[] FishPrefabNames =
    {
        DefaultFishPrefabName,
        TroutFishPrefabName
    };

    // Per-species render scale, applied over the prefab. The trout was 3.3 when its art was a
    // 48px sprite; the v2 sheet draws it 108px wide inside the shared 200x140 canvas (2.25x), so
    // the multiplier drops by the same 2.25 to keep the trout exactly the size it is in game.
    private static readonly float[] FishPrefabScales =
    {
        1f,
        0.93f // 1.20 fixes item 10: a little smaller than the bass (was 1.466667)
    };

    private static readonly string[] TroutAchievementIds =
    {
        "GULPER",
        "WHAT_A_SNACK",
        "SOLO_ARTIST"
    };

    private void Awake()
    {
        CacheOriginalSprites();
    }

    private void Start()
    {
        Next_Fish = GetSelectedFishIndex();
        RefreshFishUnlocks();
        if (!IsFishUnlocked(Next_Fish))
        {
            Next_Fish = GetFirstUnlockedFishIndex();
        }

        if (BuyButton != null)
        {
            BuyButton.gameObject.SetActive(false);
            BuyButton.onClick.RemoveListener(BuyPanelON);
            BuyButton.onClick.AddListener(BuyPanelON);
        }

        if (BuyPanelBackButton != null)
        {
            BuyPanelBackButton.onClick.RemoveListener(BuyPanleClose);
            BuyPanelBackButton.onClick.AddListener(BuyPanleClose);
        }

        if (HatButton != null)
        {
            HatButton.onClick.RemoveListener(ToggleHatDropdown);
            HatButton.onClick.AddListener(ToggleHatDropdown);
        }

        if (FishOptionButton != null)
        {
            FishOptionButton.onClick.RemoveListener(SelectFishMode);
            FishOptionButton.onClick.AddListener(SelectFishMode);
        }

        if (FishSpeciesOptionButton != null)
        {
            FishSpeciesOptionButton.onClick.RemoveListener(SelectFishSpeciesMode);
            FishSpeciesOptionButton.onClick.AddListener(SelectFishSpeciesMode);
        }

        if (DD_List_HatButton != null)
        {
            DD_List_HatButton.SetActive(false);
        }

        if (HatButtonText != null)
        {
            HatButtonText.text = currentCyclingMode == CyclingMode.FishHats ? "FISH" : "FISH SPECIES";
        }
        if (HatButtonLegacyText != null)
        {
            HatButtonLegacyText.text = currentCyclingMode == CyclingMode.FishHats ? "FISH" : "FISH SPECIES";
        }

        RegisterArrowButtons();
        ResolveDisplayObjects();

        if (BuyPanel != null)
        {
            BuyPanel.SetActive(false);
        }

        ShowSelectedFish();
        KeepArrowButtonsOnScreen();
    }


    private void OnDestroy()
    {
        if (BuyButton != null)
        {
            BuyButton.onClick.RemoveListener(BuyPanelON);
        }

        if (BuyPanelBackButton != null)
        {
            BuyPanelBackButton.onClick.RemoveListener(BuyPanleClose);
        }

        if (HatButton != null)
        {
            HatButton.onClick.RemoveListener(ToggleHatDropdown);
        }

        if (FishOptionButton != null)
        {
            FishOptionButton.onClick.RemoveListener(SelectFishMode);
        }

        if (FishSpeciesOptionButton != null)
        {
            FishSpeciesOptionButton.onClick.RemoveListener(SelectFishSpeciesMode);
        }

        if (Right_BTN != null)
        {
            Right_BTN.onClick.RemoveListener(Tap_NextButton);
        }

        if (Left_BTN != null)
        {
            Left_BTN.onClick.RemoveListener(Tap_PreviosButton);
        }
    }


    private void OnEnable()
    {
        if (BackManager.instance != null && backButton != null)
        {
            BackManager.instance.RegisterScreen(backButton);
        }

        // Fresh shop open: the fish preview starts PLAIN. The equipped hat is only previewed in
        // Fish Species mode once the user engages a hat this visit (opens Hat mode / picks a hat).
        ShopManager.ResetFishHatPreviewSession();

        RefreshFishUnlocks();
        ResolveDisplayObjects();
        if (!IsFishUnlocked(Next_Fish))
        {
            Next_Fish = GetFirstUnlockedFishIndex();
        }

        ShowSelectedFish();
        KeepArrowButtonsOnScreen();
    }

    public void BackButton()
    {
        if (BackManager.instance != null)
        {
            BackManager.instance.UnregisterScreen();
        }

        gameObject.SetActive(false);
    }

    public void Tap_NextButton()
    {
        if (TryCycleShopSelection(1))
        {
            return;
        }

        if (currentCyclingMode == CyclingMode.FishHats)
        {
            CycleActiveFishHat(1);
        }
        else
        {
            CycleActiveFish(1);
        }
    }

    public void Tap_PreviosButton()
    {
        if (TryCycleShopSelection(-1))
        {
            return;
        }

        if (currentCyclingMode == CyclingMode.FishHats)
        {
            CycleActiveFishHat(-1);
        }
        else
        {
            CycleActiveFish(-1);
        }
    }


    private bool TryCycleShopSelection(int direction)
    {
        ShopManager shop = FindShopManager();
        if (shop != null && shop.IsShopOpen())
        {
            return shop.CycleActiveDisplaySelection(direction, this);
        }

        return false;
    }

    private static ShopManager FindShopManager()
    {
        ShopManager shop = FindAnyObjectByType<ShopManager>();
        if (shop == null)
        {
            ShopManager[] shops = FindObjectsByType<ShopManager>(FindObjectsInactive.Include);
            shop = shops != null && shops.Length > 0 ? shops[0] : null;
        }

        if (shop != null)
        {
            if (!shop.gameObject.activeSelf)
            {
                shop.gameObject.SetActive(true);
            }

            if (!shop.enabled)
            {
                shop.enabled = true;
            }
        }

        return shop;
    }

    public void ApplyFishSelectionFromShop(int fishIndex)
    {
        Next_Fish = Mathf.Clamp(fishIndex, 0, FishPrefabNames.Length - 1);
        ShowSelectedFish();
    }

    public bool CycleActiveFish(int direction)
    {
        HideFishermanDisplay();

        int nextUnlocked = FindUnlockedFish(Next_Fish, direction);
        if (nextUnlocked < 0)
        {
            int startCheck = (direction > 0) ? 0 : FishPrefabNames.Length - 1;
            if (IsFishUnlocked(startCheck))
            {
                nextUnlocked = startCheck;
            }
            else
            {
                nextUnlocked = FindUnlockedFish(startCheck, direction);
            }
        }

        if (nextUnlocked >= 0 && nextUnlocked != Next_Fish)
        {
            Next_Fish = nextUnlocked;
            ShowSelectedFish();
            return true;
        }

        return false;
    }

    private void ShowSelectedFish()
    {
        RefreshFishUnlocks();
        bool troutUnlocked = IsFishUnlocked(1);
        RefreshFishVoyageDiagram(troutUnlocked);
        HideFishermanDisplay();

        if (!IsFishUnlocked(Next_Fish))
        {
            Next_Fish = GetFirstUnlockedFishIndex();
        }

        CacheOriginalSprites();
        if (Fish_Sprite != null)
        {
            for (int i = 0; i < Fish_Sprite.Length; i++)
            {
                if (Fish_Sprite[i] != null)
                {
                    Fish_Sprite[i].SetActive(i == Next_Fish);

                    // Fish Species mode always shows each species' PLAIN preview (bass / trout). Fish
                    // hats are previewed only in Hat mode (fish-hat cycling), so no hat composite is
                    // applied here — not on shop entry and not when cycling species.
                    if (originalFishSprites != null && i < originalFishSprites.Length)
                    {
                        SetPreviewFishSprite(Fish_Sprite[i], originalFishSprites[i]);
                    }
                }
            }
        }

        if (BuyFishInfoText != null)
        {
            for (int i = 0; i < BuyFishInfoText.Length; i++)
            {
                if (BuyFishInfoText[i] != null)
                {
                    BuyFishInfoText[i].SetActive(false);
                }
            }
        }

        bool selectedFishUnlocked = IsFishUnlocked(Next_Fish);
        if (LockImg != null)
        {
            LockImg.gameObject.SetActive(!selectedFishUnlocked);
        }

        if (LockItem != null)
        {
            LockItem.SetActive(!selectedFishUnlocked);
        }

        if (BuyButton != null)
        {
            BuyButton.gameObject.SetActive(false);
        }

        if (BuyPanel != null)
        {
            BuyPanel.SetActive(false);
        }

        RefreshArrowButtons();

        PlayerPrefs.SetInt(SelectedFishPrefKey, Next_Fish);
        PlayerPrefs.SetString(SelectedFishPrefabPrefKey, GetFishPrefabNameForSelection(Next_Fish));
        SetRuntimeSelectedFishIndex(Next_Fish);
        PlayerPrefs.Save();
    }

    private void RefreshArrowButtons()
    {
        SetButtonInteractable(Left_BTN, true);
        SetButtonInteractable(Right_BTN, true);
    }

    private void RegisterArrowButtons()
    {
        if (Right_BTN != null)
        {
            Right_BTN.onClick.RemoveListener(Tap_NextButton);
            Right_BTN.onClick.AddListener(Tap_NextButton);
        }

        if (Left_BTN != null)
        {
            Left_BTN.onClick.RemoveListener(Tap_PreviosButton);
            Left_BTN.onClick.AddListener(Tap_PreviosButton);
        }
    }

    private void HideFishermanDisplay()
    {
        ResolveDisplayObjects();

        if (FishermanDisplayObject != null)
        {
            FishermanDisplayObject.SetActive(false);
        }

        if (fishermanYellowHat != null)
        {
            fishermanYellowHat.SetActive(false);
        }
    }

    private void ResolveDisplayObjects()
    {
        if (FishermanDisplayObject == null)
        {
            Transform fisherman = FindChildByName(transform, "FisherMan cycling hat");
            if (fisherman == null)
            {
                fisherman = FindChildByName(transform, "Fisherman cycling hat");
            }
            if (fisherman == null)
            {
                fisherman = FindChildByName(transform, "FisherMan");
            }
            if (fisherman == null)
            {
                fisherman = FindChildByName(transform, "Fisherman");
            }
            if (fisherman == null)
            {
                fisherman = FindChildByName(transform, "Fisherman Display");
            }
            if (fisherman == null)
            {
                fisherman = FindChildByName(transform, "FishermanDisplay");
            }

            FishermanDisplayObject = fisherman != null ? fisherman.gameObject : null;
        }

        if (fishermanYellowHat == null)
        {
            Transform yellowHat = FindChildByName(transform, "FisherMan yellow hat");
            if (yellowHat == null)
            {
                yellowHat = FindChildByName(transform, "Fisherman yellow hat");
            }

            fishermanYellowHat = yellowHat != null ? yellowHat.gameObject : null;
        }
    }

    private void RefreshFishVoyageDiagram(bool troutUnlocked)
    {
        SetActiveInfoText(0, troutUnlocked);
        SetActiveInfoText(1, troutUnlocked);
        SetActiveInfoText(2, !troutUnlocked);
        SetActiveInfoText(3, !troutUnlocked);

        if (SecondFish != null)
        {
            SecondFish.color = troutUnlocked ? GetUnlockedDiagramFishColor() : GetLockedDiagramFishColor();
        }
    }

    private Color GetLockedDiagramFishColor()
    {
        return lockedDiagramFishColor.a > 0f ? lockedDiagramFishColor : new Color(0.14150941f, 0.13950692f, 0.13950692f, 1f);
    }

    private Color GetUnlockedDiagramFishColor()
    {
        return unlockedDiagramFishColor.a > 0f ? unlockedDiagramFishColor : Color.white;
    }

    private void SetActiveInfoText(int index, bool active)
    {
        if (InfoText == null || index < 0 || index >= InfoText.Length || InfoText[index] == null)
        {
            return;
        }

        InfoText[index].SetActive(active);
    }

    private static void SetButtonInteractable(Button button, bool interactable)
    {
        if (button != null)
        {
            button.interactable = interactable;
        }
    }

    private int FindUnlockedFish(int startIndex, int direction)
    {
        int index = startIndex + direction;
        while (index >= 0 && index < FishPrefabNames.Length)
        {
            if (IsFishUnlocked(index))
            {
                return index;
            }

            index += direction;
        }

        return -1;
    }

    private int GetFirstUnlockedFishIndex()
    {
        for (int i = 0; i < FishPrefabNames.Length; i++)
        {
            if (IsFishUnlocked(i))
            {
                return i;
            }
        }

        return 0;
    }

    private static bool IsFishUnlocked(int fishIndex)
    {
        if (fishIndex == 0)
        {
            return true;
        }

        if (fishIndex == 1)
        {
            return PlayerPrefs.GetInt(TroutUnlockedPrefKey, 0) == 1;
        }

        return false;
    }

    private static void RefreshFishUnlocks()
    {
        if (PlayerPrefs.GetInt(TroutUnlockedPrefKey, 0) == 1)
        {
            return;
        }

        if (AreAllTroutAchievementsUnlocked())
        {
            PlayerPrefs.SetInt(TroutUnlockedPrefKey, 1);
            PlayerPrefs.Save();
        }
    }

    private static bool AreAllTroutAchievementsUnlocked()
    {
        for (int i = 0; i < TroutAchievementIds.Length; i++)
        {
            if (!IsAchievementUnlocked(TroutAchievementIds[i]))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsAchievementUnlocked(string achievementId)
    {
        if (PlayerPrefs.GetInt("Achievement_" + achievementId, 0) == 1)
        {
            return true;
        }

        if (!SteamManager.Initialized)
        {
            return false;
        }

        return SteamUserStats.GetAchievement(achievementId, out bool achieved) && achieved;
    }

    /// <summary>Back to the starting fish (Reset Player Progress).</summary>
    public static void ForgetSelectedFish()
    {
        hasRuntimeSelectedFish = false;
        runtimeSelectedFishIndex = 0;
        PlayerPrefs.DeleteKey(SelectedFishPrefKey);
        PlayerPrefs.DeleteKey(SelectedFishPrefabPrefKey);
        PlayerPrefs.Save();
    }

    public static string GetSelectedFishPrefabName()
    {
        return GetFishPrefabNameForSelection(GetSelectedFishIndex());
    }

    public static float GetSelectedFishScale()
    {
        return GetFishScaleForSelection(GetSelectedFishIndex());
    }

    public static int GetSelectedFishIndex()
    {
        RefreshFishUnlocks();

        int selectedFish = hasRuntimeSelectedFish
            ? runtimeSelectedFishIndex
            : PlayerPrefs.GetInt(SelectedFishPrefKey, 0);

        selectedFish = Mathf.Clamp(selectedFish, 0, FishPrefabNames.Length - 1);
        if (!IsFishUnlocked(selectedFish))
        {
            selectedFish = 0;
        }

        return selectedFish;
    }

    public static void SetRuntimeSelectedFishIndex(int selectedFish)
    {
        runtimeSelectedFishIndex = Mathf.Clamp(selectedFish, 0, FishPrefabNames.Length - 1);
        hasRuntimeSelectedFish = true;
    }

    public static string GetFishPrefabNameForSelection(int selectedFish)
    {
        int fishIndex = Mathf.Clamp(selectedFish, 0, FishPrefabNames.Length - 1);
        return FishPrefabNames[fishIndex];
    }

    public static float GetFishScaleForSelection(int selectedFish)
    {
        int fishIndex = Mathf.Clamp(selectedFish, 0, FishPrefabScales.Length - 1);
        return FishPrefabScales[fishIndex];
    }

    private void KeepArrowButtonsOnScreen()
    {
        KeepButtonInsideParent(Left_BTN);
        KeepButtonInsideParent(Right_BTN);
    }

    private static void KeepButtonInsideParent(Button button)
    {
        RectTransform rect = button != null ? button.transform as RectTransform : null;
        RectTransform parent = rect != null ? rect.parent as RectTransform : null;
        if (rect == null || parent == null)
        {
            return;
        }

        float halfWidth = parent.rect.width * 0.5f;
        float halfButtonWidth = rect.rect.width * 0.5f;
        float margin = 12f;
        Vector2 position = rect.anchoredPosition;
        position.x = Mathf.Clamp(position.x, -halfWidth + halfButtonWidth + margin, halfWidth - halfButtonWidth - margin);
        rect.anchoredPosition = position;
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

    public void BuyPanelON()
    {
        if (BuyPanel != null)
        {
            BuyPanel.SetActive(true);
        }
    }

    public void BuyPanleClose()
    {
        if (BuyPanel != null)
        {
            BuyPanel.SetActive(false);
        }
    }

    private void CacheOriginalSprites()
    {
        if (originalFishSprites != null) return;

        originalFishSprites = new Sprite[Fish_Sprite.Length];
        for (int i = 0; i < Fish_Sprite.Length; i++)
        {
            if (Fish_Sprite[i] != null)
            {
                SpriteRenderer sr = Fish_Sprite[i].GetComponent<SpriteRenderer>();
                if (sr != null)
                {
                    originalFishSprites[i] = sr.sprite;
                }
                else
                {
                    Image img = Fish_Sprite[i].GetComponent<Image>();
                    if (img != null)
                    {
                        originalFishSprites[i] = img.sprite;
                    }
                }
            }
        }

        // Bass (index 0) and trout (index 1) must always fall back to their PLAIN species preview
        // ("bass" / "trout"), never to whatever hatted composite the scene assigns to the Fish 1 /
        // Fish 2 Images ("Fish orange hat" / "Trout Cap hat"). Caching those as the base would make
        // the un-hatted species render a hat on shop entry or when cycling to it. The hat composites
        // stay available in "ShopUI/Fish preview", so they appear only while cycling fish hats.
        OverridePlainSpeciesBase(0, "ShopUI/Fish preview/bass");
        OverridePlainSpeciesBase(1, "ShopUI/Fish preview/trout");
    }

    private void OverridePlainSpeciesBase(int index, string resourcePath)
    {
        if (originalFishSprites == null || index < 0 || index >= originalFishSprites.Length)
        {
            return;
        }

        Sprite plain = Resources.Load<Sprite>(resourcePath);
        if (plain != null)
        {
            originalFishSprites[index] = plain;
        }
    }

    private void SetPreviewFishSprite(GameObject fishDisplay, Sprite sprite)
    {
        if (fishDisplay == null || sprite == null) return;

        SpriteRenderer sr = fishDisplay.GetComponent<SpriteRenderer>();
        if (sr != null)
        {
            sr.sprite = sprite;
        }
        else
        {
            Image img = fishDisplay.GetComponent<Image>();
            if (img != null)
            {
                img.sprite = sprite;
            }
        }
    }

    public void RestoreOriginalFishSprites()
    {
        CacheOriginalSprites();
        if (originalFishSprites != null && Fish_Sprite != null)
        {
            for (int i = 0; i < Fish_Sprite.Length; i++)
            {
                if (Fish_Sprite[i] != null && i < originalFishSprites.Length)
                {
                    SetPreviewFishSprite(Fish_Sprite[i], originalFishSprites[i]);
                }
            }
        }
    }

    private List<Sprite> GetCompositePreviewSprites(int fishIndex)
    {
        List<Sprite> list = new List<Sprite>();
        
        CacheOriginalSprites();
        if (originalFishSprites != null && fishIndex >= 0 && fishIndex < originalFishSprites.Length)
        {
            list.Add(originalFishSprites[fishIndex]);
        }
        else
        {
            list.Add(null);
        }

        Sprite[] compositeSprites = Resources.LoadAll<Sprite>("ShopUI/Fish preview");
        if (compositeSprites != null)
        {
            foreach (Sprite sprite in compositeSprites)
            {
                if (sprite == null) continue;

                string name = sprite.name.ToLowerInvariant();
                if (fishIndex == 0) // Bass
                {
                    if (name.Contains("fish") && !name.Contains("trout"))
                    {
                        list.Add(sprite);
                    }
                }
                else if (fishIndex == 1) // Trout
                {
                    if (name.Contains("trout"))
                    {
                        list.Add(sprite);
                    }
                }
            }
        }
        
        return list;
    }

    private string GetHatNameFromCompositeSpriteName(string compositeName)
    {
        string normName = compositeName.ToLowerInvariant();
        if (normName.Contains("yellow"))
        {
            return "FisherMan_Hat_-Default_-_Fishing_Hat";
        }
        if (normName.Contains("polish"))
        {
            return "beret";
        }
        if (normName.Contains("black"))
        {
            return "hat2";
        }
        if (normName.Contains("boat"))
        {
            return "paper_boat";
        }
        if (normName.Contains("cap"))
        {
            return "cap";
        }
        if (normName.Contains("orange"))
        {
            return "hat";
        }
        return ""; // No hat
    }

    private void CycleActiveFishHat(int direction)
    {
        List<Sprite> availableSprites = GetCompositePreviewSprites(Next_Fish);
        if (availableSprites.Count == 0) return;

        Sprite currentShowSprite = null;
        if (Fish_Sprite != null && Next_Fish >= 0 && Next_Fish < Fish_Sprite.Length && Fish_Sprite[Next_Fish] != null)
        {
            SpriteRenderer sr = Fish_Sprite[Next_Fish].GetComponent<SpriteRenderer>();
            if (sr != null)
            {
                currentShowSprite = sr.sprite;
            }
            else
            {
                Image img = Fish_Sprite[Next_Fish].GetComponent<Image>();
                if (img != null)
                {
                    currentShowSprite = img.sprite;
                }
            }
        }

        int currentIndex = 0;
        if (currentShowSprite != null)
        {
            currentIndex = availableSprites.IndexOf(currentShowSprite);
        }

        if (currentIndex < 0) currentIndex = 0;

        int nextIndex = (currentIndex + direction + availableSprites.Count) % availableSprites.Count;
        Sprite nextSprite = availableSprites[nextIndex];

        if (Fish_Sprite != null && Next_Fish >= 0 && Next_Fish < Fish_Sprite.Length && Fish_Sprite[Next_Fish] != null)
        {
            SetPreviewFishSprite(Fish_Sprite[Next_Fish], nextSprite);
        }

        string hatName = nextSprite != null ? GetHatNameFromCompositeSpriteName(nextSprite.name) : "";
        Sprite hatSprite = string.IsNullOrEmpty(hatName) ? null : CosmeticRuntimeApplier.GetSpriteByName(hatName);
        CosmeticRuntimeApplier.SelectFishHat(hatSprite);

        ShopManager shop = FindShopManager();
        if (shop != null)
        {
            shop.ForceUpdateHatIconPreview(hatSprite);
        }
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

    public void ToggleHatDropdown()
    {
        if (DD_List_HatButton != null)
        {
            DD_List_HatButton.SetActive(!DD_List_HatButton.activeSelf);
        }
    }

    public void SelectFishMode()
    {
        currentCyclingMode = CyclingMode.FishHats;
        if (DD_List_HatButton != null)
        {
            DD_List_HatButton.SetActive(false);
        }
        
        if (HatButtonText != null)
        {
            HatButtonText.text = "FISH";
        }
        if (HatButtonLegacyText != null)
        {
            HatButtonLegacyText.text = "FISH";
        }
    }

    public void SelectFishSpeciesMode()
    {
        currentCyclingMode = CyclingMode.FishSpecies;
        if (DD_List_HatButton != null)
        {
            DD_List_HatButton.SetActive(false);
        }
        
        if (HatButtonText != null)
        {
            HatButtonText.text = "FISH SPECIES";
        }
        if (HatButtonLegacyText != null)
        {
            HatButtonLegacyText.text = "FISH SPECIES";
        }
    }
}


}