using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

using PanicAtThePond.Managers;
using PanicAtThePond.Utilities;

namespace PanicAtThePond.UI
{
/// <summary>
/// An achievement picture in the Fish Voyage diagram (client, 1.21): dark while the achievement is
/// locked and with the same tooltip as on the Achievements screen.
/// </summary>
public class VoyageAchievementIcon : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    // The Achievements screen fades its locked pictures into dark water; on this light paper that
    // would look washed out, so the picture stays solid and only darkens.
    private static readonly Color Locked = new Color(0.22f, 0.22f, 0.22f, 1f);

    [SerializeField] private string achievementId;
    private Image picture;
    private GameObject tooltip;

    private void OnEnable()
    {
        picture = GetComponent<Image>();
        picture.raycastTarget = true;
        picture.color = AchievementCellManager.IsAchievementUnlocked(achievementId) ? Color.white : Locked;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (tooltip == null && !CreateTooltip()) return;
        tooltip.SetActive(true);
        tooltip.transform.SetAsLastSibling();
    }

    public void OnPointerExit(PointerEventData eventData) => Hide();

    private void OnDisable() => Hide();

    private void Hide()
    {
        if (tooltip != null) tooltip.SetActive(false);
    }

    private bool CreateTooltip()
    {
        // The Achievements screen is usually closed here; its texts and tooltip are still in the scene.
        HoverTooltipManager source = FindAnyObjectByType<HoverTooltipManager>(FindObjectsInactive.Include);
        AchievementCellManager cell = null;
        foreach (AchievementCellManager c in FindObjectsByType<AchievementCellManager>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (c.Id == achievementId) cell = c;
        }
        if (source == null || cell == null) return false;

        Transform diagram = GetComponentInParent<Shop.LocalPlayManager>(true).transform;
        tooltip = source.CopyTooltip(diagram, out Text label);
        foreach (Graphic graphic in tooltip.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;
        foreach (TMPro.TextMeshProUGUI overlay in label.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true)) DestroyImmediate(overlay.gameObject);
        label.text = cell.Info;
        label.fontStyle = FontStyle.Bold;

        // Just above the picture.
        RectTransform rect = (RectTransform)tooltip.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        Vector3[] c0 = new Vector3[4];
        picture.rectTransform.GetWorldCorners(c0);
        Vector3[] c1 = new Vector3[4];
        rect.GetWorldCorners(c1);
        rect.position += (c0[1] + c0[2]) * 0.5f - (c1[0] + c1[3]) * 0.5f;
        tooltip.SetActive(true);
        LegacyTextSharpener.SharpenSubtree(tooltip.transform);
        return true;
    }
}
}
