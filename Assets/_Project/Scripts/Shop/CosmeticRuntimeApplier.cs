using UnityEngine;

using PanicAtThePond.Managers;
using PanicAtThePond.Controllers;
using PanicAtThePond.Gameplay;
using PanicAtThePond.UI;
using PanicAtThePond.Data;
using PanicAtThePond.Utilities;

namespace PanicAtThePond.Shop
{
public class CosmeticRuntimeApplier : MonoBehaviour
{
    public const string SelectedFishHatPrefKey = "SelectedFishHatCosmetic";
    public const string SelectedFishermanHatPrefKey = "SelectedFishermanHatCosmetic";
    public const string SelectedFishermanHairPrefKey = "SelectedFishermanHairCosmetic";

    private const string FishHatChildName = "Applied Fish Hat Cosmetic";

    // Where the cosmetics sit in the layered fisherman rig. The prefab draws its own layers at
    // body 1, boat 2, oars 3, arms 4, head 5, hair 6, rods 9 -- 7 and 8 are deliberately left
    // free so the hair overlay lands just above the hair sheet and the hat just above that, with
    // the rods still in front of both. These are offsets from the body (root) renderer's order.
    private const int FishermanHairSortingOffset = 6; // -> order 7, above the hair sheet at 6
    private const int FishermanHatSortingOffset = 7;  // -> order 8, above the head and the hair
    private const string FishermanHatChildName = "Applied Fisherman Hat Cosmetic";
    private const string FishermanHairChildName = "Applied Fisherman Hair Cosmetic";
    private const string ShopSpritesResourcePath = "ShopUI";

    /// <summary>Child transform on each character whose position the AnimationClips key to the head.</summary>
    private const string HeadAnchorName = "HeadAnchor";

    /// <summary>
    /// Horizontal hand-trim applied to every fisherman hat, in character-local units, positive =
    /// towards the face. One body pixel is 0.04 at the fisherman's 25 PPU, so this is a one pixel
    /// nudge. It is mirrored with the hat in <see cref="ApplyMirroring"/>, so it stays correct in
    /// both facings. Change this single value to re-trim every hat at once.
    /// </summary>
    private const float FishermanHatXTrim = -0.04f;
    private const string FishermanAnimatedHeadSheetName = "FishermansAnimations-Head_Sheet";

    /// <summary>Columns per row in the 4x24 fisherman sheets; also the width of every cosmetic bob table.</summary>
    private const int FrameColumnCount = 4;

    /// <summary>Fallback units-per-pixel used only when the body sprite cannot be read (100 PPU).</summary>
    private const float DefaultUnitsPerPixel = 0.01f;

    /// <summary>
    /// World units that one pixel of the body sprite occupies, read from the sprite the cosmetic is
    /// riding on.
    /// </summary>
    /// <remarks>
    /// The bob tables are measured in SOURCE PIXELS, so converting them to a local offset needs the
    /// body's own pixels-per-unit. This used to be hard-coded to 0.01, which is only correct at
    /// 100 PPU â€” the fisherman ships at 25 PPU and the fish at 50, so their hats moved a quarter and
    /// a half as far as the head respectively. Reading it from the sprite also means the value stays
    /// correct after the project migrates everything to 100 PPU.
    /// </remarks>
    private float UnitsPerPixel =>
        rootRenderer != null && rootRenderer.sprite != null && rootRenderer.sprite.pixelsPerUnit > 0f
            ? 1f / rootRenderer.sprite.pixelsPerUnit
            : DefaultUnitsPerPixel;

    private static Sprite selectedFishHat;
    private static Sprite selectedFishermanHat;
    private static Sprite selectedFishermanHair;
    private static Sprite[] cachedShopSprites;

    private SpriteRenderer rootRenderer;
    private SpriteRenderer cosmeticRenderer;
    private Animator rootAnimator;

    /// <summary>
    /// The head anchor this cosmetic is parented to, or null on a character with no anchor.
    /// </summary>
    /// <remarks>
    /// Non-null means the animation itself positions this cosmetic and <c>LateUpdate</c> must not
    /// touch its local position. Null keeps the legacy reconstruction path alive for anything that
    /// has not been rebuilt.
    /// </remarks>
    private Transform headAnchor;
    private Vector3 baseLocalPosition;
    private Vector3 baseLocalRotation;
    private Vector3 baseLocalScale;
    private bool followsFishermanAnimation;
    private bool usesAnimatedFishermanHeadReplacement;
    private Sprite[] animatedFishermanHeadSprites;

    private static readonly int[,] HeadCenterYGrid = new int[24, 4]
    {
        { 19, 19, 20, 20 }, // 0: castingleft
        { 20, 19, 19, 20 }, // 1: castingright
        { 20, 19, 19, 20 }, // 2: cryleft
        { 20, 19, 19, 20 }, // 3: cryright
        { 20, 19, 20, 21 }, // 4: fightingleft
        { 20, 20, 20, 20 }, // 5: fightingright
        { 20, 20, 19, 19 }, // 6: fishgotofffacingleft
        { 20, 19, 20, 21 }, // 7: fishgotofffacingright
        { 20, 19, 19, 20 }, // 8: fishingleft
        { 20, 19, 20, 21 }, // 9: fishingright
        { 20, 19, 21, 21 }, // 10: idleleft
        { 21, 20, 21, 21 }, // 11: idleright
        { 19, 19, 20, 20 }, // 12: leftpoletooar
        { 20, 19, 19, 20 }, // 13: movebackwards
        { 20, 19, 19, 20 }, // 14: moveforward
        { 20, 19, 19, 20 }, // 15: movereversebackwards
        { 20, 19, 20, 21 }, // 16: movereverseforward
        { 20, 20, 19, 20 }, // 17: oartoleftpole
        { 20, 20, 19, 19 }, // 18: oartorightpole
        { 20, 19, 20, 21 }, // 19: reelingleft
        { 20, 19, 19, 20 }, // 20: reelingright
        { 20, 19, 20, 21 }, // 21: righttoleftpole
        { 20, 19, 21, 21 }, // 22: winningleft
        { 21, 20, 21, 21 }  // 23: winningright
    };

    private struct CosmeticTransform
    {
        public readonly Vector3 Position;
        public readonly Vector3 Rotation;
        public readonly Vector3 Scale;

        public CosmeticTransform(Vector3 position, Vector3 rotation, Vector3 scale)
        {
            Position = position;
            Rotation = rotation;
            Scale = scale;
        }
    }

    /// <summary>
    /// True when <paramref name="spriteName"/> is a fisherman-category cosmetic.
    /// </summary>
    /// <remarks>
    /// Prefers <c>shop_config.json</c>'s category so renaming art cannot break the check, and falls
    /// back to the naming convention when the id is not catalogued (previews, legacy sprites).
    /// </remarks>
    private static bool IsFishermanCategorySprite(string spriteName)
    {
        if (string.IsNullOrEmpty(spriteName))
        {
            return false;
        }

        // EXACT id match only. Loose matching is wrong here: it treats the fish hat "cap" as the
        // fisherman hat "FisherMan_Hat_-Blue_Cap" (one name is a substring of the other once the
        // separators are stripped), which would reject a perfectly valid fish hat.
        string normalized = NormalizeSpriteName(spriteName);

        ShopConfig config = ShopConfig.Load();
        if (config != null && config.hats != null)
        {
            for (int i = 0; i < config.hats.Count; i++)
            {
                ShopConfig.HatEntry entry = config.hats[i];
                if (entry != null && NormalizeSpriteName(entry.id) == normalized)
                {
                    return entry.category == "fisherman_hat";
                }
            }
        }

        return normalized.StartsWith("fisherman") || normalized.Contains("turtlehat");
    }

    /// <summary>
    /// Stores the player's fish hat choice. A fisherman-category sprite is rejected outright.
    /// </summary>
    /// <remarks>
    /// The two slots used to be able to cross-contaminate: <c>ShopManager</c> routes a cosmetic click
    /// by hierarchy, and when a button matched neither the fish nor the fisherman root the routing
    /// flag kept its previous value, letting a fisherman hat be written here. That produced
    /// <c>SelectedFishHatCosmetic = FisherMan_Hat_-Default_-_Fishing_Hat</c> in a real save, and a
    /// fisherman hat cannot resolve to a valid fish cosmetic â€” so the fish rendered no hat at all.
    /// Guarding at the setter makes the mistake impossible however the caller was routed.
    /// </remarks>
    public static void SelectFishHat(Sprite sprite)
    {
        if (sprite != null && IsPreviewSprite(sprite.name))
        {
            Sprite cleanSprite = ResolveFishHatFromCompositePreview(sprite);
            if (cleanSprite != null)
            {
                sprite = cleanSprite;
            }
        }

        if (sprite != null && !IsWearableByFish(sprite.name))
        {
            Debug.LogWarning("[CosmeticRuntimeApplier] Refused to store fisherman hat '" + sprite.name
                + "' as the FISH hat. Keeping the previous fish hat.");
            return;
        }

        selectedFishHat = sprite;
        SaveSelectedSpriteName(SelectedFishHatPrefKey, sprite);
    }

    /// <summary>
    /// The default Fishing Hat is shared: it is the first cell of the fish wardrobe, has its own
    /// fish placement (<c>fishermanhatdefaultfishinghat</c>) and in-game sprite in
    /// Resources/FishHatsInGame. Every other fisherman-category hat stays off the fish.
    /// </summary>
    private const string SharedDefaultHatId = "fishermanhatdefaultfishinghat";

    /// <summary>True when a fish may wear this hat.</summary>
    public static bool IsWearableByFish(string spriteName)
    {
        if (string.IsNullOrEmpty(spriteName))
        {
            return true;
        }

        return NormalizeSpriteName(spriteName) == SharedDefaultHatId
            || !IsFishermanCategorySprite(spriteName);
    }

    /// <summary>
    /// Resolves a fish hat cosmetic from a composite preview sprite name (e.g. "Fish_Hat_Boat_Fish1")
    /// back to the clean shop UI sprite (e.g. "paper_boat").
    /// Mirrors LocalPlayManager.GetHatNameFromCompositeSpriteName.
    /// </summary>
    private static Sprite ResolveFishHatFromCompositePreview(Sprite previewSprite)
    {
        if (previewSprite == null) return null;
        string hatName = GetFishHatNameFromCompositePreview(previewSprite.name);
        return string.IsNullOrEmpty(hatName) ? null : GetSpriteByName(hatName);
    }

    /// <summary>
    /// Extracts the hat sprite name from a composite preview sprite name.
    /// e.g. "Fish_Hat_Boat_Fish1" â†’ "paper_boat"
    /// </summary>
    private static string GetFishHatNameFromCompositePreview(string compositeName)
    {
        if (string.IsNullOrEmpty(compositeName)) return string.Empty;
        string normName = compositeName.ToLowerInvariant();
        if (normName.Contains("yellow")) return "FisherMan_Hat_-Default_-_Fishing_Hat";
        if (normName.Contains("polish")) return "beret";
        if (normName.Contains("black")) return "hat2";
        if (normName.Contains("boat")) return "paper_boat";
        if (normName.Contains("cap")) return "cap";
        if (normName.Contains("orange")) return "hat";
        return string.Empty;
    }

    public static Sprite GetSelectedFishHat()
    {
        EnsureSelectionsLoaded();
        return selectedFishHat;
    }

