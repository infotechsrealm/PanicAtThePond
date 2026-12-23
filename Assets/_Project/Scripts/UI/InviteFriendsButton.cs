using UnityEngine;
using UnityEngine.UI;

using PanicAtThePond.Managers;
using PanicAtThePond.Utilities;

namespace PanicAtThePond.UI
{
/// <summary>The lobby's Invite Friends button (client, 1.21), a copy of the Hints button above it.</summary>
public static class InviteFriendsButton
{
    // In Hints-button heights/widths. The row is lower than the other buttons so that it clears
    // the third row of the player table.
    private const float RowHeight = 0.65f;
    private const float RowUp = 0.875f;
    private const float NextColumn = 1.07f;

    /// <param name="debugButton">The host's Debug Mode button, placed to the right; null for clients.</param>
    public static void Create(Button hints, Button debugButton)
    {
        if (hints == null || hints.transform.parent.Find("Invite Friends") != null) return;

        Button invite = Object.Instantiate(hints, hints.transform.parent);
        invite.name = "Invite Friends";
        invite.onClick = new Button.ButtonClickedEvent();
        invite.onClick.AddListener(() =>
        {
            string problem = SteamInvites.OpenInviteDialog();
            if (problem != null) DashManager.ShowMessage(problem);
        });
        Text label = invite.GetComponentInChildren<Text>(true);
        if (label != null)
        {
            // The copy also copied Hints' sharp-text overlay, which still belongs to Hints.
            foreach (TMPro.TextMeshProUGUI overlay in label.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true))
            {
                Object.DestroyImmediate(overlay.gameObject);
            }
            label.text = "INVITE\nFRIENDS";
        }

        Place((RectTransform)invite.transform, (RectTransform)hints.transform, 0f);
        if (debugButton != null) Place((RectTransform)debugButton.transform, (RectTransform)hints.transform, NextColumn);
        LegacyTextSharpener.SharpenSubtree(invite.transform);
    }

    private static void Place(RectTransform rect, RectTransform hints, float columns)
    {
        rect.localScale = hints.localScale;
        rect.sizeDelta = new Vector2(hints.sizeDelta.x, hints.sizeDelta.y * RowHeight);
        Vector3[] c = new Vector3[4];
        hints.GetWorldCorners(c);
        Vector3 center = (c[0] + c[2]) * 0.5f + (c[1] - c[0]) * RowUp + (c[3] - c[0]) * columns;
        rect.GetWorldCorners(c);
        rect.position += center - (c[0] + c[2]) * 0.5f;

        // Two short lines instead of the old size, which was made for the taller button.
        Text label = rect.GetComponentInChildren<Text>(true);
        if (label != null)
        {
            label.resizeTextForBestFit = true;
            label.resizeTextMaxSize = 27;
            label.lineSpacing = 0.9f;
        }
    }
}
}
