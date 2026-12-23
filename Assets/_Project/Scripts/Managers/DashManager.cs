using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;

using PanicAtThePond.Controllers;
using PanicAtThePond.Gameplay;
using PanicAtThePond.UI;
using PanicAtThePond.Shop;
using PanicAtThePond.Data;
using PanicAtThePond.Utilities;

namespace PanicAtThePond.Managers
{
public class DashManager : MonoBehaviour
{
    public GameObject createAndJoinButtons,settingUI, quitUI,craditsUI,localPlayerUI,prefabPanret,hintsUI;

    [SerializeField] private Button createAndJoinButtonsBackButton;

    [SerializeField] private TextMeshProUGUI CoinText;

    public static DashManager Instance;

    private void Awake()
    {
        Instance = this;
        LegacyTextSharpener.EnsureSceneTextIsSharp();
    }

    private void Start()
    {
        LegacyTextSharpener.EnsureSceneTextIsSharp();
        GS.Instance.SetMusicVolume();
        GS.Instance.BGMusic.Play();
        if (settingUI != null)
        {
            settingUI.SetActive(false);
        }

        StartCoroutine(FetchCoinsWhenReady());

        ShowPendingMessage();
    }

    /// <summary>Shows the message left for the main menu, if there is one and the menu is up.</summary>
    public static void ShowPendingMessage()
    {
        if (Instance == null || GS.Instance == null || !GS.Instance.hostLeftMessagePending) return;
        GS.Instance.hostLeftMessagePending = false;
        ShowMessage(GS.Instance.hostLeftMessage);
        GS.Instance.hostLeftMessage = "The host left the game.";
    }

    /// <summary>A short message over the menu that fades out by itself.</summary>
    public static void ShowMessage(string message)
    {
        if (Instance != null && Instance.isActiveAndEnabled) Instance.StartCoroutine(Instance.ShowNotice(message));
    }

    /// <summary>A short message across the middle of the main menu that fades out by itself.</summary>
    private GameObject notice;

    private IEnumerator ShowNotice(string message)
    {
        Canvas canvas = CoinText != null ? CoinText.GetComponentInParent<Canvas>() : FindAnyObjectByType<Canvas>();
        if (canvas == null)
        {
            yield break;
        }

        if (notice != null) Destroy(notice); // the newest message replaces the one before it
        GameObject go = new GameObject("Notice", typeof(RectTransform), typeof(CanvasGroup));
        notice = go;
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(canvas.rootCanvas.transform, false);
        rect.anchorMin = new Vector2(0.2f, 0.45f);
        rect.anchorMax = new Vector2(0.8f, 0.58f);
        rect.offsetMin = rect.offsetMax = Vector2.zero;

        UnityEngine.UI.Image backing = go.AddComponent<UnityEngine.UI.Image>();
        backing.color = new Color(0f, 0f, 0f, 0.65f);
        backing.raycastTarget = false;

        GameObject label = new GameObject("Text", typeof(RectTransform));
        RectTransform labelRect = (RectTransform)label.transform;
        labelRect.SetParent(rect, false);
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = labelRect.offsetMax = Vector2.zero;
        TMPro.TextMeshProUGUI text = label.AddComponent<TMPro.TextMeshProUGUI>();
        PanicAtThePond.UI.GameFonts.Apply(text);
        text.text = message;
        text.fontSize = 64f;
        text.alignment = TMPro.TextAlignmentOptions.Center;
        text.color = Color.white;
        text.raycastTarget = false;

        CanvasGroup group = go.GetComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        yield return new WaitForSeconds(3.5f);
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime)
        {
            if (go == null) yield break;
            group.alpha = 1f - t;
            yield return null;
        }
        Destroy(go);
    }

    private IEnumerator FetchCoinsWhenReady()
    {
        if (PlayFabManager.Instance != null && CoinText != null)
        {
            // Wait until PlayFab is fully logged in
            while (!PlayFabManager.Instance.IsLoggedIn)
            {
                yield return null; // wait to next frame
            }

            RefreshCoins();
        }
    }

    /// <summary>Reads the Worm Bank again and shows it.</summary>
    public void RefreshCoins()
    {
        if (PlayFabManager.Instance == null || CoinText == null) return;
        PlayFabManager.Instance.GetCurrency(amount =>
        {
            if (CoinText != null) CoinText.text = amount.ToString();
        });
    }
    public void OnClickAction(string action)
    {
        switch (action)
        {   
            case "Play":
                {
                    BackManager.instance.RegisterScreen(createAndJoinButtonsBackButton);
                    createAndJoinButtons.SetActive(true);
                    LegacyTextSharpener.EnsureSceneTextIsSharp();
                    break;
                }

            case "LocalPlay":
                {
                    localPlayerUI.SetActive(true);
                    LegacyTextSharpener.EnsureSceneTextIsSharp();
                    break;
                }

            case "Settings":
                {
                    OpenSettings();
                    break;
                }

            case "Credits":
                {
                    craditsUI.SetActive(true);
                    LegacyTextSharpener.EnsureSceneTextIsSharp();
                    break;
                }

            case "Quit":
                {
                    quitUI.SetActive(true);
                    LegacyTextSharpener.EnsureSceneTextIsSharp();
                    break;
                }  
                
            case "hints":
                {
                    hintsUI.SetActive(true);
                    LegacyTextSharpener.EnsureSceneTextIsSharp();
                    break;
                }   
        }
    }

    public void Click_Fish(){
        craditsUI.SetActive(true);
    }
    public void Back_Credit()
    {
        craditsUI.SetActive(false);
    }
    public void LocalPLayBack()
    {
        localPlayerUI.SetActive(false);
    }

    public void OpenSettings()
    {
        if (settingUI == null)
        {
            SettingsMenu settingsMenu = FindAnyObjectByType<SettingsMenu>(FindObjectsInactive.Include);
            if (settingsMenu != null)
            {
                settingUI = settingsMenu.gameObject;
            }
        }

        if (settingUI == null)
        {
            Debug.LogWarning("DashManager.OpenSettings called, but settingUI is not assigned.");
            return;
        }

        RectTransform rectTransform = settingUI.transform as RectTransform;
        if (rectTransform != null)
        {
            rectTransform.localPosition = new Vector3(rectTransform.localPosition.x, rectTransform.localPosition.y, 0f);
            rectTransform.SetAsLastSibling();
        }

        settingUI.SetActive(true);
        LegacyTextSharpener.EnsureSceneTextIsSharp();
    }
}

}