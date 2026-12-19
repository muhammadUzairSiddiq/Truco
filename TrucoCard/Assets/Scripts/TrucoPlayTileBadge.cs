using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Green "JUGAR" ribbon over the top edge of the main-menu tiles (MESA 1vs1 / TORNEOS).
/// The tile captions are baked into the sprite, so the call-to-action is a live child instead.
/// </summary>
public static class TrucoPlayTileBadge
{
    const string BadgeName = "JugarBadge";
    static readonly Color BadgeGreen = new Color32(46, 125, 50, 255);
    static readonly Color BadgeBorder = new Color32(226, 191, 118, 255);

    public static void Ensure(Button tile)
    {
        if (tile == null || tile.transform.Find(BadgeName) != null) return;

        var border = TrucoClubUI.Panel(BadgeName, tile.transform, BadgeBorder,
            new Vector2(.5f, 1f), new Vector2(.5f, 1f));
        var rt = border.rectTransform;
        rt.pivot = new Vector2(.5f, .5f);
        rt.sizeDelta = new Vector2(132, 40);
        rt.anchoredPosition = new Vector2(0, -6);
        border.raycastTarget = false;

        var fill = TrucoClubUI.Panel("Fill", border.transform, BadgeGreen, Vector2.zero, Vector2.one,
            new Vector2(3, 3), new Vector2(-3, -3));
        fill.raycastTarget = false;

        var label = TrucoClubUI.Text(fill.transform, "JUGAR", 26, Color.white, Vector2.zero, Vector2.one,
            true, TextAlignmentOptions.Center);
        var lrt = label.rectTransform; lrt.offsetMin = Vector2.zero; lrt.offsetMax = Vector2.zero;
        label.enableAutoSizing = true; label.fontSizeMin = 16; label.fontSizeMax = 26;
        label.characterSpacing = 4;
        label.outlineWidth = .18f; label.outlineColor = new Color32(20, 60, 24, 255);
    }
}
