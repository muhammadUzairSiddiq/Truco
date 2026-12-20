# TrucoPY – Milestone 4 Game (Unity) Handover

Date: 2026-12-20 · Version 1.0 (build 1)

---

## 1. Task split – remaining 8 points

### ✅ GAME / UNITY SIDE (done by game team)

| # | Item | Status |
|---|------|--------|
| 3 | "JUGAR" badge above MESA 1vs1 / TORNEOS (`TrucoPlayTileBadge.cs`) | ✅ Done |
| 4 | Terms §3: 1 Trucoin = G. 1.000 (ES + EN, `TrucoLegalGate.cs`) | ✅ Done |
| 5 | Rules §4: "No es un juego de azar" (`TrucoLegalGate.cs`) | ✅ Done |
| 2 | New Truco logo with traditional Spanish cards (from client reference, native aspect ratio via `TrucoRawImageAspect.cs`) | ✅ Done |
| 6 | Permanent package name `com.trucopy.game` | ✅ Set |
| — | Version reset: `bundleVersion 1.0`, `versionCode 1` | ✅ Set |
| 24 | Permanent Android keystore `Keystore/trucopy-release.keystore` (alias `trucopy`) | ✅ Created & linked in Player Settings |
| 23 | Unity documentation | ✅ Section 3 below |
| 23 | Photon documentation | ✅ Section 4 below |
| 24 | Unity source code + assets (this repo) | ✅ Ready for handover |
| 24 | Final signed APK | ✅ Build steps in Section 2 (built manually) |
| 25 | Client-side security check (no hardcoded passwords, HTTPS-only API) | ✅ Section 5 |
| 8 | Initial match sync – both devices reveal cards and start the turn timer at the same Photon server time (`PhotonNetwork.Time` + 1.2 s, sent with the deal event), 1v1 + tournaments | ✅ Fixed (`GameManager.SetCards / ScheduleSyncedDealReveal`) |

### 🔧 BACKEND SIDE (to be handled by backend team)

| # | Item |
|---|------|
| 1 | Web Admin Panel audit logs: "Recurso" column shows player username (e.g. arma3333) instead of user ID; transactions keep their codes – ✅ done |
| 4 | Duplicate-operation protection (idempotency keys, atomic Mongo transactions for deductions, prizes, credits, refunds) – evidence |
| 5 | JWT + refresh tokens, HTTPS/WSS, endpoint authorization, rate limiting, replay protection, server-side validation – evidence |
| 19 | `arma1111` = only SuperAdmin; `admin@truco.com` → normal Admin (after client approval) |
| 21 | List of test accounts to remove + reset procedure (balances, stats, matches, tournaments, commissions, purchases, sales). Nothing deleted without client approval |
| 22 | Full MongoDB backup + restore test in separate environment – evidence |
| 23 | Admin Manual, Economy Guide, Backend/API docs, MongoDB docs, Deployment guide, Backup & Restore guide, Maintenance guide, Environment variables |
| 24 | Backend + Web Admin Panel source, server / MongoDB / Photon dashboard access, deployment configs |
| 25 | Server-side backdoor / hardcoded credentials / dev accounts / permissions review; critical-bug support procedure |

---

## 2. Building the signed APK

1. Open the project in **Unity 6000.7.1f1** (Android Build Support installed).
2. *File → Build Profiles → Android* → Switch Platform.
3. *Player Settings → Other Settings*: Package Name `com.trucopy.game`, Version `1.0`, Bundle Version Code `1`. Scripting Backend IL2CPP, ARM64, Min SDK 26.
4. *Player Settings → Publishing Settings*: Custom Keystore ✔ → `Keystore/trucopy-release.keystore`, alias `trucopy`. Enter keystore & key password (shared privately).
5. Build → output `TrucoPY_v1.0_b1.apk`.
6. For every future release: increase **Bundle Version Code** (2, 3, …) and Version (1.0.1, …). Always sign with the same keystore – otherwise updates will not install over the existing app.