    public static void SelectFishermanHat(Sprite sprite)
    {
        if (sprite != null && IsPreviewSprite(sprite.name))
        {
            Sprite cleanSprite = GetSpriteByName(sprite.name);
            if (cleanSprite != null)
            {
                sprite = cleanSprite;
            }
        }
        selectedFishermanHat = sprite;
        // Client, Dec 21: a hair COLOUR (red/black) is kept when a hat is chosen - the v2 rig draws
        // the hat over the coloured hair. Only old-style hair cosmetics still replace each other.
        if (!IsHairColor(selectedFishermanHair))
        {
            selectedFishermanHair = null;
            SaveSelectedSpriteName(SelectedFishermanHairPrefKey, null);
        }
        SaveSelectedSpriteName(SelectedFishermanHatPrefKey, sprite);
    }

    /// <summary>True for the red/black hair colours, which combine with any hat.</summary>
    public static bool IsHairColor(Sprite hair)
    {
        if (hair == null) return false;
        string n = hair.name.ToLowerInvariant();
        return n.Contains("red") || n.Contains("black");
    }

    public static Sprite GetSelectedFishermanHat()
    {
        EnsureSelectionsLoaded();
        return selectedFishermanHat;
    }

    public static void SelectFishermanHair(Sprite sprite)
    {
        if (sprite != null && IsPreviewSprite(sprite.name))
        {
            Sprite cleanSprite = GetSpriteByName(sprite.name);
            if (cleanSprite != null)
            {
                sprite = cleanSprite;
            }
        }
        selectedFishermanHair = sprite;
        if (!IsHairColor(sprite))
        {
            selectedFishermanHat = null;
            SaveSelectedSpriteName(SelectedFishermanHatPrefKey, null);
        }
        SaveSelectedSpriteName(SelectedFishermanHairPrefKey, sprite);
    }

    public static Sprite GetSelectedFishermanHair()
    {
        EnsureSelectionsLoaded();
        return selectedFishermanHair;
    }

    public static void ApplyToFish(GameObject fish)
    {
        EnsureSelectionsLoaded();

        if (fish == null)
        {
            return;
        }

        Animator anim = fish.GetComponent<Animator>();
        RemoveCosmetic(fish, FishHatChildName);

        if (selectedFishHat == null)
        {
            if (anim != null)
            {
                if (IsBassFish(fish))
                    anim.runtimeAnimatorController = Resources.Load<RuntimeAnimatorController>("FishControllers/Fish 1 Default");
                else if (IsTroutFish(fish))
                    anim.runtimeAnimatorController = Resources.Load<RuntimeAnimatorController>("FishControllers/Fish 2 Default");
            }
            return;
        }

        RuntimeAnimatorController newController = anim != null
            ? Resources.Load<RuntimeAnimatorController>("FishControllers/" + selectedFishHat.name)
            : null;

        if (newController != null)
        {
            if (anim.runtimeAnimatorController != newController)
            {
                anim.runtimeAnimatorController = newController;
            }

            return;
        }

        // No pre-baked controller answers to this name. The controllers under FishControllers/ are
        // species-prefixed ("bass_orange_hat_0", "trout_top_hat_0") while the shop stores a tile or
        // sprite name, and SO_CosmeticCatalog - which exists to bridge the two - has an empty
        // animator on every entry. Without this fallback the hat the player bought renders as
        // nothing at all, because the modular hat was already removed above.
        ApplyFishHatByName(fish, selectedFishHat.name);
    }

    public static void ApplyToFisherman(GameObject fisherman)
    {
        EnsureSelectionsLoaded();

        if (fisherman == null)
        {
            return;
        }

        // --- NEW MODULAR FISHERMAN LOGIC ---
        Transform headTransform = fisherman.transform.Find(SceneObjectNames.FishermanHeadLower); // Prefab (2) uses lowercase "head"
        if (headTransform == null) headTransform = fisherman.transform.Find(SceneObjectNames.FishermanHeadUpper);

        if (headTransform != null)
        {
            // Destroy obsolete modular animation components at runtime to prevent logs/warnings and conflicts
            MonoBehaviour[] scripts = fisherman.GetComponents<MonoBehaviour>();
            foreach (MonoBehaviour script in scripts)
            {
                if (script != null)
                {
                    string typeName = script.GetType().Name;
                    if (typeName == "FishermanAnimationSystem" ||
                        typeName == "FishermanAnimationController" ||
                        typeName == "FishermanAnimationVerifier" ||
                        typeName == "FishermanHatSystem")
                    {
                        if (Application.isPlaying)
                            Destroy(script);
                        else
                            DestroyImmediate(script);
                    }
                }
            }

            // Ensure the root has a SpriteRenderer for the animation to play on!
            SpriteRenderer rootRenderer = fisherman.GetComponent<SpriteRenderer>();
            if (rootRenderer == null)
            {
                rootRenderer = fisherman.AddComponent<SpriteRenderer>();
                rootRenderer.sortingLayerName = "Default"; 
                rootRenderer.sortingOrder = 1; 
            }

            // Let's resolve the controller to play on the root based on selected hat and hair
            string hairName = selectedFishermanHair != null ? selectedFishermanHair.name.ToLowerInvariant() : "";
            string hatName = selectedFishermanHat != null ? selectedFishermanHat.name.ToLowerInvariant() : "";
            RuntimeAnimatorController newController = null;
            
            bool isPreBaked = IsHatPreBaked(hatName);

            if (isPreBaked)
            {
                if (hatName.Contains("yellow") || hatName.Contains("fishing_hat") || hatName.Contains("default")) 
                    newController = Resources.Load<RuntimeAnimatorController>("FishermanControllers/ANIM_FisherManYellowHat");
                else if (hatName.Contains("backwards_cap") || hatName.Contains("backwards"))
                    newController = Resources.Load<RuntimeAnimatorController>("FishermanControllers/FisherMan (Backwards Cap)");
                else if (hatName.Contains("blue_cap") || hatName.Contains("blue cap"))
                    newController = Resources.Load<RuntimeAnimatorController>("FishermanControllers/FisherMan (Blue Cap)");
                else if (hatName.Contains("frog") || hatName.Contains("griin"))
                    newController = Resources.Load<RuntimeAnimatorController>("FishermanControllers/FisherMan (Frog Hat)");
                else if (hatName.Contains("green_bucket_hat") || (hatName.Contains("green") && !hatName.Contains("pointed") && !hatName.Contains("griin")))
                    newController = Resources.Load<RuntimeAnimatorController>("FishermanControllers/FisherMan (Green Bucket Hat)");
                else if (hatName.Contains("green_pointed_hat") || hatName.Contains("griin"))
                    newController = Resources.Load<RuntimeAnimatorController>("FishermanControllers/FisherMan (Green Pointed Hat)");
                else if (hatName.Contains("headphones") || hatName.Contains("headphone"))
                    newController = Resources.Load<RuntimeAnimatorController>("FishermanControllers/FisherMan (Headphones)");
                else if (hatName.Contains("silver_bucket_hat") || hatName.Contains("silver"))
                    newController = Resources.Load<RuntimeAnimatorController>("FishermanControllers/FisherMan (Silver Bucket Hat)");
                else if (hatName.Contains("straw_hat") || hatName.Contains("straw") || hatName.Contains("white hat"))
                    newController = Resources.Load<RuntimeAnimatorController>("FishermanControllers/FisherMan (Straw Hat)");
            }

            // A hat may be flagged pre-baked but its baked controller asset may be missing from
            // Resources (only "Yellow Hat", "Black Hair", "Red Hair" actually ship). In that case fall
            // back to MODULAR rendering (clean body controller + child hat sprite) so the hat STILL
            // shows instead of silently disappearing.
            bool renderHatAsModular = !isPreBaked || newController == null;

            if (newController == null)
            {
                // Fallback to clean hair controller (no hat pre-baked)
                if (hairName.Contains("black"))
                    newController = Resources.Load<RuntimeAnimatorController>("FishermanControllers/ANIM_FisherManBlackHair");
                else
                    newController = Resources.Load<RuntimeAnimatorController>("FishermanControllers/ANIM_FisherManRedHair");
            }

            Animator rootAnim = fisherman.GetComponent<Animator>();
            if (rootAnim != null && newController != null)
            {
                if (rootAnim.runtimeAnimatorController != newController)
                {
                    rootAnim.runtimeAnimatorController = newController;
                }
            }

            // Enable root renderer only when the hat is truly baked into the body; otherwise disable
            // it so the modular child parts (incl. the hat sprite) drive the visuals.
            rootRenderer.enabled = !renderHatAsModular;

            // Find or setup the child hat cosmetic object
            Transform hatCosmeticTransform = headTransform.Find(SceneObjectNames.HatCosmetic);
            bool enableHatCosmetic = selectedFishermanHat != null && renderHatAsModular;

            // Ensure the child head and hat Cosmetic GameObjects are kept active/enabled!
            headTransform.gameObject.SetActive(true);
            if (hatCosmeticTransform != null)
            {
                hatCosmeticTransform.gameObject.SetActive(true);
            }

            // If the hat is baked into the body, disable child modular renderers; if modular, enable them!
            SpriteRenderer[] allRenderers = fisherman.GetComponentsInChildren<SpriteRenderer>(true);
            foreach (SpriteRenderer sr in allRenderers)
            {
                if (sr.gameObject == fisherman) continue;

                if (hatCosmeticTransform != null && sr.gameObject == hatCosmeticTransform.gameObject)
                {
                    sr.enabled = enableHatCosmetic;
                    continue;
                }

                sr.enabled = renderHatAsModular;
            }

            // If we have a custom non-prebaked hat, assign its sprite and setup bobbing
            if (enableHatCosmetic && hatCosmeticTransform != null)
            {
                SpriteRenderer hatSR = hatCosmeticTransform.GetComponent<SpriteRenderer>();
                if (hatSR != null)
                {
                    hatSR.sprite = selectedFishermanHat;
                    hatSR.sortingOrder = rootRenderer.sortingOrder + 10;
                }

                CosmeticRuntimeApplier applier = hatCosmeticTransform.GetComponent<CosmeticRuntimeApplier>();
                if (applier == null)
                {
                    applier = hatCosmeticTransform.gameObject.AddComponent<CosmeticRuntimeApplier>();
                }
                applier.rootRenderer = rootRenderer;
                applier.cosmeticRenderer = hatSR;
                applier.rootAnimator = rootAnim;
                applier.baseLocalPosition = new Vector3(-0.029f, 0.075f, -0.9f); // Perfect alignment as requested
                applier.baseLocalRotation = Vector3.zero;
                applier.baseLocalScale = new Vector3(0.73484f, 0.73484f, 0.73484f);
                applier.followsFishermanAnimation = true;
            }

            // Attach the flipper script to flip the root sprite automatically
            if (fisherman.GetComponent<FishermanDirectionFlipper>() == null)
            {
                fisherman.AddComponent<FishermanDirectionFlipper>();
            }

            return;
        }
        // --- END MODULAR LOGIC ---

        Animator anim = fisherman.GetComponent<Animator>();
        if (anim != null && !ApplyV2RigHairColor(fisherman, anim, selectedFishermanHair))
        {
            string hairName = selectedFishermanHair != null ? selectedFishermanHair.name.ToLowerInvariant() : "";
            string hatName = selectedFishermanHat != null ? selectedFishermanHat.name.ToLowerInvariant() : "";
            RuntimeAnimatorController newController = null;
            
            if (hatName.Contains("yellow") || hatName.Contains("fishing_hat")) 
                newController = Resources.Load<RuntimeAnimatorController>("FishermanControllers/ANIM_FisherManYellowHat");
            else if (hatName.Contains("backwards_cap"))
                newController = Resources.Load<RuntimeAnimatorController>("FishermanControllers/FisherMan (Backwards Cap)");
            else if (hatName.Contains("blue_cap"))
                newController = Resources.Load<RuntimeAnimatorController>("FishermanControllers/FisherMan (Blue Cap)");
            else if (hatName.Contains("frog"))
                newController = Resources.Load<RuntimeAnimatorController>("FishermanControllers/FisherMan (Frog Hat)");
            else if (hatName.Contains("green_bucket_hat"))
                newController = Resources.Load<RuntimeAnimatorController>("FishermanControllers/FisherMan (Green Bucket Hat)");
            else if (hatName.Contains("green_pointed_hat"))
                newController = Resources.Load<RuntimeAnimatorController>("FishermanControllers/FisherMan (Green Pointed Hat)");
            else if (hatName.Contains("headphones"))
                newController = Resources.Load<RuntimeAnimatorController>("FishermanControllers/FisherMan (Headphones)");
            else if (hatName.Contains("silver_bucket_hat"))
                newController = Resources.Load<RuntimeAnimatorController>("FishermanControllers/FisherMan (Silver Bucket Hat)");
            else if (hatName.Contains("straw_hat"))
                newController = Resources.Load<RuntimeAnimatorController>("FishermanControllers/FisherMan (Straw Hat)");
            else if (hairName.Contains("black"))
                newController = Resources.Load<RuntimeAnimatorController>("FishermanControllers/ANIM_FisherManBlackHair");
            else if (hairName.Contains("red"))
                newController = Resources.Load<RuntimeAnimatorController>("FishermanControllers/ANIM_FisherManRedHair");

            // The catalog is the source of truth when it has an explicit animator for this cosmetic;
            // the Contains() chain above remains as the fallback for IDs not yet catalogued.
            RuntimeAnimatorController catalogController = GetCatalogAnimator(hatName, hairName);
            if (catalogController != null)
            {
                newController = catalogController;
            }

            if (newController != null && anim.runtimeAnimatorController != newController)
            {
                anim.runtimeAnimatorController = newController;
            }
        }

        if (selectedFishermanHair != null)
        {
            ClearFishermanHatLayer(fisherman);
            string hairName = selectedFishermanHair.name.ToLowerInvariant();
            if (hairName.Contains("red") || hairName.Contains("black"))
            {
                RemoveCosmetic(fisherman, FishermanHairChildName);
                RemoveCosmetic(fisherman, FishermanHatChildName);
                return;
            }

            RemoveCosmetic(fisherman, FishermanHatChildName);
            CosmeticTransform hairTransform = GetFishermanHairTransform(selectedFishermanHair);
            CreateOrUpdateCosmetic(fisherman, FishermanHairChildName, selectedFishermanHair, hairTransform.Position, hairTransform.Rotation, hairTransform.Scale, FishermanHairSortingOffset, true);
            return;
        }

        if (selectedFishermanHat != null)
        {
            // A v2 sheet is checked first and wins outright. The special cases below exist because
            // the legacy cropped art could not be placed correctly; a sheet has no such problem.
            if (TryApplyFishermanHatLayer(fisherman, selectedFishermanHat))
            {
                RemoveCosmetic(fisherman, FishermanHairChildName);
                return;
            }

            string hatNameCheck = selectedFishermanHat.name.ToLowerInvariant();
            if (hatNameCheck.Contains("yellow") || hatNameCheck.Contains("fishing_hat"))
            {
                RemoveCosmetic(fisherman, FishermanHairChildName);
                RemoveCosmetic(fisherman, FishermanHatChildName);
                return;
            }

            RemoveCosmetic(fisherman, FishermanHairChildName);
            CosmeticTransform hatTransform = GetFishermanHatTransform(selectedFishermanHat);
            CreateOrUpdateCosmetic(fisherman, FishermanHatChildName, selectedFishermanHat, hatTransform.Position, hatTransform.Rotation, hatTransform.Scale, FishermanHatSortingOffset, true);
        }
    }

