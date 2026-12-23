using UnityEngine;
using PlayFab;
using PlayFab.ClientModels;
using System;
using System.Collections.Generic;

using PanicAtThePond.Controllers;
using PanicAtThePond.Gameplay;
using PanicAtThePond.UI;
using PanicAtThePond.Shop;
using PanicAtThePond.Data;
using PanicAtThePond.Utilities;

namespace PanicAtThePond.Managers
{
public class PlayFabManager : MonoBehaviour
{
    public static PlayFabManager Instance;
    
    public bool IsLoggedIn = false;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    /// <summary>Test harness only: test players share this PC's account, so they may read it but never change it.</summary>
    public static bool BlockWritesForTest;

    /// <summary>Test harness only: log in as the Editor's player, which must already exist.</summary>
    public static bool UseEditorAccountForTest;

    /// <summary>Test harness only: this many login attempts fail first.</summary>
    public static int FailLoginsForTest;

    private const float FirstRetrySeconds = 5f;
    private const float LongestRetrySeconds = 60f;
    private float retrySeconds = FirstRetrySeconds;

    /// <summary>Worm Coins earned while PlayFab could not be reached; paid in at the next chance.</summary>
    public const string PendingCoinsPrefKey = "PendingWormCoins";

    public void Login()
    {
        if (FailLoginsForTest > 0)
        {
            FailLoginsForTest--;
            RetryLoginLater("failed on purpose (test)");
            return;
        }

        string customId = SystemInfo.deviceUniqueIdentifier;
        
        // If testing in the Unity Editor at the same time as a standalone build on the same PC, 
        // make the Editor act as a different player to prevent PlayFab account collisions.
#if UNITY_EDITOR
        customId += "_EDITOR";
#endif

        var request = new LoginWithCustomIDRequest
        {
            CustomId = customId,
            CreateAccount = true
        };
        if (UseEditorAccountForTest)
        {
            request.CustomId = SystemInfo.deviceUniqueIdentifier + "_EDITOR";
            request.CreateAccount = false;
        }
        PlayFabClientAPI.LoginWithCustomID(request, OnLoginSuccess, OnLoginFailure);
    }

    private void OnLoginSuccess(LoginResult result)
    {
        Debug.Log("Successful PlayFab Login!");
        IsLoggedIn = true;
        retrySeconds = FirstRetrySeconds;
        SyncLocalAchievements();
        PayInPendingCoins();
    }

    private void PayInPendingCoins()
    {
        if (PlayerPrefs.GetInt(PendingCoinsPrefKey, 0) <= 0) return;
        AddCurrency(0, _ =>
        {
            if (DashManager.Instance != null) DashManager.Instance.RefreshCoins();
        });
    }

    private static void KeepForLater(int amount)
    {
        PlayerPrefs.SetInt(PendingCoinsPrefKey, PlayerPrefs.GetInt(PendingCoinsPrefKey, 0) + amount);
        PlayerPrefs.Save();
        Debug.Log($"[PlayFab] {amount} Worm Coins kept until PlayFab can be reached.");
    }

    /// <summary>
    /// Login used to be tried once, at startup. One failure (no internet yet, or PlayFab busy) left
    /// the whole session without shop and Worm Bank.
    /// </summary>
    private void RetryLoginLater(string reason)
    {
        Debug.LogWarning($"[PlayFab] Login {reason}; trying again in {retrySeconds:0} s.");
        CancelInvoke(nameof(Login));
        Invoke(nameof(Login), retrySeconds);
        retrySeconds = Mathf.Min(retrySeconds * 2f, LongestRetrySeconds);
    }

    public static readonly string[] AllAchievements = { "SOLO_ARTIST", "SURVIVOR", "EARTH_PRAISER", "WHAT_A_SNACK", "FISH_SLAYER", "WE_COME_IN_SWARMS", "GULPER" };

    /// <summary>
    /// Reset Player Progress, the PlayFab half: takes the Worm Bank to 0 and removes the saved
    /// cosmetics and achievements of the account that is logged in here. The account itself and its
    /// login stay. Calls back with null when everything went through, else with the reason.
    /// </summary>
    public void ResetSavedProgress(Action<string> done)
    {
        if (!IsLoggedIn)
        {
            done("not logged in to PlayFab");
            return;
        }

        PlayFabClientAPI.GetUserInventory(new GetUserInventoryRequest(), inventory =>
        {
            int coins = 0;
            if (inventory.VirtualCurrency != null) inventory.VirtualCurrency.TryGetValue("WC", out coins);
            if (coins > 0) SubtractCurrency(coins, _ => RemoveSavedProgressKeys(done), done);
            else RemoveSavedProgressKeys(done);
        }, error => done(error.ErrorMessage));
    }

