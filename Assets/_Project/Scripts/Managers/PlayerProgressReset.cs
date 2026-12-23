using System.Collections.Generic;
using System.IO;
using ExitGames.Client.Photon;
using Photon.Pun;
using Photon.Realtime;
using Steamworks;
using UnityEngine;
using UnityEngine.UI;

using PanicAtThePond.Shop;
using PanicAtThePond.UI;
using PanicAtThePond.Utilities;

namespace PanicAtThePond.Managers
{
/// <summary>
/// Debug Mode's "Reset Player Progress" (client, 1.21). Plumick, as the lobby's host, picks a player
/// who is in the lobby; the reset itself runs on that player's own game, the only place that can
/// write to their PlayFab account and Steam achievements.
///
/// Both ends check: the sender must be the authorized account and the lobby's host, and the player
/// must be on the allowlist (StreamingAssets/player_reset_allowlist.txt, one name per line). The
/// player's own copy of the game checks its own list, so nobody can be reset by editing a file on
/// another PC.
/// </summary>
public class PlayerProgressReset : MonoBehaviour, IOnEventCallback
{
    private const byte RequestCode = 151;
    private const byte ResultCode = 152;
    private const string AllowlistFile = "player_reset_allowlist.txt";

    /// <summary>The account that may start a reset.</summary>
    private const string AuthorizedName = "Plumick";

    /// <summary>
    /// The same account's SteamID64. While this is empty the Steam name alone decides, and a Steam
    /// name can be copied; once filled in, only that Steam account can start a reset.
    /// </summary>
    private const string AuthorizedSteamId = "";

    /// <summary>Test harness only: lets a test player act as the authorized account.</summary>
    public static string AuthorizedNameOverride;

    /// <summary>Test harness only: every player on one PC shares a PlayFab account, so a test leaves it alone.</summary>
    public static bool SkipPlayFabForTest;

    private static PlayerProgressReset instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        if (instance != null) return;
        GameObject go = new GameObject("PlayerProgressReset");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<PlayerProgressReset>();
    }

    private void OnEnable() => PhotonNetwork.AddCallbackTarget(this);

    private void OnDisable() => PhotonNetwork.RemoveCallbackTarget(this);

    // ---------- who may do what ----------

    private static bool IsAuthorized(Player player)
    {
        if (player == null) return false;
        if (AuthorizedSteamId.Length > 0 && string.IsNullOrEmpty(AuthorizedNameOverride))
        {
            return (MatchSession.SidOf(player) ?? string.Empty).Split('#')[0] == "steam:" + AuthorizedSteamId;
        }
        return SameName(player.NickName, string.IsNullOrEmpty(AuthorizedNameOverride) ? AuthorizedName : AuthorizedNameOverride);
    }

    /// <summary>The button shows only for the authorized account, hosting an online lobby.</summary>
    public static bool CanInitiate => PhotonNetwork.InRoom && !PhotonNetwork.OfflineMode
        && PhotonNetwork.IsMasterClient && IsAuthorized(PhotonNetwork.LocalPlayer);

    /// <summary>Names compare without capitals or the " 2" a second player of the same name gets.</summary>
    private static bool SameName(string a, string b)
    {
        return string.Equals(Plain(a), Plain(b), System.StringComparison.OrdinalIgnoreCase);
    }

    private static string Plain(string name)
    {
        return System.Text.RegularExpressions.Regex.Replace((name ?? string.Empty).Trim(), @" \d$", string.Empty);
    }

    /// <summary>The allowlist, read fresh each time so an edit counts without a restart.</summary>
    public static List<string> ReadAllowlist()
    {
        List<string> names = new List<string>();
        try
        {
            foreach (string raw in File.ReadAllLines(Path.Combine(Application.streamingAssetsPath, AllowlistFile)))
            {
                string line = raw.Trim();
                if (line.Length > 0 && line[0] != '#') names.Add(line);
            }
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[ProgressReset] Could not read the allowlist: " + e.Message);
        }
        return names;
    }

    public static bool IsOnAllowlist(string playerName)
    {
        return ReadAllowlist().Exists(name => SameName(name, playerName));
    }

    // ---------- Plumick's side ----------

    private static GameObject selector;

    /// <summary>The list of players in this lobby.</summary>
    public static void OpenSelector(Transform page)
    {
        if (!CanInitiate) return;
        CloseSelector();

        Canvas canvas = page.GetComponentInParent<Canvas>().rootCanvas;
        selector = new GameObject("Reset Player Selector", typeof(RectTransform), typeof(Image));
        RectTransform root = (RectTransform)selector.transform;
        root.SetParent(canvas.transform, false);
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = root.offsetMax = Vector2.zero;
        selector.GetComponent<Image>().color = new Color(0f, 0.08f, 0.12f, 0.92f);

        AddLabel(root, "Reset which player's progress?", 0.84f, 0.94f, 64);
        List<string> allowed = ReadAllowlist();
        Player[] players = PhotonNetwork.PlayerList;
        for (int i = 0; i < players.Length; i++)
        {
            Player player = players[i];
            bool eligible = allowed.Exists(name => SameName(name, player.NickName));
            float top = 0.80f - i * 0.085f;
            AddButton(root, eligible ? player.NickName : player.NickName + "  (not on the allowlist)", top - 0.075f, top, eligible, () => Confirm(player));
        }
        AddButton(root, "Cancel", 0.06f, 0.14f, true, CloseSelector);
    }

    private static void CloseSelector()
    {
        if (selector != null) Destroy(selector);
        selector = null;
    }

