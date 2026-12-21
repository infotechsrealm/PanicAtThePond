using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PanicAtThePond.UI
{
/// <summary>
/// The game's font (BebasNeue Book) for text built at runtime (client, Dec 21: "make sure all font
/// is using our game font"). Both versions are already loaded by the scenes' own text, so they are
/// found among the loaded assets rather than through Resources.
/// </summary>
public static class GameFonts
{
    private static Font legacy;
    private static TMP_FontAsset tmp;

    public static Font Legacy
    {
        get
        {
            if (legacy == null)
            {
                foreach (Font f in Resources.FindObjectsOfTypeAll<Font>())
                {
                    if (f != null && f.name.Contains("Bebas")) { legacy = f; break; }
                }
            }
            return legacy;
        }
    }

    public static TMP_FontAsset Tmp
    {
        get
        {
            if (tmp == null)
            {
                foreach (TMP_FontAsset f in Resources.FindObjectsOfTypeAll<TMP_FontAsset>())
                {
                    if (f != null && f.name.Contains("Bebas")) { tmp = f; break; }
                }
            }
            return tmp;
        }
    }

    public static void Apply(Text text)
    {
        if (text != null && Legacy != null) text.font = Legacy;
    }

    public static void Apply(TMP_Text text)
    {
        if (text != null && Tmp != null) text.font = Tmp;
    }
}

/// <summary>A Yes/No question in the same white box as the game's Quit popup.</summary>
public static class ConfirmPopup
{
    /// <summary>
    /// Shows <paramref name="question"/>; Yes runs <paramref name="onYes"/>, No just closes. Built
    /// from the canvas's own "Quit" popup so it looks the same; returns false when there is none.
    /// </summary>
    public static bool Show(Transform anywhereOnCanvas, string question, System.Action onYes)
    {
        Canvas canvas = anywhereOnCanvas != null ? anywhereOnCanvas.GetComponentInParent<Canvas>(true) : null;
        if (canvas == null)
        {
            return false;
        }

        Transform template = null;
        foreach (Transform t in canvas.rootCanvas.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "Quit" && t.GetComponentInChildren<Button>(true) != null) { template = t; break; }
        }
        if (template == null)
        {
            return false;
        }

        GameObject popup = Object.Instantiate(template.gameObject, canvas.rootCanvas.transform, false);
        popup.name = "Confirm Popup";
        foreach (MonoBehaviour behaviour in popup.GetComponents<MonoBehaviour>())
        {
            if (!(behaviour is Graphic)) Object.Destroy(behaviour); // drop the Quit logic, keep the look
        }

        Button[] buttons = popup.GetComponentsInChildren<Button>(true);
        foreach (Text text in popup.GetComponentsInChildren<Text>(true))
        {
            GameFonts.Apply(text);
            if (text.GetComponentInParent<Button>() == null) text.text = question;
        }

        foreach (Button button in buttons)
        {
            button.onClick.RemoveAllListeners();
            for (int i = button.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
            {
                button.onClick.SetPersistentListenerState(i, UnityEngine.Events.UnityEventCallState.Off);
            }
            Text label = button.GetComponentInChildren<Text>(true);
            bool yes = button.name.ToLowerInvariant().Contains("yes");
            if (label != null) label.text = yes ? "Yes" : "No";
            button.onClick.AddListener(() =>
            {
                Object.Destroy(popup);
                if (yes) onYes?.Invoke();
            });
        }

        popup.SetActive(true);
        popup.transform.SetAsLastSibling();
        return true;
    }
}

}
