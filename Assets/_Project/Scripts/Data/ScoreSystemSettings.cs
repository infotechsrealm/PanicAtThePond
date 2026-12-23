using ExitGames.Client.Photon;
using UnityEngine;

using PanicAtThePond.Managers;
using PanicAtThePond.Controllers;
using PanicAtThePond.Gameplay;
using PanicAtThePond.UI;
using PanicAtThePond.Shop;
using PanicAtThePond.Utilities;

namespace PanicAtThePond.Data
{
[System.Serializable]
public class ScoreSystemSettings
{
    public const int DefaultFishermanWinPoints = 15;
    public const int DefaultFishermanCatchFishPoints = 3;
    public const int DefaultFishermanBucketWormPoints = 1;
    public const int DefaultFishWinPoints = 10;
    public const int DefaultFishEatWormPoints = 1;
    public const int DefaultFishSurvivePoints = 5;
    public const int DefaultGoldenFishBonusPoints = 3;
    public const float DefaultSpacebarJamMin = 30f;
    public const float DefaultSpacebarJamMax = 70f;
    public const float DefaultFishTimerSeconds = 2.5f;
    public const float DefaultHungerWormRateAmount = 5f;
    public const float DefaultHookWormHunger = 15f;
    public const float DefaultHungerDepletionRate = 2f;
    public const float DefaultBassSpeed = 3f;
    public const float DefaultTroutSpeed = 3.3f;
    public const float DefaultGoldenFishSpeed = 3f;
    public const float DefaultWormSpawnRate = 5f;
    public const int DefaultWormsPerPlayer = 3;
    public const float DefaultVerticalSwimSpeed = 1.2f;
    public const float DefaultSnagEscapeTimer = 1.8f;
    public const float DefaultBaseReelSpeed = 4.5f;
    public const float DefaultReelBoost = 3f;
    public const float DefaultJunkSpawnInterval = 60f;
    public const int DefaultJunkSpawnThreshold = 70;
    public const int DefaultJunkMaxCount = 2;

    public const string FishermanWinPointsKey = "ss_fisherman_win";
    public const string FishermanCatchFishPointsKey = "ss_fisherman_catch";
    public const string FishermanBucketWormPointsKey = "ss_fisherman_bucket";
    public const string FishWinPointsKey = "ss_fish_win";
    public const string FishEatWormPointsKey = "ss_fish_worm";
    public const string FishSurvivePointsKey = "ss_fish_survive";
    public const string GoldenFishBonusPointsKey = "ss_golden_bonus";
    public const string SpacebarJamMinKey = "ss_mash_min";
    public const string SpacebarJamMaxKey = "ss_mash_max";
    public const string FishTimerSecondsKey = "ss_fish_timer";
    public const string HungerWormRateKey = "ss_hunger_worm";
    public const string HookWormHungerKey = "ss_hook_worm";
    public const string HungerDepletionRateKey = "ss_hunger_depletion";
    public const string BassSpeedKey = "ss_bass_speed";
    public const string GoldenFishSpeedKey = "ss_golden_speed";
    public const string TroutSpeedKey = "ss_trout_speed";
    public const string WormSpawnRateKey = "ss_worm_spawn_rate";
    public const string WormsPerPlayerKey = "ss_worms_per_player";
    public const string VerticalSwimSpeedKey = "ss_vertical_swim";
    public const string SnagEscapeTimerKey = "ss_snag_timer";
    public const string BaseReelSpeedKey = "ss_reel_speed";
    public const string ReelBoostKey = "ss_reel_boost";
    public const string JunkSpawnIntervalKey = "ss_junk_interval";
    public const string JunkSpawnThresholdKey = "ss_junk_threshold";
    public const string JunkMaxCountKey = "ss_junk_max";

