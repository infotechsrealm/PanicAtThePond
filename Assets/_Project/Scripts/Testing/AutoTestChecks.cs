using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using PanicAtThePond.Controllers;
using PanicAtThePond.Gameplay;
using PanicAtThePond.Managers;
using PanicAtThePond.Shop;
using Photon.Pun;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace PanicAtThePond.Testing
{
    /// <summary>
    /// Checks for the 1.21 fixes, picked with <c>-testcheck name</c> (test players only):
    /// sync, race, starve (golden round); rapidcast, trash, lose (with a fisherman, -testcatchgold);
    /// reset (in the lobby).
    /// </summary>
    public sealed partial class AutoTestDirector
    {
        private string check = string.Empty;
        private string inviteFrom; // -testinvite REGION: the client joins as from an accepted Steam invite

        private IEnumerator GoldenRoundChecks()
        {
            if (check == "sync") yield return SyncCheck();
            else if (check == "race") yield return RaceCheck();
            else if (check == "starve") yield return StarveCheck();
        }

        private IEnumerator FishermanRoundChecks()
        {
            if (check == "rapidcast") yield return RapidCastCheck();
            else if (check == "trash") yield return TrashCheck();
            else if (check == "lose") yield return LoseFightCheck();
        }

        /// <summary>Same network-clock moment on every side.</summary>
        private static IEnumerator WaitForSharedMoment(double every)
        {
            // On LAN there is no Photon clock; both test players run on one PC, so its clock will do.
            double Now() => PhotonNetwork.InRoom ? PhotonNetwork.Time : System.DateTime.UtcNow.TimeOfDay.TotalSeconds;
            double at = (System.Math.Floor(Now() / every) + 1) * every;
            if (at - Now() < 1.0) at += every;
            while (Now() < at) yield return null;
        }

        private static void PutMouthOn(FishController fish, Vector2 target)
        {
            Collider2D mouth = fish.GetComponent<Collider2D>();
            Vector2 to = target + (Vector2)(fish.transform.position - mouth.bounds.center);
            fish.GetComponent<Rigidbody2D>().position = to;
        }

        /// <summary>Everybody swims a circle; every side writes where it sees every fish and when.
        /// The two logs are compared afterwards (sync121.py).</summary>
        private IEnumerator SyncCheck()
        {
            FishController me = GameManager.Instance.myFish;
            Rigidbody2D body = me.GetComponent<Rigidbody2D>();
            Vector2 centre = role == "host" ? new Vector2(-3f, -1.5f) : new Vector2(3f, -1.5f);
            yield return WaitForSharedMoment(5);
            Log("STEP", "swimming in circles for the sync check");
            float start = Time.time;
            while (Time.time - start < 12f)
            {
                if (body == null) { Log("INFO", "swam into the golden fish and became the fisherman: sync samples end here"); yield break; }
                float a = (Time.time - start) * 2f; // radius 1.6 at 2 rad/s = 3.2 units/s, about a fish's speed
                body.position = centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 1.6f;
                body.linearVelocity = Vector2.zero;
                foreach (PhotonView v in FindObjectsByType<PhotonView>(FindObjectsSortMode.None))
                {
                    if (v.GetComponent<FishController>() == null && !v.name.Contains("Golden Fish")) continue;
                    Vector3 p = v.transform.position;
                    Debug.Log(FormattableString($"{Prefix} {role} SYNC {PhotonNetwork.Time:0.0000} {v.ViewID} {(v.IsMine ? 1 : 0)} {p.x:0.0000} {p.y:0.0000}"));
                }
                yield return new WaitForFixedUpdate();
            }
        }

        private static string FormattableString(System.FormattableString s) => System.FormattableString.Invariant(s);

        /// <summary>Both players reach the golden fish at the same moment: exactly one becomes the fisherman.</summary>
        private IEnumerator RaceCheck()
        {
            yield return WaitForSharedMoment(5);
            Log("STEP", "both sides go for the golden fish now");
            yield return DevShortcuts.CatchGoldenFish(10f, m => Log("INFO", m));
            yield return Step("fisherman spawned", () => FishermanController.Instance != null);
            yield return new WaitForSeconds(3f);
            int fishermen = FindObjectsByType<FishermanController>(FindObjectsSortMode.None).Length;
            int fish = FindObjectsByType<FishController>(FindObjectsSortMode.None).Length;
            Log("MATCH", $"race: iAmFisherman={GameManager.Instance.isFisherMan} fishermen={fishermen} fish={fish} "
                + $"players={PlayerCountNow}");
            if (fishermen != 1) Fail($"{fishermen} fishermen after both ate the golden fish");
            if (GameManager.Instance.isFisherMan == (GameManager.Instance.myFish != null && GameManager.Instance.myFish.gameObject.activeInHierarchy))
                Log("INFO", $"own fish still present: {GameManager.Instance.myFish != null}");
            yield return Shot("race");
        }

        private static void Starve()
        {
            typeof(HungerSystem).GetField("currentHunger", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(HungerSystem.Instance, 0f);
        }

        private bool RoundOver => GameManager.Instance.gameOverPanel != null && GameManager.Instance.gameOverPanel.activeInHierarchy;

        /// <summary>"First" starves; the round must go on until the others have starved as well.</summary>
        private IEnumerator StarveCheck()
        {
            GameManager gm = GameManager.Instance;
            yield return WaitForSharedMoment(10);
            if (nickName == "AutoClient")
            {
                Log("STEP", "this fish starves first");
                Starve();
            }
            yield return new WaitForSeconds(4f);
            int alive = FindObjectsByType<FishController>(FindObjectsSortMode.None).Count(f => !f.isDead);
            Log("MATCH", $"one fish starved: alive={alive} roundOver={RoundOver} myFishDead={(gm.myFish == null || gm.myFish.isDead)} canMove={(gm.myFish != null && gm.myFish.canMove)} msg='{gm.messageText.text}'");
            if (RoundOver) Fail("the round ended although other fish were still alive");
            if (alive != playersToWait - 1) Fail($"expected {playersToWait - 1} fish alive, this side sees {alive}");
            yield return Shot("starve-one");
            yield return WaitForSharedMoment(5);
            if (nickName != "AutoClient") Starve();
            yield return Step("round over once all starved", () => RoundOver);
            Log("MATCH", $"all starved: text='{gm.gameOverText.text}'");
            yield return Shot("starve-all");
        }

        /// <summary>The fisherman hammers X+V. The keys go in through the input system, as from a keyboard.</summary>
        private IEnumerator RapidCastCheck()
        {
            GameManager gm = GameManager.Instance;
            int most = 0, casts = 0;
            bool out1 = false;
            int seen = 0;
            FishermanController fm = FishermanController.Instance;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            if (Keyboard.current != null && !Keyboard.current.enabled) InputSystem.EnableDevice(Keyboard.current); // disabled while the window has no focus
            if (gm.isFisherMan && fm.currentRod == null) fm.currentRod = fm.leftRod;
            float end = Time.time + 9f;
            float press = 0f;
            bool down = false;
            while (Time.time < end)
            {
                if (Keyboard.current != null && Keyboard.current.xKey.isPressed && Keyboard.current.vKey.isPressed) seen++;
                if (gm.isFisherMan && Time.time >= press && Keyboard.current != null)
                {
                    down = !down;
                    press = Time.time + 0.07f;
                    InputSystem.QueueStateEvent(Keyboard.current, down ? new KeyboardState(Key.X, Key.V) : new KeyboardState());
                    if (down) casts++;
                }
                int hooks = FindObjectsByType<Hook>(FindObjectsSortMode.None).Count(h => h.gameObject.activeInHierarchy);
                most = Mathf.Max(most, hooks);
                out1 |= hooks > 0;
                yield return null;
            }
            if (gm.isFisherMan) InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
            Log("MATCH", $"rapid X+V: presses={casts} most hooks at once={most} worms={(fm != null ? fm.worms : -1)}");
            if (gm.isFisherMan) Log("INFO", $"keys seen down in {seen} frames, keyboard={Keyboard.current?.name} enabled={Keyboard.current?.enabled} rod={fm.currentRod?.name} canCast={fm.isCanCast} canMove={fm.isCanMove} master={PhotonNetwork.IsMasterClient} focused={Application.isFocused}");
            if (!out1) Fail("no line was cast at all, the check proves nothing");
            else if (most > 1) Fail($"{most} lines in the water at once");
            else Log("OK", "one line only");
            yield return Shot("rapidcast");
        }

        /// <summary>A fish carrying trash cannot eat; after dropping it, it can again.</summary>
        private IEnumerator TrashCheck()
        {
            GameManager gm = GameManager.Instance;
            Transform RestingBubbles() => FindObjectsByType<JunkManager>(FindObjectsSortMode.None).Select(j => j.transform.Find("Junk Bubbles")).FirstOrDefault(b => b != null && b.gameObject.activeInHierarchy);
            yield return Step("trash resting on the sand with bubbles", () => RestingBubbles() != null);
            Transform column = RestingBubbles();
            if (column != null)
            {
                Bounds body = column.parent.GetComponent<SpriteRenderer>().bounds;
                Log("MATCH", $"bubbles: junk bottom={body.min.y:F2} top={body.max.y:F2} bubbleY={string.Join(" ", column.Cast<Transform>().Select(b => b.position.y.ToString("F2")))}");
                yield return Shot("trash-resting");
            }
            if (gm.isFisherMan)
            {
                yield return Step("the fisherman's side sees the fish carry trash", () => FindObjectsByType<FishController>(FindObjectsSortMode.None).Any(f => f.carriedJunk != null));
                yield return new WaitForSeconds(1f);
                yield return Shot("trash-carried");
                yield return Step("the fisherman's side sees the trash dropped", () => FindObjectsByType<FishController>(FindObjectsSortMode.None).All(f => f.carriedJunk == null));
                yield return new WaitForSeconds(6f);
                yield return Shot("trash-dropped");
                yield break;
            }

            FishController me = gm.myFish;
            int Eaten() => GS.Instance.wormsEatenThisRound.Values.Sum();
            Transform FreeWorm() => GameObject.FindGameObjectsWithTag("Worm").Where(w => w.GetComponentInParent<Hook>() == null && (lan || w.GetComponentInParent<PhotonView>() != null))
                .Select(w => w.transform).FirstOrDefault();
            JunkManager junk = null;
            yield return Step("trash in the pond", () => (junk = FindAnyObjectByType<JunkManager>()) != null);
            yield return new WaitForSeconds(2.5f);
            yield return Shot("trash-bubbles");
            float until = Time.time + 10f;
            while (me.carriedJunk == null && Time.time < until && junk != null) { PutMouthOn(me, junk.GetComponent<Collider2D>().bounds.center); yield return new WaitForFixedUpdate(); }
            if (me.carriedJunk == null) { Fail("could not pick up trash"); yield break; }
            Log("OK", $"carrying '{me.carriedJunk.name}'");
            me.GetComponent<Rigidbody2D>().position = new Vector2(0f, -1f);
            yield return new WaitForSeconds(2f);
            yield return Shot("trash-carried");

            yield return Step("a free worm", () => FreeWorm() != null);
            int before = Eaten();
            until = Time.time + 2.5f;
            while (Time.time < until) { Transform w = FreeWorm(); if (w != null) PutMouthOn(me, w.position); yield return new WaitForFixedUpdate(); }
            Log("MATCH", $"with trash in the mouth, 2.5 s on a worm: eaten {Eaten() - before}, trash still held={me.carriedJunk != null}");
            if (Eaten() != before) Fail("a fish carrying trash ate a worm");

            me.DropCarriedJunk(); // what Space does
            yield return new WaitForSeconds(0.3f);
            if (me.carriedJunk != null) Fail("the trash was not dropped");
            until = Time.time + 6f;
            while (Time.time < until && Eaten() == before) { Transform w = FreeWorm(); if (w != null) PutMouthOn(me, w.position); yield return new WaitForFixedUpdate(); }
            Log("MATCH", $"after dropping it: eaten {Eaten() - before}");
            if (Eaten() == before) Fail("could not eat after dropping the trash");
            else Log("OK", "eats again after dropping the trash");
        }

        /// <summary>After a snag (-testhook snag) the fish loses the key game: the bass is caught at once,
        /// the trout must get its Spacebar battle.</summary>
        private IEnumerator LoseFightCheck()
        {
            GameManager gm = GameManager.Instance;
            if (!gm.isFisherMan) Log("STEP", "letting the escape timer run out");
            bool battle = false, over = false;
            string text = string.Empty;
            float end = Time.time + 14f;
            bool shot = false, down = false;
            float press = 0f, battleFrom = 0f;
            // -testmash host|client: that side hammers the space bar once the battle is on.
            bool masher = string.Equals(ReadArg("-testmash"), role, System.StringComparison.OrdinalIgnoreCase);
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            if (Keyboard.current != null && !Keyboard.current.enabled) InputSystem.EnableDevice(Keyboard.current); // disabled while the window has no focus
            while (Time.time < end)
            {
                if (MashPhaseManager.Instance != null && MashPhaseManager.Instance.active)
                {
                    if (!battle) battleFrom = Time.time;
                    battle = true;
                    if (masher && Time.time > battleFrom + 2f && Time.time >= press && Keyboard.current != null)
                    {
                        down = !down;
                        press = Time.time + 0.03f;
                        InputSystem.QueueStateEvent(Keyboard.current, down ? new KeyboardState(Key.Space) : new KeyboardState());
                    }
                    if (!shot) { shot = true; yield return Shot("lose-battle"); }
                }
                if (RoundOver && !over) { over = true; text = gm.gameOverText.text; yield return Shot("lose-over"); }
                yield return null;
            }
            Hook hook = Hook.Instance;
            Log("MATCH", $"after losing the key game: battle={battle} stillOn={MashPhaseManager.Instance != null && MashPhaseManager.Instance.active} fishFree={(gm.myFish != null && gm.myFish.canMove && !gm.myFish.catchadeFish)} fishSeen={FindObjectsByType<FishController>(FindObjectsSortMode.None).Count(f => !f.isFisherMan)} roundOver={over} text='{text}' hookVisible={(hook != null && hook.gameObject.activeInHierarchy)}");
        }

        /// <summary>
        /// Reset Player Progress, asked for over the network by the host. The PlayFab half is skipped:
        /// every player on this PC logs in to the same PlayFab account, so it would wipe a real one.
        /// </summary>
        private IEnumerator ResetCheck()
        {
            if (PlayFabManager.UseEditorAccountForTest) { yield return RealResetCheck(); yield break; }
            PlayerProgressReset.SkipPlayFabForTest = true;
            string[] keys = { "Achievement_GULPER", "Achievement_SOLO_ARTIST", LocalPlayManager.TroutUnlockedPrefKey };
            if (role != "host")
            {
                foreach (string k in keys) PlayerPrefs.SetInt(k, 1);
                PlayerPrefs.SetInt("SomeSoundSetting", 7);
                GS.Instance.wormCoins = 55;
                float until = Time.time + 25f;
                while (Time.time < until && PlayerPrefs.GetInt(keys[0], 0) == 1) yield return null;
                yield return new WaitForSeconds(0.5f);
                bool left = keys.Any(k => PlayerPrefs.GetInt(k, 0) != 0);
                Log("MATCH", $"reset: nick={PhotonNetwork.LocalPlayer.NickName} progressLeft={left} coins={GS.Instance.wormCoins} otherSettingKept={PlayerPrefs.GetInt("SomeSoundSetting", 0) == 7}");
                PlayerPrefs.DeleteKey("SomeSoundSetting");
                bool expected = ReadFlag("-testexpectreset");
                if (expected == left) Fail(expected ? "progress was not reset" : "progress was reset although it must not be");
                else Log("OK", expected ? "progress reset" : "nothing was reset");
                foreach (string k in keys) PlayerPrefs.DeleteKey(k);
                yield return Shot("reset");
                yield break;
            }

            yield return new WaitForSeconds(4f);
            Log("MATCH", $"reset: canInitiate={PlayerProgressReset.CanInitiate} nick={PhotonNetwork.LocalPlayer.NickName}");
            PlayerProgressReset.OpenSelector(FindAnyObjectByType<PanicAtThePond.UI.HostLobby>().transform);
            yield return new WaitForSeconds(0.5f);
            yield return Shot("reset-selector");
            if (ReadFlag("-testrealreset")) yield return new WaitForSeconds(24f); // the other side saves its account first
            PlayerProgressReset.Request(PhotonNetwork.PlayerListOthers[0]);
            if (ReadFlag("-testforgereset"))
            {
                Log("STEP", "sending the raw request anyway, as a modified game would");
                PhotonNetwork.RaiseEvent(151, null, new Photon.Realtime.RaiseEventOptions(), ExitGames.Client.Photon.SendOptions.SendReliable);
            }
            yield return new WaitForSeconds(4f);
            yield return Shot("reset-done");
        }
    }
}
