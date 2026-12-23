using UnityEngine;
using UnityEngine.UI;

using PanicAtThePond.Controllers;
using PanicAtThePond.Gameplay;
using PanicAtThePond.UI;
using PanicAtThePond.Shop;
using PanicAtThePond.Data;
using PanicAtThePond.Utilities;

namespace PanicAtThePond.Managers
{
public class HoverTooltipManager : MonoBehaviour
{
    public static HoverTooltipManager instance;

    [SerializeField] private GameObject tooltipObject;
    public Text tooltipText;

    private Canvas canvas;


   [SerializeField] private float offsetX = 0f;
   public float offsetY = -100f;
    private Vector2 defaultSizeDelta;
    private Vector3 defaultLocalScale;

    /// <summary>A hidden copy of the achievements tooltip for another screen (the Fish Voyage diagram).</summary>
    public GameObject CopyTooltip(Transform parent, out Text label)
    {
        GameObject copy = Instantiate(tooltipObject, parent);
        copy.SetActive(false);
        label = copy.GetComponentInChildren<Text>(true);
        return copy;
    }

    void Awake()
    {
        instance = this;
        canvas = GetComponentInParent<Canvas>();
        if (tooltipObject != null)
        {
            RectTransform rt = tooltipObject.GetComponent<RectTransform>();
            defaultSizeDelta = rt.sizeDelta;
            defaultLocalScale = rt.localScale;
            tooltipObject.SetActive(false);
        }
    }

  
    public void ShowTooltip(string info, RectTransform target)
    {
        tooltipText.text = info;
        tooltipObject.SetActive(true);

        RectTransform rt = tooltipObject.GetComponent<RectTransform>();

        if (info.Contains("Game Terms") || (target != null && target.name.ToLowerInvariant().Contains("mag")))
        {
            rt.anchoredPosition = new Vector2(90f, -284.52f);
            rt.sizeDelta = new Vector2(400f, 175.44f);
            rt.localScale = new Vector3(1.593115f, 1.593115f, 1f);
            
            tooltipText.text = "<b>Game Terms (Info Text)</b>\n\n<b>Gamemode</b>\nThe type of game you choose to play (e.g., Quick Cast, Deep Sea Fishing, Survival).\n\n<b>Match</b>\nA full play session of a selected gamemode, made up of multiple rounds. The match ends when the number of rounds have fully been played through.\n\n<b>Round</b>\nA single segment of gameplay within a match. Players compete in those rounds.";
            tooltipText.fontStyle = FontStyle.Normal;
        }
        else
        {
            // Target position → tooltip offset
            Vector2 targetPos;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                canvas.transform as RectTransform,
                RectTransformUtility.WorldToScreenPoint(canvas.worldCamera, target.position),
                canvas.worldCamera,
                out targetPos
            );

            rt.anchoredPosition = targetPos + new Vector2(offsetX, offsetY);
            rt.sizeDelta = defaultSizeDelta;
            rt.localScale = defaultLocalScale;
            tooltipText.fontStyle = FontStyle.Bold;
        }
    }

    public void ShowTooltip(string info)
    {
        tooltipText.text = info;
        tooltipObject.SetActive(true);

        RectTransform rt = tooltipObject.GetComponent<RectTransform>();

        if (info.Contains("Game Terms"))
        {
            rt.anchoredPosition = new Vector2(90f, -284.52f);
            rt.sizeDelta = new Vector2(400f, 175.44f);
            rt.localScale = new Vector3(1.593115f, 1.593115f, 1f);
            
            tooltipText.text = "<b>Game Terms (Info Text)</b>\n\n<b>Gamemode</b>\nThe type of game you choose to play (e.g., Quick Cast, Deep Sea Fishing, Survival).\n\n<b>Match</b>\nA full play session of a selected gamemode, made up of multiple rounds. The match ends when the number of rounds have fully been played through.\n\n<b>Round</b>\nA single segment of gameplay within a match. Players compete in those rounds.";
            tooltipText.fontStyle = FontStyle.Normal;
        }
        else
        {
            // Reset to normal values just in case
            rt.sizeDelta = defaultSizeDelta;
            rt.localScale = defaultLocalScale;
            tooltipText.fontStyle = FontStyle.Bold;
        }
    }

    public void HideTooltip()
    {
        tooltipObject.SetActive(false);
    }
}

}