    public static void ApplyFishermanCosmeticsByName(GameObject fisherman, string hatName, string hairName)
    {
        if (fisherman == null) return;

        Sprite hatSprite = GetSpriteByName(hatName);
        Sprite hairSprite = GetSpriteByName(hairName);

        // --- NEW MODULAR FISHERMAN LOGIC ---
        Transform headTransform = fisherman.transform.Find(SceneObjectNames.FishermanHeadLower);
        if (headTransform == null) headTransform = fisherman.transform.Find(SceneObjectNames.FishermanHeadUpper);

        if (headTransform != null)
        {
            // For modular, clean up non-modular cosmetic children
            RemoveCosmetic(fisherman, FishermanHairChildName);
            RemoveCosmetic(fisherman, FishermanHatChildName);

            // Destroy obsolete modular animation components at runtime to prevent logs/warnings and conflicts
            MonoBehaviour[] scripts = fisherman.GetComponents<MonoBehaviour>();
            foreach (MonoBehaviour script in scripts)
            {
                if (script != null)
                {
                    string typeName = script.GetType().Name;
                    if (typeName == "FishermanAnimationSystem" ||
                        typeName == "FishermanAnimationController" ||
                        typeName == "FishermanAnimationVerifier" ||
                        typeName == "FishermanHatSystem")
                    {
                        if (Application.isPlaying)
                            Destroy(script);
                        else
                            DestroyImmediate(script);
                    }
                }
            }

            // Ensure the root has a SpriteRenderer for the animation to play on!
            SpriteRenderer rootRenderer = fisherman.GetComponent<SpriteRenderer>();
            if (rootRenderer == null)
            {
                rootRenderer = fisherman.AddComponent<SpriteRenderer>();
                rootRenderer.sortingLayerName = "Default"; 
                rootRenderer.sortingOrder = 1; 
            }

            // Let's resolve the controller to play on the root based on selected hat and hair
            string normalizedHairName = hairSprite != null ? hairSprite.name.ToLowerInvariant() : "";
            string normalizedHatName = hatSprite != null ? hatSprite.name.ToLowerInvariant() : "";
            RuntimeAnimatorController newController = null;
            
            bool isPreBaked = IsHatPreBaked(normalizedHatName);

            if (isPreBaked)
            {
                if (normalizedHatName.Contains("yellow") || normalizedHatName.Contains("fishing_hat") || normalizedHatName.Contains("default")) 
                    newController = Resources.Load<RuntimeAnimatorController>("FishermanControllers/ANIM_FisherManYellowHat");
                else if (normalizedHatName.Contains("backwards_cap") || normalizedHatName.Contains("backwards"))
                    newController = Resources.Load<RuntimeAnimatorController>("FishermanControllers/FisherMan (Backwards Cap)");
                else if (normalizedHatName.Contains("blue_cap") || normalizedHatName.Contains("blue cap"))
                    newController = Resources.Load<RuntimeAnimatorController>("FishermanControllers/FisherMan (Blue Cap)");
                else if (normalizedHatName.Contains("frog") || normalizedHatName.Contains("griin"))
                    newController = Resources.Load<RuntimeAnimatorController>("FishermanControllers/FisherMan (Frog Hat)");
                else if (normalizedHatName.Contains("green_bucket_hat") || (normalizedHatName.Contains("green") && !normalizedHatName.Contains("pointed") && !normalizedHatName.Contains("griin")))
                    newController = Resources.Load<RuntimeAnimatorController>("FishermanControllers/FisherMan (Green Bucket Hat)");
                else if (normalizedHatName.Contains("green_pointed_hat") || normalizedHatName.Contains("griin"))
                    newController = Resources.Load<RuntimeAnimatorController>("FishermanControllers/FisherMan (Green Pointed Hat)");
                else if (normalizedHatName.Contains("headphones") || normalizedHatName.Contains("headphone"))
                    newController = Resources.Load<RuntimeAnimatorController>("FishermanControllers/FisherMan (Headphones)");
                else if (normalizedHatName.Contains("silver_bucket_hat") || normalizedHatName.Contains("silver"))
                    newController = Resources.Load<RuntimeAnimatorController>("FishermanControllers/FisherMan (Silver Bucket Hat)");
                else if (normalizedHatName.Contains("straw_hat") || normalizedHatName.Contains("straw") || normalizedHatName.Contains("white hat"))
                    newController = Resources.Load<RuntimeAnimatorController>("FishermanControllers/FisherMan (Straw Hat)");
            }

            // A hat may be flagged pre-baked but its baked controller asset may be missing from
            // Resources (only "Yellow Hat", "Black Hair", "Red Hair" actually ship). In that case fall
            // back to MODULAR rendering (clean body controller + child hat sprite) so the hat STILL
            // shows instead of silently disappearing.
            bool renderHatAsModular = !isPreBaked || newController == null;

            if (newController == null)
            {
                if (normalizedHairName.Contains("black"))
                    newController = Resources.Load<RuntimeAnimatorController>("FishermanControllers/ANIM_FisherManBlackHair");
                else
                    newController = Resources.Load<RuntimeAnimatorController>("FishermanControllers/ANIM_FisherManRedHair");
            }

            Animator rootAnim = fisherman.GetComponent<Animator>();
            if (rootAnim != null && newController != null)
            {
                if (rootAnim.runtimeAnimatorController != newController)
                {
                    rootAnim.runtimeAnimatorController = newController;
                }
            }

            // Enable root renderer only when the hat is truly baked into the body; otherwise disable
            // it so the modular child parts (incl. the hat sprite) drive the visuals.
            rootRenderer.enabled = !renderHatAsModular;

            // Find or setup the child hat cosmetic object
            Transform hatCosmeticTransform = headTransform.Find(SceneObjectNames.HatCosmetic);
            bool enableHatCosmetic = hatSprite != null && renderHatAsModular;

            // Ensure the child head and hat Cosmetic GameObjects are kept active/enabled!
            headTransform.gameObject.SetActive(true);
            if (hatCosmeticTransform != null)
            {
                hatCosmeticTransform.gameObject.SetActive(true);
            }

            // If the hat is baked into the body, disable child modular renderers; if modular, enable them!
            SpriteRenderer[] allRenderers = fisherman.GetComponentsInChildren<SpriteRenderer>(true);
            foreach (SpriteRenderer sr in allRenderers)
            {
                if (sr.gameObject == fisherman) continue;

                if (hatCosmeticTransform != null && sr.gameObject == hatCosmeticTransform.gameObject)
                {
                    sr.enabled = enableHatCosmetic;
                    continue;
                }

                sr.enabled = renderHatAsModular;
            }

            // If we have a custom non-prebaked hat, assign its sprite and setup bobbing
            if (enableHatCosmetic && hatCosmeticTransform != null)
            {
                SpriteRenderer hatSR = hatCosmeticTransform.GetComponent<SpriteRenderer>();
                if (hatSR != null)
                {
                    hatSR.sprite = hatSprite;
                    hatSR.sortingOrder = rootRenderer.sortingOrder + 10;
                }

                CosmeticRuntimeApplier applier = hatCosmeticTransform.GetComponent<CosmeticRuntimeApplier>();
                if (applier == null)
                {
                    applier = hatCosmeticTransform.gameObject.AddComponent<CosmeticRuntimeApplier>();
                }
                applier.rootRenderer = rootRenderer;
                applier.cosmeticRenderer = hatSR;
                applier.rootAnimator = rootAnim;
                applier.baseLocalPosition = new Vector3(-0.029f, 0.075f, -0.9f); // Perfect alignment as requested
                applier.baseLocalRotation = Vector3.zero;
                applier.baseLocalScale = new Vector3(0.73484f, 0.73484f, 0.73484f);
                applier.followsFishermanAnimation = true;
            }

            return;
        }
        // --- END MODULAR LOGIC ---

        Animator anim = fisherman.GetComponent<Animator>();
        if (anim != null && !ApplyV2RigHairColor(fisherman, anim, hairSprite))
        {
            string currentHairName = hairSprite != null ? hairSprite.name.ToLowerInvariant() : "";
            string currentHatName = hatSprite != null ? hatSprite.name.ToLowerInvariant() : "";
            RuntimeAnimatorController newController = null;
            
            if (currentHatName.Contains("yellow") || currentHatName.Contains("fishing_hat"))
                newController = Resources.Load<RuntimeAnimatorController>("FishermanControllers/ANIM_FisherManYellowHat");
            else if (currentHairName.Contains("black"))
                newController = Resources.Load<RuntimeAnimatorController>("FishermanControllers/ANIM_FisherManBlackHair");
            else 
                newController = Resources.Load<RuntimeAnimatorController>("FishermanControllers/ANIM_FisherManRedHair");
                
            if (newController != null && anim.runtimeAnimatorController != newController)
            {
                anim.runtimeAnimatorController = newController;
            }
        }

        if (hairSprite != null)
        {
            string currentHairName = hairSprite.name.ToLowerInvariant();
            if (currentHairName.Contains("red") || currentHairName.Contains("black"))
            {
                // The colour is already on the hair layer (ApplyV2RigHairColor); a hat, if any, goes
                // on top of it below.
                RemoveCosmetic(fisherman, FishermanHairChildName);
                if (hatSprite == null)
                {
                    ClearFishermanHatLayer(fisherman);
                    RemoveCosmetic(fisherman, FishermanHatChildName);
                    return;
                }
            }
            else
            {
            ClearFishermanHatLayer(fisherman);

            RemoveCosmetic(fisherman, FishermanHatChildName);
            CosmeticTransform hairTransform = GetFishermanHairTransform(hairSprite);
            CreateOrUpdateCosmetic(fisherman, FishermanHairChildName, hairSprite, hairTransform.Position, hairTransform.Rotation, hairTransform.Scale, FishermanHairSortingOffset, true);
            return;
            }
        }

        if (hatSprite != null)
        {
            if (TryApplyFishermanHatLayer(fisherman, hatSprite))
            {
                if (!IsHairColor(hairSprite)) RemoveCosmetic(fisherman, FishermanHairChildName);
                return;
            }

            string currentHatNameCheck = hatSprite.name.ToLowerInvariant();
            if (currentHatNameCheck.Contains("yellow") || currentHatNameCheck.Contains("fishing_hat"))
            {
                RemoveCosmetic(fisherman, FishermanHairChildName);
                RemoveCosmetic(fisherman, FishermanHatChildName);
                return;
            }

            RemoveCosmetic(fisherman, FishermanHairChildName);
            CosmeticTransform hatTransform = GetFishermanHatTransform(hatSprite);
            CreateOrUpdateCosmetic(fisherman, FishermanHatChildName, hatSprite, hatTransform.Position, hatTransform.Rotation, hatTransform.Scale, FishermanHatSortingOffset, true);
            return;
        }

        if (hairSprite == null && hatSprite == null)
        {
            ClearFishermanHatLayer(fisherman);
            RemoveCosmetic(fisherman, FishermanHairChildName);
            RemoveCosmetic(fisherman, FishermanHatChildName);
        }
    }

