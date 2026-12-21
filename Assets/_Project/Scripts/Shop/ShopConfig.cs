using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Data model + loader for StreamingAssets/shop_config.json — the single balancing file that
/// controls every hat item, its price and the pool of items available for the daily rotation.
/// Only the authority (Mirror host / Photon master client / offline fallback) reads this file;
/// regular clients receive the resolved shop state over the network (see SaltShopClientState).
/// </summary>
using PanicAtThePond.Managers;
using PanicAtThePond.Controllers;
using PanicAtThePond.Gameplay;
using PanicAtThePond.UI;
using PanicAtThePond.Data;
using PanicAtThePond.Utilities;

namespace PanicAtThePond.Shop
{
[Serializable]
public class ShopConfig
{
    [Serializable]
    public class HatEntry
    {
        public string id;
        public string displayName;
        public string category;
        public int price;
        public string iconResource;
        public bool inRotation;
        public bool unlockedByDefault;

        /// <summary>
        /// Rarity 1-1000, edited in the file (client, Dec 21): how likely the hat is to be one of the
        /// shop's picks (higher = more common). The game fills in <see cref="rarityTitle"/> from it.
        /// </summary>
        public int rarity = 500;

        /// <summary>Written by the game from <see cref="rarity"/>, e.g. "Rare - Sunken Treasure".
        /// Edit the number, not this.</summary>
        public string rarityTitle;
    }

    [SerializeField] private int configVersion = 1;
    public string currency = "WC";
    public int rotationSlots = 3;
    public int rotationIntervalHours = 24;
    public int rotationSeedSalt = 0;
    public List<HatEntry> hats = new List<HatEntry>();

    public const string FileName = "shop_config.json";

    private static ShopConfig cached;

    public static string ConfigFilePath => Path.Combine(Application.streamingAssetsPath, FileName);

    /// <summary>
    /// Loads and caches the config from StreamingAssets. Returns null when the file is missing
    /// or unparsable so callers can fail loudly instead of inventing prices client-side.
    /// </summary>
    public static ShopConfig Load()
    {
        if (cached != null)
        {
            return cached;
        }

        try
        {
            string path = ConfigFilePath;
            if (!File.Exists(path))
            {
                Debug.LogError($"[ShopConfig] Missing shop config at: {path}");
                return null;
            }

            string json = File.ReadAllText(path);
            ShopConfig config = JsonUtility.FromJson<ShopConfig>(json);
            if (config == null || config.hats == null || config.hats.Count == 0)
            {
                Debug.LogError("[ShopConfig] shop_config.json parsed empty — check the JSON structure.");
                return null;
            }

            config.rotationSlots = Mathf.Max(1, config.rotationSlots);
            config.rotationIntervalHours = Mathf.Max(1, config.rotationIntervalHours);
            bool titlesChanged = false;
            foreach (HatEntry hat in config.hats)
            {
                if (hat == null) continue;
                hat.rarity = Mathf.Clamp(hat.rarity <= 0 ? 500 : hat.rarity, 1, 1000);
                string title = CosmeticRarity.Describe(hat.rarity);
                if (hat.rarityTitle != title)
                {
                    hat.rarityTitle = title;
                    titlesChanged = true;
                }
            }

            // Fill in the matching rarity title under each number, so the file always says what the
            // number means. Best effort: a read-only install simply keeps the old titles.
            if (titlesChanged)
            {
                try
                {
                    File.WriteAllText(path, JsonUtility.ToJson(config, true));
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[ShopConfig] Could not write rarity titles back: {e.Message}");
                }
            }
            cached = config;
            Debug.Log($"[ShopConfig] Loaded {config.hats.Count} hats, {config.rotationSlots} rotation slots, {config.rotationIntervalHours}h interval.");
            return cached;
        }
        catch (Exception e)
        {
            Debug.LogError($"[ShopConfig] Failed to load shop config: {e.Message}");
            return null;
        }
    }

    /// <summary>Drops the cache so edits to the JSON are picked up without restarting.</summary>
    public static void Reload()
    {
        cached = null;
        Load();
    }

    public HatEntry FindHat(string hatId)
    {
        if (string.IsNullOrEmpty(hatId))
        {
            return null;
        }

        for (int i = 0; i < hats.Count; i++)
        {
            if (hats[i] != null && hats[i].id == hatId)
            {
                return hats[i];
            }
        }
        return null;
    }
}


/// <summary>
/// The client's rarity tiers (1.20 fixes, item 7), decided by a hat's spawn weight.
/// </summary>
public static class CosmeticRarity
{
    public static string Describe(int spawnWeight)
    {
        if (spawnWeight >= 701) return "Common - Driftwood";
        if (spawnWeight >= 401) return "Uncommon - Seashell";
        if (spawnWeight >= 151) return "Rare - Sunken Treasure";
        if (spawnWeight >= 31) return "Epic - Pearl";
        return "Legendary - Atlantis";
    }
}

}
