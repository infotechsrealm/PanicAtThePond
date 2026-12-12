using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using PanicAtThePond.Controllers;
using PanicAtThePond.Managers;
using PanicAtThePond.UI;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PanicAtThePond.Testing
{
    /// <summary>
    /// Drives one side of a two-player match without a human, and reports what that side actually
    /// observed. Dormant unless <c>-autotest</c> is on the command line, so shipping builds are
    /// unaffected.
    /// </summary>
    /// <remarks>
    /// <para><b>It drives the game, it does not re-implement it.</b> Every step calls the same
    /// method the button calls — <c>CreateCustomeRoom</c>, <c>PhotonNetwork.JoinRoom</c> — and reads
    /// the same state the UI reads. A step that reimplemented the flow would pass while the real
    /// path was broken, which is the failure mode this harness exists to catch.</para>
    ///
    /// <para><b>Every line is prefixed and timestamped</b> so the two players' logs can be merged
    /// and read as one interleaved transcript afterwards.</para>
    ///
    /// <para>Command line:
    /// <c>-autotest host|client [-testroom NAME] [-testnick NAME] [-testtimeout SECONDS]</c></para>
    /// </remarks>
    public sealed class AutoTestDirector : MonoBehaviour
    {
        public const string Prefix = "[AUTOTEST]";

        private const string RoleArg = "-autotest";
        private const string RoomArg = "-testroom";
        private const string NickArg = "-testnick";
        private const string TimeoutArg = "-testtimeout";
        private const string FishHatArg = "-testfishhat";
        private const string FishermanHatArg = "-testfishermanhat";
        private const string HoldArg = "-testhold";
        private const string CatchGoldArg = "-testcatchgold";
        private const string ModeArg = "-testmode";
        private const string SettingsArg = "-testsettings";
        private const string SpeciesArg = "-testspecies";
        private const string EndRoundArg = "-testendround";
        private const string TieArg = "-testtie";
        private const string WatchArg = "-testwatch";

        private string role = "host";
        private string roomName = "AUTOTEST_ROOM";
        private string nickName = "AutoHost";
        private float stepTimeout = 45f;
        private string fishHat;
        private string fishermanHat;
        private bool hold;
        // Which side eats the golden fish and becomes the fisherman: "host", "client" or empty
        // (nobody; the run stays in the golden fish round, as it always did).
        private string goldCatcher;

        // Game-flow switches (all test-only; see ApplyHostMatchSetup / FlowWatch).
        private int gameMode = -1;          // -testmode 0|1|2: the lobby's game mode dropdown
        private string settingsSpec;        // -testsettings "hungerDepletionRate=25,troutSpeed=6"
        private int species = -1;           // -testspecies 0|1: bass / trout for this player
        private string endRoundMessage;     // -testendround "Fishes Win!": host ends the round
        private bool forceTie;              // -testtie: equal scores when the score screen shows
        private float watchSeconds;         // -testwatch N: follow the end-of-round flow for N s
        private int playersToWait = 2;      // -testplayers N: host starts once N players are in
        private string forcedScores;        // -testscores "AutoHost=10,AutoClient=10": set on the score screen
        private string tieCatcher;          // -testtiecatch NICK: that player eats the golden fish in the tiebreaker

        private float startTime;
        private int failures;
        private int checksRun;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap()
        {
            if (string.IsNullOrEmpty(ReadArg(RoleArg)))
            {
                return; // not a test run
            }

            var go = new GameObject("~AutoTestDirector");
            DontDestroyOnLoad(go);
            go.AddComponent<AutoTestDirector>();
        }

        /// <summary>
        /// Starts the harness inside the Editor, where there is no command line to read. The Editor
        /// side is the one with MCP attached, so this is what makes visual checks possible: it can
        /// be screenshotted and inspected while a built player holds the other seat.
        /// </summary>
        public static AutoTestDirector StartInEditor(string role, string room, string fishHat,
            string fishermanHat = null, bool hold = true, string goldCatcher = null)
        {
            var go = new GameObject("~AutoTestDirector");
            DontDestroyOnLoad(go);
            var d = go.AddComponent<AutoTestDirector>();
            d.configured = true;
            d.role = (role ?? "client").Trim().ToLowerInvariant();
            d.roomName = room;
            d.nickName = d.role == "host" ? "EditorHost" : "EditorClient";
            d.fishHat = fishHat;
            d.fishermanHat = fishermanHat;
            d.hold = hold;
            d.goldCatcher = (goldCatcher ?? string.Empty).Trim().ToLowerInvariant();
            d.ReadFlowArgs();
            d.stepTimeout = 90f;
            d.Begin();
            return d;
        }

        private bool configured;

        private void Awake()
        {
            // Awake runs inside AddComponent, i.e. before StartInEditor has set `configured`. Only
            // the command-line bootstrap may self-start; otherwise an Editor run would spawn a second,
            // stray director with default settings that clicks the same menus as the real one.
            if (configured || string.IsNullOrEmpty(ReadArg(RoleArg)))
            {
                return;
            }

            role = (ReadArg(RoleArg) ?? "host").Trim().ToLowerInvariant();
            roomName = ReadArg(RoomArg) ?? roomName;
            nickName = ReadArg(NickArg) ?? (role == "host" ? "AutoHost" : "AutoClient");
            if (float.TryParse(ReadArg(TimeoutArg), out float parsed) && parsed > 0f)
            {
                stepTimeout = parsed;
            }

            fishHat = ReadArg(FishHatArg);
            fishermanHat = ReadArg(FishermanHatArg);
            hold = ReadFlag(HoldArg);
            goldCatcher = (ReadArg(CatchGoldArg) ?? string.Empty).Trim().ToLowerInvariant();
            ReadFlowArgs();

            Begin();
        }

        private void ReadFlowArgs()
        {
            if (int.TryParse(ReadArg(ModeArg), out int mode)) gameMode = mode;
            settingsSpec = ReadArg(SettingsArg);
            if (int.TryParse(ReadArg(SpeciesArg), out int fish)) species = fish;
            endRoundMessage = ReadArg(EndRoundArg);
            forceTie = ReadFlag(TieArg);
            if (float.TryParse(ReadArg(WatchArg), out float watch)) watchSeconds = watch;
            if (int.TryParse(ReadArg("-testplayers"), out int players) && players > 1) playersToWait = players;
            forcedScores = ReadArg("-testscores");
            tieCatcher = ReadArg("-testtiecatch");
        }

        private void Begin()
        {
            startTime = Time.realtimeSinceStartup;
            Application.runInBackground = true;
            Mute();

            ApplySelection(Shop.CosmeticRuntimeApplier.SelectedFishHatPrefKey, fishHat, "fish hat");
            EquipFishermanHat(fishermanHat);
            if (species >= 0)
            {
                // Trout is normally earned; a test player starts with nothing unlocked.
                if (species == 1) PlayerPrefs.SetInt(Shop.LocalPlayManager.TroutUnlockedPrefKey, 1);
                // Saved AND runtime, exactly as the shop's species arrows do: the match re-reads the
                // saved choice, so setting only the runtime value spawned a trout that then turned
                // back into a bass (a combination no player can reach).
                PlayerPrefs.SetInt(Shop.LocalPlayManager.SelectedFishPrefKey, species);
                PlayerPrefs.SetString(Shop.LocalPlayManager.SelectedFishPrefabPrefKey,
                    Shop.LocalPlayManager.GetFishPrefabNameForSelection(species));
                Shop.LocalPlayManager.SetRuntimeSelectedFishIndex(species);
                PlayerPrefs.Save();
                Log("STEP", $"selected fish species {species} ({(species == 1 ? "trout" : "bass")})");
            }
            if (fishHat != null || fishermanHat != null)
            {
                PlayerPrefs.Save();
            }

            Log("INFO", $"role={role} room='{roomName}' nick='{nickName}' product='{Application.productName}' "
                + $"unity={Application.unityVersion} timeout={stepTimeout}s hold={hold} "
                + $"goldCatcher='{goldCatcher}' audio=muted");
            StartCoroutine(RunScenario());
        }

        /// <summary>
        /// Silences the run. Two players start on one desktop and both would otherwise fight over
        /// the audio device and make unattended runs unusable to sit next to.
        /// </summary>
        /// <remarks>
        /// <c>AudioListener.volume</c> is the global master, downstream of every AudioSource and
        /// mixer the game sets, so this cannot be undone by the game's own volume handling. Nothing
        /// in the project writes to it, but <see cref="Update"/> re-pins it anyway: a mute that
        /// silently lapses halfway through a run is worse than no mute at all.
        /// </remarks>
        private static void Mute()
        {
            AudioListener.volume = 0f;
            AudioListener.pause = true;
        }

        private void Update()
        {
            if (AudioListener.volume != 0f || !AudioListener.pause)
            {
                Mute();
            }

            // A Development build pops its console up on any error (Steam is not running on a test
            // machine), and it covers the lower part of every screenshot.
            if (Debug.developerConsoleVisible)
            {
                Debug.developerConsoleVisible = false;
            }
        }

        // ------------------------------------------------------------------ scenario

        private IEnumerator RunScenario()
        {
            yield return Step("reach Dash scene", () => SceneManager.GetActiveScene().name == "Dash");

            // Singletons, not FindAnyObjectByType: the Dash scene carries inactive copies of these
            // managers whose serialized fields are unassigned, and picking one of those makes the
            // harness report failures that the running game does not have.
            yield return Step("managers available",
                () => CoustomeRoomManager.Instance != null && CreateJoinManager.Instance != null);

            CoustomeRoomManager rooms = CoustomeRoomManager.Instance;
            CreateJoinManager menu = CreateJoinManager.Instance;
            if (rooms == null || menu == null)
            {
                Fail($"managers missing (rooms={rooms != null}, menu={menu != null})");
                yield return Finish();
                yield break;
            }

            SetNickName();
            VerifySelectionSurvived();
            ForcePhotonMode(menu);

            if (role == "host")
            {
                yield return HostFlow(rooms, menu);
            }
            else
            {
                yield return ClientFlow(rooms, menu);
            }

            yield return Finish();
        }

        /// <summary>
        /// Nothing connects to Photon on its own -- the game connects when the player presses a
        /// button, so the harness presses the same buttons in the same order.
        /// </summary>
        private IEnumerator HostFlow(CoustomeRoomManager rooms, CreateJoinManager menu)
        {
            Click(menu, "Create");
            yield return new WaitForSeconds(0.5f);

            if (!FillCreateRoomForm(rooms))
            {
                yield break;
            }

            // First Continue connects (the game shows a preloader); a second one creates the room
            // once the connection is up. This mirrors exactly what OnClickAction does.
            Click(menu, "Continue");
            yield return Step("Photon connected and in lobby",
                () => PhotonNetwork.IsConnectedAndReady && PhotonNetwork.InLobby);
            LogConnection();

            Click(menu, "Continue");

            yield return Step("host is in the room",
                () => PhotonNetwork.InRoom && PhotonNetwork.CurrentRoom.Name == roomName);
            Log("INFO", $"room='{PhotonNetwork.CurrentRoom.Name}' visible={PhotonNetwork.CurrentRoom.IsVisible} "
                + $"open={PhotonNetwork.CurrentRoom.IsOpen} max={PhotonNetwork.CurrentRoom.MaxPlayers}");

            yield return Step($"{playersToWait} players in room",
                () => PhotonNetwork.CurrentRoom != null && PhotonNetwork.CurrentRoom.PlayerCount >= playersToWait);

            ReportRoomMembers();

            // Broadcast the visibility mode the way the lobby dropdown does. Setting the GS flags on
            // the host alone is not enough: the fish-side cover is decided on each client from its
            // own flags, so without this every client would play the default mode.
            ApplyHostMatchSetup(menu);
            menu.SetVissiblity_Photon_RPC();
            Log("STEP", $"visibility broadcast: clear={GS.Instance.ClearWaters} murky={GS.Instance.MurkyWaters} "
                + $"deep={GS.Instance.DeepWaters} reflective={GS.Instance.ReflectiveWater}");
            yield return new WaitForSeconds(1f);

            // Only the master client can start, and customeStartGame closes the room to exactly the
            // players present before loading Play on everyone via PhotonNetwork.LoadLevel.
            yield return new WaitForSeconds(1f);
            Click(menu, "Start");
            yield return PlayPhase();
        }

        private IEnumerator ClientFlow(CoustomeRoomManager rooms, CreateJoinManager menu)
        {
            Click(menu, "Join");
            yield return new WaitForSeconds(0.5f);

            Click(menu, "JoinCustome"); // connects when offline
            yield return Step("Photon connected and in lobby",
                () => PhotonNetwork.IsConnectedAndReady && PhotonNetwork.InLobby);
            LogConnection();

            // The assertion the original room-list bug would have caught: the client has to actually
            // SEE the host's room in the list it builds from OnRoomListUpdate.
            yield return Step($"room '{roomName}' appears in the client's room list",
                () => rooms.aliveRooms != null && rooms.aliveRooms.ContainsKey(roomName));

            var visible = new List<string>();
            if (rooms.aliveRooms != null)
            {
                foreach (KeyValuePair<string, RoomInfo> kv in rooms.aliveRooms)
                {
                    visible.Add($"{kv.Key}({kv.Value.PlayerCount}/{kv.Value.MaxPlayers})");
                }
            }

            Log("INFO", $"client sees {visible.Count} room(s): {string.Join(", ", visible)}");

            // Join the way a player does: click the row in the room table. That row is what sets
            // CoustomeRoomManager.joinRoomName, so going straight to the join call would skip the
            // table entirely -- and the table is exactly where the "room does not show up" class of
            // bug lives.
            RoomRowPrefab row = FindRoomRow(roomName);
            if (row == null)
            {
                Fail($"no room row in the table for '{roomName}' even though the list contains it");
                yield break;
            }

            Log("STEP", $"selecting room row '{roomName}'");
            row.SelectRoom();
            yield return new WaitForSeconds(0.25f);

            if (rooms.joinRoomName == null || rooms.joinRoomName.text != roomName)
            {
                Fail($"selecting the row did not set joinRoomName "
                    + $"(got '{(rooms.joinRoomName == null ? "null" : rooms.joinRoomName.text)}')");
            }

            Click(menu, "JoinCustome");

            yield return Step("client is in the room",
                () => PhotonNetwork.InRoom && PhotonNetwork.CurrentRoom.Name == roomName);
            yield return Step("both players present",
                () => PhotonNetwork.CurrentRoom != null && PhotonNetwork.CurrentRoom.PlayerCount >= 2);

            ReportRoomMembers();
            yield return PlayPhase();
        }

        /// <summary>
        /// Both sides run this once the match starts. The cosmetic report is the payload: a hat that
        /// renders for one player and not the other shows up as a difference between the two sides'
        /// COSMETIC lines for the same owner.
        /// </summary>
        private IEnumerator PlayPhase()
        {
            yield return Step("Play scene loaded", () => SceneManager.GetActiveScene().name == "Play");

            // Players, fish and cosmetics are spawned across several frames after the load, and
            // remote cosmetics additionally wait on a network round trip.
            yield return new WaitForSeconds(6f);

            ReportPlayers();
            ReportCosmetics();
            yield return Shot("play");

            yield return new WaitForSeconds(4f);
            Log("STEP", "second cosmetic sample (catches cosmetics applied late)");
            ReportCosmetics();
            yield return Shot("play-late");

            ReportSpeed();

            if (!string.IsNullOrEmpty(forcedScores))
            {
                // Before the round ends (pair with -testendround and a message that gives no
                // bonuses), so the score screen animates to exactly these scores on every side.
                foreach (string pair in forcedScores.Split(','))
                {
                    string[] kv = pair.Split('=');
                    if (kv.Length == 2 && int.TryParse(kv[1], out int v)) GS.Instance.playerScores[kv[0].Trim()] = v;
                }

                Log("STEP", $"scores set for the test: {forcedScores}");
            }

            if (!string.IsNullOrEmpty(goldCatcher))
            {
                yield return FishermanPhase();
            }

            if (!string.IsNullOrEmpty(endRoundMessage) && role == "host")
            {
                yield return new WaitForSeconds(1f);
                Log("STEP", $"host ends the round: TriggerRoundEnd(\"{endRoundMessage}\")");
                GameManager.Instance.TriggerRoundEnd(endRoundMessage);
            }

            if (watchSeconds > 0f)
            {
                yield return FlowWatch(watchSeconds);
            }
        }

        // ------------------------------------------------------------------ game-flow switches

        /// <summary>
        /// Host only, in the lobby before Start: the game mode and Debug Mode settings, set and
        /// broadcast through the same calls the lobby dropdown and the score page make.
        /// </summary>
        private void ApplyHostMatchSetup(CreateJoinManager menu)
        {
            if (gameMode >= 0)
            {
                GS.Instance.currentGameMode = gameMode;
                menu.CallGameMode_Photon_RPC();
                Log("STEP", $"game mode set to {gameMode} and broadcast");
            }

            if (string.IsNullOrEmpty(settingsSpec))
            {
                return;
            }

            Data.ScoreSystemSettings settings = GS.Instance.scoreSystemSettings;
            foreach (string pair in settingsSpec.Split(','))
            {
                string[] kv = pair.Split('=');
                if (kv.Length != 2) continue;
                FieldInfo field = typeof(Data.ScoreSystemSettings).GetField(kv[0].Trim());
                if (field == null)
                {
                    Fail($"unknown score setting '{kv[0]}'");
                    continue;
                }

                field.SetValue(settings, kv[1].Trim());
            }

            GS.Instance.BroadcastScoreSystemSettingsIfHost();
            Log("STEP", $"Debug Mode settings set and broadcast: {settingsSpec}");
        }

        /// <summary>This player's fish: species and the speed it actually moves at.</summary>
        private void ReportSpeed()
        {
            FishController fish = GameManager.Instance != null ? GameManager.Instance.myFish : null;
            if (fish == null)
            {
                Log("INFO", "no local fish to report speed for");
                return;
            }

            bool isTrout = Shop.CosmeticRuntimeApplier.IsTroutFish(fish.gameObject);
            if (species >= 0 && isTrout != (species == 1))
            {
                Fail($"chose {(species == 1 ? "trout" : "bass")} but this player's fish is a {(isTrout ? "trout" : "bass")}");
            }

            // Every fish this side can see, so the other player's species shows up too.
            foreach (FishController other in GameManager.Instance.allFishes)
            {
                if (other == null) continue;
                Log("SPECIES", $"{other.name} {(other == fish ? "MINE" : "remote")}: "
                    + $"{(Shop.CosmeticRuntimeApplier.IsTroutFish(other.gameObject) ? "trout" : "bass")} "
                    + $"sprite={(other.GetComponent<SpriteRenderer>().sprite != null ? other.GetComponent<SpriteRenderer>().sprite.name : "-")}");
            }

            Data.ScoreSystemSettings settings = GS.Instance.scoreSystemSettings;
            Log("SPEED", $"species={(Shop.CosmeticRuntimeApplier.IsTroutFish(fish.gameObject) ? "trout" : "bass")} "
                + $"speed={fish.speed} (settings here: bass={settings?.bassSpeed} trout={settings?.troutSpeed} "
                + $"hungerWormRate={settings?.hungerWormRateAmount} depletion={settings?.hungerDepletionRate})");
        }

        /// <summary>
        /// Follows the end of a round: logs and screenshots every change of what is on screen
        /// (game over panel, score screen, winner screen, tiebreaker, scene, round number).
        /// </summary>
        private IEnumerator FlowWatch(float seconds)
        {
            Log("STEP", $"watching the end-of-round flow for {seconds}s");
            float end = Time.realtimeSinceStartup + seconds;
            string last = null;
            bool tieApplied = false;
            bool tieCatchStarted = false;
            bool playAgainPressed = false;
            int shot = 0;
            while (Time.realtimeSinceStartup < end)
            {
                string state = DescribeFlowState(out bool scoreShowing);
                if (!string.IsNullOrEmpty(tieCatcher) && !tieCatchStarted
                    && GameManager.Instance != null && GameManager.Instance.IsTiebreakerScene && GameManager.Instance.myFish != null
                    && PhotonNetwork.LocalPlayer.NickName == tieCatcher)
                {
                    tieCatchStarted = true;
                    Log("STEP", "tiebreaker: this player goes for the golden fish");
                    StartCoroutine(DevShortcuts.CatchGoldenFish(30f, m => Log("INFO", m)));
                }

                if (ReadFlag("-testplayagain") && role == "host" && !playAgainPressed && ScoreManager.Instance != null
                    && ScoreManager.Instance.winnerScreen != null && ScoreManager.Instance.winnerScreen.activeInHierarchy)
                {
                    playAgainPressed = true;
                    yield return new WaitForSecondsRealtime(2f);
                    Log("STEP", "host presses Play Again on the winner screen");
                    ScoreManager.Instance.OnPlayAgainClicked();
                }

                if (forceTie && scoreShowing && !tieApplied && GS.Instance.playerScores.Count > 1)
                {
                    // Test-only: make the top score shared, the way two players drawing would.
                    var names = new List<string>(GS.Instance.playerScores.Keys);
                    int top = 0;
                    foreach (int v in GS.Instance.playerScores.Values) top = Mathf.Max(top, v);
                    foreach (string n in names) GS.Instance.playerScores[n] = top;
                    tieApplied = true;
                    Log("STEP", $"forced a tie: every player on {top}");
                }

                if (state != last)
                {
                    last = state;
                    Log("FLOW", state);
                    yield return Shot($"flow{++shot:00}");
                }

                yield return new WaitForSecondsRealtime(0.25f);
            }
        }

        private string DescribeFlowState(out bool scoreShowing)
        {
            scoreShowing = false;
            var sb = new StringBuilder();
            sb.Append($"scene={SceneManager.GetActiveScene().name} mode={GS.Instance.currentGameMode} round={GS.Instance.currentRound}");
            GameManager gm = GameManager.Instance;
            if (gm != null && gm.gameOverPanel != null && gm.gameOverPanel.activeInHierarchy)
            {
                sb.Append($" GAMEOVER('{(gm.gameOverText != null ? gm.gameOverText.text : "")}'");
                if (UI.GameOver.Instance != null)
                {
                    sb.Append($" playAgain={UI.GameOver.Instance.playAgainBtn.gameObject.activeInHierarchy}"
                        + $" lobby={UI.GameOver.Instance.lobbyButton.gameObject.activeInHierarchy}");
                }

                sb.Append(")");
            }

            if (ScoreManager.Instance != null)
            {
                GameObject score = GetPrivateField<GameObject>(ScoreManager.Instance, "scoreScreen");
                GameObject winner = GetPrivateField<GameObject>(ScoreManager.Instance, "winnerScreen");
                if (score != null && score.activeInHierarchy) { sb.Append(" SCORESCREEN"); scoreShowing = true; }
                if (winner != null && winner.activeInHierarchy) sb.Append(" WINNERSCREEN");
            }

            if (GameObject.Find("TiePreloderUI(Clone)") != null) sb.Append(" TIESCENE");
            if (GS.Instance.isTiebreakerRound)
            {
                sb.Append($" TIEBREAKER-ROUND[{string.Join("|", GS.Instance.tiebreakerPlayers)}]"
                    + $" {(GameManager.IsTiebreakerSpectator() ? "spectator" : "playing")}");
            }

            if (gm != null)
            {
                int fishCount = 0;
                foreach (FishController f in gm.allFishes) if (f != null) fishCount++;
                sb.Append($" fish={fishCount}");
                if (gm.messageText != null && !string.IsNullOrWhiteSpace(gm.messageText.text)) sb.Append($" msg='{gm.messageText.text}'");
            }

            if (scoreShowing && GS.Instance.chestHeights.Count > 0)
            {
                sb.Append(" chests=");
                foreach (var kv in GS.Instance.chestHeights) sb.Append($"{kv.Key}:{kv.Value:0.00} ");
            }
            sb.Append(" scores=");
            foreach (var kv in GS.Instance.playerScores) sb.Append($"{kv.Key}:{kv.Value} ");
            return sb.ToString().TrimEnd();
        }

        /// <summary>
        /// Skips the golden fish chase: the chosen side's fish is moved onto the golden fish, so
        /// the game's own catch makes it the fisherman. Both sides then report what the fisherman
        /// looks like from where they sit.
        /// </summary>
        private IEnumerator FishermanPhase()
        {
            if (goldCatcher == role)
            {
                Log("STEP", "this side eats the golden fish (dev shortcut, same as F9)");
                yield return DevShortcuts.CatchGoldenFish(stepTimeout, message => Log("INFO", message));
            }
            else
            {
                Log("STEP", $"waiting for the {goldCatcher} to eat the golden fish");
            }

            yield return Step("fisherman spawned", () => FishermanController.Instance != null);

            // The fisherman's cosmetics arrive with its spawn data, then the rig settles.
            yield return new WaitForSeconds(4f);
            FishermanController fisherman = FishermanController.Instance;
            if (fisherman != null)
            {
                PhotonView view = fisherman.GetComponent<PhotonView>();
                Log("FISHERMAN", $"object='{fisherman.name}' "
                    + $"{(view != null && view.IsMine ? "MINE" : $"remote(actor {view?.OwnerActorNr})")} "
                    + $"pos={fisherman.transform.position}");
                foreach (SpriteRenderer sr in fisherman.GetComponentsInChildren<SpriteRenderer>(true))
                {
                    string n = sr.gameObject.name.ToLowerInvariant();
                    if (n.Contains("hat") || n.Contains("hair") || n.Contains("cosmetic"))
                    {
                        Log("FISHERMAN", $"node='{sr.gameObject.name}' sprite='{(sr.sprite == null ? "NULL" : sr.sprite.name)}' "
                            + $"enabled={sr.enabled} active={sr.gameObject.activeInHierarchy} order={sr.sortingOrder} "
                            + $"pos={sr.transform.position}");
                    }
                }
            }

            // The catcher knows which hat it chose, so it can check the hat is actually drawn
            // (a sprite on FM_Hat, renderer on), not just that the selection was stored.
            if (goldCatcher == role && !string.IsNullOrEmpty(fishermanHat) && fisherman != null)
            {
                SpriteRenderer hat = null;
                foreach (SpriteRenderer sr in fisherman.GetComponentsInChildren<SpriteRenderer>(true))
                {
                    if (sr.gameObject.name == "FM_Hat") hat = sr;
                }

                if (hat == null || hat.sprite == null || !hat.enabled || !hat.gameObject.activeInHierarchy)
                {
                    Fail($"fisherman hat '{fishermanHat}' chosen but FM_Hat draws nothing "
                        + $"(sprite={(hat == null || hat.sprite == null ? "NULL" : hat.sprite.name)}, enabled={hat != null && hat.enabled})");
                }
                else
                {
                    Log("OK", $"fisherman wears '{hat.sprite.name}'");
                }
            }

            ReportCosmetics();
            yield return Shot("fisherman");
        }

        /// <summary>Every networked player object this side can see, and who owns it.</summary>
        private void ReportPlayers()
        {
            int count = 0;
            foreach (PhotonView view in FindObjectsByType<PhotonView>(
                FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (view == null)
                {
                    continue;
                }

                count++;
                Log("PLAYER", $"view={view.ViewID} owner={view.OwnerActorNr} "
                    + $"{(view.IsMine ? "MINE" : "remote")} object='{view.gameObject.name}' "
                    + $"active={view.gameObject.activeInHierarchy}");
            }

            Log("INFO", $"networked objects visible from this side: {count}");
        }

        /// <summary>The room table row whose label matches, or null when the table has no such row.</summary>
        private static RoomRowPrefab FindRoomRow(string wanted)
        {
            foreach (RoomRowPrefab row in FindObjectsByType<RoomRowPrefab>(
                FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (row != null && row.roomName != null && row.roomName.text == wanted)
                {
                    return row;
                }
            }

            return null;
        }

        private void Click(CreateJoinManager menu, string action)
        {
            Log("STEP", $"OnClickAction(\"{action}\")");
            try
            {
                menu.OnClickAction(action);
            }
            catch (Exception e)
            {
                Fail($"OnClickAction(\"{action}\") threw {e.GetType().Name}: {e.Message}");
            }
        }

        /// <summary>
        /// The Create/Join handlers read the LAN toggle and route to Mirror when it is on. This
        /// harness tests the Photon path, so the toggle is forced off before any of them run.
        /// </summary>
        private void ForcePhotonMode(CreateJoinManager menu)
        {
            Toggle lan = GetPrivateField<Toggle>(menu, "LAN") ?? GetPublicField<Toggle>(menu, "LAN");
            if (lan != null)
            {
                lan.isOn = false;
            }

            if (GS.Instance != null)
            {
                GS.Instance.isLan = false;
            }

            Log("STEP", $"forced Photon mode (LAN toggle {(lan == null ? "not found" : "set false")})");
        }

        private void LogConnection()
        {
            Log("INFO", $"region='{PhotonNetwork.CloudRegion}' appVersion='{PhotonNetwork.AppVersion}' "
                + $"server={PhotonNetwork.Server} nick='{PhotonNetwork.NickName}'");
        }

        /// <summary>
        /// Has this player render itself to a PNG.
        /// </summary>
        /// <remarks>
        /// Capturing a built player's window from the desktop does not work: Windows refuses
        /// SetForegroundWindow to a background process, so the grab returns whatever was actually on
        /// screen (usually the wallpaper), and DPI scaling resizes it. Unity's own capture renders
        /// the real backbuffer regardless of focus, occlusion or scaling -- so each side produces its
        /// own screenshot and both can be compared honestly.
        /// </remarks>
        private IEnumerator Shot(string label)
        {
            string dir = System.IO.Path.Combine(
                System.IO.Directory.GetCurrentDirectory(), "TestBuilds", "Logs", "shots");
            try
            {
                System.IO.Directory.CreateDirectory(dir);
            }
            catch (Exception e)
            {
                Log("INFO", $"could not create shot directory: {e.Message}");
                yield break;
            }

            string file = System.IO.Path.Combine(dir, $"{role}-{label}.png");
            if (System.IO.File.Exists(file))
            {
                try { System.IO.File.Delete(file); } catch { }
            }

            ScreenCapture.CaptureScreenshot(file);

            // CaptureScreenshot completes at end of frame and writes asynchronously.
            for (int i = 0; i < 120 && !System.IO.File.Exists(file); i++)
            {
                yield return new WaitForEndOfFrame();
            }

            Log("SHOT", System.IO.File.Exists(file)
                ? $"{label} -> {file}"
                : $"{label} FAILED to write {file}");
        }

        // ------------------------------------------------------------------ observations

        private void ReportRoomMembers()
        {
            if (!PhotonNetwork.InRoom)
            {
                Fail("ReportRoomMembers called while not in a room");
                return;
            }

            var sb = new StringBuilder();
            foreach (Player p in PhotonNetwork.PlayerList)
            {
                sb.Append($"[{p.ActorNumber}] '{p.NickName}'{(p.IsLocal ? " (me)" : string.Empty)}"
                    + $"{(p.IsMasterClient ? " (master)" : string.Empty)} ");
            }

            Log("INFO", $"room members ({PhotonNetwork.CurrentRoom.PlayerCount}): {sb}");
        }

        /// <summary>
        /// Records every cosmetic this side can see, tagged by whether it belongs to the local
        /// player. "The hat shows for everyone except its owner" is only visible by comparing these
        /// two logs, so this deliberately records the owner rather than just the sprite.
        /// </summary>
        private void ReportCosmetics()
        {
            int found = 0;
            foreach (SpriteRenderer sr in FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (sr == null || !sr.gameObject.name.Contains("Cosmetic"))
                {
                    continue;
                }

                found++;
                Transform owner = sr.transform.root;
                PhotonView view = owner.GetComponentInChildren<PhotonView>();
                string ownership = view == null
                    ? "no PhotonView"
                    : (view.IsMine ? "MINE" : $"remote(actor {view.OwnerActorNr})");

                Log("COSMETIC", $"{ownership} owner='{owner.name}' node='{sr.gameObject.name}' "
                    + $"sprite='{(sr.sprite == null ? "NULL" : sr.sprite.name)}' "
                    + $"enabled={sr.enabled} activeInHierarchy={sr.gameObject.activeInHierarchy} "
                    + $"order={sr.sortingOrder} scale={sr.transform.lossyScale.x:0.###}");
            }

            Log("INFO", $"cosmetic nodes visible from this side: {found}");
        }

        // ------------------------------------------------------------------ plumbing

        private void ApplySelection(string prefKey, string spriteName, string label)
        {
            if (string.IsNullOrEmpty(spriteName))
            {
                return;
            }

            PlayerPrefs.SetString(prefKey, spriteName);
            Log("STEP", $"equipped {label} '{spriteName}' (PlayerPrefs['{prefKey}'])");
        }

        /// <summary>
        /// Equips a fisherman hat through the same call the shop makes, not by writing its
        /// PlayerPrefs key.
        /// </summary>
        /// <remarks>
        /// The shop treats hat and hair as one slot: choosing a hat clears the hair. Writing only
        /// the hat key left whatever hair an earlier session had saved, a combination no player can
        /// reach, and the game then (correctly, for that state) drew the hair and no hat.
        /// </remarks>
        private void EquipFishermanHat(string spriteName)
        {
            if (string.IsNullOrEmpty(spriteName))
            {
                return;
            }

            Sprite sprite = Shop.CosmeticRuntimeApplier.GetSpriteByName(spriteName);
            if (sprite == null)
            {
                Fail($"fisherman hat '{spriteName}' is not a known sprite");
                return;
            }

            Shop.CosmeticRuntimeApplier.SelectFishermanHat(sprite);
            Log("STEP", $"equipped fisherman hat '{sprite.name}' via SelectFishermanHat (clears hair, as the shop does)");
        }

        /// <summary>
        /// Reports what the game kept of the requested selection. The loader deletes a key whose
        /// sprite it cannot resolve, so a name that looks fine on the command line can silently
        /// become "nothing equipped" -- that has to be visible, not inferred from an empty report.
        /// </summary>
        private void VerifySelectionSurvived()
        {
            if (!string.IsNullOrEmpty(fishHat))
            {
                string kept = Shop.CosmeticRuntimeApplier.GetSelectedFishHatName();
                if (string.IsNullOrEmpty(kept))
                {
                    Fail($"fish hat '{fishHat}' did not resolve to a sprite - the game dropped the selection");
                }
                else
                {
                    Log("INFO", $"fish hat selection kept: '{kept}'");
                }
            }

            if (!string.IsNullOrEmpty(fishermanHat))
            {
                string kept = Shop.CosmeticRuntimeApplier.GetSelectedFishermanHatName();
                if (string.IsNullOrEmpty(kept))
                {
                    Fail($"fisherman hat '{fishermanHat}' did not resolve to a sprite - the game dropped the selection");
                }
                else
                {
                    Log("INFO", $"fisherman hat selection kept: '{kept}'");
                }
            }
        }

        private void SetNickName()
        {
            if (GS.Instance != null)
            {
                GS.Instance.nickName = nickName;
            }

            PhotonNetwork.NickName = nickName;
            Log("STEP", $"nickname set to '{nickName}'");
        }

        /// <summary>
        /// Fills the create-room InputFields the same way a player typing into them would.
        /// </summary>
        /// <remarks>
        /// The fields are <c>[SerializeField] private</c>, so this reaches them by reflection. That
        /// is deliberate: the alternative is widening the game's API purely for a test, and a test
        /// should not change the shape of the thing it measures.
        /// </remarks>
        private bool FillCreateRoomForm(CoustomeRoomManager rooms)
        {
            InputField name = GetPrivateField<InputField>(rooms, "createRoomName");
            InputField password = GetPrivateField<InputField>(rooms, "roomPasswordInput");
            Text nameError = GetPrivateField<Text>(rooms, "createRoomNameError");
            Text passwordError = GetPrivateField<Text>(rooms, "roomPasswordInputError");

            if (name == null)
            {
                Fail("create-room name InputField not found - cannot drive room creation");
                return false;
            }

            name.text = roomName;
            // InputFields carry a characterLimit. Silently keeping a truncated name would have the
            // host create "AUTOTEST_4" while the client hunts for "AUTOTEST_4679" forever, so this
            // reports the truncation and then works with the name that actually exists.
            if (name.text != roomName)
            {
                Fail($"room name truncated by the InputField: asked for '{roomName}', "
                    + $"field kept '{name.text}' (characterLimit={name.characterLimit}). "
                    + "Use a room name within that limit.");
                roomName = name.text;
            }
            // No password, so the client's join path never raises the password popup. The field is
            // optional: some scenes leave it unassigned and the game copes.
            if (password != null) password.text = string.Empty;
            else Log("INFO", "roomPasswordInput unassigned on this manager; leaving password empty");
            if (nameError != null) nameError.text = string.Empty;
            if (passwordError != null) passwordError.text = string.Empty;
            if (rooms.maxPlayers <= 0) rooms.maxPlayers = 4;

            Log("STEP", $"create-room form filled: name='{name.text}' maxPlayers={rooms.maxPlayers}");
            return true;
        }

        private static T GetPrivateField<T>(object target, string field) where T : class
        {
            FieldInfo info = target.GetType().GetField(field,
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            return info?.GetValue(target) as T;
        }

        private static T GetPublicField<T>(object target, string field) where T : class
        {
            FieldInfo info = target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.Public);
            return info?.GetValue(target) as T;
        }

        private IEnumerator Step(string description, Func<bool> condition)
        {
            checksRun++;
            float deadline = Time.realtimeSinceStartup + stepTimeout;
            Log("STEP", description);

            while (Time.realtimeSinceStartup < deadline)
            {
                bool ok = false;
                try
                {
                    ok = condition();
                }
                catch (Exception e)
                {
                    Log("INFO", $"condition threw (still waiting): {e.GetType().Name}: {e.Message}");
                }

                if (ok)
                {
                    Log("OK", description);
                    yield break;
                }

                yield return new WaitForSeconds(0.25f);
            }

            Fail($"TIMEOUT after {stepTimeout}s waiting for: {description}");
        }

        private IEnumerator Finish()
        {
            Log(failures == 0 ? "RESULT-PASS" : "RESULT-FAIL",
                $"role={role} checks={checksRun} failures={failures}");
            yield return new WaitForSeconds(1f);

            if (hold)
            {
                // Stay in the match. The point of holding is to be looked at -- screenshotted from
                // the Editor, or left on screen while the other side is inspected. Keep refreshing a
                // screenshot so that whatever gets triggered from the other side is visible here
                // within a few seconds, without needing to talk to this process.
                Log("INFO", "holding in match (not quitting); refreshing hold screenshot every 8s");
                while (true)
                {
                    yield return new WaitForSeconds(8f);
                    ReportCosmetics();
                    yield return Shot("hold");
                }
            }

            Log("INFO", "quitting");
            Application.Quit(failures == 0 ? 0 : 1);
        }

        private void Fail(string message)
        {
            failures++;
            Log("FAIL", message);
        }

        private void Log(string kind, string message)
        {
            Debug.Log($"{Prefix} {role} t={Time.realtimeSinceStartup - startTime:0.00} {kind} {message}");
        }

        private static bool ReadFlag(string key)
        {
            foreach (string a in AllArgs())
            {
                if (string.Equals(a, key, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Extra "-flag value" pairs for an Editor run, where there is no command line.</summary>
        public static string[] EditorArgs = new string[0];

        private static string[] AllArgs()
        {
            string[] cmd = Environment.GetCommandLineArgs();
            if (EditorArgs == null || EditorArgs.Length == 0) return cmd;
            string[] all = new string[cmd.Length + EditorArgs.Length];
            cmd.CopyTo(all, 0);
            EditorArgs.CopyTo(all, cmd.Length);
            return all;
        }

        private static string ReadArg(string key)
        {
            string[] args = AllArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], key, StringComparison.OrdinalIgnoreCase))
                {
                    return args[i + 1];
                }
            }

            return null;
        }
    }
}
