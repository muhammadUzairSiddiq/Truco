# TrucoPy – Game Technical Guide (Unity & Photon)

Version 1.0 (build 1) · Package `com.trucopy.game`

---

## 1. Overview

| Item | Value |
|------|-------|
| Engine | Unity 6000.7.1f1 (Unity 6.7), URP 2D |
| Platform | Android (IL2CPP, ARM64, minimum Android 8.0 / API 26) |
| Multiplayer | Photon PUN 2 |
| Backend API | `https://srv983121.hstgr.cloud/api` (HTTPS) |
| Other SDKs | Firebase, LeanTween, TextMeshPro |

---

## 2. Opening the project

1. Install **Unity Hub** and **Unity 6000.7.1f1** with **Android Build Support** (including OpenJDK and Android SDK & NDK).
2. In Unity Hub choose **Add → Add project from disk** and select the `TrucoCard` folder.
3. The first import takes several minutes. Use this exact Unity version, because a different version may cause compile errors.

---

## 3. Unity documentation

### Scenes (build order)

| Scene | Purpose |
|-------|---------|
| `InitScene` | Startup and loading |
| `LoginScreen` | Login, registration, email verification (OTP), password recovery, Terms acceptance |
| `MainMenu` | Lobby: 1vs1 tables, tournaments, wallet (Trucoins), profile, notifications |
| `Gameplay` | Truco match (1vs1 and tournament), spectator mode |

### Code structure (`Assets/`)

| Location | Responsibility |
|----------|----------------|
| `Scripts/GameManager.cs` | Dealing, hand scoring, Envido, Flor, Truco, Mazo, match end |
| `Scripts/TurnManager.cs` | Turns and turn timer |
| `Scripts/TrucoMatchRules.cs`, `TrucoRulePoints.cs`, `TrucoCardRules.cs` | Game rules and point tables |
| `Scripts/UIMANAGER.cs` | Gameplay UI and challenge buttons |
| `Scripts/OneVsOne/` | 1vs1 lobby, tables, entry fees, commission, refunds |
| `Scripts/Tournament*.cs`, `TrucoTournamentService.cs` | Tournaments and brackets |
| `Scripts/TrucoWallet*.cs` | Trucoin wallet, buying and selling (validated by the server) |
| `Scripts/TrucoLegalGate.cs` | Terms, Policies and Game Rules texts (Spanish / English) |
| `Scripts/UI/` | Theme, animations, dialogs, notifications |
| `__TrucoCard/Code/Core/TrucoCardAPI/` | Communication with the backend API |
| `Truco Assets/Logo.png` | Game logo |

### Configuration

- **Server address:** asset `TrucoApiEndpointsSO` (and `ApiConfig.cs`). Change it there to use another server, then build again.
- **Terms / Rules texts:** `Scripts/TrucoLegalGate.cs`. A new APK is needed after any text change.
- **Economy:** all balances, entry fees, prizes, commissions and refunds are calculated on the server. The game only displays them.

### Match synchronization

At the start of a match, both devices use a common start time based on the Photon server clock. They show the cards and start the turn timer at that same moment, in 1vs1 matches and in tournaments.

### Card dealing

In the current version, the host player's device shuffles the deck and deals the cards through Photon. The backend does not generate or validate the cards. The opponent's unplayed cards are not shown on screen, but both hands are present in the game data on both devices. Server-side dealing and validation would require a separate backend and Unity development phase.

---

## 4. Photon documentation

| Setting | Value |
|---------|-------|
| SDK | Photon PUN 2 |
| Settings file | `Assets/Photon/PhotonUnityNetworking/Resources/PhotonServerSettings.asset` |
| App ID (Realtime) | Stored in the settings file and on the Photon Dashboard |
| App Version | `trucopy-1.0.0` (players only match with the same app version) |
| Region | `sa` (South America). All players connect to the same region. |
| Authentication | The server issues a ticket before the player connects to Photon (`TrucoPhotonAuthentication.cs`) |
| Reconnection | Automatic reconnection to an ongoing match (`TrucoPunReconnectionManager.cs`) |

**Photon account:** the Photon application should be in your own Photon account (Dashboard → your app → Manage). Remove any developer accounts that are no longer needed. If the App ID ever changes, update `PhotonServerSettings.asset` and build a new APK.

**Plan / capacity:** check the CCU (concurrent users) limit of your Photon plan on the Dashboard and upgrade it when the number of simultaneous players grows.

---

## 5. Building the APK

1. Open the project and go to **File → Build Profiles → Android** (select **Switch Platform** if Android is not active).
2. **Player Settings → Other Settings**

   | Field | Value |
   |-------|-------|
   | Package Name | `com.trucopy.game` |
   | Version | `1.0` |
   | Bundle Version Code | `1` |
   | Scripting Backend | IL2CPP |
   | Target Architectures | ARM64 |
   | Minimum API Level | 26 |

3. **Player Settings → Publishing Settings**
   - Enable **Custom Keystore** and select `Keystore/trucopy-release.keystore`.
   - Alias: `trucopy`.
   - Enter the keystore password and the key password. Unity does not save them, so enter them each time the project is opened.
4. Make sure **Development Build** is **off**.
5. Click **Build** and choose the output file name, e.g. `TrucoPy_v1.0_b1.apk`.

### Future updates

- Always increase the **Bundle Version Code** (2, 3, 4…) and update the **Version** (1.0.1, 1.1…).
- Always sign with the **same keystore**. An APK signed with a different key cannot be installed over the existing app.
- For Google Play, enable **Build App Bundle (AAB)** in the Build Profile.

### Keystore safety

- Keep the keystore file and its passwords in at least two safe places, for example an encrypted drive and a password manager.
- Never publish them in a public repository or send them by email or chat.
- If the keystore is lost, the app can no longer be updated under the same package name.

---

## 6. Game security (client side)

- No passwords or secret keys are written in the game code.
- All communication with the server uses HTTPS.
- The economy (Trucoins, entry fees, prizes, refunds) is controlled by the server.
- Release builds are made with Development Build turned off.