    private static void Confirm(Player player)
    {
        string question = $"Reset ALL progress of {player.NickName}? This cannot be undone.";
        ConfirmPopup.Show(selector.transform, question, () =>
        {
            CloseSelector();
            Request(player);
        });
    }

    /// <summary>Asks the chosen player's game to reset itself.</summary>
    public static void Request(Player player)
    {
        if (!CanInitiate || player == null) return;
        if (!IsOnAllowlist(player.NickName))
        {
            DashManager.ShowMessage(player.NickName + " is not on the allowlist.");
            return;
        }

        Debug.Log($"[ProgressReset] Asking {player.NickName} to reset.");
        DashManager.ShowMessage($"Resetting {player.NickName}...");
        PhotonNetwork.RaiseEvent(RequestCode, null, new RaiseEventOptions { TargetActors = new[] { player.ActorNumber } }, SendOptions.SendReliable);
    }

    // ---------- the chosen player's side ----------

    public void OnEvent(EventData photonEvent)
    {
        if (photonEvent.Code != RequestCode && photonEvent.Code != ResultCode) return;
        Player sender = PhotonNetwork.InRoom ? PhotonNetwork.CurrentRoom.GetPlayer(photonEvent.Sender) : null;
        if (sender == null) return;

        if (photonEvent.Code == ResultCode)
        {
            if (photonEvent.CustomData is string result) DashManager.ShowMessage(sender.NickName + ": " + result);
            return;
        }

        string myName = PhotonNetwork.LocalPlayer.NickName;
        if (!sender.IsMasterClient || !IsAuthorized(sender))
        {
            Debug.LogWarning($"[ProgressReset] Refused: {sender.NickName} may not reset players.");
            return;
        }
        if (!IsOnAllowlist(myName))
        {
            Reply(sender, "not on the allowlist, nothing was reset");
            return;
        }

        if (SkipPlayFabForTest)
        {
            ResetOnThisComputer();
            Reply(sender, "progress reset (test, without PlayFab)");
            return;
        }

        if (PlayFabManager.Instance == null)
        {
            Reply(sender, "reset failed (PlayFab is not available)");
            return;
        }

        // PlayFab first: if it cannot be reached nothing has changed yet and it can be tried again.
        PlayFabManager.Instance.ResetSavedProgress(error =>
        {
            if (error != null)
            {
                Debug.LogWarning("[ProgressReset] Failed: " + error);
                Reply(sender, "reset failed (" + error + ")");
                return;
            }

            bool steam = ResetOnThisComputer();
            Debug.Log($"[ProgressReset] {myName}: progress reset (Steam achievements: {steam}).");
            DashManager.ShowMessage("Your progress was reset by " + sender.NickName + ".");
            Reply(sender, steam ? "progress reset" : "progress reset (Steam achievements could not be cleared)");
        });
    }

    private static void Reply(Player to, string result)
    {
        if (!PhotonNetwork.InRoom) return;
        PhotonNetwork.RaiseEvent(ResultCode, result, new RaiseEventOptions { TargetActors = new[] { to.ActorNumber } }, SendOptions.SendReliable);
    }

    /// <summary>Everything saved on this PC. Sound, screen and account settings stay.</summary>
    private static bool ResetOnThisComputer()
    {
        // Steam first: the achievement screens copy whatever Steam still has back into the save.
        bool steam = false;
        if (GS.MayWriteSteamProgress)
        {
            steam = true;
            foreach (string id in PlayFabManager.AllAchievements) steam &= SteamUserStats.ClearAchievement(id);
            steam &= SteamUserStats.StoreStats();
        }

        foreach (string id in PlayFabManager.AllAchievements) PlayerPrefs.DeleteKey("Achievement_" + id);
        PlayerPrefs.DeleteKey(LocalPlayManager.TroutUnlockedPrefKey);
        PlayerPrefs.DeleteKey(PlayFabManager.PendingCoinsPrefKey);
        CosmeticRuntimeApplier.ForgetSelections();
        LocalPlayManager.ForgetSelectedFish();
        CosmeticUnlocks.ForgetAll();

        if (GS.Instance != null) GS.Instance.wormCoins = 0;
        if (DashManager.Instance != null) DashManager.Instance.RefreshCoins();
        return steam;
    }

    // ---------- selector pieces ----------

    private static Text AddLabel(RectTransform parent, string text, float bottom, float top, int size)
    {
        GameObject go = new GameObject("Text", typeof(RectTransform));
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(0.1f, bottom);
        rect.anchorMax = new Vector2(0.9f, top);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        Text label = go.AddComponent<Text>();
        GameFonts.Apply(label);
        label.text = text;
        label.alignment = TextAnchor.MiddleCenter;
        label.resizeTextForBestFit = true;
        label.resizeTextMinSize = 14;
        label.resizeTextMaxSize = size;
        label.color = Color.white;
        label.raycastTarget = false;
        return label;
    }

    private static void AddButton(RectTransform parent, string text, float bottom, float top, bool enabled, UnityEngine.Events.UnityAction onClick)
    {
        GameObject go = new GameObject("Player Button", typeof(RectTransform), typeof(Image), typeof(Button));
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(0.28f, bottom);
        rect.anchorMax = new Vector2(0.72f, top);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        go.GetComponent<Image>().color = new Color(0.05f, 0.45f, 0.55f, enabled ? 0.95f : 0.3f);
        Button button = go.GetComponent<Button>();
        button.interactable = enabled;
        button.onClick.AddListener(onClick);
        Text label = AddLabel(rect, text, 0.08f, 0.92f, 48);
        if (!enabled) label.color = new Color(1f, 1f, 1f, 0.45f);
    }
}

}
