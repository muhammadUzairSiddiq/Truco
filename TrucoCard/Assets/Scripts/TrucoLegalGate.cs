using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 18+ confirmation and Terms / Rules / Policies (client point 6, Dec 12).
/// Shown over the login screen until the player confirms age and accepts; a small
/// "TÉRMINOS Y POLÍTICAS" link stays on the login screen to read them again.
/// The legal wording is a basic placeholder until the organisation sends the final text:
/// replace TermsBody below (bump AcceptedKey so everyone accepts the new version).
/// </summary>
public class TrucoLegalGate : MonoBehaviour
{
    const string AcceptedKey = "truco_legal_accepted_v2";

    static string L(string es, string en) => TrucoLocalization.IsEnglish ? en : es;

    public static bool Accepted => PlayerPrefs.GetInt(AcceptedKey, 0) == 1;

    GameObject _gate, _terms;
    Toggle _ageToggle;
    Button _acceptButton;
    Action _afterAccept;

    /// <summary>Adds the login-screen link and opens the gate if the player has not accepted yet.</summary>
    public static TrucoLegalGate AttachToLogin(MonoBehaviour host)
    {
        var gate = host.GetComponent<TrucoLegalGate>() ?? host.gameObject.AddComponent<TrucoLegalGate>();
        gate.BuildLoginLink();
        if (!Accepted) gate.ShowGate(null);
        return gate;
    }

    /// <summary>Runs the action now if accepted, otherwise after the player accepts.</summary>
    public void RequireAccepted(Action action)
    {
        if (Accepted) { action?.Invoke(); return; }
        ShowGate(action);
    }

