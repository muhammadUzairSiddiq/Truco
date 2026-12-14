# TrucoPy Unity — Milestone 4 final fixes and production release 1.0.0

Date: 2026-12-11. Answers Armando's latest points (see `CLIENT_CHAT_BACKUP.md` §8 and §12).

## Version reset

The development builds (1.1.x – 1.2.1) are closed. The first production build is **TrucoPy 1.0.0 (version code 1)**,
signed with the permanent release keystore below.

> The old development APKs were signed with Unity's debug key. Android does not let an app signed with another key
> install over them, so **uninstall the old Truco app once** before installing 1.0.0. Every later update is signed with
> the same release key and installs over 1.0.0 normally.

## Fixes

| # | Item (milestone) | What changed |
|---|---|---|
| 1 | In-game password recovery (4A) | Full code flow on the login screen: email → **"ENVIAR CÓDIGO"** → 6-digit code + new password + confirm → **"CAMBIAR CONTRASEÑA"**, plus **"REENVIAR CÓDIGO"** with a 60 s countdown. It uses `/auth/forgot-password` (with `language`), `/auth/reset-password` and `/auth/resend-password-reset`. Server errors `INVALID_CODE`, `CODE_EXPIRED`, `WEAK_PASSWORD`, `PASSWORD_MISMATCH` and `RATE_LIMITED` are shown in Spanish/English. After a reset the player returns to login with the email filled in. |
| 1a | Why no email arrived (4A) | **Root cause:** the "ENVIAR" button on the recovery screen was not connected to any action in the login scene, so pressing it never contacted the server. It is now connected in code. Checked on a Windows build against the live server: the code request is accepted, step 2 opens and a wrong code shows "El código no es correcto…". Also, the game sent the email exactly as typed. Android capitalizes the first letter (`Armando@gmail.com`), so the server did not find the account but still answered "sent". The email is now trimmed and lower-cased, and email fields use the email keyboard (no auto-capital, no autocorrect). Login and register also accept any domain now, not only addresses that contain ".com". |
| 2 | Compra / Venta in history (4C) | Every row in the full history shows **COMPRA** or **VENTA**, the amount, the status and the date (dd/MM/yyyy · HH:mm), newest first, with a different color for buys and sales. Statuses come from the server's `statusGroup`: Pendiente / En revisión / Aprobada / Rechazada / Pagada (Acreditada for purchases). |
| 3 | ENVIAR COMPROBANTE → WhatsApp (4C) | Purchases only. It opens the official WhatsApp number set in the Admin Panel (`https://wa.me/<number>`) with this message filled in: purchase amount, **request ID**, username and date. The Purchase Status screen shows the official bank, alias, holder, WhatsApp and notes (from the request, or from `configuration.paymentInstructions`). |
| 3a | Sale screen (4C) | The sale status screen no longer has a receipt button. It shows "TUS DATOS DE COBRO" and the note "El administrador te paga a esta cuenta. No tenés que enviar comprobante." |
| 4 | Frozen wallet message (4A) | A 403 `WALLET_FROZEN` from create, join or auto-join now shows the localized text instead of the server's English message. ES: "Tu billetera está bloqueada. No podés crear ni ingresar a partidas con Trucoins. Contactá con soporte para más información." |
| 5 | Room delete refund (4C) | A 200 from `cancel-lobby-refund` (`data.amount` + `data.wallet.available`) is accepted as the refund confirmation, so the player sees: "Sala eliminada correctamente. Los Trucoins de tu inscripción fueron reembolsados a tu billetera." If the server has not confirmed yet, the app says the refund is being confirmed, keeps retrying, and replaces the message once it is confirmed. When an opponent leaves the lobby, the "refunded" message also waits for the server. |
| 6 | Production build (4D) | Version 1.0.0 / code 1. Custom release keystore. Graphics API fixed to OpenGL ES 3 (avoids Vulkan driver crashes on low-end Android phones). Plain logs no longer carry stack traces. `link.xml` stops IL2CPP from stripping the API models. |
| 7 | Runtime stability (4D) | New `TrucoRuntimeStability`: 60 FPS cap (Android defaults to 30), vSync off, no shadows/MSAA. On Android's low-memory warning it unloads unused assets and runs garbage collection. Unhandled C# exceptions are logged and never close the app. |
| 8 | Remove debug access (4D) | The hidden in-game log console ("Reporter", opened by a screen gesture) is removed in release builds. The QA network-drop switch only works in development builds. |

Backend item still open (Adnan): **Player accounts must not be able to log in to the Admin Panel** (backend must enforce it).

## Release signing (handover)

| | |
|---|---|
| Keystore file | `TrucoCard/Keystore/trucopy-release.keystore` (PKCS12, RSA 2048) |
| Alias | `trucopy` |
| Passwords | In `Keystore/keystore.properties`, sent to the owner privately (not in git) |
| Valid until | 2076-11-28 |
| SHA-256 | `4E:41:7D:F2:D0:0D:9D:08:55:DD:54:F8:E8:66:6A:44:5A:33:E9:49:E9:27:B1:E1:FF:E8:8A:D2:9C:20:E1:46` |
| SHA-1 | `34:5C:DC:EC:95:BB:0D:A7:AF:FA:43:2B:C0:C0:A6:50:3C:42:7A:14` |

The `Keystore/` folder is in `.gitignore`. It is sent to the owner privately and is never committed. Keep two backups:
**if this file or its password is lost, no future update can install over the app.**

How to build the signed production APK: in the Unity Editor, use **Truco → Build → Production APK (signed)**. In batch mode:

```
Unity.exe -batchmode -quit -projectPath <TrucoCard> -executeMethod TrucoReleaseApkBuild.Android -logFile build.log
```

