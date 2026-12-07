using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class TrucoProfilePresentation : MonoBehaviour
{
    TextMeshProUGUI _stats;
    Button[] _avatars;
    public static void Ensure(Transform main)
    {
        var profile = main.Find("Profile Panel");
        if (profile == null || profile.GetComponent<TrucoProfilePresentation>() != null) return;
        var host = profile.gameObject.AddComponent<TrucoProfilePresentation>();
        TrucoMenuTheme.Background(profile);
        var marker = TrucoClubUI.Rect("ProfileTheme", profile, Vector2.zero, Vector2.one); marker.SetAsFirstSibling();
        var logo = profile.Find("logo"); if (logo != null) logo.gameObject.SetActive(false);
        var title = profile.Find("TITLE");
        if (title != null)
        {
            Place((RectTransform)title, new Vector2(.06f, .79f), new Vector2(.64f, .85f));
            var text = title.GetComponent<TextMeshProUGUI>();
            if (text != null) { text.text = "MI PERFIL"; text.color = TrucoMenuTheme.Ink; text.fontSize = 42; text.fontStyle = FontStyles.Bold; text.alignment = TextAlignmentOptions.MidlineLeft; }
        }
        var summary = TrucoClubUI.Panel("ProfileSummary", profile, TrucoMenuTheme.Card, new Vector2(.06f, .705f), new Vector2(.94f, .79f));
        host._stats = TrucoClubUI.Text(summary.transform, "", 27, TrucoMenuTheme.Ink, Vector2.zero, Vector2.one, true, TextAlignmentOptions.Center);
        TrucoClubUI.Text(profile, "ELEGÍ TU AVATAR", 28, TrucoMenuTheme.Secondary, new Vector2(.06f, .655f), new Vector2(.94f, .705f), true);
        var grid = profile.Find("Avatar Selection Panel");
        if (grid != null)
        {
            Place((RectTransform)grid, new Vector2(.06f, .40f), new Vector2(.94f, .655f));
            var image = grid.GetComponent<Image>(); if (image != null) TrucoMenuTheme.Surface(image, TrucoMenuTheme.Card);
            var layout = grid.GetComponent<GridLayoutGroup>() ?? grid.gameObject.AddComponent<GridLayoutGroup>();
            layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount; layout.constraintCount = 4;
            layout.cellSize = new Vector2(128, 128); layout.spacing = new Vector2(30, 14);
            layout.padding = new RectOffset(24, 24, 14, 14); layout.childAlignment = TextAnchor.MiddleCenter;
            host._avatars = grid.GetComponentsInChildren<Button>(true).Where(b => b.name.StartsWith("Avatar Button")).OrderBy(b => b.transform.GetSiblingIndex()).ToArray();
            foreach (var button in host._avatars)
            {
                button.transform.localScale = Vector3.one;
                var portrait = button.GetComponent<Image>(); if (portrait != null) portrait.preserveAspect = true;
                if (button.GetComponent<Outline>() == null) button.gameObject.AddComponent<Outline>().effectDistance = new Vector2(3, -3);
            }
        }
        var logout = profile.Find("logout Button");
        if (logout != null)
        {
            // Log out is a low-priority action: small quiet pill beside the title, away from the wallet.
            Place((RectTransform)logout, new Vector2(.66f, .80f), new Vector2(.94f, .84f));
            StyleQuietButton(logout.GetComponent<Button>());
        }
        BuildWalletButton(profile, host);
        host.Refresh();
    }

    static readonly Color WalletGold = new Color32(247, 196, 66, 255);
    static readonly Color WalletInk = new Color32(58, 34, 14, 255);
    TextMeshProUGUI _walletBalance;

    /// <summary>Primary call-to-action: full-width gold wallet card (coin, live balance, chevron).</summary>
    static void BuildWalletButton(Transform profile, TrucoProfilePresentation host)
    {
        var button = TrucoClubUI.Button(profile, "", () => TrucoWalletScreen.Show(), new Vector2(.06f, .118f), new Vector2(.94f, .238f));
        button.name = "Wallet Button";
        var image = (Image)button.targetGraphic;
        TrucoMenuTheme.Surface(image, WalletGold);
        var outline = image.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color32(150, 92, 20, 255); outline.effectDistance = new Vector2(4, -4);
        var shadow = image.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0, 0, 0, .4f); shadow.effectDistance = new Vector2(0, -10);
        foreach (var old in button.GetComponentsInChildren<TextMeshProUGUI>(true)) TrucoMenuTheme.DestroyUI(old.gameObject);

        // Glossy finish: light top half + darker bottom band, like a polished gold bar.
        var gloss = TrucoClubUI.Rect("WalletGloss", image.transform, new Vector2(0, .52f), Vector2.one, new Vector2(6, 0), new Vector2(-6, -6));
        var glossImg = gloss.gameObject.AddComponent<Image>(); glossImg.raycastTarget = false;
        TrucoMenuTheme.Surface(glossImg, new Color(1f, .97f, .78f, .35f));
        var band = TrucoClubUI.Rect("WalletBand", image.transform, Vector2.zero, new Vector2(1, .16f), new Vector2(6, 6), new Vector2(-6, 0));
        var bandImg = band.gameObject.AddComponent<Image>(); bandImg.raycastTarget = false;
        TrucoMenuTheme.Surface(bandImg, new Color(.72f, .45f, .08f, .35f));

        var icon = TrucoClubUI.Rect("WalletIcon", image.transform, new Vector2(0, .5f), new Vector2(0, .5f));
        icon.sizeDelta = new Vector2(150, 150); icon.anchoredPosition = new Vector2(104, 0);
        var iconImg = icon.gameObject.AddComponent<Image>(); iconImg.raycastTarget = false; iconImg.preserveAspect = true;
        var coin = LoadWalletCoin();
        if (coin != null) iconImg.sprite = coin;
        else TrucoMenuTheme.Surface(iconImg, TrucoMenuTheme.DeepBrown);

        var title = TrucoClubUI.Text(image.transform, "MI BILLETERA", 56, WalletInk, new Vector2(0, .48f), new Vector2(1, 1), true);
        title.rectTransform.offsetMin = new Vector2(200, 0); title.rectTransform.offsetMax = new Vector2(-130, -14);
        host._walletBalance = TrucoClubUI.Text(image.transform, "Comprar · Vender TRUCOINS", 34, new Color32(110, 62, 16, 255), new Vector2(0, 0), new Vector2(1, .5f), true);
        host._walletBalance.rectTransform.offsetMin = new Vector2(200, 14); host._walletBalance.rectTransform.offsetMax = new Vector2(-130, 0);

        // Round dark "open" badge with a chevron on the right side.
        var go = TrucoClubUI.Rect("WalletGo", image.transform, new Vector2(1, .5f), new Vector2(1, .5f));
        go.sizeDelta = new Vector2(96, 96); go.anchoredPosition = new Vector2(-74, 0);
        var goImg = go.gameObject.AddComponent<Image>(); goImg.raycastTarget = false;
        TrucoMenuTheme.Surface(goImg, WalletInk);
        TrucoClubUI.Text(go, ">", 60, WalletGold, Vector2.zero, Vector2.one, true, TextAlignmentOptions.Center)
            .rectTransform.offsetMin = new Vector2(0, 6);
    }

    static Sprite _walletCoin;
    static Sprite LoadWalletCoin()
    {
        if (_walletCoin != null) return _walletCoin;
        _walletCoin = Resources.Load<Sprite>("TrucoUI/Club/WalletCoin");
        if (_walletCoin != null) return _walletCoin;
        var tex = Resources.Load<Texture2D>("TrucoUI/Club/WalletCoin");
        if (tex != null) _walletCoin = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), Vector2.one * .5f);
        return _walletCoin;
    }

    static void StyleQuietButton(Button button)
    {
        if (button == null) return;
        TrucoMenuTheme.StyleButton(button, false);
        var image = button.GetComponent<Image>();
        if (image != null)
        {
            TrucoMenuTheme.Surface(image, TrucoMenuTheme.Card);
            var outline = image.GetComponent<Outline>() ?? image.gameObject.AddComponent<Outline>();
            outline.effectColor = TrucoMenuTheme.Secondary; outline.effectDistance = new Vector2(2, -2);
        }
        foreach (var label in button.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            label.color = TrucoMenuTheme.Secondary; label.fontSizeMax = 24; label.fontSize = 24; label.fontSizeMin = 18;
        }
    }
    static void Place(RectTransform rt, Vector2 min, Vector2 max)
    { rt.anchorMin = min; rt.anchorMax = max; rt.offsetMin = rt.offsetMax = Vector2.zero; rt.localScale = Vector3.one; }
    void OnEnable() { if (Application.isPlaying) InvokeRepeating(nameof(Refresh), 0, .4f); }
    void OnDisable() => CancelInvoke(nameof(Refresh));
    public void Refresh()
    {
        var stats = ApiController.GetSessionUser?.Data?.stats;
        if (_stats != null) _stats.text = stats == null ? "TU PERFIL\nElegí cómo te ven en la mesa" : $"{stats.matchesPlayed} PARTIDAS    ·    {stats.wins} VICTORIAS    ·    {stats.losses} DERROTAS";
        if (_walletBalance != null)
        {
            int balance = ApiController.GetSessionUser?.Data?.wallet?.balance ?? -1;
            _walletBalance.text = balance >= 0 ? balance + " TRUCOINS  ·  Comprar / Vender" : "Comprar · Vender TRUCOINS";
        }
        if (_avatars != null) for (int i = 0; i < _avatars.Length; i++)
        {
            var outline = _avatars[i].GetComponent<Outline>();
            if (outline != null) outline.effectColor = i == PlayerAvatarData.SelectedIndex ? TrucoMenuTheme.Gold : Color.clear;
        }
    }
}