    void BuildLoginLink()
    {
        if (transform.Find("LegalLinkCanvas") != null) return;
        var root = new GameObject("LegalLinkCanvas");
        root.transform.SetParent(transform, false);
        var canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = TrucoCanvasOrder.Navigation - 10;
        root.AddComponent<GraphicRaycaster>();
        var scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920); scaler.matchWidthOrHeight = .5f;
        var safe = TrucoClubUI.Rect("SafeArea", root.transform, Vector2.zero, Vector2.one);
        safe.gameObject.AddComponent<TrucoSafeArea>();
        var strip = TrucoClubUI.Rect("LegalLink", safe, new Vector2(.15f, 0f), new Vector2(.85f, 0f),
            new Vector2(0, 6), new Vector2(0, 70));
        var image = strip.gameObject.AddComponent<Image>();
        image.color = new Color(0, 0, 0, 0);
        var button = strip.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(() => ShowTerms(false));
        var label = TrucoClubUI.Text(strip, L("18+ · TÉRMINOS Y POLÍTICAS", "18+ · TERMS AND POLICIES"), 24,
            TrucoMenuTheme.Secondary, Vector2.zero, Vector2.one, true, TextAlignmentOptions.Center);
        label.fontStyle |= FontStyles.Underline;
        strip.name = "LegalLinkBtn";
    }

    void ShowGate(Action afterAccept)
    {
        if (afterAccept != null) _afterAccept = afterAccept;
        if (_gate != null) { _gate.SetActive(true); return; }

        _gate = new GameObject("LegalGate");
        _gate.transform.SetParent(transform, false);
        var safe = TrucoClubUI.Screen(_gate, TrucoCanvasOrder.Confirm);
        var card = TrucoClubUI.Panel("Card", safe, TrucoMenuTheme.Card, new Vector2(.07f, .2f), new Vector2(.93f, .8f));

        TrucoClubUI.Text(card.transform, "18+", 110, TrucoMenuTheme.Brown, new Vector2(0, .78f), new Vector2(1, .98f),
            true, TextAlignmentOptions.Center);
        TrucoClubUI.Text(card.transform, L("JUEGO SOLO PARA MAYORES DE 18 AÑOS", "ADULTS ONLY (18+)"), 36,
            TrucoMenuTheme.Ink, new Vector2(0, .68f), new Vector2(1, .78f), true, TextAlignmentOptions.Center);
        TrucoClubUI.Text(card.transform, L(
                "Para jugar torneos y mesas con Trucoins debés ser mayor de 18 años y aceptar los Términos y Condiciones, el Reglamento y las Políticas de Privacidad.",
                "To play tournaments and tables with Trucoins you must be 18 or older and accept the Terms and Conditions, the Rules and the Privacy Policy."),
            27, TrucoMenuTheme.Secondary, new Vector2(.04f, .48f), new Vector2(.96f, .68f), false, TextAlignmentOptions.Center);

        // Age + acceptance checkbox
        var row = TrucoClubUI.Rect("AgeConfirm", card.transform, new Vector2(.05f, .33f), new Vector2(.95f, .47f));
        var box = TrucoClubUI.Panel("Box", row, Color.white, new Vector2(0, .5f), new Vector2(0, .5f));
        var boxRt = (RectTransform)box.transform; boxRt.sizeDelta = new Vector2(64, 64); boxRt.anchoredPosition = new Vector2(44, 0);
        TrucoMenuTheme.Surface(box, Color.white);
        var outline = box.gameObject.AddComponent<Outline>(); outline.effectColor = TrucoMenuTheme.Brown; outline.effectDistance = new Vector2(3, 3);
        var check = TrucoClubUI.Panel("Check", box.transform, TrucoClubUI.Green, Vector2.zero, Vector2.one, new Vector2(10, 10), new Vector2(-10, -10));
        _ageToggle = row.gameObject.AddComponent<Toggle>();
        _ageToggle.targetGraphic = box; _ageToggle.graphic = check; _ageToggle.isOn = false;
        var rowHit = row.gameObject.AddComponent<Image>(); rowHit.color = new Color(0, 0, 0, 0);
        var confirmText = TrucoClubUI.Text(row, L(
                "Confirmo que tengo 18 años o más y acepto los Términos, el Reglamento y las Políticas.",
                "I confirm I am 18 or older and accept the Terms, the Rules and the Policies."),
            26, TrucoMenuTheme.Ink, Vector2.zero, Vector2.one, true);
        confirmText.rectTransform.offsetMin = new Vector2(96, 4);

        TrucoClubUI.Button(card.transform, L("VER TÉRMINOS Y POLÍTICAS", "READ TERMS AND POLICIES"), () => ShowTerms(true),
            new Vector2(.06f, .19f), new Vector2(.94f, .31f), true);
        _acceptButton = TrucoClubUI.Button(card.transform, L("ACEPTAR Y CONTINUAR", "ACCEPT AND CONTINUE"), Accept,
            new Vector2(.06f, .05f), new Vector2(.94f, .17f));
        _acceptButton.name = "LegalAcceptBtn";
        _acceptButton.interactable = false;
        _ageToggle.onValueChanged.AddListener(on => _acceptButton.interactable = on);
    }

    void Accept()
    {
        if (_ageToggle == null || !_ageToggle.isOn) return;
        PlayerPrefs.SetInt(AcceptedKey, 1);
        PlayerPrefs.Save();
        if (_gate != null) _gate.SetActive(false);
        var next = _afterAccept; _afterAccept = null;
        next?.Invoke();
    }

    void ShowTerms(bool fromGate)
    {
        if (_terms != null) Destroy(_terms);
        _terms = new GameObject("LegalTerms");
        _terms.transform.SetParent(transform, false);
        var safe = TrucoClubUI.Screen(_terms, TrucoCanvasOrder.Confirm + 5);
        TrucoClubUI.Text(safe, L("TÉRMINOS, REGLAMENTO Y POLÍTICAS", "TERMS, RULES AND POLICIES"), 40, TrucoClubUI.Gold,
            new Vector2(0, .9f), new Vector2(1, .97f), true, TextAlignmentOptions.Center);

        var view = TrucoClubUI.Panel("Scroll", safe, TrucoMenuTheme.Card, new Vector2(.05f, .14f), new Vector2(.95f, .89f));
        var scroll = view.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false; scroll.movementType = ScrollRect.MovementType.Clamped; scroll.scrollSensitivity = 40;
        var viewport = TrucoClubUI.Rect("Viewport", view.transform, Vector2.zero, Vector2.one, new Vector2(16, 16), new Vector2(-16, -16));
        viewport.gameObject.AddComponent<RectMask2D>();
        var vpImage = viewport.gameObject.AddComponent<Image>(); vpImage.color = new Color(0, 0, 0, 0);
        var content = TrucoClubUI.Rect("Content", viewport, new Vector2(0, 1), new Vector2(1, 1));
        content.pivot = new Vector2(.5f, 1f);
        var fitter = content.gameObject.AddComponent<ContentSizeFitter>(); fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.childControlHeight = true; layout.childControlWidth = true; layout.childForceExpandHeight = false;
        layout.padding = new RectOffset(12, 12, 12, 12);
        var body = TrucoClubUI.Text(content, TermsBody(), 27, TrucoMenuTheme.Ink, Vector2.zero, Vector2.one);
        body.enableAutoSizing = false; body.fontSize = 27; body.alignment = TextAlignmentOptions.TopLeft;
        scroll.viewport = viewport; scroll.content = content;

        TrucoClubUI.Button(safe, fromGate ? L("VOLVER", "BACK") : L("CERRAR", "CLOSE"), () => { Destroy(_terms); _terms = null; },
            new Vector2(.1f, .03f), new Vector2(.9f, .12f), true).name = "LegalTermsCloseBtn";
    }

    static string TermsBody() => L(
        "<b>1. Edad mínima</b>\nTorneo de Truco es exclusivamente para mayores de 18 años. Al aceptar declarás que tenés 18 años o más. Las cuentas de menores serán cerradas.\n\n" +
        "<b>2. Cuenta</b>\nCada persona puede tener una sola cuenta, con datos reales y un correo propio. Sos responsable de mantener tu contraseña en secreto.\n\n" +
        "<b>3. Trucoins</b>\nLos Trucoins se compran y venden únicamente por los canales oficiales de la billetera. Cada solicitud es revisada por la administración antes de acreditarse o pagarse. La administración puede congelar una billetera ante actividad sospechosa. Cada Trucoin tiene un valor equivalente a G. 1.000 (mil guaraníes paraguayos). Es decir, 1 Trucoin = G. 1.000.\n\n" +
        "<b>4. Reglamento de juego</b>\nEl Truco es un juego en el que predominan la habilidad, la estrategia y la toma de decisiones de los jugadores. No es un juego de azar. Se juega Truco con las reglas publicadas para cada mesa o torneo (puntos, inscripción y premio). Las inscripciones de salas canceladas antes de comenzar se reembolsan a la billetera. Abandonar una partida en curso puede significar perderla.\n\n" +
        "<b>5. Juego limpio</b>\nEstá prohibido el uso de trampas, programas externos, cuentas múltiples o acuerdos entre jugadores. Su detección implica la suspensión de la cuenta y la retención de los Trucoins involucrados.\n\n" +
        "<b>6. Privacidad</b>\nUsamos tu correo, nombre de usuario y datos de cobro solo para operar tu cuenta, tus solicitudes de compra/venta y la seguridad del juego. No vendemos tus datos a terceros.\n\n" +
        "<b>7. Juego responsable</b>\nJugá con moderación y solo con lo que puedas permitirte. Si sentís que perdés el control, dejá de jugar y pedí ayuda.\n\n" +
        "<b>8. Cambios</b>\nEstos términos pueden actualizarse; te pediremos aceptarlos nuevamente cuando cambien.\n\n" +
        "<i>Texto provisorio: la organización publicará la versión legal definitiva.</i>",
        "<b>1. Minimum age</b>\nTorneo de Truco is only for people aged 18 or older. By accepting you declare you are 18 or older. Accounts of minors will be closed.\n\n" +
        "<b>2. Account</b>\nOne account per person, with real details and your own email. You are responsible for keeping your password secret.\n\n" +
        "<b>3. Trucoins</b>\nTrucoins are bought and sold only through the official wallet channels. Every request is reviewed by the administration before it is credited or paid. The administration may freeze a wallet when activity looks suspicious. Each Trucoin is worth G. 1,000 (one thousand Paraguayan guaraníes), that is, 1 Trucoin = G. 1,000.\n\n" +
        "<b>4. Game rules</b>\nTruco is a game where the players' skill, strategy and decision-making prevail. It is not a game of chance. Truco is played with the rules shown for each table or tournament (points, entry fee and prize). Entry fees of rooms cancelled before starting are refunded to the wallet. Leaving a match in progress may mean losing it.\n\n" +
        "<b>5. Fair play</b>\nCheats, external programs, multiple accounts or collusion are forbidden. If detected, the account is suspended and the Trucoins involved are withheld.\n\n" +
        "<b>6. Privacy</b>\nWe use your email, username and payout details only to run your account, your buy/sell requests and game security. We do not sell your data.\n\n" +
        "<b>7. Responsible play</b>\nPlay in moderation and only with what you can afford. If you feel you are losing control, stop and ask for help.\n\n" +
        "<b>8. Changes</b>\nThese terms may be updated; you will be asked to accept them again when they change.\n\n" +
        "<i>Provisional text: the organisation will publish the final legal version.</i>");
}