    public string fishermanWinPoints = DefaultFishermanWinPoints.ToString();
    public string fishermanCatchFishPoints = DefaultFishermanCatchFishPoints.ToString();
    public string fishermanBucketWormPoints = DefaultFishermanBucketWormPoints.ToString();
    public string fishWinPoints = DefaultFishWinPoints.ToString();
    public string fishEatWormPoints = DefaultFishEatWormPoints.ToString();
    public string fishSurvivePoints = DefaultFishSurvivePoints.ToString();
    public string goldenFishBonusPoints = DefaultGoldenFishBonusPoints.ToString();
    public string spacebarJamMin = DefaultSpacebarJamMin.ToString();
    public string spacebarJamMax = DefaultSpacebarJamMax.ToString();
    public string fishTimerSeconds = DefaultFishTimerSeconds.ToString();
    public string hungerWormRateAmount = DefaultHungerWormRateAmount.ToString();
    public string hookWormHunger = DefaultHookWormHunger.ToString();
    public string hungerDepletionRate = DefaultHungerDepletionRate.ToString();
    public string bassSpeed = DefaultBassSpeed.ToString();
    public string goldenFishSpeed = DefaultGoldenFishSpeed.ToString();
    public string troutSpeed = DefaultTroutSpeed.ToString();
    public string wormSpawnRate = DefaultWormSpawnRate.ToString();
    public string wormsPerPlayer = DefaultWormsPerPlayer.ToString();
    public string verticalSwimSpeed = DefaultVerticalSwimSpeed.ToString();
    public string snagEscapeTimer = DefaultSnagEscapeTimer.ToString();
    public string baseReelSpeed = DefaultBaseReelSpeed.ToString();
    public string reelBoost = DefaultReelBoost.ToString();
    public string junkSpawnInterval = DefaultJunkSpawnInterval.ToString();
    public string junkSpawnThreshold = DefaultJunkSpawnThreshold.ToString();
    public string junkMaxCount = DefaultJunkMaxCount.ToString();

    public void Reset()
    {
        fishermanWinPoints = DefaultFishermanWinPoints.ToString();
        fishermanCatchFishPoints = DefaultFishermanCatchFishPoints.ToString();
        fishermanBucketWormPoints = DefaultFishermanBucketWormPoints.ToString();
        fishWinPoints = DefaultFishWinPoints.ToString();
        fishEatWormPoints = DefaultFishEatWormPoints.ToString();
        fishSurvivePoints = DefaultFishSurvivePoints.ToString();
        goldenFishBonusPoints = DefaultGoldenFishBonusPoints.ToString();
        spacebarJamMin = DefaultSpacebarJamMin.ToString();
        spacebarJamMax = DefaultSpacebarJamMax.ToString();
        fishTimerSeconds = DefaultFishTimerSeconds.ToString();
        hungerWormRateAmount = DefaultHungerWormRateAmount.ToString();
        hookWormHunger = DefaultHookWormHunger.ToString();
        hungerDepletionRate = DefaultHungerDepletionRate.ToString();
        bassSpeed = DefaultBassSpeed.ToString();
        goldenFishSpeed = DefaultGoldenFishSpeed.ToString();
        troutSpeed = DefaultTroutSpeed.ToString();
        wormSpawnRate = DefaultWormSpawnRate.ToString();
        wormsPerPlayer = DefaultWormsPerPlayer.ToString();
        verticalSwimSpeed = DefaultVerticalSwimSpeed.ToString();
        snagEscapeTimer = DefaultSnagEscapeTimer.ToString();
        baseReelSpeed = DefaultBaseReelSpeed.ToString();
        reelBoost = DefaultReelBoost.ToString();
        junkSpawnInterval = DefaultJunkSpawnInterval.ToString();
        junkSpawnThreshold = DefaultJunkSpawnThreshold.ToString();
        junkMaxCount = DefaultJunkMaxCount.ToString();
    }