    /// <summary>
    /// In-game art for a fish hat whose shop sprite has been replaced by a shop icon.
    /// </summary>
    /// <remarks>
    /// A fish hat is drawn from the same sprite the shop shows, at a placement tuned per hat name to
    /// that sprite's exact pixels (<see cref="GetDefaultFishHatTransform"/>). When the shop sprite is
    /// swapped for new icon art, the original file goes here under the same name, so the hat on the
    /// fish looks exactly as before. The default Fishing Hat is the case today: its sprite became the
    /// fisherman's 128x128 shop icon, which drawn on a fish was about four times too large.
    /// </remarks>
    private const string FishHatInGameResourceFolder = "FishHatsInGame/";

    /// <summary>Where the artist's fish hat shop icons live, each named after its hat id.</summary>
    private const string FishHatShopIconResourceFolder = "ShopIcons/FishHats/";

    /// <summary>The artist's hair shop icons, named after the hair id (Red_Hair, Black_Hair).</summary>
    private const string FishermanHairShopIconResourceFolder = "ShopIcons/FishermanHair/";

    /// <summary>
    /// The picture the shop shows for a hat: its shop icon when one exists, otherwise the sprite
    /// itself. Only for display; the selection keeps the hat's own sprite, whose name is its id.
    /// </summary>
    public static Sprite GetShopIcon(Sprite hat)
    {
        if (hat == null)
        {
            return null;
        }

        Sprite icon = Resources.Load<Sprite>(FishHatShopIconResourceFolder + hat.name);
        if (icon == null)
        {
            icon = Resources.Load<Sprite>(FishermanHairShopIconResourceFolder + hat.name);
        }
        return icon != null ? icon : hat;
    }

    public static void ApplyFishHatByName(GameObject fish, string spriteName)
    {
        if (fish == null)
        {
            return;
        }

        if (string.IsNullOrEmpty(spriteName))
        {
            RemoveFishHat(fish);
            return;
        }

        Sprite hatSprite = Resources.Load<Sprite>(FishHatInGameResourceFolder + spriteName);
        if (hatSprite == null)
        {
            hatSprite = GetSpriteByName(spriteName);
        }

        if (hatSprite == null)
        {
            RemoveFishHat(fish);
            return;
        }

        CosmeticTransform cosmeticTransform = GetFishHatTransform(fish, hatSprite);
        CreateOrUpdateCosmetic(fish, FishHatChildName, hatSprite, cosmeticTransform.Position, cosmeticTransform.Rotation, cosmeticTransform.Scale, 2, false);
    }

    public static void RemoveFishHat(GameObject fish)
    {
        RemoveCosmetic(fish, FishHatChildName);
    }

    /// <summary>
    /// Looks up an animator override from the <see cref="CosmeticCatalog"/> for a hat, falling back
    /// to the hair ID. Returns null when no catalog exists or neither ID is catalogued, which lets
    /// the caller keep whatever the legacy name-matching chain resolved.
    /// </summary>
    /// <param name="hatName">Hat cosmetic ID, may be empty.</param>
    /// <param name="hairName">Hair cosmetic ID, used when the hat has no catalog animator.</param>
    private static RuntimeAnimatorController GetCatalogAnimator(string hatName, string hairName)
    {
        CosmeticCatalog catalog = CosmeticCatalog.Active;
        if (catalog == null)
        {
            return null;
        }

        RuntimeAnimatorController controller = catalog.GetAnimator(hatName);
        return controller != null ? controller : catalog.GetAnimator(hairName);
    }

    public static Sprite GetSpriteByName(string spriteName)
    {
        if (string.IsNullOrEmpty(spriteName)) return null;

        // Catalog first: an explicit Inspector reference, so the artwork can be swapped or renamed
        // without touching code, shop_config.json, save data or the network payload. Falls through
        // to the legacy name matching below when the catalog has no entry, so a partially filled
        // catalog degrades gracefully instead of losing the cosmetic.
        CosmeticCatalog catalog = CosmeticCatalog.Active;
        if (catalog != null)
        {
            Sprite fromCatalog = catalog.GetIcon(spriteName);
            if (fromCatalog != null)
            {
                return fromCatalog;
            }
        }

        if (cachedShopSprites == null || cachedShopSprites.Length == 0)
        {
            cachedShopSprites = Resources.LoadAll<Sprite>(ShopSpritesResourcePath);
        }

        // Pass 1: Exact match, non-preview
        for (int i = 0; i < cachedShopSprites.Length; i++)
        {
            Sprite sprite = cachedShopSprites[i];
            if (sprite != null && !IsPreviewSprite(sprite.name) && AreSpritesMatching(sprite.name, spriteName, true))
            {
                return sprite;
            }
        }

        // Pass 2: Exact match, fallback
        for (int i = 0; i < cachedShopSprites.Length; i++)
        {
            Sprite sprite = cachedShopSprites[i];
            if (sprite != null && AreSpritesMatching(sprite.name, spriteName, true))
            {
                return sprite;
            }
        }

        // Pass 3: Loose match, non-preview
        for (int i = 0; i < cachedShopSprites.Length; i++)
        {
            Sprite sprite = cachedShopSprites[i];
            if (sprite != null && !IsPreviewSprite(sprite.name) && AreSpritesMatching(sprite.name, spriteName, false))
            {
                return sprite;
            }
        }

        // Pass 4: Loose match, fallback
        for (int i = 0; i < cachedShopSprites.Length; i++)
        {
            Sprite sprite = cachedShopSprites[i];
            if (sprite != null && AreSpritesMatching(sprite.name, spriteName, false))
            {
                return sprite;
            }
        }
        return null;
    }

    private static void CreateOrUpdateCosmetic(GameObject owner, string childName, Sprite sprite, Vector3 localPosition, Vector3 localEulerAngles, Vector3 localScale, int sortingOffset, bool followsFishermanAnimation)
    {
        // Hats ride the head anchor, which the clips key on the same timeline as the body sprite, so
        // no code has to work out where the head is. Hair is the animated head sheet itself â€” it
        // composites against the root frame, so putting it under the anchor would apply the head's
        // motion to it twice.
        Transform anchor = childName != FishermanHairChildName ? FindHeadAnchor(owner) : null;
        Transform parent = anchor != null ? anchor : owner.transform;

        Transform cosmetic = FindCosmetic(owner, childName);
        if (cosmetic == null)
        {
            cosmetic = new GameObject(childName).transform;
        }

        if (cosmetic.parent != parent)
        {
            cosmetic.SetParent(parent, false);
        }

        // The caller authors placement relative to the character root, as it always has. Under the
        // anchor that becomes a one-time sit offset: subtracting the anchor's current position keeps
        // the hat exactly where it was authored on this frame, and the anchor supplies every frame
        // after it.
        // A fish hat is authored against the fish's REST head (its idle frame 0), not whatever frame
        // the anchor happens to be on when the hat is applied -- otherwise the same hat sat up to
        // 6 px differently on each fish depending on the moment it was put on.
        // Only when an Animator is actually driving the anchor: the shop's preview rig strips the
        // Animator, so there the anchor holds still and its own position is already exact.
        Vector3 anchorAtAuthoring = anchor != null ? anchor.localPosition : Vector3.zero;
        Animator ownerAnimator = owner.GetComponent<Animator>();
        bool anchorIsAnimated = ownerAnimator != null && ownerAnimator.enabled
            && ownerAnimator.runtimeAnimatorController != null;
        if (anchor != null && anchorIsAnimated && childName == FishHatChildName)
        {
            Vector2 rest = IsTroutFish(owner) ? TroutHeadRest : BassHeadRest;
            anchorAtAuthoring = new Vector3(rest.x, rest.y, anchor.localPosition.z);
        }

        cosmetic.localPosition = anchor != null
            ? localPosition - anchorAtAuthoring
            : localPosition;
        cosmetic.localEulerAngles = localEulerAngles;
        cosmetic.localScale = localScale;

        SpriteRenderer renderer = cosmetic.GetComponent<SpriteRenderer>();
        if (renderer == null)
        {
            renderer = cosmetic.gameObject.AddComponent<SpriteRenderer>();
        }

        renderer.sprite = sprite;

        SpriteRenderer ownerRenderer = owner.GetComponent<SpriteRenderer>();
        if (ownerRenderer != null)
        {
            renderer.sortingLayerID = ownerRenderer.sortingLayerID;
            renderer.sortingOrder = ownerRenderer.sortingOrder + sortingOffset;
            renderer.flipX = ownerRenderer.flipX;
            renderer.flipY = ownerRenderer.flipY;
        }

        CosmeticRuntimeApplier applier = cosmetic.GetComponent<CosmeticRuntimeApplier>();
        if (applier == null)
        {
            applier = cosmetic.gameObject.AddComponent<CosmeticRuntimeApplier>();
        }

        applier.rootRenderer = ownerRenderer;
        applier.cosmeticRenderer = renderer;
        applier.rootAnimator = owner.GetComponent<Animator>();

        applier.headAnchor = anchor;
        applier.baseLocalPosition = cosmetic.localPosition;
        applier.baseLocalRotation = localEulerAngles;
        applier.baseLocalScale = localScale;
        applier.followsFishermanAnimation = followsFishermanAnimation;
        applier.usesAnimatedFishermanHeadReplacement = childName == FishermanHairChildName && IsAnimatedFishermanHeadSelection(sprite);
        applier.animatedFishermanHeadSprites = applier.usesAnimatedFishermanHeadReplacement ? GetAnimatedFishermanHeadSprites() : null;
    }

