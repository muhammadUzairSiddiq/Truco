using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Batch-mode captures of the Milestone 3D review fixes (profile wallet, create room, back buttons).
/// Usage: Unity -batchmode -projectPath . -executeMethod TrucoMilestone3DFixGallery.Capture -galleryTag after</summary>
public static class TrucoMilestone3DFixGallery
{
    const string GalleryDir = "Artifacts/UI/PlayerGallery";
    const string OutRoot = "Artifacts/UI/M3D-Fixes";

    public static void Capture()
    {
        string tag = "after";
        var args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-galleryTag") tag = args[i + 1];
        string outDir = Path.Combine(OutRoot, tag);
        Directory.CreateDirectory(outDir);
        Directory.CreateDirectory(GalleryDir);

        var scene = EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity", OpenSceneMode.Single);
        var canvas = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Canvas>(true)).First(c => c.isRootCanvas);
        var main = canvas.transform.Find("MAIN"); var nav = main.Find("Bottom Navigation Panel");
        var buttons = nav.GetComponentsInChildren<Button>(true);
        var ordered = new[] { buttons.Single(b => b.name.EndsWith("Menu")), buttons.Single(b => b.name.EndsWith("Tournament")), buttons.Single(b => b.name.Contains("Profile")), buttons.Single(b => b.name.EndsWith("Notification")) };
        var layout = nav.gameObject.AddComponent<TrucoBottomNavLayout>(); layout.Refresh();
        void Tab(string name, int index)
        {
            foreach (Transform child in main) child.gameObject.SetActive(child == nav || child.name == name);
            MainMenuNavBarVisuals.Apply(ordered[0], ordered[1], ordered[2], ordered[3], index);
        }
        void Shot(string file)
        {
            TrucoPlayerScreenGallery.Render(canvas.gameObject, file);
            File.Copy(Path.Combine(GalleryDir, file + ".png"), Path.Combine(outDir, file + ".png"), true);
        }

        TrucoProfilePresentation.Ensure(main); TrucoProfilePrefsBarUi.EnsureOnProfilePanel(main);
        Tab("Profile Panel", 2); Shot("m3d-01-profile-wallet");

        var rooms = main.Find("Room List Panel"); var scroll = rooms.GetComponentInChildren<ScrollRect>(true);
        Truco1v1SceneUiWiring.PolishRoomListShell(rooms.gameObject, scroll);
        Truco1v1SceneUiWiring.EnsureRoomListRefreshButton(rooms);
        Tab("Room List Panel", 0); Shot("m3d-02-room-list-back");

        var create = main.Find("Room Creation Panel"); TrucoMenuTheme.Background(create);
        var host = Truco1v1SceneUiWiring.GetOrCreateFormHost(create, 300, 220, 24);
        var panel = TrucoRuntimeUiBuilders.EnsureCreateRoomForm(create, 1.1f, host);
        Truco1v1SceneUiWiring.PolishRoomCreationHeader(create, host);
        Tab("Room Creation Panel", 0);
        panel.Open(_ => { });
        Shot("m3d-03-create-room-public");

        // Real user path: tap "Privada" (fires the same listeners as a touch).
        var priv = create.GetComponentsInChildren<Toggle>(true).FirstOrDefault(t => t.GetComponentInChildren<TMPro.TMP_Text>(true)?.text == TrucoTextosClient.Privada);
        if (priv != null) priv.isOn = true;
        else Debug.LogWarning("[M3D GALLERY] Privada toggle not found");
        Shot("m3d-04-create-room-private");

        // Server-driven commission: SuperAdmin picks 8 % → preview for entry 100 shows 184.
        TrucoOneVsOneCommission.ApplyFromServer(8);
        var fee100 = create.GetComponentsInChildren<Toggle>(true).FirstOrDefault(t => t.GetComponentInChildren<TMPro.TMP_Text>(true)?.text == "100");
        if (fee100 != null)
        {
            var feeScroll = fee100.GetComponentInParent<ScrollRect>();
            if (feeScroll != null) feeScroll.verticalNormalizedPosition = 0f;
            fee100.isOn = true;
        }
        Shot("m3d-05-commission-8pct-preview");
        TrucoOneVsOneCommission.ApplyFromServer(10);

        // Existing rooms keep the prize the server stored when they were created.
        var listScroll = rooms.GetComponentInChildren<ScrollRect>(true);
        Truco1v1SceneUiWiring.EnsureScrollContentLayout(listScroll.content);
        foreach (Transform child in listScroll.content.Cast<Transform>().ToArray()) TrucoMenuTheme.DestroyUI(child.gameObject);
        var samples = new[] { ("Sala promo 5%", 190), ("Sala 8%", 184), ("Sala 10%", 180) };
        for (int i = 0; i < samples.Length; i++)
        {
            var row = TrucoRuntimeUiBuilders.CreateRoomRowTemplate(listScroll.content);
            row.gameObject.SetActive(true);
            row.Bind(new Player1v1Match { _id = "srv-room-" + i, name = samples[i].Item1, cost = 100, prize = samples[i].Item2, isPublic = true, type = "public", withFlor = true, targetScore = 15, playerCount = 1, maxPlayers = 2, players = new[] { new User { _id = "host" + i, username = "Jugador" } } }, (m, r) => { }, false);
        }
        Tab("Room List Panel", 0); Shot("m3d-06-rooms-server-prize");

        TrucoProfilePrefsBarUi.ResetForLeavingMainMenu();
        Debug.Log("[M3D GALLERY] Captured to " + outDir);
        EditorApplication.Exit(0);
    }
}