    public void FillBlankValuesWithDefaults()
    {
        fishermanWinPoints = DefaultIfBlank(fishermanWinPoints, DefaultFishermanWinPoints.ToString());
        fishermanCatchFishPoints = DefaultIfBlank(fishermanCatchFishPoints, DefaultFishermanCatchFishPoints.ToString());
        fishermanBucketWormPoints = DefaultIfBlank(fishermanBucketWormPoints, DefaultFishermanBucketWormPoints.ToString());
        fishWinPoints = DefaultIfBlank(fishWinPoints, DefaultFishWinPoints.ToString());
        fishEatWormPoints = DefaultIfBlank(fishEatWormPoints, DefaultFishEatWormPoints.ToString());
        fishSurvivePoints = DefaultIfBlank(fishSurvivePoints, DefaultFishSurvivePoints.ToString());
        goldenFishBonusPoints = DefaultIfBlank(goldenFishBonusPoints, DefaultGoldenFishBonusPoints.ToString());
        spacebarJamMin = DefaultIfBlank(spacebarJamMin, DefaultSpacebarJamMin.ToString());
        spacebarJamMax = DefaultIfBlank(spacebarJamMax, DefaultSpacebarJamMax.ToString());
        fishTimerSeconds = DefaultIfBlank(fishTimerSeconds, DefaultFishTimerSeconds.ToString());
        hungerWormRateAmount = DefaultIfBlank(hungerWormRateAmount, DefaultHungerWormRateAmount.ToString());
        hookWormHunger = DefaultIfBlank(hookWormHunger, DefaultHookWormHunger.ToString());
        hungerDepletionRate = DefaultIfBlank(hungerDepletionRate, DefaultHungerDepletionRate.ToString());
        bassSpeed = DefaultIfBlank(bassSpeed, DefaultBassSpeed.ToString());
        goldenFishSpeed = DefaultIfBlank(goldenFishSpeed, DefaultGoldenFishSpeed.ToString());
        troutSpeed = DefaultIfBlank(troutSpeed, DefaultTroutSpeed.ToString());
        wormSpawnRate = DefaultIfBlank(wormSpawnRate, DefaultWormSpawnRate.ToString());
        wormsPerPlayer = DefaultIfBlank(wormsPerPlayer, DefaultWormsPerPlayer.ToString());
        verticalSwimSpeed = DefaultIfBlank(verticalSwimSpeed, DefaultVerticalSwimSpeed.ToString());
        snagEscapeTimer = DefaultIfBlank(snagEscapeTimer, DefaultSnagEscapeTimer.ToString());
        baseReelSpeed = DefaultIfBlank(baseReelSpeed, DefaultBaseReelSpeed.ToString());
        reelBoost = DefaultIfBlank(reelBoost, DefaultReelBoost.ToString());
        junkSpawnInterval = DefaultIfBlank(junkSpawnInterval, DefaultJunkSpawnInterval.ToString());
        junkSpawnThreshold = DefaultIfBlank(junkSpawnThreshold, DefaultJunkSpawnThreshold.ToString());
        junkMaxCount = DefaultIfBlank(junkMaxCount, DefaultJunkMaxCount.ToString());
    }

    public void CopyFrom(ScoreSystemSettings other)
    {
        if (other == null)
        {
            Reset();
            return;
        }

        fishermanWinPoints = other.fishermanWinPoints ?? string.Empty;
        fishermanCatchFishPoints = other.fishermanCatchFishPoints ?? string.Empty;
        fishermanBucketWormPoints = other.fishermanBucketWormPoints ?? string.Empty;
        fishWinPoints = other.fishWinPoints ?? string.Empty;
        fishEatWormPoints = other.fishEatWormPoints ?? string.Empty;
        fishSurvivePoints = other.fishSurvivePoints ?? string.Empty;
        goldenFishBonusPoints = other.goldenFishBonusPoints ?? string.Empty;
        spacebarJamMin = other.spacebarJamMin ?? string.Empty;
        spacebarJamMax = other.spacebarJamMax ?? string.Empty;
        fishTimerSeconds = other.fishTimerSeconds ?? string.Empty;
        hungerWormRateAmount = other.hungerWormRateAmount ?? string.Empty;
        hookWormHunger = other.hookWormHunger ?? string.Empty;
        hungerDepletionRate = other.hungerDepletionRate ?? string.Empty;
        bassSpeed = other.bassSpeed ?? string.Empty;
        goldenFishSpeed = other.goldenFishSpeed ?? string.Empty;
        troutSpeed = other.troutSpeed ?? string.Empty;
        wormSpawnRate = other.wormSpawnRate ?? string.Empty;
        wormsPerPlayer = other.wormsPerPlayer ?? string.Empty;
        verticalSwimSpeed = other.verticalSwimSpeed ?? string.Empty;
        snagEscapeTimer = other.snagEscapeTimer ?? string.Empty;
        baseReelSpeed = other.baseReelSpeed ?? string.Empty;
        reelBoost = other.reelBoost ?? string.Empty;
        junkSpawnInterval = other.junkSpawnInterval ?? string.Empty;
        junkSpawnThreshold = other.junkSpawnThreshold ?? string.Empty;
        junkMaxCount = other.junkMaxCount ?? string.Empty;
    }