    private void LateUpdate()
    {
        if (rootRenderer == null || cosmeticRenderer == null)
        {
            return;
        }

        // Hair is not a hat: it swaps in a slice of the animated head sheet rather than sitting on
        // top of the head, so it keeps its own path.
        if (usesAnimatedFishermanHeadReplacement)
        {
            string clipName = GetCurrentClipName();
            ApplyAnimatedFishermanHeadReplacement(
                string.IsNullOrEmpty(clipName) ? string.Empty : clipName.ToLowerInvariant());
            return;
        }

        // Everything else needs no positioning code at all: the anchor and the body sprite are keyed
        // on one timeline and sampled by the same evaluator in the same frame, so they cannot drift.
        // What is left here is mirroring and the dead-fish pose, neither of which is head tracking.
        if (headAnchor != null && gameObject.name == FishHatChildName)
        {
            ApplyFishDeadPose();
        }

        ApplyMirroring();
    }

    /// <summary>Mirrors the cosmetic with the body it rides on.</summary>
    /// <remarks>
    /// The beret is drawn facing the other way, so it mirrors against the body rather than with it.
    /// That is a property of the artwork, not of the animation, which is why it survives the move to
    /// the anchor.
    /// </remarks>
    private void ApplyMirroring()
    {
        // Only the OLD 18x13 beret was drawn facing right. The artist's 140px beret in
        // Resources/FishHatsInGame faces left like every other hat, so it must mirror normally.
        bool isBeret = cosmeticRenderer.sprite != null
            && cosmeticRenderer.sprite.name.ToLowerInvariant() == "beret"
            && cosmeticRenderer.sprite.rect.width < 32f;

        if (rootRenderer.sprite != null
            && TryGetFishermanFacingLeft(rootRenderer.sprite.name, out bool isLeft))
        {
            // The right-facing clips use their own artwork rather than a mirrored copy, so nothing
            // ever sets the body renderer's flipX. A hat therefore keeps the direction it was drawn
            // in unless it is mirrored explicitly here.
            cosmeticRenderer.flipX = isBeret ? isLeft : !isLeft;
            cosmeticRenderer.flipY = rootRenderer.flipY;

            // The hats carrying a -160 degree yaw are authored for the right-facing pose. That yaw
            // is a mirror in all but name, so it has to come off when he turns to face left or the
            // hat stays reversed.
            Vector3 euler = baseLocalRotation;
            if (isLeft && Mathf.Abs(Mathf.DeltaAngle(euler.y, -160f)) < 1f)
            {
                euler.y = 0f;
            }

            transform.localEulerAngles = euler;

            // Hand trim on top of the authored placement. It has to mirror with the hat, or
            // correcting the left-facing pose knocks the right-facing one out by twice as much.
            if (!Mathf.Approximately(FishermanHatXTrim, 0f))
            {
                transform.localPosition = baseLocalPosition
                    + new Vector3(isLeft ? FishermanHatXTrim : -FishermanHatXTrim, 0f, 0f);
            }

            return;
        }

        cosmeticRenderer.flipX = isBeret || rootRenderer.flipX;
        cosmeticRenderer.flipY = rootRenderer.flipY;
    }

    /// <summary>
    /// Which way the fisherman's body frame faces, read from the body sprite's name.
    /// </summary>
    /// <remarks>
    /// Most frames say so in their name, but three families do not: the rowing frames
    /// (<c>MoveForward</c>, <c>MoveBackwards</c>, <c>MoveReverse*</c>) and <c>Winning</c> carry no
    /// side at all, and the pole/oar transitions contain <i>both</i> words while actually turning
    /// over the course of the clip. Those entries were measured off the artwork by matching each
    /// frame's head against the <c>IdleLeft1</c> and <c>IdleRight1</c> heads, which match
    /// pixel-exactly, rather than guessed from the names.
    /// </remarks>
    private static bool TryGetFishermanFacingLeft(string spriteName, out bool isLeft)
    {
        isLeft = true;
        if (string.IsNullOrEmpty(spriteName))
        {
            return false;
        }

        string name = spriteName.ToLowerInvariant();

        // The v2 sheets name every frame "<Layer>_<Animation>_<L|R>_<frame>", e.g.
        // "bodygreen_idle_l_0". That states the side outright, so it wins over every rule below --
        // and without it none of them match, because "idle_l" contains neither "left" nor "right".
        int lastUnderscore = name.LastIndexOf('_');
        if (lastUnderscore > 1)
        {
            int sideUnderscore = name.LastIndexOf('_', lastUnderscore - 1);
            if (sideUnderscore >= 0 && lastUnderscore - sideUnderscore == 2)
            {
                char side = name[sideUnderscore + 1];
                if (side == 'l') { isLeft = true; return true; }
                if (side == 'r') { isLeft = false; return true; }
            }
        }

        // Names containing both sides, or neither, resolved from the measured artwork.
        if (name.StartsWith("lefttorightpole"))
        {
            isLeft = EndsWithFrameBelow(name, 3);   // turns to the right half way through
            return true;
        }
        if (name.StartsWith("righttoleftpole"))
        {
            isLeft = !EndsWithFrameBelow(name, 3);  // turns to the left half way through
            return true;
        }
        if (name.StartsWith("oartoleftpole") || name.StartsWith("leftpoletooar"))
        {
            isLeft = true;
            return true;
        }
        if (name.StartsWith("rightpoletooar") || name.StartsWith("oartorightpole"))
        {
            isLeft = false;
            return true;
        }
        if (name.StartsWith("movereverseforward") || name.StartsWith("movebackwards"))
        {
            isLeft = false;
            return true;
        }
        if (name.StartsWith("movereversebackwards") || name.StartsWith("moveforward"))
        {
            isLeft = true;
            return true;
        }
        if (name.StartsWith("winning"))
        {
            isLeft = !name.Contains("right");
            return true;
        }

        // Everything else names its side once and unambiguously.
        bool saysRight = name.Contains("right");
        bool saysLeft = name.Contains("left");
        if (saysRight == saysLeft)
        {
            return false;   // unknown - leave the caller on its previous behaviour
        }

        isLeft = saysLeft;
        return true;
    }

    /// <summary>True when the trailing 1-based frame number of <paramref name="name"/> is below
    /// <paramref name="frame"/>.</summary>
    private static bool EndsWithFrameBelow(string name, int frame)
    {
        for (int i = name.Length - 1; i >= 0; i--)
        {
            if (!char.IsDigit(name[i]))
            {
                return i + 1 < name.Length
                    && int.TryParse(name.Substring(i + 1), out int n)
                    && n < frame;
            }
        }

        return false;
    }

    /// <summary>
    /// Drops the hat onto the upturned belly when the fish dies, and restores the sit offset when it
    /// is alive.
    /// </summary>
    /// <remarks>
    /// This is a pose change, not head tracking: a dead fish is upside down, so the crown measurement
    /// the anchor is keyed from finds the belly rather than the head and cannot be used. The offsets
    /// are expressed relative to the character root and converted into the anchor's space, so they
    /// stay put whatever frame the anchor is on.
    /// </remarks>
    private void ApplyFishDeadPose()
    {
        string clipName = GetCurrentClipName();
        bool isDead = (!string.IsNullOrEmpty(clipName) && clipName.ToLowerInvariant().Contains("dead"))
            || (rootAnimator != null && rootAnimator.GetBool("isDead"));

        if (!isDead)
        {
            transform.localPosition = baseLocalPosition;
            transform.localEulerAngles = baseLocalRotation;
            transform.localScale = baseLocalScale;
            return;
        }

        Vector3 rootRelative;
        if (transform.parent != null && transform.parent.parent != null
            && IsTroutFish(transform.parent.parent.gameObject))
        {
            string hatName = cosmeticRenderer != null && cosmeticRenderer.sprite != null
                ? NormalizeSpriteName(cosmeticRenderer.sprite)
                : string.Empty;

            switch (hatName)
            {
                case "beret": rootRelative = new Vector3(-0.05f, -0.111f, -0.01f); break;
                case "hat": rootRelative = new Vector3(-0.05f, -0.133f, -0.01f); break;
                case "hat2": rootRelative = new Vector3(-0.05f, -0.16f, -0.01f); break;
                case "cap": rootRelative = new Vector3(-0.05f, -0.10f, -0.01f); break;
                case "paperboat": rootRelative = new Vector3(-0.05f, -0.135f, -0.01f); break;
                case "fishermanhatdefaultfishinghat": rootRelative = new Vector3(-0.05f, -0.10f, -0.01f); break;
                default: rootRelative = new Vector3(-0.05f, -0.11f, -0.01f); break;
            }
        }
        else
        {
            rootRelative = new Vector3(-0.05f, -0.29f, -0.01f);
        }

        transform.localPosition = rootRelative - headAnchor.localPosition;
        transform.localEulerAngles = new Vector3(180f, 0f, 0f);
        transform.localScale = baseLocalScale;
    }


    private static CosmeticTransform GetFishHatTransform(GameObject fish, Sprite sprite)
    {
        if (fish == null || sprite == null)
        {
            return new CosmeticTransform(
                new Vector3(0f, 0.28f, -0.01f),
                Vector3.zero,
                Vector3.one * 2.7f);
        }

        return IsTroutFish(fish)
            ? GetTroutFishHatTransform(sprite)
            : GetDefaultFishHatTransform(sprite);
    }

    private static CosmeticTransform GetDefaultFishHatTransform(Sprite sprite)
    {
        string name = NormalizeSpriteName(sprite);
        switch (name)
        {
            case "fishermanhatdefaultfishinghat":
                return new CosmeticTransform(
                    new Vector3(-0.123f, 0.225f, -0.01f),
                    new Vector3(0f, 0f, 3.55f),
                    new Vector3(2.05f, 1.95f, 2.05f));
            case "hat":
                return new CosmeticTransform(
                    new Vector3(-0.08f, 0.249f, -0.025f),
                    new Vector3(0f, 0f, -18f),
                    Vector3.one * 2.15f);
            case "hat2":
                return new CosmeticTransform(
                    new Vector3(-0.0748f, 0.375f, -0.01f),
                    new Vector3(0f, 0f, 0f),
                    new Vector3(2.526296f, 2.378349f, 2.15f));
            case "beret":
                return new CosmeticTransform(
                    new Vector3(-0.155f, 0.262f, -0.01f),
                    new Vector3(0f, 0f, 16.16f),
                    new Vector3(3.04668f, 2.82906f, 3.04668f));
            case "cap":
                return new CosmeticTransform(
                    new Vector3(-0.187f, 0.232f, -0.01f),
                    new Vector3(0f, 0f, -0.47f),
                    new Vector3(3.19176f, 3.19176f, 3.19176f));
            case "paperboat":
                return new CosmeticTransform(
                    new Vector3(-0.1229999f, 0.303f, -0.01f),
                    new Vector3(0f, 0f, -5.059f),
                    new Vector3(2.45423f, 2.45423f, 2.45423f));
            default:
                return new CosmeticTransform(
                    new Vector3(0f, 0.27f, -0.01f),
                    Vector3.zero,
                    Vector3.one * 2f);
        }
    }

