using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PanicAtThePond.Managers;
using PlayFab;
using PlayFab.ClientModels;
using UnityEngine;

namespace PanicAtThePond.Testing
{
    /// <summary>
    /// <c>-testcheck reset -testeditoraccount</c>: Reset Player Progress against the real PlayFab, on the
    /// Editor's own player. What that player had is saved to a file first and put back afterwards.
    /// </summary>
    public sealed partial class AutoTestDirector
    {
        private sealed class Account
        {
            public int coins;
            public readonly SortedDictionary<string, string> data = new SortedDictionary<string, string>(StringComparer.Ordinal);
            public override string ToString() => coins + "|" + string.Join("|", data.Select(p => p.Key + "=" + p.Value));
        }

        private string playFabProblem;

        private IEnumerator Ask(Action<Action, Action<PlayFabError>> call)
        {
            bool done = false;
            call(() => done = true, e => { playFabProblem = e.GenerateErrorReport(); done = true; });
            float until = Time.realtimeSinceStartup + 20f;
            while (!done && Time.realtimeSinceStartup < until) yield return null;
            if (!done) playFabProblem = "no answer from PlayFab";
        }

        private IEnumerator ReadAccount(Account into)
        {
            into.data.Clear();
            yield return Ask((ok, no) => PlayFabClientAPI.GetUserInventory(new GetUserInventoryRequest(), r =>
            {
                r.VirtualCurrency.TryGetValue("WC", out into.coins);
                ok();
            }, no));
            yield return Ask((ok, no) => PlayFabClientAPI.GetUserData(new GetUserDataRequest(), r =>
            {
                foreach (var pair in r.Data) into.data[pair.Key] = pair.Value.Value;
                ok();
            }, no));
        }

        private IEnumerator WriteKeys(Dictionary<string, string> data)
        {
            for (int i = 0; i < data.Count; i += 10)
            {
                var part = data.Skip(i).Take(10).ToDictionary(p => p.Key, p => p.Value);
                yield return Ask((ok, no) => PlayFabClientAPI.UpdateUserData(new UpdateUserDataRequest { Data = part }, _ => ok(), no));
            }
        }

        private static bool IsProgress(string key) => key.StartsWith("Cosmetic_", StringComparison.Ordinal) || key.StartsWith("Achievement_", StringComparison.Ordinal);

        private IEnumerator RealResetCheck()
        {
            PlayFabManager playFab = PlayFabManager.Instance;
            yield return Step("logged in to PlayFab as the Editor's player", () => playFab.IsLoggedIn);
            if (!playFab.IsLoggedIn) yield break;

            Account before = new Account(), now = new Account();
            yield return ReadAccount(before);
            if (playFabProblem != null) { Fail("could not save the account first, nothing was touched: " + playFabProblem); yield break; }
            string backup = Path.Combine(Path.GetDirectoryName(Application.consoleLogPath), "editor-account-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".txt");
            File.WriteAllText(backup, before.coins + "\n" + string.Join("\n", before.data.Select(p => p.Key + "\t" + p.Value)));
            Log("MATCH", $"editor account before: coins={before.coins} progressKeys={before.data.Keys.Count(IsProgress)} otherKeys={before.data.Keys.Count(k => !IsProgress(k))}, saved to {backup}");

            // Coins earned while PlayFab cannot be reached, and a login that fails once first.
            playFab.IsLoggedIn = false;
            PlayFabManager.FailLoginsForTest = 1;
            playFab.AddCurrency(7);
            Log("MATCH", $"earned 7 while logged out: waiting={PlayerPrefs.GetInt(PlayFabManager.PendingCoinsPrefKey, 0)}");
            playFab.Login();
            yield return Step("logged in again by itself", () => playFab.IsLoggedIn);
            yield return new WaitForSeconds(2f);
            yield return ReadAccount(now);
            Log("MATCH", $"after logging in again: coins={now.coins} waiting={PlayerPrefs.GetInt(PlayFabManager.PendingCoinsPrefKey, 0)}");
            if (now.coins != before.coins + 7) Fail($"coins earned offline: expected {before.coins + 7}, PlayFab has {now.coins}");

            // Twelve keys, so that removing them takes more than one request.
            var extra = Enumerable.Range(0, 11).ToDictionary(i => "Cosmetic_ResetTest" + i, _ => PlayFabManager.CosmeticUnlockedValue);
            extra["Achievement_GULPER"] = "1";
            extra["ResetTestKeep"] = "\"keep\"";
            yield return WriteKeys(extra);
            if (playFabProblem != null) Log("MATCH", "saving the test progress: " + playFabProblem.Replace('\n', ' '));
            // One bought the way the shop does it.
            extra["Cosmetic_ResetTestBought"] = null;
            bool? bought = null;
            playFab.UpdateCosmeticData("ResetTestBought", ok => bought = ok);
            yield return Step("bought cosmetic answered", () => bought.HasValue);
            if (bought != true) Fail("PlayFab refused a bought cosmetic");
            PlayerPrefs.SetInt("Achievement_GULPER", 1);
            yield return ReadAccount(now);
            Log("MATCH", $"ready to be reset: coins={now.coins} progressKeys={now.data.Keys.Count(IsProgress)}");
            if (now.data.Keys.Count(IsProgress) < 13) Fail("the progress to reset was not saved");

            Log("OK", "ready for the reset request");
            float until = Time.time + 40f;
            while (Time.time < until && PlayerPrefs.GetInt("Achievement_GULPER", 0) == 1) yield return null;
            yield return new WaitForSeconds(1f);
            yield return Shot("real-reset");
            yield return ReadAccount(now);
            int left = now.data.Keys.Count(IsProgress);
            Log("MATCH", $"after the reset: coins={now.coins} progressKeys={left} otherKeyKept={now.data.ContainsKey("ResetTestKeep")} local={PlayerPrefs.GetInt("Achievement_GULPER", 0)}");
            if (now.coins != 0 || left != 0) Fail("PlayFab still holds progress after the reset");
            if (!now.data.ContainsKey("ResetTestKeep")) Fail("the reset removed something that is not progress");

            // Put the account back exactly as it was.
            playFabProblem = null;
            PlayerPrefs.DeleteKey("Achievement_GULPER");
            var added = extra.Keys.Where(k => !before.data.ContainsKey(k)).ToList();
            for (int i = 0; i < added.Count; i += 10)
            {
                var part = added.Skip(i).Take(10).ToList();
                yield return Ask((ok, no) => PlayFabClientAPI.UpdateUserData(new UpdateUserDataRequest { KeysToRemove = part }, _ => ok(), no));
            }
            yield return WriteKeys(new Dictionary<string, string>(before.data));
            int owed = before.coins - now.coins;
            if (owed > 0) yield return Ask((ok, no) => PlayFabClientAPI.AddUserVirtualCurrency(new AddUserVirtualCurrencyRequest { VirtualCurrency = "WC", Amount = owed }, _ => ok(), no));
            yield return ReadAccount(now);
            bool same = now.ToString() == before.ToString();
            Log("MATCH", $"editor account put back: same={same} coins={now.coins} keys={now.data.Count} problem='{playFabProblem}'");
            if (!same) Fail("the Editor's account was not put back exactly; its data is in " + backup);
        }
    }
}