    public Hashtable ToPhotonProperties()
    {
        return new Hashtable
        {
            [FishermanWinPointsKey] = fishermanWinPoints ?? string.Empty,
            [FishermanCatchFishPointsKey] = fishermanCatchFishPoints ?? string.Empty,
            [FishermanBucketWormPointsKey] = fishermanBucketWormPoints ?? string.Empty,
            [FishWinPointsKey] = fishWinPoints ?? string.Empty,
            [FishEatWormPointsKey] = fishEatWormPoints ?? string.Empty,
            [FishSurvivePointsKey] = fishSurvivePoints ?? string.Empty,
            [GoldenFishBonusPointsKey] = goldenFishBonusPoints ?? string.Empty,
            [SpacebarJamMinKey] = spacebarJamMin ?? string.Empty,
            [SpacebarJamMaxKey] = spacebarJamMax ?? string.Empty,
            [FishTimerSecondsKey] = fishTimerSeconds ?? string.Empty,
            [HungerWormRateKey] = hungerWormRateAmount ?? string.Empty,
            [HookWormHungerKey] = hookWormHunger ?? string.Empty,
            [HungerDepletionRateKey] = hungerDepletionRate ?? string.Empty,
            [BassSpeedKey] = bassSpeed ?? string.Empty,
            [GoldenFishSpeedKey] = goldenFishSpeed ?? string.Empty,
            [TroutSpeedKey] = troutSpeed ?? string.Empty,
            [WormSpawnRateKey] = wormSpawnRate ?? string.Empty,
            [WormsPerPlayerKey] = wormsPerPlayer ?? string.Empty,
            [VerticalSwimSpeedKey] = verticalSwimSpeed ?? string.Empty,
            [SnagEscapeTimerKey] = snagEscapeTimer ?? string.Empty,
            [BaseReelSpeedKey] = baseReelSpeed ?? string.Empty,
            [ReelBoostKey] = reelBoost ?? string.Empty,
            [JunkSpawnIntervalKey] = junkSpawnInterval ?? string.Empty,
            [JunkSpawnThresholdKey] = junkSpawnThreshold ?? string.Empty,
            [JunkMaxCountKey] = junkMaxCount ?? string.Empty
        };
    }

    public void ApplyPhotonProperties(Hashtable properties)
    {
        if (properties == null)
        {
            return;
        }

        fishermanWinPoints = GetStringValue(properties, FishermanWinPointsKey, DefaultFishermanWinPoints.ToString());
        fishermanCatchFishPoints = GetStringValue(properties, FishermanCatchFishPointsKey, DefaultFishermanCatchFishPoints.ToString());
        fishermanBucketWormPoints = GetStringValue(properties, FishermanBucketWormPointsKey, DefaultFishermanBucketWormPoints.ToString());
        fishWinPoints = GetStringValue(properties, FishWinPointsKey, DefaultFishWinPoints.ToString());
        fishEatWormPoints = GetStringValue(properties, FishEatWormPointsKey, DefaultFishEatWormPoints.ToString());
        fishSurvivePoints = GetStringValue(properties, FishSurvivePointsKey, DefaultFishSurvivePoints.ToString());
        goldenFishBonusPoints = GetStringValue(properties, GoldenFishBonusPointsKey, DefaultGoldenFishBonusPoints.ToString());
        spacebarJamMin = GetStringValue(properties, SpacebarJamMinKey, DefaultSpacebarJamMin.ToString());
        spacebarJamMax = GetStringValue(properties, SpacebarJamMaxKey, DefaultSpacebarJamMax.ToString());
        fishTimerSeconds = GetStringValue(properties, FishTimerSecondsKey, DefaultFishTimerSeconds.ToString());
        hungerWormRateAmount = GetStringValue(properties, HungerWormRateKey, DefaultHungerWormRateAmount.ToString());
        hookWormHunger = GetStringValue(properties, HookWormHungerKey, DefaultHookWormHunger.ToString());
        hungerDepletionRate = GetStringValue(properties, HungerDepletionRateKey, DefaultHungerDepletionRate.ToString());
        bassSpeed = GetStringValue(properties, BassSpeedKey, DefaultBassSpeed.ToString());
        goldenFishSpeed = GetStringValue(properties, GoldenFishSpeedKey, DefaultGoldenFishSpeed.ToString());
        troutSpeed = GetStringValue(properties, TroutSpeedKey, DefaultTroutSpeed.ToString());
        wormSpawnRate = GetStringValue(properties, WormSpawnRateKey, DefaultWormSpawnRate.ToString());
        wormsPerPlayer = GetStringValue(properties, WormsPerPlayerKey, DefaultWormsPerPlayer.ToString());
        verticalSwimSpeed = GetStringValue(properties, VerticalSwimSpeedKey, DefaultVerticalSwimSpeed.ToString());
        snagEscapeTimer = GetStringValue(properties, SnagEscapeTimerKey, DefaultSnagEscapeTimer.ToString());
        baseReelSpeed = GetStringValue(properties, BaseReelSpeedKey, DefaultBaseReelSpeed.ToString());
        reelBoost = GetStringValue(properties, ReelBoostKey, DefaultReelBoost.ToString());
        junkSpawnInterval = GetStringValue(properties, JunkSpawnIntervalKey, DefaultJunkSpawnInterval.ToString());
        junkSpawnThreshold = GetStringValue(properties, JunkSpawnThresholdKey, DefaultJunkSpawnThreshold.ToString());
        junkMaxCount = GetStringValue(properties, JunkMaxCountKey, DefaultJunkMaxCount.ToString());
    }