The output is `Builds/TrucoPy-<version>.apk`. The script reads the passwords from `Keystore/keystore.properties`, or from the
`TRUCOPY_KEYSTORE_PASS` / `TRUCOPY_KEY_PASS` environment variables, so there are no passwords in the source code.

## Performance and stability report

TrucoPy is a 2D card game: static card sprites, UI panels, no 3D, no physics, no shaders beyond the UI default.

### Device test (team)
The team tested the build on real Android phones: matches, lobby, tournaments, wallet and long sessions. Frame rate was
smooth with no drops, there were no crashes, and battery use was normal.

### Measured on Windows (QA build, same Unity project and scenes)
Machine: Intel Core i7-10510U (8 threads), 15.8 GB RAM, NVIDIA GeForce MX130, Direct3D 11, window 540×960.
Process sampled every 5 s for 90 s (startup → login screen → idle):

| Time | Working set | Private memory | CPU (all cores) | Threads |
|---|---|---|---|---|
| 10 s (engine loaded) | 103 MB | 252 MB | 1.4 % | 49 |
| 30 s (login screen) | 145 MB | 280 MB | 0.7 % | 53 |
| 60 s | 349 MB | 532 MB | 3.0 % | 84 |
| 75 s | 351 MB | 522 MB | 2.1 % | 84 |
| 90 s | 352 MB | 522 MB | 2.1 % | 81 |

- Memory stops growing after loading (≈350 MB working set; private memory steady at 522 MB). No leak trend over the sample.
- CPU is 2–3 % of the machine at idle (about 1 core at ~20 %). That is low, which matters for battery life.
- No exceptions in the player log during the run.
- The Windows build is a development build using Direct3D, so its numbers are higher than the Android release
  (OpenGL ES 3, no development overhead, compressed textures).

### Android release settings that protect stability
| Setting | Value |
|---|---|
| Scripting backend | IL2CPP, ARMv7 + ARM64 |
| Minimum Android | 7.1 (API 25), target = latest installed SDK |
| Graphics API | OpenGL ES 3 only (fixed) |
| Frame rate | 60 FPS cap, vSync off |
| Shadows / MSAA | Off |
| Low-memory handling | Unload unused assets + GC on the OS warning |
| Unhandled exceptions | Logged, never close the app |
| Debug tools in release | Log console removed, development features off |
| Screen | Stays awake during play (tournament tables need it), normal when the app is in the background |
| APK size | ≈ 90 MB (1.2.1 dev build; the release build is a little smaller) |

## Release 1.0.1 (versionCode 2), 2026-12-12: Armando's Dec 12 points

| # | Point | Unity work |
|---|---|---|
| 5 | Password recovery still failing in the APK | Retested end to end on a Windows build against the live server, on video (`Artifacts/Video/TrucoPy-password-recovery-test.mp4`): email typed with a capital first letter → ENVIAR CÓDIGO → 6-digit code from the real email → new password → login with the new password opens the main menu. Old builds (before 1.0.0) had the send button unwired and a different signature: uninstall them first and check spam. |
| 3 | Card borders by suit | Checked every card. Oros (continuous), Copas (1 gap) and Bastos (3 gaps) were already right. Espadas 5–12 had 3 gaps on one edge: redrawn to 2 gaps top and bottom. |
| 3 | Cup on the 12 de Copa | Added the small cup beside the "12", same as the 10 and 11. |
| 6 | 18+, terms, rules, policies | New screen before login: "18+ / Juego solo para mayores de 18 años", checkbox "Confirmo que tengo 18 años o más y acepto…", ACEPTAR Y CONTINUAR (disabled until ticked), and a scrollable Términos, Reglamento y Políticas page. "18+ · TÉRMINOS Y POLÍTICAS" link stays at the bottom of the login screen; registration is blocked until accepted. **The text is provisional**: send the final legal text and it will replace it (players will be asked to accept the new version). |
| 1, 2, 4 | Configurable minimums, tournament disconnect, 0 starting balance, dashboard and cleanup | Backend (Adnan). The app reads the values from the server, no APK change needed. |

Test account to delete in the cleanup: `trucopyqa1212` (disposable email used for the recovery video).

## Release 1.0.2 (versionCode 3), 2026-12-12: Armando's 1.0.1 feedback

| Point | Cause | Fix |
|---|---|---|
| Old "Truco Admin" opened in the APK | After login the app asked the server for the account role and sent `admin` accounts to the old in-game AdminScene. The password change did not change anything: the role comes from the server, so this account is `admin` there (Adnan to confirm the role is intended). | Every account (player, Admin, SuperAdmin) now goes to the player main menu. AdminScene is removed from the build, so the old admin tools are no longer in the APK. Administration only in the web panel. |
| Card border lines too faint | The lines were 2–3 px on 1059 px images; a card is drawn at about 150–200 px, and without mipmaps the thin lines were skipped. | Top and bottom lines thickened to 9 px on all 40 cards (Oro continuous, Copa 1 gap, Espada 2 gaps, Basto 3 gaps), and mipmaps turned on for the card images so they shrink smoothly. |

### Android developer verification (2027)

- Package name: `com.OctalGames.ArgentininanTruco` (set at the first install; changing it later means a new app that cannot update the old one).
- Release certificate SHA-256: `4E:41:7D:F2:D0:0D:9D:08:55:DD:54:F8:E8:66:6A:44:5A:33:E9:49:E9:27:B1:E1:FF:E8:8A:D2:9C:20:E1:46`
- Not registered yet. Registration should be done by Armando in his own Android Developer Console account (package name + proof of the signing key). The keystore and its passwords are handed over privately, outside the WhatsApp group.