    /// <summary>Head crown of the bass on its rest frame (Bass_Idle_0), in fish-local units.</summary>
    private static readonly Vector2 BassHeadRest = new Vector2(-0.20f, 0.27f);

    /// <summary>Head crown of the v2 trout on its rest frame (Trout_Idle_0), in fish-local units:
    /// 16 px behind the snout, on the top edge. The trout HeadAnchor curves are keyed by the same rule.</summary>
    private static readonly Vector2 TroutHeadRest = new Vector2(-0.40f, 0.04f);

    /// <summary>How big a trout's hat is relative to the same hat on a bass, in fish-local units.
    /// The trout root is scaled 1.47x and its head is far slimmer than the bass's, so the bass
    /// placement is shrunk to keep the hat about three quarters of the bass hat's on-screen size.</summary>
    private const float TroutHatScale = 0.51f;

    /// <summary>Extra lift for trout hats (1.20 fixes, item 8): seated straight from the bass
    /// placement the brim covered the trout's eye, so every trout hat sits a little higher and
    /// a touch further back on the head.</summary>
    private static readonly Vector2 TroutHatLift = new Vector2(0.03f, 0.04f);

    /// <summary>
    /// A trout wears each hat exactly as the bass does, seated on its own head and scaled to it.
    /// </summary>
    /// <remarks>
    /// The old hand-tuned trout table was authored for the 48x30 trout art. The v2 trout (200x140,
    /// root scale 1.47) left every trout hat floating above the middle of its back. Deriving the
    /// trout placement from the bass one means a hat tuned on the bass is right on both fish.
    /// </remarks>
    private static CosmeticTransform GetTroutFishHatTransform(Sprite sprite)
    {
        CosmeticTransform bass = GetDefaultFishHatTransform(sprite);
        Vector2 seat = new Vector2(bass.Position.x, bass.Position.y) - BassHeadRest;
        Vector2 trout = TroutHeadRest + seat * TroutHatScale + TroutHatLift;
        return new CosmeticTransform(
            new Vector3(trout.x, trout.y, bass.Position.z),
            bass.Rotation,
            bass.Scale * TroutHatScale);
    }

    /// <summary>
    /// Where a v2 fisherman hat sheet lives, named after the hat it belongs to.
    /// </summary>
    /// <remarks>
    /// The other rig layers reach a build because the animation clips reference them; nothing
    /// references a hat sheet, so it has to sit under Resources or the build strips it. The file is
    /// named with <see cref="NormalizeSpriteName"/>, which means a new hat needs no mapping table
    /// and no code: drop <c>Resources/FishermanHatSheets/&lt;normalized hat name&gt;.png</c> in,
    /// sliced on the head sheet's rows, and it is picked up.
    /// </remarks>
    private const string FishermanHatSheetResourceFolder = "FishermanHatSheets/";

    /// <summary>
    /// Points the fisherman's <c>FM_Hat</c> layer at this hat's v2 sheet, if it has one. Returns
    /// true when the layer took the hat, in which case the legacy cropped-sprite path must not run.
    /// </summary>
    /// <remarks>
    /// A v2 sheet is drawn on the same canvas, rows and frame order as the head, so the layer needs
    /// no position, rotation or scale — which is the whole reason the format was asked for. Hats
    /// without a sheet keep the old hand-tuned placement, so the two can coexist while the art is
    /// delivered one hat at a time.
    /// </remarks>
    private static bool TryApplyFishermanHatLayer(GameObject fisherman, Sprite hatSprite)
    {
        if (fisherman == null)
        {
            return false;
        }

        FishermanHatLayer layer = fisherman.GetComponentInChildren<FishermanHatLayer>(true);
        if (layer == null)
        {
            return false; // rig predates the hat layer; nothing to drive
        }

        Sprite[] sheet = hatSprite == null
            ? null
            : Resources.LoadAll<Sprite>(FishermanHatSheetResourceFolder + NormalizeSpriteName(hatSprite));

        if (sheet == null || sheet.Length == 0)
        {
            layer.SetSheet(null);
            return false;
        }

        layer.SetSheet(sheet);

        // The legacy overlay would draw a second copy of the same hat on top of the layer.
        RemoveCosmetic(fisherman, FishermanHatChildName);
        return true;
    }

    /// <summary>
    /// The v2 rig has one animator controller for every look. The legacy chain swaps in a whole
    /// controller per hair colour or baked hat, which on the v2 rig drives only the root renderer
    /// with old art and freezes the layers; so on that rig the controller is kept and the hair
    /// colour goes to its hair layer. Returns false for a rig without the layer (legacy path).
    /// </summary>
    private static bool ApplyV2RigHairColor(GameObject fisherman, Animator animator, Sprite hair)
    {
        FishermanHairColorLayer hairLayer = fisherman.GetComponentInChildren<FishermanHairColorLayer>(true);
        if (hairLayer == null)
        {
            return false;
        }

        hairLayer.RestoreRigController(animator);
        hairLayer.SetBlack(hair != null && hair.name.ToLowerInvariant().Contains("black"));
        return true;
    }

    /// <summary>
    /// The v2 sheet of a fisherman hat (empty when the hat has none), for previews that draw the
    /// rig themselves, such as the shop display.
    /// </summary>
    public static Sprite[] LoadFishermanHatSheet(Sprite hatSprite)
    {
        return hatSprite == null
            ? new Sprite[0]
            : Resources.LoadAll<Sprite>(FishermanHatSheetResourceFolder + NormalizeSpriteName(hatSprite));
    }

    /// <summary>Clears the hat layer, for the paths that end with no hat on the fisherman.</summary>
    private static void ClearFishermanHatLayer(GameObject fisherman)
    {
        if (fisherman == null)
        {
            return;
        }

        FishermanHatLayer layer = fisherman.GetComponentInChildren<FishermanHatLayer>(true);
        if (layer != null)
        {
            layer.SetSheet(null);
        }
    }

    private static CosmeticTransform GetFishermanHatTransform(Sprite sprite)
    {
        string name = NormalizeSpriteName(sprite);
        switch (name)
        {
            case "fishermanhatbluecap":
                return new CosmeticTransform(
                    new Vector3(-0.005f, 0.67f, 0f),
                    new Vector3(0f, 0f, -1.767f),
                    new Vector3(4.565172f, 4.707734f, 3.9f));
            case "fishermanhatredcap":
                return new CosmeticTransform(
                    new Vector3(0.04f, 0.7f, -0.01f),
                    new Vector3(0f, -160f, 2.5f),
                    new Vector3(4.538098f, 4.007359f, 4.27908f));
            case "fishermanhatchefhat":
                return new CosmeticTransform(
                    new Vector3(-0.01f, 0.73f, 0f),
                    new Vector3(0f, 0f, 20f),
                    new Vector3(4.647937f, 4.647937f, 4.647937f));
            case "fishermanhatsodahat":
                return new CosmeticTransform(
                    new Vector3(-0.0225f, 0.73f, 0f),
                    new Vector3(0f, 0f, 2.5f),
                    new Vector3(4f, 4f, 4f));
            case "turtlehat":
                return new CosmeticTransform(
                    new Vector3(0.0125f, 0.785f, 0f),
                    new Vector3(0f, -160f, 2.5f),
                    new Vector3(3.451032f, 3.451032f, 3.9f));
            case "fishermanhatrangerhat":
                return new CosmeticTransform(
                    new Vector3(-0.0444f, 0.8293f, 0f),
                    new Vector3(0f, 0f, 2.5f),
                    new Vector3(3.924813f, 3.635097f, 3.9f));
            case "fishermanhatfishhat":
                return new CosmeticTransform(
                    new Vector3(-0.0416f, 0.6991f, 0f),
                    new Vector3(0f, 0f, 2.5f),
                    new Vector3(3.621509f, 3.79665f, 3.9f));
            default:
                return new CosmeticTransform(
                    new Vector3(-0.005f, 0.77f, 0f),
                    new Vector3(0f, -160f, 2.5f),
                    Vector3.one * 3.9f);
        }
    }

    private static CosmeticTransform GetFishermanHairTransform(Sprite sprite)
    {
        if (IsAnimatedFishermanHeadSelection(sprite))
        {
            return new CosmeticTransform(
                new Vector3(-0.48f, 0.16f, -0.01f),
                Vector3.zero,
                Vector3.one * 4f);
        }

        return new CosmeticTransform(
            new Vector3(0.04f, -0.2f, 0f),
            new Vector3(0f, -160f, 2.5f),
            new Vector3(4.86f, 5.72f, 10.99f));
    }

    private void ApplyAnimatedFishermanHeadReplacement(string state)
    {
        if (animatedFishermanHeadSprites == null || animatedFishermanHeadSprites.Length == 0)
        {
            animatedFishermanHeadSprites = GetAnimatedFishermanHeadSprites(selectedFishermanHair);
        }

        int row = GetAnimatedFishermanHeadRow(state);
        int frameIndex = GetCurrentSpriteFrameIndex();
        int spriteIndex = row * 4 + Mathf.Clamp(frameIndex, 0, 3);

        if (spriteIndex >= 0 && spriteIndex < animatedFishermanHeadSprites.Length)
        {
            Sprite headSprite = animatedFishermanHeadSprites[spriteIndex];
            if (headSprite != null)
            {
                cosmeticRenderer.sprite = headSprite;
            }
        }

        // Apply bobbing offset and preserve local scale (including sign for flipX)
        transform.localPosition = baseLocalPosition + GetFishermanHeadBobOffset(state, frameIndex, UnitsPerPixel);
        float currentSignX = Mathf.Sign(transform.localScale.x);
        transform.localScale = new Vector3(currentSignX * Mathf.Abs(baseLocalScale.x), baseLocalScale.y, baseLocalScale.z);
        transform.localEulerAngles = Vector3.zero;
        cosmeticRenderer.flipX = false;
        cosmeticRenderer.flipY = rootRenderer.flipY;
    }

    private void AlignTrimmedHeadSpriteToRootFrame(Sprite headSprite)
    {
        if (headSprite == null || rootRenderer == null || rootRenderer.sprite == null)
        {
            transform.localPosition = baseLocalPosition;
            transform.localScale = baseLocalScale;
            return;
        }

        Sprite rootSprite = rootRenderer.sprite;
        float rootPixelsPerUnit = rootSprite.pixelsPerUnit;
        float sourceFrameWidth = headSprite.texture != null
            ? Mathf.Max(1f, headSprite.texture.width / 4f)
            : Mathf.Max(1f, rootSprite.rect.width);
        float sourceFrameHeight = sourceFrameWidth;
        float headXInFrame = headSprite.rect.x % sourceFrameWidth;
        float headYInFrame = headSprite.rect.y % sourceFrameHeight;

        transform.localPosition = new Vector3(
            (headXInFrame - rootSprite.pivot.x) / rootPixelsPerUnit,
            (headYInFrame - rootSprite.pivot.y) / rootPixelsPerUnit,
            baseLocalPosition.z);

        float scale = headSprite.pixelsPerUnit / rootPixelsPerUnit;
        transform.localScale = Vector3.one * scale;
    }

    public static bool IsTroutFish(GameObject fish)
    {
        // The controller is the authoritative signal: a species swap replaces it synchronously,
        // whereas the GameObject name never changes (a "Fish 2" spawned then switched to bass is
        // still named "Fish 2") and the sprite only follows on the animator's next tick.
        Animator animator = fish.GetComponent<Animator>();
        if (animator != null && animator.runtimeAnimatorController != null)
        {
            string controllerName = animator.runtimeAnimatorController.name.ToLowerInvariant();
            if (controllerName.Contains("fish2")) return true;
            if (controllerName.Contains("fish1")) return false;
        }

        string objectName = fish.name.ToLowerInvariant();
        if (objectName.Contains("fish 2") || objectName.Contains("trout"))
        {
            return true;
        }

        SpriteRenderer renderer = fish.GetComponent<SpriteRenderer>();
        return renderer != null
            && renderer.sprite != null
            && renderer.sprite.name.ToLowerInvariant().Contains("trout");
    }