    public int GetFishermanWinPoints()
    {
        return ParseIntOrDefault(fishermanWinPoints, DefaultFishermanWinPoints, 0, 999);
    }

    public int GetFishermanCatchFishPoints()
    {
        return ParseIntOrDefault(fishermanCatchFishPoints, DefaultFishermanCatchFishPoints, 0, 999);
    }

    public int GetFishermanBucketWormPoints()
    {
        return ParseIntOrDefault(fishermanBucketWormPoints, DefaultFishermanBucketWormPoints, 0, 999);
    }

    public int GetFishWinPoints()
    {
        return ParseIntOrDefault(fishWinPoints, DefaultFishWinPoints, 0, 999);
    }

    public int GetFishEatWormPoints()
    {
        return ParseIntOrDefault(fishEatWormPoints, DefaultFishEatWormPoints, 0, 999);
    }

    public int GetFishSurvivePoints()
    {
        return ParseIntOrDefault(fishSurvivePoints, DefaultFishSurvivePoints, 0, 999);
    }

    public int GetGoldenFishBonusPoints()
    {
        return ParseIntOrDefault(goldenFishBonusPoints, DefaultGoldenFishBonusPoints, 0, 999);
    }

    public float GetSpacebarJamMin()
    {
        ResolveMashRange(out float minValue, out _);
        return minValue;
    }

    public float GetSpacebarJamMax()
    {
        ResolveMashRange(out _, out float maxValue);
        return maxValue;
    }

    public float GetHungerWormRateAmount()
    {
        return ParseFloatOrDefault(hungerWormRateAmount, DefaultHungerWormRateAmount, 0f, 100f);
    }

    /// <summary>Hunger restored by the bait on a fishing hook (separate from free worms).</summary>
    public float GetHookWormHunger() => ParseFloatOrDefault(hookWormHunger, DefaultHookWormHunger, 0f, 100f);

    public float GetFishTimerSeconds()
    {
        return ParseFloatOrDefault(fishTimerSeconds, DefaultFishTimerSeconds, 0.5f, 60f);
    }

    public float GetHungerDepletionRate()
    {
        return ParseFloatOrDefault(hungerDepletionRate, DefaultHungerDepletionRate, 0f, 100f);
    }

    public float GetBassSpeed()
    {
        return ParseFloatOrDefault(bassSpeed, DefaultBassSpeed, 0.1f, 100f);
    }

    public bool TryGetGoldenFishSpeed(out float configuredSpeed)
    {
        if (float.TryParse(goldenFishSpeed, out configuredSpeed))
        {
            configuredSpeed = Mathf.Clamp(configuredSpeed, 0.1f, 100f);
            return true;
        }

        configuredSpeed = 0f;
        return false;
    }

