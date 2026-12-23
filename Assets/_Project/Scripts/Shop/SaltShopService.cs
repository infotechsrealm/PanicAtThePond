using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// This player's current Sal-T shop rotation, resolved from shop_config.json.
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
public class SaltShopState
{
    [Serializable]
    public class ShopItem
    {
        public string id;
        public string displayName;
        public string category;
        public int price;
        public string iconResource;
        public int spawnWeight = 500;
    }

    public long windowStartUtcTicks;
    public long windowEndUtcTicks;

    /// <summary>
    /// The whole rotation pool for this window, in the authority's deterministic order.
    /// It is NOT the shelf contents: the shelf shows the first <see cref="visibleSlots"/> entries
    /// that the *local* player has not unlocked yet (PDF: "new hats that they don't have unlocked").
    /// Unlocks are per-player, so this per-player filter has to happen client-side — but the order
    /// and the prices still come from the authority, so two players never see different prices.
    /// </summary>
    public List<ShopItem> items = new List<ShopItem>();

    /// <summary>How many shelf slots the shop front may fill (shop_config.json "rotationSlots").</summary>
    public int visibleSlots = 3;

    public DateTime WindowEndUtc => new DateTime(windowEndUtcTicks, DateTimeKind.Utc);

    public string ToJson() => JsonUtility.ToJson(this);

    public static SaltShopState FromJson(string json)
    {
        if (string.IsNullOrEmpty(json))
        {
            return null;
        }

        try
        {
            SaltShopState state = JsonUtility.FromJson<SaltShopState>(json);
            if (state == null || state.items == null)
            {
                return null;
            }

            // Payloads written before visibleSlots existed deserialize it as 0; fall back to the
            // item count so those rooms still fill the shelf instead of showing nothing.
            state.visibleSlots = state.visibleSlots > 0 ? state.visibleSlots : Mathf.Max(1, state.items.Count);
            return state;
        }
        catch (Exception e)
        {
            Debug.LogError($"[SaltShopState] Failed to parse shop state: {e.Message}");
            return null;
        }
    }
}

/// <summary>
/// Server-side shop logic. Reads shop_config.json and resolves the rotation for the current
/// 24-hour window: N random hats from the rotation pool, locked for the whole window.
///
/// The pick is seeded by the UTC window index (unix-time / interval) + a salt from the JSON, so
/// a player's rotation is the same all day. The player's own ID is part of the seed, so every player
/// has a different shop (client, 1.21); nothing about it is sent over the network.
/// </summary>
public static class SaltShopService
{
    private static readonly DateTime UnixEpochUtc = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    // Debug Mode "Shop Rotation" (1.20 fixes, item 7). Both are local to this install and only
    // exist for testing; a player who never touches Debug Mode gets the 24-hour rotation from
    // shop_config.json, aligned to UTC midnight-based windows exactly as before.
    private const string IntervalOverridePref = "shop_rotation_interval_seconds";
    private const string AnchorPref = "shop_rotation_anchor_ticks";

    /// <summary>Raised when Debug Mode changes the interval or restarts the countdown.</summary>
    public static event Action OnRotationSettingsChanged;

    /// <summary>The rotation interval in seconds: the Debug Mode override, else the config's hours.</summary>
    public static double IntervalSeconds
    {
        get
        {
            if (roomInterval >= 1.0)
            {
                return roomInterval;
            }
            double overrideSeconds = PlayerPrefs.GetFloat(IntervalOverridePref, 0f);
            if (overrideSeconds >= 1.0)
            {
                return overrideSeconds;
            }
            ShopConfig config = ShopConfig.Load();
            return (config != null ? config.rotationIntervalHours : 24) * 3600.0;
        }
    }

    public static bool HasIntervalOverride => PlayerPrefs.GetFloat(IntervalOverridePref, 0f) >= 1f;

    /// <summary>Debug Mode: sets the interval (at least 1 second). 0 or less goes back to the config.</summary>
    public static void SetIntervalOverride(double seconds)
    {
        if (seconds <= 0)
        {
            PlayerPrefs.DeleteKey(IntervalOverridePref);
        }
        else
        {
            PlayerPrefs.SetFloat(IntervalOverridePref, (float)Math.Max(1.0, seconds));
        }
        PlayerPrefs.Save();
        OnRotationSettingsChanged?.Invoke();
    }

    /// <summary>Debug Mode "Reset Rotation Timer": a fresh window (and a fresh pick) starts now.</summary>
    public static void ResetRotationTimer()
    {
        PlayerPrefs.SetString(AnchorPref, DateTime.UtcNow.Ticks.ToString());
        PlayerPrefs.Save();
        OnRotationSettingsChanged?.Invoke();
    }

    // The room host's Debug Mode clock, so a shortened rotation can be tested by the whole lobby.
    // Only the clock is shared: every player still gets their own hats.
    private static double roomInterval;
    private static long roomAnchorTicks;

    /// <summary>This install's rotation clock as "seconds|anchor", for the room host to share.</summary>
    public static string LocalClock => IntervalSeconds.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "|" + Anchor.Ticks;