    private void RemoveSavedProgressKeys(Action<string> done)
    {
        PlayFabClientAPI.GetUserData(new GetUserDataRequest(), result =>
        {
            var keys = new List<string>();
            if (result.Data != null)
            {
                foreach (string key in result.Data.Keys)
                {
                    if (key.StartsWith("Cosmetic_", StringComparison.Ordinal) || key.StartsWith("Achievement_", StringComparison.Ordinal)) keys.Add(key);
                }
            }
            RemoveKeys(keys, done);
        }, error => done(error.ErrorMessage));
    }

    /// <summary>PlayFab takes a limited number of keys per request, so they go in groups of 10.</summary>
    private void RemoveKeys(List<string> keys, Action<string> done)
    {
        if (keys.Count == 0)
        {
            done(null);
            return;
        }

        int count = Math.Min(10, keys.Count);
        PlayFabClientAPI.UpdateUserData(new UpdateUserDataRequest { KeysToRemove = keys.GetRange(0, count) }, _ =>
        {
            keys.RemoveRange(0, count);
            RemoveKeys(keys, done);
        }, error => done(error.ErrorMessage));
    }

    private void SyncLocalAchievements()
    {
        if (BlockWritesForTest) return;
        string[] allAchievements = AllAchievements;
        var dataToSync = new Dictionary<string, string>();

        foreach (var ach in allAchievements)
        {
            if (PlayerPrefs.GetInt("Achievement_" + ach, 0) == 1)
            {
                dataToSync["Achievement_" + ach] = "1";
            }
        }

        if (dataToSync.Count > 0)
        {
            var request = new UpdateUserDataRequest
            {
                Data = dataToSync
            };

            PlayFabClientAPI.UpdateUserData(request, res =>
            {
                Debug.Log($"Successfully synced {dataToSync.Count} local achievements to PlayFab on login.");
            }, err =>
            {
                Debug.LogError("Error syncing local achievements on login: " + err.GenerateErrorReport());
            });
        }
    }

    private void OnLoginFailure(PlayFabError error)
    {
        RetryLoginLater("failed (" + error.GenerateErrorReport() + ")");
    }

    public void AddCurrency(int amount, Action<int> onSuccess = null)
    {
        if (BlockWritesForTest)
        {
            Debug.Log($"[PlayFab] Test player: {amount} Worm Coins not paid in.");
            return;
        }

        // Without this PlayFab throws, which also stopped whatever was adding the coins.
        if (!IsLoggedIn)
        {
            if (amount > 0) KeepForLater(amount);
            return;
        }

        amount += PlayerPrefs.GetInt(PendingCoinsPrefKey, 0);
        PlayerPrefs.DeleteKey(PendingCoinsPrefKey);
        if (amount <= 0) return;

        var request = new AddUserVirtualCurrencyRequest
        {
            VirtualCurrency = "WC",
            Amount = amount
        };

        PlayFabClientAPI.AddUserVirtualCurrency(request, result =>
        {
            Debug.Log($"Successfully awarded {amount} Worm Coins! New balance: {result.Balance}");
            onSuccess?.Invoke(result.Balance);
        }, error =>
        {
            Debug.LogError("Error awarding Worm Coins: " + error.GenerateErrorReport());
            KeepForLater(amount);
        });
    }

    public void SubtractCurrency(int amount, Action<int> onSuccess = null, Action<string> onFailure = null)
    {
        if (BlockWritesForTest)
        {
            onFailure?.Invoke("blocked for test players");
            return;
        }

        if (!IsLoggedIn)
        {
            Debug.LogWarning("SubtractCurrency called before login finished.");
            onFailure?.Invoke("Not logged in");
            return;
        }

        var request = new SubtractUserVirtualCurrencyRequest
        {
            VirtualCurrency = "WC",
            Amount = amount
        };

        PlayFabClientAPI.SubtractUserVirtualCurrency(request, result =>
        {
            Debug.Log($"Spent {amount} Worm Coins. New balance: {result.Balance}");
            onSuccess?.Invoke(result.Balance);
        }, error =>
        {
            Debug.LogError("Error spending Worm Coins: " + error.GenerateErrorReport());
            onFailure?.Invoke(error.ErrorMessage);
        });
    }

    public void GetUserData(Action<Dictionary<string, string>> onSuccess)
    {
        if (!IsLoggedIn)
        {
            Debug.LogWarning("GetUserData called before login finished.");
            onSuccess?.Invoke(null);
            return;
        }

        PlayFabClientAPI.GetUserData(new GetUserDataRequest(), result =>
        {
            var data = new Dictionary<string, string>();
            if (result.Data != null)
            {
                foreach (var pair in result.Data)
                {
                    data[pair.Key] = pair.Value.Value;
                }
            }
            onSuccess?.Invoke(data);
        }, error =>
        {
            Debug.LogError("Error fetching PlayFab user data: " + error.GenerateErrorReport());
            onSuccess?.Invoke(null);
        });
    }

