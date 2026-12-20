Hi Armando,

Thank you for your feedback. Please find below the status of all corrections and the final APK.

**Corrections list (Dec 16) + Initial match synchronization**

| # | Item | Side | Status |
|---|------|------|--------|
| 1 | Audit Logs – "Recurso" shows the player's username (e.g. arma3333); transactions keep their codes | Backend / Web Admin | ✅ Done |
| 2 | New Truco logo with traditional Spanish playing cards (as per your reference image) | Game | ✅ Done |
| 3 | "JUGAR" above "MESA 1vs1" and "TORNEOS" | Game | ✅ Done |
| 4 | Terms – Section 3: "Cada Trucoin tiene un valor equivalente a G. 1.000…" | Game | ✅ Done |
| 5 | Rules – Section 4: "…No es un juego de azar" | Game | ✅ Done |
| 6 | Permanent package name `com.trucopy.game` | Game | ✅ Done |
| 7 | Editable Terms / Rules from the Admin Panel | — | Removed as per your decision |
| 8 | Initial match synchronization – card dealing, card display and turn timer now start at the same server time on both devices (1vs1 and tournaments) | Game | ✅ Done |

**Final APK**

| Setting | Value |
|---------|-------|
| Package name | `com.trucopy.game` |
| Version (versionName) | `1.0` (reset to the first official version) |
| Build number (versionCode) | `1` |
| Signing | Release build, signed with the permanent TrucoPy keystore (alias `trucopy`) |
| Build type | Release (Development Build off) |

Because the package name changed, Android treats this as a new app: please uninstall the old version and install this APK. Player accounts, balances and data are not affected, because they are stored on the server and players log in with their email and password as before.

The keystore file and its passwords will be shared with you only through a secure private channel. Please keep at least two backups. Every future update must be signed with this same keystore.

**Milestone 4 – remaining points (status)**

| # | Item | Side | Status |
|---|------|------|--------|
| 4 | Protection against duplicate operations – evidence | Backend | In progress (backend team) |
| 5 | Connection and session security – evidence | Backend | In progress (backend team) |
| 19 | arma1111 as the only SuperAdmin; admin@truco.com → Admin after your approval | Backend | In progress (backend team) |
| 21 | Test accounts removal list and reset procedure (nothing deleted without your approval) | Backend | In progress (backend team) |
| 22 | Full backup + restoration test | Backend | In progress (backend team) |
| 23 | Documentation – **Unity documentation** and **Photon documentation** | Game | ✅ Ready |
| 23 | Documentation – Admin Manual, Economy Guide, Backend/API, MongoDB, Deployment, Backup & Restore, Maintenance, Environment variables | Backend | In progress (backend team) |
| 24 | Unity source code and assets, final signed APK, permanent keystore | Game | ✅ Ready for handover |
| 24 | Backend + Web Admin source, server / MongoDB / Photon access, deployment configs | Backend | In progress (backend team) |
| 25 | Final security review – game client (no hardcoded credentials, HTTPS only, economy validated on server) | Game | ✅ Done |
| 25 | Final security review – server side + support procedure | Backend | In progress (backend team) |

The game-side documentation (Unity + Photon + APK build/signing guide) is attached as **Milestone4_Game_Handover**.

Please install the new APK and let us know your results.

Thank you!
