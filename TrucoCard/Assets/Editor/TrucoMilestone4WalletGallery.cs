using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Renders the Milestone 4 wallet screens (Compra/Venta history, purchase status with the official
/// WhatsApp, sale status) with local sample data only: no login, no requests, no money movement.
/// Batch: -executeMethod TrucoMilestone4WalletGallery.Capture → Artifacts/UI/M4-Final
/// </summary>
public static class TrucoMilestone4WalletGallery
{
    const string Output = "Artifacts/UI/M4-Final";

    public static void Capture()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        Directory.CreateDirectory(Output);
        Directory.CreateDirectory("Artifacts/UI/PlayerGallery");

        TrucoWalletService.Request Req(string id, string type, int amount, string status, string group, string iso,
            string bank, string alias, string holder, string whatsapp, string notes = null) => new TrucoWalletService.Request
        {
            id = id, type = type, amount = amount, status = status, statusGroup = group, createdAt = iso,
            bank = bank, alias = alias, holder = holder, whatsapp = whatsapp, paymentNotes = notes,
            history = new List<TrucoWalletService.Stage> { new TrucoWalletService.Stage { status = "pending", at = iso } }
        };

        var buyPending = Req("6758a1f2c4e9b01a2f3d4e51", "buy", 200, "pending", "pending", "2026-12-11T13:42:00Z",
            "Banco Itaú", "trucopy.pagos", "TrucoPy S.A.", "+595 981 123456", "Transferí el monto exacto e indicá tu usuario.");
        var sellReview = Req("6758a0e1b3d8a0192e2c3d40", "sell", 100, "under_review", "under_review", "2026-12-11T12:05:00Z",
            "Banco Continental", "jugador.cuenta", "Juan Pérez", "+595 971 654321");
        var buyPaid = Req("67589ff0a2c7f0081d1b2c3f", "buy", 150, "credited", "paid", "2026-12-10T18:30:00Z",
            "Banco Itaú", "trucopy.pagos", "TrucoPy S.A.", "+595 981 123456");
        var sellPaid = Req("67589ee09fb6e0f70c0a1b2e", "sell", 50, "paid", "paid", "2026-12-09T21:15:00Z",
            "Banco Continental", "jugador.cuenta", "Juan Pérez", "+595 971 654321");
        var sellRejected = Req("67589dd08ea5d0e60b09a01d", "sell", 300, "rejected", "rejected", "2026-12-08T10:00:00Z",
            "Banco Continental", "jugador.cuenta", "Juan Pérez", "+595 971 654321");
        var buyApproved = Req("67589cc07d94c0d50a08f90c", "buy", 75, "approved", "approved", "2026-12-07T16:20:00Z",
            "Banco Itaú", "trucopy.pagos", "TrucoPy S.A.", "+595 981 123456");

        var fixture = new TrucoWalletService.Snapshot
        {
            available = 297, held = 100,
            configuration = new TrucoWalletService.Configuration
            {
                minimumBuy = 5, minimumSell = 50, maximumAmount = 5000,
                buyPresets = new[] { 50, 60, 75, 100, 150, 200 }, sellPresets = new[] { 50, 100, 150, 200 },
                identificationRequired = true,
                paymentInstructions = new TrucoWalletService.PaymentInstructions
                { bank = "Banco Itaú", alias = "trucopy.pagos", holder = "TrucoPy S.A.", whatsapp = "+595 981 123456" }
            },
            requests = new List<TrucoWalletService.Request> { sellPaid, buyPending, sellRejected, sellReview, buyApproved, buyPaid }
        };

        Shot(TrucoWalletScreen.EditorPreview(4, fixture), "m4-01-history-compra-venta");
        Shot(TrucoWalletScreen.EditorPreview(0, fixture), "m4-02-wallet-recent");
        Shot(TrucoWalletScreen.EditorPreview(3, fixture, buyPending), "m4-03-purchase-status-whatsapp");
        Shot(TrucoWalletScreen.EditorPreview(3, fixture, sellReview), "m4-04-sale-status");
        Debug.Log("[M4 GALLERY] Rendered to " + Path.GetFullPath(Output));
        if (Application.isBatchMode) EditorApplication.Exit(0);
    }

    static void Shot(GameObject root, string name)
    {
        // The preview fills the notice line with an editor tag; hide it for the client screenshots.
        foreach (var t in root.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true))
            if (t.text.StartsWith("VISTA EDITOR", StringComparison.Ordinal)) t.text = "Saldo confirmado por el servidor";
        TrucoPlayerScreenGallery.Render(root, "__m4tmp");
        string from = "Artifacts/UI/PlayerGallery/__m4tmp.png";
        string to = Path.Combine(Output, name + ".png");
        if (File.Exists(to)) File.Delete(to);
        File.Move(from, to);
        UnityEngine.Object.DestroyImmediate(root);
    }
}