    public void GetCurrency(Action<int> onSuccess)
    {
        if (!IsLoggedIn)
        {
            Debug.LogWarning("GetCurrency called before login finished. Skipping or handle retry.");
            return;
        }

        var request = new GetUserInventoryRequest();

        PlayFabClientAPI.GetUserInventory(request, result =>
        {
            Debug.Log("Fetched PlayFab Inventory!");
            if (result.VirtualCurrency.TryGetValue("WC", out int coinsAmount))
            {
                onSuccess?.Invoke(coinsAmount);
            }
            else
            {
                onSuccess?.Invoke(0); // If WC currency not found, return 0
            }
        }, error =>
        {
            Debug.LogError("Error fetching PlayFab inventory: " + error.GenerateErrorReport());
        });
    }

    public void UpdateAchievementData(string achievementId, string value, Action<bool> onComplete = null)
    {
        if (!IsLoggedIn || BlockWritesForTest)
        {
            Debug.LogWarning("UpdateAchievementData called before login finished.");
            onComplete?.Invoke(false);
            return;
        }

        var request = new UpdateUserDataRequest
        {
            Data = new Dictionary<string, string>
            {
                { "Achievement_" + achievementId, value }
            }
        };

        PlayFabClientAPI.UpdateUserData(request, result =>
        {
            Debug.Log($"Successfully synced achievement {achievementId} to PlayFab");
            onComplete?.Invoke(true);
        }, error =>
        {
            Debug.LogError("Error syncing achievement to PlayFab: " + error.GenerateErrorReport());
            onComplete?.Invoke(false);
        });
    }

    // ---- COSMETICS & INVENTORY ----

    public void GetInventory(Action<List<ItemInstance>> onSuccess)
    {
        if (!IsLoggedIn)
        {
            Debug.LogWarning("GetInventory called before login finished.");
            return;
        }

        var request = new GetUserInventoryRequest();

        PlayFabClientAPI.GetUserInventory(request, result =>
        {
            Debug.Log("Fetched PlayFab Inventory items!");
            onSuccess?.Invoke(result.Inventory);
        }, error =>
        {
            Debug.LogError("Error fetching PlayFab inventory: " + error.GenerateErrorReport());
        });
    }

    // Option 1: Using PlayFab Economy (Catalog & Inventory)
    public void PurchaseCosmetic(string itemId, int price, Action onPurchaseSuccess, Action<string> onPurchaseFailure)
    {
        if (!IsLoggedIn)
        {
            Debug.LogWarning("PurchaseCosmetic called before login finished.");
            onPurchaseFailure?.Invoke("Not logged in");
            return;
        }

        var request = new PurchaseItemRequest
        {
            ItemId = itemId,
            VirtualCurrency = "WC",
            Price = price
        };

        PlayFabClientAPI.PurchaseItem(request, result =>
        {
            Debug.Log($"Successfully purchased {itemId} from PlayFab Economy!");
            onPurchaseSuccess?.Invoke();
        }, error =>
        {
            Debug.LogError("Error purchasing item: " + error.GenerateErrorReport());
            onPurchaseFailure?.Invoke(error.ErrorMessage);
        });
    }

    /// <summary>
    /// In quotes, because this PlayFab title only takes JSON values. The bare word was refused, so
    /// no bought cosmetic ever reached the account.
    /// </summary>
    public const string CosmeticUnlockedValue = "\"Unlocked\"";

    /// <summary>Sends cosmetics owned on this PC that the account does not know about, 10 per request.</summary>
    public void UploadCosmetics(List<string> ids)
    {
        if (!IsLoggedIn || BlockWritesForTest || ids.Count == 0) return;

        List<string> now = ids.GetRange(0, Math.Min(10, ids.Count));
        var data = new Dictionary<string, string>();
        foreach (string id in now) data["Cosmetic_" + id] = CosmeticUnlockedValue;
        PlayFabClientAPI.UpdateUserData(new UpdateUserDataRequest { Data = data }, _ =>
        {
            Debug.Log($"[PlayFab] {now.Count} cosmetics owned on this PC added to the account.");
            UploadCosmetics(ids.GetRange(now.Count, ids.Count - now.Count));
        }, error => Debug.LogWarning("[PlayFab] Could not add cosmetics to the account: " + error.GenerateErrorReport()));
    }

    // Option 2: Using PlayFab Player Data (Title) to store cosmetics
    public void UpdateCosmeticData(string cosmeticId, Action<bool> onComplete = null)
    {
        if (!IsLoggedIn || BlockWritesForTest)
        {
            Debug.LogWarning("UpdateCosmeticData called before login finished.");
            onComplete?.Invoke(false);
            return;
        }

        var request = new UpdateUserDataRequest
        {
            Data = new Dictionary<string, string>
            {
                { "Cosmetic_" + cosmeticId, CosmeticUnlockedValue }
            }
        };

        PlayFabClientAPI.UpdateUserData(request, result =>
        {
            Debug.Log($"Successfully synced cosmetic {cosmeticId} to PlayFab User Data");
            onComplete?.Invoke(true);
        }, error =>
        {
            Debug.LogError("Error syncing cosmetic to PlayFab: " + error.GenerateErrorReport());
            onComplete?.Invoke(false);
        });
    }
}

}