    public float GetTroutSpeed()
    {
        return ParseFloatOrDefault(troutSpeed, DefaultTroutSpeed, 0.1f, 100f);
    }

    public float GetGoldenFishSpeed()
    {
        return ParseFloatOrDefault(goldenFishSpeed, DefaultGoldenFishSpeed, 0.1f, 100f);
    }

    public float GetWormSpawnRate()
    {
        return ParseFloatOrDefault(wormSpawnRate, DefaultWormSpawnRate, 0.25f, 60f);
    }

    /// <summary>Worms the fisherman gets per fish player (client's "Worms Per Player", default 3).</summary>
    public int GetWormsPerPlayer() => ParseIntOrDefault(wormsPerPlayer, DefaultWormsPerPlayer, 0, 99);

    /// <summary>Speed of straight up/down swimming (W or S alone). Diagonals keep the full speed.</summary>
    public float GetVerticalSwimSpeed() => ParseFloatOrDefault(verticalSwimSpeed, DefaultVerticalSwimSpeed, 0f, 100f);

    /// <summary>Escape-minigame time when a fish is snagged by the reeling hook (decimals allowed).</summary>
    public float GetSnagEscapeTimer() => ParseFloatOrDefault(snagEscapeTimer, DefaultSnagEscapeTimer, 0.01f, 60f);

    /// <summary>Normal upward speed of the hook while reeling in.</summary>
    public float GetBaseReelSpeed() => ParseFloatOrDefault(baseReelSpeed, DefaultBaseReelSpeed, 0.1f, 100f);

    /// <summary>Extra upward speed for the brief right-click boost (boosts never stack).</summary>
    public float GetReelBoost() => ParseFloatOrDefault(reelBoost, DefaultReelBoost, 0f, 100f);

    /// <summary>Seconds between junk spawn rolls.</summary>
    public float GetJunkSpawnInterval() => ParseFloatOrDefault(junkSpawnInterval, DefaultJunkSpawnInterval, 1f, 3600f);

    /// <summary>A roll of 1-100 spawns junk when it is at least this value.</summary>
    public int GetJunkSpawnThreshold() => ParseIntOrDefault(junkSpawnThreshold, DefaultJunkSpawnThreshold, 1, 101);

    /// <summary>Chance per roll, in percent: rolls from threshold to 100 succeed.</summary>
    public int GetJunkSpawnChancePercent() => Mathf.Clamp(101 - GetJunkSpawnThreshold(), 0, 100);

    /// <summary>Most pieces of junk allowed in the pond at once.</summary>
    public int GetJunkMaxCount() => ParseIntOrDefault(junkMaxCount, DefaultJunkMaxCount, 0, 50);

    private void ResolveMashRange(out float minValue, out float maxValue)
    {
        minValue = ParseFloatOrDefault(spacebarJamMin, DefaultSpacebarJamMin, 1f, 100f);
        maxValue = ParseFloatOrDefault(spacebarJamMax, DefaultSpacebarJamMax, 1f, 100f);

        if (maxValue < minValue)
        {
            float swap = minValue;
            minValue = maxValue;
            maxValue = swap;
        }
    }

    private static int ParseIntOrDefault(string rawValue, int fallbackValue, int minValue, int maxValue)
    {
        if (!int.TryParse(rawValue, out int parsedValue))
        {
            parsedValue = fallbackValue;
        }

        return Mathf.Clamp(parsedValue, minValue, maxValue);
    }

    private static float ParseFloatOrDefault(string rawValue, float fallbackValue, float minValue, float maxValue)
    {
        if (!float.TryParse(rawValue, out float parsedValue))
        {
            parsedValue = fallbackValue;
        }

        return Mathf.Clamp(parsedValue, minValue, maxValue);
    }

    private static string GetStringValue(Hashtable properties, string key, string fallbackValue)
    {
        if (properties.TryGetValue(key, out object value) && value != null)
        {
            return value.ToString();
        }

        return fallbackValue;
    }

    private static string DefaultIfBlank(string value, string fallbackValue)
    {
        return string.IsNullOrWhiteSpace(value) ? fallbackValue : value;
    }
}

}