    public static bool IsBassFish(GameObject fish)
    {
        if (fish == null)
        {
            return false;
        }

        string objectName = fish.name.ToLowerInvariant();
        if (objectName.Contains("fish 1") || objectName.Contains("bass") || objectName == "fish" || objectName.StartsWith("fish(clone)"))
        {
            return true;
        }

        SpriteRenderer renderer = fish.GetComponent<SpriteRenderer>();
        if (renderer == null || renderer.sprite == null)
        {
            return false;
        }

        string spriteName = renderer.sprite.name.ToLowerInvariant();
        return spriteName.Contains("fish 1") || spriteName.Contains("bass");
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


    private static Vector3 GetFishermanHeadBobOffset(string clipName, int frameIndex, float unitsPerPixel)
    {
        Vector3 offset = GetFishermanHeadOffset(clipName, frameIndex, unitsPerPixel);
        offset.x *= 0.35f;
        return offset;
    }

    private static void EnsureSelectionsLoaded()
    {
        if (selectedFishHat == null)
        {
            selectedFishHat = LoadSelectedSprite(SelectedFishHatPrefKey);

            // Self-heal saves that stored a shop PREVIEW tile ("Fish Cap Hat") instead of the hat
            // ("cap"). The fish then wore a picture of a fish, and the wardrobe arrows could never
            // find the selection among the hat cells. Resolve it to the hat it shows and re-save.
            if (selectedFishHat != null && IsPreviewSprite(selectedFishHat.name))
            {
                Sprite clean = ResolveFishHatFromCompositePreview(selectedFishHat);
                Debug.LogWarning("[CosmeticRuntimeApplier] Stored fish hat '" + selectedFishHat.name
                    + "' is a shop preview picture; using '" + (clean != null ? clean.name : "no hat") + "'.");
                selectedFishHat = clean;
                SaveSelectedSpriteName(SelectedFishHatPrefKey, clean);
            }

            // Self-heal saves written before the setter was guarded: a fisherman hat parked in the
            // fish slot can never resolve to a valid fish cosmetic, so the fish would silently
            // render bare. Drop it rather than carrying a value that can only fail.
            if (selectedFishHat != null && !IsWearableByFish(selectedFishHat.name))
            {
                Debug.LogWarning("[CosmeticRuntimeApplier] Stored fish hat '" + selectedFishHat.name
                    + "' is a fisherman cosmetic â€” clearing it. Pick a fish hat again in the shop.");
                selectedFishHat = null;
                PlayerPrefs.DeleteKey(SelectedFishHatPrefKey);
                PlayerPrefs.Save();
            }
        }

        if (selectedFishermanHair == null)
        {
            selectedFishermanHair = LoadSelectedSprite(SelectedFishermanHairPrefKey);
        }

        if (selectedFishermanHat == null)
        {
            selectedFishermanHat = LoadSelectedSprite(SelectedFishermanHatPrefKey);
        }
    }

    /// <summary>Takes off every equipped cosmetic on this install (Reset Player Progress).</summary>
    public static void ForgetSelections()
    {
        selectedFishHat = null;
        selectedFishermanHat = null;
        selectedFishermanHair = null;
        PlayerPrefs.DeleteKey(SelectedFishHatPrefKey);
        PlayerPrefs.DeleteKey(SelectedFishermanHatPrefKey);
        PlayerPrefs.DeleteKey(SelectedFishermanHairPrefKey);
        PlayerPrefs.Save();
    }

    private static Sprite LoadSelectedSprite(string key)
    {
        if (!PlayerPrefs.HasKey(key))
        {
            return null;
        }

        string selectedSpriteName = PlayerPrefs.GetString(key, string.Empty);
        if (string.IsNullOrEmpty(selectedSpriteName))
        {
            return null;
        }

        if (cachedShopSprites == null || cachedShopSprites.Length == 0)
        {
            cachedShopSprites = Resources.LoadAll<Sprite>(ShopSpritesResourcePath);
        }

        // Pass 1: Exact match, non-preview
        for (int i = 0; i < cachedShopSprites.Length; i++)
        {
            Sprite sprite = cachedShopSprites[i];
            if (sprite != null && !IsPreviewSprite(sprite.name) && AreSpritesMatching(sprite.name, selectedSpriteName, true))
            {
                return sprite;
            }
        }

        // Pass 2: Exact match, fallback
        for (int i = 0; i < cachedShopSprites.Length; i++)
        {
            Sprite sprite = cachedShopSprites[i];
            if (sprite != null && AreSpritesMatching(sprite.name, selectedSpriteName, true))
            {
                return sprite;
            }
        }

        // Pass 3: Loose match, non-preview
        for (int i = 0; i < cachedShopSprites.Length; i++)
        {
            Sprite sprite = cachedShopSprites[i];
            if (sprite != null && !IsPreviewSprite(sprite.name) && AreSpritesMatching(sprite.name, selectedSpriteName, false))
            {
                return sprite;
            }
        }

        // Pass 4: Loose match, fallback
        for (int i = 0; i < cachedShopSprites.Length; i++)
        {
            Sprite sprite = cachedShopSprites[i];
            if (sprite != null && AreSpritesMatching(sprite.name, selectedSpriteName, false))
            {
                return sprite;
            }
        }

        return null;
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

    private static void RemoveCosmetic(GameObject owner, string childName)
    {
        Transform cosmetic = FindCosmetic(owner, childName);
        if (cosmetic == null)
        {
            return;
        }

        if (Application.isPlaying)
        {
            Destroy(cosmetic.gameObject);
        }
        else
        {
            DestroyImmediate(cosmetic.gameObject);
        }
    }

    private string GetCurrentClipName()
    {
        if (rootAnimator == null)
        {
            return string.Empty;
        }

        if (rootAnimator.IsInTransition(0))
        {
            AnimatorClipInfo[] nextClips = rootAnimator.GetNextAnimatorClipInfo(0);
            if (nextClips != null && nextClips.Length > 0 && nextClips[0].clip != null)
            {
                return nextClips[0].clip.name;
            }
        }

        AnimatorClipInfo[] clips = rootAnimator.GetCurrentAnimatorClipInfo(0);
        return clips != null && clips.Length > 0 && clips[0].clip != null ? clips[0].clip.name : string.Empty;
    }

    /// <summary>
    /// Returns the 0-based column (0â€“3) of the animation frame the body renderer is currently showing.
    /// This is the index every cosmetic bob table is keyed by.
    /// </summary>
    /// <remarks>
    /// Two sprite-naming conventions coexist in this project and they do NOT share a base:
    /// <list type="bullet">
    /// <item>Animation frames are <b>1-based</b> and append the number directly to the state name â€”
    /// <c>IdleLeft1</c>â€¦<c>IdleLeft4</c>, <c>Idle1</c>â€¦<c>Idle4</c>. Column = (n - 1) % 4.</item>
    /// <item>Raw sprite-sheet slices are <b>0-based</b> and separate the number with an underscore â€”
    /// <c>FishermansAnimations-GreenBody_Sheet_4</c>. Column = n % 4.</item>
    /// </list>
    /// Reading the 1-based names as 0-based shifted every lookup one frame late and wrapped the final
    /// frame back onto the first, so the hat bobbed against the head instead of with it.
    /// </remarks>
    private int GetCurrentSpriteFrameIndex()
    {
        if (rootRenderer == null || rootRenderer.sprite == null)
        {
            return 0;
        }

        string spriteName = rootRenderer.sprite.name;

        // Walk back over the trailing digits in place â€” this runs every LateUpdate, so no Substring.
        int digitStart = spriteName.Length;
        while (digitStart > 0)
        {
            char c = spriteName[digitStart - 1];
            if (c < '0' || c > '9')
            {
                break;
            }
            digitStart--;
        }

        if (digitStart == spriteName.Length)
        {
            return 0;
        }

        int frameNumber = 0;
        for (int i = digitStart; i < spriteName.Length; i++)
        {
            frameNumber = frameNumber * 10 + (spriteName[i] - '0');
        }

        // An underscore before the digits marks a 0-based sheet slice; anything else is a 1-based frame.
        bool isSheetSliceIndex = digitStart > 0 && spriteName[digitStart - 1] == '_';
        if (!isSheetSliceIndex)
        {
            frameNumber--;
        }

        if (frameNumber < 0)
        {
            return 0;
        }

        return frameNumber % FrameColumnCount;
    }

    private static bool IsAnimatedFishermanHeadSelection(Sprite sprite)
    {
        if (sprite == null) return false;
        string name = NormalizeSpriteName(sprite);
        return name == "redhair" || name == "blackhair" || name.Contains("hair") || name.StartsWith(NormalizeSpriteName(FishermanAnimatedHeadSheetName));
    }

    private static string GetHeadSheetPrefixForHair(Sprite hairSprite)
    {
        if (hairSprite == null)
        {
            return "FishermansAnimations-Head_Sheet";
        }

        string hairName = hairSprite.name;
        if (hairName.StartsWith("FishermansAnimations-Head"))
        {
            int underscoreIdx = hairName.LastIndexOf('_');
            if (underscoreIdx > 0 && char.IsDigit(hairName[hairName.Length - 1]))
            {
                return hairName.Substring(0, underscoreIdx);
            }
            return hairName;
        }

        string normalizedHairName = hairName.ToLowerInvariant().Replace("_", "").Replace("-", "");
        if (normalizedHairName.Contains("blackhair"))
        {
            return "FishermansAnimations-Head-BlackHair-Sheet";
        }
        if (normalizedHairName.Contains("redhair"))
        {
            return "FishermansAnimations-Head_Sheet";
        }

        string cleanName = hairName.Replace("_", "").Replace("-", "");
        if (cleanName.EndsWith("Hair", System.StringComparison.OrdinalIgnoreCase))
        {
            return "FishermansAnimations-Head-" + cleanName + "-Sheet";
        }

        return "FishermansAnimations-Head_Sheet";
    }

    private static Sprite[] GetAnimatedFishermanHeadSprites(Sprite hairSprite = null)
    {
        if (hairSprite == null)
        {
            EnsureSelectionsLoaded();
            hairSprite = selectedFishermanHair;
        }

        if (cachedShopSprites == null || cachedShopSprites.Length == 0)
        {
            cachedShopSprites = Resources.LoadAll<Sprite>(ShopSpritesResourcePath);
        }

        if (cachedShopSprites == null || cachedShopSprites.Length == 0)
        {
            return new Sprite[0];
        }

        string sheetPrefix = NormalizeSpriteName(GetHeadSheetPrefixForHair(hairSprite));
        Sprite[] matches = System.Array.FindAll(cachedShopSprites, sprite =>
            sprite != null && NormalizeSpriteName(sprite.name).StartsWith(sheetPrefix));

        System.Array.Sort(matches, (a, b) => GetSpriteNumericSuffix(a.name).CompareTo(GetSpriteNumericSuffix(b.name)));
        return matches;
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

    private static int GetAnimatedFishermanHeadRow(string clipName)
    {
        string state = NormalizeSpriteName(clipName);

        switch (state)
        {
            case "castingleft": return 0;
            case "castingright": return 1;
            case "cryleft": return 2;
            case "cryright": return 3;
            case "fightingleft": return 4;
            case "fightingright": return 5;
            case "fishgotofffacingleft": return 6;
            case "fishgotofffacingright": return 7;
            case "fishingleft": return 8;
            case "fishingright": return 9;
            case "idelleft":
            case "idleleft": return 10;
            case "idelright":
            case "idleright": return 11;
            case "leftpoletooar": return 12;
            case "movebackwards": return 13;
            case "moveforward": return 14;
            case "movereversebackwards": return 15;
            case "movereverseforward": return 16;
            case "oartoleftpole": return 17;
            case "oartorightpole":
            case "ourtorightpole": return 18;
            case "reelingleft": return 19;
            case "reelingright": return 20;
            case "righttoleftpole": return 21;
            case "winningleft": return 22;
            case "winningright": return 23;
            default: return 10;
        }
    }

    private static Vector3 GetFishermanHeadOffset(string clipName, int frameIndex, float unitsPerPixel)
    {
        string state = string.IsNullOrEmpty(clipName) ? string.Empty : clipName.ToLowerInvariant();
        int row = GetAnimatedFishermanHeadRow(state);
        int cy = HeadCenterYGrid[row, Mathf.Clamp(frameIndex, 0, 3)];
        int cy0 = HeadCenterYGrid[row, 0];

        // HeadCenterYGrid is measured in SOURCE PIXELS, so the conversion must use the body sprite's
        // own pixels-per-unit. Hard-coding 0.01 here made the hat travel 4x too little on the 25 PPU
        // fisherman â€” right direction, wrong distance, which still reads as "out of sync".
        float bob = (cy0 - cy) * unitsPerPixel;

        if (state.Contains("left"))
        {
            return new Vector3(-0.05f, bob, 0f);
        }

        if (state.Contains("right"))
        {
            return new Vector3(0.05f, bob, 0f);
        }

        if (state.Contains("move"))
        {
            return new Vector3(0f, bob + 0.03f, 0f);
        }

        if (state.Contains("cast") || state.Contains("fish") || state.Contains("reel") || state.Contains("fight"))
        {
            return new Vector3(0f, bob - 0.02f, 0f);
        }

        return new Vector3(0f, bob, 0f);
    }

    /// <summary>
    /// The character's <c>HeadAnchor</c>, or null on a character that has not been rebuilt yet.
    /// </summary>
    /// <remarks>
    /// The anchor's local position is keyed inside the same AnimationClips that swap the body sprite,
    /// so a cosmetic parented to it is positioned by the animation evaluator rather than by code.
    /// Regenerate with <c>Panic At The Pond â–¸ Rebuild Head Anchors</c>.
    /// </remarks>
    private static Transform FindHeadAnchor(GameObject owner)
    {
        return owner != null ? FindDirectChild(owner.transform, HeadAnchorName) : null;
    }

    /// <summary>
    /// Finds an applied cosmetic whether it hangs off the head anchor or, on a character with no
    /// anchor, directly off the root. Checking both also migrates saves and open scenes that still
    /// have the cosmetic parented the old way.
    /// </summary>
    private static Transform FindCosmetic(GameObject owner, string childName)
    {
        if (owner == null)
        {
            return null;
        }

        Transform anchor = FindHeadAnchor(owner);
        Transform onAnchor = anchor != null ? FindDirectChild(anchor, childName) : null;
        return onAnchor != null ? onAnchor : FindDirectChild(owner.transform, childName);
    }

    private static Transform FindDirectChild(Transform root, string childName)
    {
        if (root == null)
        {
            return null;
        }

        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (child.name == childName)
            {
                return child;
            }
        }

        return null;
    }

    private static void SaveSelectedSpriteName(string key, Sprite sprite)
    {
        if (sprite == null)
        {
            PlayerPrefs.DeleteKey(key);
            PlayerPrefs.Save();
            return;
        }

        PlayerPrefs.SetString(key, sprite.name);
        PlayerPrefs.Save();
    }

    private static bool AreSpritesMatching(string nameA, string nameB, bool exactOnly = false)
    {
        if (string.IsNullOrEmpty(nameA) || string.IsNullOrEmpty(nameB)) return false;
        
        string a = nameA.ToLowerInvariant();
        string b = nameB.ToLowerInvariant();
        
        if (a == b) return true;
        
        // Remove spaces, underscores, dashes, numbers and suffixes
        string cleanA = a.Replace(" ", "").Replace("_", "").Replace("-", "").Replace("hat", "").Replace("cosmetic", "");
        string cleanB = b.Replace(" ", "").Replace("_", "").Replace("-", "").Replace("hat", "").Replace("cosmetic", "");
        
        if (cleanA.EndsWith("0")) cleanA = cleanA.Substring(0, cleanA.Length - 1);
        if (cleanB.EndsWith("0")) cleanB = cleanB.Substring(0, cleanB.Length - 1);
        
        if (cleanA == cleanB) return true;
        
        if (exactOnly) return false;

        if (!string.IsNullOrEmpty(cleanA) && !string.IsNullOrEmpty(cleanB))
        {
            if (cleanA.Contains(cleanB) || cleanB.Contains(cleanA)) return true;
        }
        
        // Special case for turtle and other keywords
        if (a.Contains("turtle") && b.Contains("turtle")) return true;
        if (a.Contains("frog") && b.Contains("frog")) return true;
        if (a.Contains("blue") && a.Contains("cap") && b.Contains("blue") && b.Contains("cap")) return true;
        if (a.Contains("backwards") && b.Contains("backwards")) return true;
        if (a.Contains("headphones") && b.Contains("headphones")) return true;
        if (a.Contains("straw") && b.Contains("straw")) return true;
        if (a.Contains("silver") && b.Contains("silver")) return true;
        if (a.Contains("pointed") && b.Contains("pointed")) return true;
        if (a.Contains("green") && a.Contains("bucket") && b.Contains("green") && b.Contains("bucket")) return true;
        if (a.Contains("black") && a.Contains("hair") && b.Contains("black") && b.Contains("hair")) return true;
        if (a.Contains("red") && a.Contains("hair") && b.Contains("red") && b.Contains("hair")) return true;
        
        return false;
    }

    public static bool IsHatPreBaked(string hatName)
    {
        if (string.IsNullOrEmpty(hatName)) return false;
        string name = hatName.ToLowerInvariant();
        return name.Contains("yellow") || name.Contains("fishing_hat") || name.Contains("default") ||
               name.Contains("backwards") || name.Contains("blue") || name.Contains("frog") || name.Contains("griin") ||
               (name.Contains("green") && !name.Contains("turtle")) || name.Contains("headphones") || 
               name.Contains("silver") || name.Contains("straw") || name.Contains("white");
    }

    private static bool IsPreviewSprite(string spriteName)
    {
        if (string.IsNullOrEmpty(spriteName)) return false;
        string name = spriteName.ToLowerInvariant();
        
        // Fisherman preview sprites have a space after fisherman/fishermna/fishaerman
        if (name.StartsWith("fisherman ") ||
            name.StartsWith("fishermna ") ||
            name.StartsWith("fishaerman ") ||
            name.Contains("preview"))
        {
            return true;
        }

        // The fish and trout shop tiles follow the same convention with their own prefixes
        // ("Fish Cap Hat", "trout yellow hat"). Without these the preview was stored verbatim, so
        // the fish wore a 500x500 picture of a fish instead of the hat. The trailing space is what
        // keeps the worn sprites out: "FisherMan_Hat_-Fish_Hat" and the bare "trout" tile do not
        // match.
        if (name.StartsWith("fish ") || name.StartsWith("trout "))
        {
            return true;
        }

        return false;
    }

    public static void ApplyFishSpeciesByIndex(GameObject fish, int fishIndex)
    {
        string prefabName = LocalPlayManager.GetFishPrefabNameForSelection(fishIndex);
        ApplyFishSpeciesByName(fish, prefabName);
    }

    public static void ApplyFishSpeciesByName(GameObject fish, string prefabName)
    {
        if (fish == null || string.IsNullOrEmpty(prefabName))
        {
            return;
        }

        GameObject speciesPrefab = Resources.Load<GameObject>(prefabName);
        if (speciesPrefab == null)
        {
            return;
        }

        // Controller first: assigning a controller rebinds the Animator, which writes the OLD
        // species' default sprite back onto the renderer. Setting the sprite before it meant a
        // trout kept showing (and reporting) a bass sprite until the next animator tick, so a hat
        // applied in the same frame got the bass placement.
        Animator targetAnimator = fish.GetComponent<Animator>();
        Animator prefabAnimator = speciesPrefab.GetComponent<Animator>();
        if (targetAnimator != null && prefabAnimator != null)
        {
            targetAnimator.runtimeAnimatorController = prefabAnimator.runtimeAnimatorController;
        }

        SpriteRenderer targetRenderer = fish.GetComponent<SpriteRenderer>();
        SpriteRenderer prefabRenderer = speciesPrefab.GetComponent<SpriteRenderer>();
        if (targetRenderer != null && prefabRenderer != null)
        {
            targetRenderer.sprite = prefabRenderer.sprite;
            targetRenderer.size = prefabRenderer.size;
        }

        int selectedFish = prefabName == LocalPlayManager.TroutFishPrefabName ? 1 : 0;
        fish.transform.localScale = Vector3.one * LocalPlayManager.GetFishScaleForSelection(selectedFish);

        FishController fishController = fish.GetComponent<FishController>();
        if (fishController != null)
        {
            fishController.RefreshOriginalScaleFromTransform();
        }
    }

    public static RuntimeAnimatorController GetPreBakedFishermanHatController(string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        string controllerPath = string.Empty;

        if (name.Contains("yellow") || name.Contains("fishing_hat") || name.Contains("default"))
            controllerPath = "FishermanControllers/ANIM_FisherManYellowHat";
        else if (name.Contains("backwards_cap") || name.Contains("backwards"))
            controllerPath = "FishermanControllers/FisherMan (Backwards Cap)";
        else if (name.Contains("blue_cap") || name.Contains("blue cap"))
            controllerPath = "FishermanControllers/FisherMan (Blue Cap)";
        else if (name.Contains("frog") || name.Contains("griin"))
            controllerPath = "FishermanControllers/FisherMan (Frog Hat)";
        else if (name.Contains("green_bucket_hat") || (name.Contains("green") && !name.Contains("pointed") && !name.Contains("griin")))
            controllerPath = "FishermanControllers/FisherMan (Green Bucket Hat)";
        else if (name.Contains("green_pointed_hat"))
            controllerPath = "FishermanControllers/FisherMan (Green Pointed Hat)";
        else if (name.Contains("headphones") || name.Contains("headphone"))
            controllerPath = "FishermanControllers/FisherMan (Headphones)";
        else if (name.Contains("silver_bucket_hat") || name.Contains("silver"))
            controllerPath = "FishermanControllers/FisherMan (Silver Bucket Hat)";
        else if (name.Contains("straw_hat") || name.Contains("straw") || name.Contains("white hat"))
            controllerPath = "FishermanControllers/FisherMan (Straw Hat)";

        return string.IsNullOrEmpty(controllerPath)
            ? null
            : Resources.Load<RuntimeAnimatorController>(controllerPath);
    }

    public static string GetSelectedFishermanHatName()
    {
        EnsureSelectionsLoaded();
        return selectedFishermanHat != null ? selectedFishermanHat.name : string.Empty;
    }

    public static string GetSelectedFishermanHairName()
    {
        EnsureSelectionsLoaded();
        return selectedFishermanHair != null ? selectedFishermanHair.name : string.Empty;
    }

    public static string GetSelectedFishHatName()
    {
        EnsureSelectionsLoaded();
        return selectedFishHat != null ? selectedFishHat.name : string.Empty;
    }

    private static CosmeticTransform GetPreBakedFishermanHatTransform(Sprite sprite)
    {
        return new CosmeticTransform(new Vector3(-0.029f, 0.075f, -0.9f), Vector3.zero, new Vector3(0.73484f, 0.73484f, 0.73484f));
    }
}

}