> Keystore + passwords must be sent to the client only through a secure private channel and backed up in at least 2 places. Losing it means the app can never be updated under the same package.

---

## 3. Unity documentation

**Engine:** Unity 6000.7.1f1, URP 2D, Android (IL2CPP, ARM64).
**SDKs:** Photon PUN 2, Firebase, PlayFab SDK, LeanTween, TextMeshPro.

### Scenes
| Scene | Purpose |
|-------|---------|
| `LoginScreen` | Login, register, OTP, password recovery, legal gate |
| `MainMenu` | Lobby, 1v1 rooms, tournaments, wallet (Trucoins), profile, club, notifications |
| `Gameplay` | Truco match (1v1 & tournament), spectator mode |
| `AdminScene` | In-app admin dashboard / control center |

### Code layout (`Assets/`)
| Folder / file | Responsibility |
|---------------|----------------|
| `Scripts/GameManager.cs` | Hand scoring, Mazo, Flor, Envido, match end |
| `Scripts/TurnManager.cs`, `TrucoMatchRules.cs`, `TrucoRulePoints.cs`, `TrucoCardRules.cs` | Turns, rules, point tables |
| `Scripts/UIMANAGER.cs` | Challenge buttons / gameplay UI state |
| `Scripts/NetworkManager.cs`, `TrucoPunChallenges.cs`, `TrucoPunReconnectionManager.cs` | Photon networking, challenges, reconnection |
| `Scripts/OneVsOne/` | 1v1 lobby, room list, match lifecycle, commission, refunds |
| `Scripts/Tournament*`, `TrucoTournamentService.cs` | Tournament brackets, status, polling |
| `Scripts/TrucoWallet*.cs` | Trucoin balance, buy/sell UI (server-authoritative) |
| `Scripts/Admin/` | Admin operations, audit log, maintenance mode |
| `Scripts/UI/` | Theme, motion, dialogs, notifications |
| `__TrucoCard/Code/Core/TrucoCardAPI/` | HTTP API client (`ApiController`, `ApiConfig`, `TrucoApiEndpointsSO`) |
| `__TrucoCard/Code/Core/ClientSettings/` | Client settings & Photon region ScriptableObjects |

### Configuration
- **API base URL:** `https://srv983121.hstgr.cloud/api` (`ApiConfig.cs` / `TrucoApiEndpointsSO`). Remote config: `/api/client/config`.
- Change server = edit the `TrucoApiEndpointsSO` asset, rebuild.
- All balances, prizes and commissions are calculated on the backend; the client only displays results.

---

## 4. Photon documentation

| Setting | Value |
|---------|-------|
| SDK | Photon PUN 2 |
| Settings asset | `Assets/Photon/PhotonUnityNetworking/Resources/PhotonServerSettings.asset` |
| App ID (Realtime) | `7667f450-…a887` (full ID in asset; client's Photon dashboard) |
| App Version | `trucopy-1.0.0` (players on different versions never match) |
| Fixed Region | `sa` (South America) – all players must be in the same region to match |
| Authentication | `TrucoPhotonAuthentication.cs` – backend issues a ticket (app version/region) before connect |
| Reconnection | `TrucoPunReconnectionManager.cs` |

**Handover:** transfer the Photon application to the client's Photon account (Dashboard → App → Transfer / add client as admin) and remove developer accounts afterwards. If the App ID changes, update `PhotonServerSettings.asset` and rebuild.

A separate staging Photon App ID can be set in `TrucoDevelopmentSettings` (development only; not used in release builds).

---

## 5. Client-side security review (point 25 – game part)

- No hardcoded user/admin passwords found in game scripts.
- `TrucoClientSettingsSO.apiKey` is empty in code.
- All API calls go over **HTTPS**.
- Economy logic (deductions, prizes, refunds) is server-side; the client cannot change balances.
- Before final build: make sure development/QA tools (`TrucoDevelopmentBot`, `TrucoQaNetworkDrop`, `TrucoQaRecoveryAutopilot`, Unity Logs Viewer) are disabled in the release build.
