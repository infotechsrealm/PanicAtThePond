using Photon.Pun;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

using PanicAtThePond.Controllers;
using PanicAtThePond.Gameplay;
using PanicAtThePond.UI;
using PanicAtThePond.Shop;
using PanicAtThePond.Data;
using PanicAtThePond.Utilities;

namespace PanicAtThePond.Managers
{
public class MiniGameManager : MonoBehaviourPunCallbacks
{
    public static MiniGameManager Instance;

    public Text miniGameText;      // UI text to show sequence
    public Text timerText;         // UI text to show countdown
    [SerializeField] private GameObject miniGamePanel;

    private string currentSequence;
    private int progress;
    internal bool active = false;

    private float timeLimit = 3f;
    /// <summary>Time the current (or last) escape minigame was given.</summary>
    public float TimeLimit => timeLimit;
    private float timeRemaining;


    void Awake()
    {
        Instance = this;

        timeRemaining = Random.Range(0.5f, 1.5f);
    }

    public void StartMiniGame() => StartMiniGame(-1f);

    /// <summary>
    /// Starts the escape minigame. A snagged fish passes Debug Mode's "Snagging Escape Timer";
    /// a fish that bit uses the normal fish timer (pass a negative value).
    /// </summary>
    public void StartMiniGame(float overrideSeconds)
    {
        if (active)
        {
            return; // already running: a second start would restart the timer (seen as a double minigame)
        }

        HungerSystem.Instance.canDecrease = false;
        if (FishermanController.Instance != null) FishermanController.Instance.isCasting = false;
        // This player's own fish. FishController.Instance is whichever fish was created first, which
        // on a client was often somebody else's.
        if (GameManager.Instance.myFish != null) GameManager.Instance.myFish.canMove = false;

        active = true;
        progress = 0;
        timeLimit = GS.Instance != null && GS.Instance.scoreSystemSettings != null
            ? GS.Instance.scoreSystemSettings.GetFishTimerSeconds()
            : ScoreSystemSettings.DefaultFishTimerSeconds;
        if (overrideSeconds > 0f)
        {
            timeLimit = overrideSeconds;
        }

        currentSequence = LetterBlacklist.RandomSequence(3);

        // show UI
        miniGamePanel.transform.localScale = Vector3.one;
        UpdateMiniGameText();

        // timer
        timeRemaining = timeLimit;
        StartCoroutine(UpdateTimer());
    }

 

    void Update()
    {
        if (!active) return;

        if (Keyboard.current.anyKey.wasPressedThisFrame)
        {
            var expectedKey = currentSequence[progress].ToString().ToLower();

            // convert the expected character to a Key enum
            Key key = (Key)System.Enum.Parse(typeof(Key), expectedKey.ToUpper());

            if (Keyboard.current[key].wasPressedThisFrame)
            {
                progress++;
                UpdateMiniGameText(); // refresh UI colors

                if (progress >= currentSequence.Length)
                {
                    Success();
                }
            }
            else
            {
                Fail();
            }
        }
    }


    void UpdateMiniGameText()
    {
        string display = "";
        for (int i = 0; i < currentSequence.Length; i++)
        {
            if (i < progress)
                display += $"<color=green>{currentSequence[i]}</color> ";
            else
                display += $"{currentSequence[i]} ";
        }
        miniGameText.text = "Press: " + display;
    }

    IEnumerator UpdateTimer()
    {
        while (active && timeRemaining > 0)
        {
            if (timerText != null)
                timerText.text = "Time: " + (timeLimit < 10f && timeLimit % 1f != 0f ? timeRemaining.ToString("0.0") : Mathf.Ceil(timeRemaining).ToString());

            timeRemaining -= Time.deltaTime;
            yield return null;
        }

        if (active)
            Fail();
    }

    /// <summary>Closes the escape keys without a result (the hook is gone).</summary>
    public void Cancel()
    {
        if (!active) return;
        active = false;
        miniGamePanel.transform.localScale = Vector3.zero;
        if (timerText != null) timerText.text = "";
    }

    void Success()
    {
        Debug.Log("Mini-game Success! Fish escaped with worm!");

        HungerSystem.Instance.canDecrease = GameManager.Instance.myFish.canMove = true;
        HungerSystem.Instance.AddHunger(HungerSystem.HookWormAmount);
        GameManager.Instance.myFish.animator.SetBool("isFight", false);
        active = false;
        miniGamePanel.transform.localScale = Vector3.zero;
        if (GameManager.Instance.myFish != null)
        {
            GameManager.Instance.myFish.catchadeFish = false;
            GameManager.Instance.myFish.OnFightEnded();
        }
        if(GS.Instance.isLan)
        {
            GameManager.Instance.myFish.fishController_Mirror.ReturnRoadOfHook();
        }
        else
        {
            GameManager.Instance.myFish.SendHookBack();
        }
        if (timerText != null) timerText.text = "";
    }

    void Fail()
    {
        Debug.Log("Mini-game Failed! Fisherman caught the fish!");

        active = false;
        miniGamePanel.transform.localScale = Vector3.zero;


        if (!PhotonNetwork.IsMasterClient || GS.Instance.isLan)
        {
            MashPhaseManager.Instance.StartMashPhase();
        }



        if (timerText != null) timerText.text = "";
    }
}

}