    /// <summary>Follow the host's rotation clock while in their room; null goes back to our own.</summary>
    public static void SetRoomClock(string clock)
    {
        roomInterval = 0;
        string[] parts = (clock ?? string.Empty).Split('|');
        if (parts.Length == 2
            && double.TryParse(parts[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double seconds)
            && long.TryParse(parts[1], out long ticks) && seconds >= 1.0 && ticks >= UnixEpochUtc.Ticks && ticks <= DateTime.UtcNow.AddDays(1).Ticks)
        {
            roomInterval = seconds;
            roomAnchorTicks = ticks;
        }
    }

    /// <summary>
    /// A number that stays the same for this player and differs between players (client, 1.21:
    /// every player gets their own shop). string.GetHashCode is not stable between runs, so this
    /// is FNV-1a over the player's Steam ID (or install ID).
    /// </summary>
    public static int PlayerSeed(string playerId)
    {
        uint hash = 2166136261;
        foreach (char c in playerId ?? string.Empty)
        {
            hash = unchecked((hash ^ c) * 16777619);
        }
        return unchecked((int)hash);
    }

    private static DateTime Anchor
    {
        get
        {
            if (roomInterval >= 1.0)
            {
                return new DateTime(roomAnchorTicks, DateTimeKind.Utc);
            }
            string raw = PlayerPrefs.GetString(AnchorPref, string.Empty);
            return long.TryParse(raw, out long ticks) && ticks > 0 ? new DateTime(ticks, DateTimeKind.Utc) : UnixEpochUtc;
        }
    }

    /// <summary>Time left in the current rotation window.</summary>
    public static TimeSpan TimeUntilNextRotation(DateTime utcNow)
    {
        SaltShopState state = SaltShopClientState.GetCurrent();
        DateTime end = state != null ? state.WindowEndUtc : utcNow;
        TimeSpan left = end - utcNow;
        return left < TimeSpan.Zero ? TimeSpan.Zero : left;
    }

    /// <summary>"23:59:59" style, with days when the interval is longer than a day.</summary>
    public static string FormatCountdown(TimeSpan left)
    {
        if (left.TotalDays >= 1)
        {
            return $"{(int)left.TotalDays}d {left.Hours:00}:{left.Minutes:00}:{left.Seconds:00}";
        }
        return $"{(int)left.TotalHours:00}:{left.Minutes:00}:{left.Seconds:00}";
    }

    /// <summary>
    /// Computes the shop for the window containing <paramref name="utcNow"/>: rotationSlots hats
    /// drawn by spawn weight, without repeats. Owned hats stay in the draw (they show as
    /// "Already Owned"), and buying a hat does not change the window's picks.
    ///
    /// The draw is seeded by the window and the player, so each player has their own shop and sees
    /// the same one again after a restart (client, 1.21).
    /// </summary>
    public static SaltShopState ResolveCurrentShop(DateTime utcNow) => ResolveCurrentShop(utcNow, MatchSession.PlayerId);

    public static SaltShopState ResolveCurrentShop(DateTime utcNow, string playerId)
    {
        ShopConfig config = ShopConfig.Load();
        if (config == null)
        {
            return null;
        }

        double intervalSeconds = IntervalSeconds;
        DateTime anchor = Anchor;
        double secondsSinceAnchor = Math.Max(0.0, (utcNow - anchor).TotalSeconds);
        long windowIndex = (long)Math.Floor(secondsSinceAnchor / intervalSeconds);

        DateTime windowStart = anchor.AddSeconds(windowIndex * intervalSeconds);
        DateTime windowEnd = windowStart.AddSeconds(intervalSeconds);

        List<ShopConfig.HatEntry> pool = new List<ShopConfig.HatEntry>();
        foreach (ShopConfig.HatEntry hat in config.hats)
        {
            if (hat != null && hat.inRotation && !hat.unlockedByDefault)
            {
                pool.Add(hat);
            }
        }

        int seed = unchecked((int)(windowIndex * 31 + config.rotationSeedSalt + anchor.Ticks % 100003) ^ PlayerSeed(playerId));
        System.Random rng = new System.Random(seed);

        SaltShopState state = new SaltShopState
        {
            windowStartUtcTicks = windowStart.Ticks,
            windowEndUtcTicks = windowEnd.Ticks,
            visibleSlots = config.rotationSlots
        };

        // Weighted draw without replacement: each pick's chance is its weight over the weights left.
        int picks = Math.Min(config.rotationSlots, pool.Count);
        for (int n = 0; n < picks; n++)
        {
            int total = 0;
            foreach (ShopConfig.HatEntry hat in pool) total += hat.rarity;
            int roll = rng.Next(total);
            int index = 0;
            for (; index < pool.Count - 1; index++)
            {
                roll -= pool[index].rarity;
                if (roll < 0) break;
            }

            ShopConfig.HatEntry chosen = pool[index];
            pool.RemoveAt(index);
            state.items.Add(new SaltShopState.ShopItem
            {
                id = chosen.id,
                displayName = chosen.displayName,
                category = chosen.category,
                price = chosen.price,
                iconResource = chosen.iconResource,
                spawnWeight = chosen.rarity
            });
        }

        return state;
    }

    public static SaltShopState ResolveCurrentShop() => ResolveCurrentShop(DateTime.UtcNow);
}

}
