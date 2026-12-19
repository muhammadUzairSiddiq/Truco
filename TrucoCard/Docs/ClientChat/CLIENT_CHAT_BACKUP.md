# TrucoPy — Client Discussion Backup

Group: Armando (client / project owner), Adnan Jamil (backend + Admin Panel), Uxayr (Unity), Wahab.
Newest entries at the bottom. Older history: `Builds/Client-Message-*.txt` (local only, not in git).

---

## 1. APK v1.2.1 and the two server changes (Uxayr)

- APK v1.2.1 sent to Armando.
- Asked Adnan for 3 server changes (the Unity side was already in 1.2.1):
  1. Private room code: minimum 4 characters (was 6), maximum 48, for create and join.
  2. 1vs1 commission set by SuperAdmin: `GET /api/client/config` → `data.oneVsOneCommissionPercent` (5, 8 or 10; missing = 10%). The revision number must never go down.
  3. The server works out the prize per room: `prize = floor(entry × 2 × (100 − %) / 100)` (entry 100 → 190 / 184 / 180). It ignores the app's prize, saves `prize` and `commissionPercent` with the room, returns them in list/details/create/join, and pays the winner from the saved value.

## 2. Server update live (Adnan)

- Room code 4–48 characters. `oneVsOneCommissionPercent` returned (10, revision 1).
- `player-create` ignores the app's prize; the saved prize is returned everywhere (the join response now also includes `match`). The winner is paid from the saved prize.

## 3. Armando: Milestone 3D accepted, Freeze Wallet bug

- 5/8/10% commission tested OK. **Milestone 3D completed and paid.**
- Asked Uxayr to finish the Android performance checks (memory, FPS, battery, stability).
- Bug: a frozen wallet could still play paid 1vs1 matches (72 → 76 → 66). It must be blocked on the server for create and join. A match already in progress must settle safely.

## 4. Freeze Wallet fix (Adnan)

- Create, join and auto-join return **403 `WALLET_FROZEN`** before any Trucoins are taken. An active match finishes normally.
- Unity must show the message to the player.

## 5. Armando: two message issues

1. Frozen-wallet warning on 1vs1 create appeared in English. Spanish text:
   "Tu billetera está bloqueada. No podés crear ni ingresar a partidas con Trucoins. Contactá con soporte para más información."
2. Deleting a 1vs1 room showed "Sala eliminada. El reembolso está pendiente de confirmación." After the server confirms the refund, show:
   "Sala eliminada correctamente. Los Trucoins de tu inscripción fueron reembolsados a tu billetera."
   Both must follow the selected language.
- Team asked for the full Milestone 4 task list.

## 6. Armando: consolidated Milestone 4 checklist (final scope)

- **4A Security & anti-fraud:** JWT + renewal, backend permissions, HTTPS/WSS, rate limiting, replay protection; all money operations validated by the server; no duplicate payments/deductions; fraud detection, security logs, reconnection records; **password recovery** (no email was received).
- **4B Dashboard & reports:** online players, active matches/tournaments, economy stats (issued, active, circulating, commissions), CSV/Excel exports, basic reports, queries that match the database.
- **4C Manual buy/sell:** official payment details on Purchase Status (were empty); admin review and one-time manual credit with audit; sale requests visible in Withdrawal Center; statuses Pending / Under Review / Approved / Rejected / Paid; a rejected sale refunds exactly once; no withdrawals above the available balance; check the purpose of "Send Receipt".
- **4D Roles, documentation, handover:** Player / Moderator / Admin, with SuperAdmin only for Armando; roles enforced by the backend; audit records; Admin Manual, Economy Guide, technical docs; remove test accounts, hardcoded credentials and backdoors; full ownership and access; **final production APK + permanent signing keystore and credentials**; handover support.
- 3A–3D are complete and paid. Finished features need final checks only.
- Armando confirmed this is the final list: no new features, but bugs found in testing are fixed within the milestone.

## 7. Milestone 4 backend + Admin Panel live (Adnan)

- Withdrawal Center shows sale and purchase requests with all statuses; credits happen once; a rejected sale refunds once; audit records kept. "Official payment instructions" are set in the Withdrawal Center.
- Password recovery: a 6-digit code by email (needs a Unity update).
- Roles Player/Moderator/Admin/SuperAdmin; admin@truco.com is SuperAdmin (commission, maintenance, payment instructions, roles).
- Dashboard commission and Trucoin statistics. Docs are in the backend repo `docs/`.

### Unity contract sent to Uxayr
- `WALLET_FROZEN` (403) → localized text.
- `POST /matches/{id}/cancel-lobby-refund` is synchronous: 200 = refund done (`data.amount`, `data.wallet.available`).
- Forgot Password (code, not a link):
  - `POST /auth/forgot-password {email, language}` → 6-digit code (valid 15 min, 5 attempts)
  - `POST /auth/reset-password {email, code, newPassword, confirmPassword}`
  - `POST /auth/resend-password-reset {email}` (60 s cooldown)
  - Errors: `INVALID_CODE`, `CODE_EXPIRED`, `WEAK_PASSWORD` (min 8, upper + lower + number), `PASSWORD_MISMATCH`, `RATE_LIMITED`. After a reset, old sessions are logged out → go to login.
- Purchase requests return `bank`, `alias`, `holder`, `whatsapp`, `paymentNotes`; also in `GET /wallet/snapshot → configuration.paymentInstructions`. Every request has a `statusGroup` (pending, under_review, approved, rejected, paid).
- "Send Receipt" is for purchases only.
- Still to do: Android performance check, final production APK, signing keystore + passwords.

## 8. Armando: remaining Milestone 4 issues

1. In-game password recovery: no code arrives; build the code + new-password screen; use "Enviar código" instead of "Enviar enlace".
2. History must label each request "Compra" or "Venta", with amount, status and date.
3. "ENVIAR COMPROBANTE" must open the official WhatsApp number from the Admin Panel, ideally naming the purchase request. Purchases only.
4. SuperAdmin must move to Armando's own account; he must be able to change and recover his password himself.
5. Final checks: Android performance, signed production APK + keystore, full handover, security and permission tests.

## 9. Admin Panel password control (Adnan)

- "Change password" in the sidebar; "Forgot password?" on the login page (6-digit code).
- Process: Armando sends his Gmail → logs in once → it becomes the only SuperAdmin; admin@truco.com becomes Admin.
- Armando: will send the Gmail privately; wants to keep admin@truco.com temporarily until his access is verified.

## 10. Status update (Adnan)

- Armando's account (arma1111) has SuperAdmin; the old admin stays SuperAdmin until he confirms.
- The SuperAdmin account also works as a normal player (one active session per account).
- Pending on Unity: in-game Forgot Password ("Enviar código"), Compra/Venta in history, ENVIAR COMPROBANTE → WhatsApp, Android performance check, signed APK + keystore.
- Handover: transfer access, rotate credentials and remove test accounts after confirmation.

## 11. Armando: keeping communication in the group

- All technical communication stays in the group.
- He will test arma1111 (login, change/recover password, commission, maintenance, payment instructions, roles) and then confirm it as the only SuperAdmin.

## 12. Armando: two security points (latest)

1. Password recovery works in the Admin Panel, but **not in the Unity APK**: no email arrives when the code is requested in the game.
2. **A regular Player account can log in to the Admin Panel** and see tournament information. Only administrative roles may access the panel, and the backend must enforce this. *(Backend/Admin Panel: Adnan.)*

---

## Unity work after the latest messages (production release 1.0.0)

See `Docs/ClientChat/UNITY_M4_FINAL_FIXES.md` for the fix list, the release/keystore details and the stability report.

## 13. Production APK 1.0.0 sent (Uxayr, 2026-12-11)

- APK 1.0.0 (first production build, signed with the permanent release key). Old test installs must be uninstalled once.
- Fixed: in-game password recovery (code flow), Compra/Venta in history, ENVIAR COMPROBANTE → official WhatsApp, localized frozen-wallet message, confirmed room-delete refund message.

## 14. Armando: testing APK 1.0.0 (2026-12-12)

1. **Configurable minimum Trucoin amounts:** buy minimum is 5 and sell minimum is 50 now. The SuperAdmin should set both in the Admin Panel, enforced by the server, with no new APK.
2. **Tournament disconnection:** confirm that the "both players disconnect before the match" case is solved and tested.
3. **Spanish card art:** keep the suit-specific border cuts from the original Adobe/Inkscape files: Oros = continuous line, Copas = 1 gap, Espadas = 2 gaps, Bastos = 3 gaps. The **12 de Copa** is missing the small cup at the top.
4. **Starting balance:** new users start with 0 Trucoins (no welcome credit). Existing balances stay the same.
5. **Password recovery in the APK still does not work** (it works in the Admin Panel). Review the full flow: 6-digit code to the registered email, then reset.
6. **18+, rules and policies:** add a clear section for Terms / Rules of the game, Policies and other legal information. Confirm how it will work in the APK and/or the Admin Panel.

## 15. Armando: launch preparation

- **Dashboard:** "Total Coins" 14,813 vs "Trucoins in Circulation" 13,544 (difference 1,269). Adnan to explain both formulas.
- **Clean launch:** keep Armando's own player accounts (username, email, password, profile) but reset balances and statistics to 0. Keep arma1111 as SuperAdmin. Remove the developer test accounts, after Armando approves the list. Reset test matches, tournaments, commissions, purchases, sales and balances, but keep legitimate transactions and audit records.
- **Full database backup first. Nothing is deleted or reset without Armando's final approval.**

## 16. Adnan: backend update and cleanup report

- Done: configurable buy/sell minimums (SuperAdmin, enforced by the server); new accounts start with 0 Trucoins; dashboard aligned (Total Coins = available; Circulating = available + held); tournament disconnection already solved (automatic walkover, or cancel + refund); cleanup flow prepared (report → approval → backup → reset, with history archived, not deleted).
- Scope note: points 1, 4 and 6 were outside the agreed Milestone 4 scope. 1 and 4 were done as a courtesy; 6 (18+ / terms) would be additional work.
- Unity side (Uxayr): card designs and the 18+ / terms screens (the legal text must come from Armando).
- Cleanup report (read-only):
  - **Keep:** armacosta1111 (SuperAdmin), armacosta255 (Admin), armacosta955, armacosta555, armacosta3333, armacosta2222, benitezbenitez92, benitezalderete92, noelia444alderete, derlisdiazacosta@gmail.com, admin@truco.com (becomes a normal Admin).
  - **Remove:** tester1–8@trucotest.com, developer accounts (adnanjamildev, uzairsiddiq935, muhammaduzairsiddiq, uzairsoftwareengineer, musiddique935, musiddique, gamedevelopment112233, shayanofficeal, imrannofficeal, samizafar100, samizafar2000), user@gmail.com, abc@gmail.com, aaaaaa@gmail.com, the three "trucop…" accounts, cipir99588@gxuzi.com, gidegeg572@codgal.com.
  - Questions for Armando: is derlisdiazacosta@gnail.com a typo duplicate (remove?); are alinach@gmail.com and bigeyes935@gmail.com his (keep) or test (remove)?; two sale requests still hold 150 + 50 Trucoins (mark Paid/Rejected first, or reset to 0).
  - After approval: full backup → maintenance mode → reset (balances, wins and losses set to 0; matches, tournaments, transactions, purchases/sales and commissions archived; audit logs and settings kept).

## 17. Uxayr: APK 1.0.1 (2026-12-12)

- Password recovery retested on video against the live server (works end to end).
- Espadas borders fixed to 2 gaps; cup added to the 12 de Copa; Oros/Copas/Bastos confirmed correct.
- 18+ confirmation and Terms / Rules / Policies screen added with provisional text, waiting for Armando's final legal text.
- Test account `trucopyqa1212` added to Adnan's removal list.

## 18. Armando: testing APK 1.0.1 (2026-12-12)

- **Old in-game "Truco Admin" still opens** after logging in with the account whose password was changed (All Tournaments, Add New Tournament, Panel en vivo, Control / kill switch; some screens empty or showing server errors). Admin/SuperAdmin accounts must use the APK as normal players; admin work only in the secure web panel. Also check the password change did not alter the account role or routing.
- **Cards:** 12 de Copa now correct. Border lines are now too faint; make the top/bottom lines clearly visible again (Oro continuous, Copa 1 central gap, Espada 2 gaps, Basto 3 gaps).
- **Data/cleanup questions (backend):** Admin Panel shows zero players/Trucoins, but player accounts still show old Pending/Paid/Credited requests. Confirm what was reset vs archived and whether old requests can still affect balances. Keep his player accounts, credentials and SuperAdmin; reset balances/stats only after his approval. Add to the proposed cleanup list: derlisdiazacosta@gnail.com (typo duplicate), alinachagmail.com and bigeyes935@gmail.com (not his). Nothing deleted until he approves the final list. Explain the Total vs Available coins discrepancy and what happened to the 150 and 50 Trucoin sale requests (no coins left reserved). No more permanent deletions/resets without his confirmation; prefers finishing tests with existing data or a separate test environment.
- **Android developer verification 2027:** confirm final package name, release certificate SHA-256, whether TrucoPy is registered; registration and ownership should stay under his own developer account while keeping the production signing key. Keystore and passwords to be transferred privately, not in the WhatsApp group.

## 19. Adnan (2026-12-12)

Configurable minimums, 0 starting balance and tournament disconnection handling are live. Cleanup report waiting for Armando's approval; trucopyqa1212 added to the removal list. Nothing reset until Armando approves and a full backup is taken.

## 20. Armando / Adnan: dashboard zeros (2026-12-12, 8:49–8:51 PM)

- Armando: panel shows 0 players/Trucoins/stats although players still see old requests; keep everything unchanged. Correction: the account is alinach@gmail.com (not alinachagmail.com); it and bigeyes935@gmail.com are not his.
- Adnan: nothing was reset, archived or deleted (checked production DB). Zeros came from one-session-per-account: the game login ended the panel session and the panel showed zeros. Fixed 15:48 UTC: panel and game keep separate sessions; an ended panel session now signs out with a message. The 150 + 50 sale requests are still active and held. Total vs Available now use the same accounts (Total = available; Circulating = available + held). Removal list proposal: derlisdiazacosta@gnail.com, alinach@gmail.com, bigeyes935@gmail.com, trucopyqa1212; nothing deleted until approval and full backup. Uxayr to confirm package name and SHA-256.

## 2026-12-16 — Armando: final corrections before APK delivery

1. Admin panel audit logs: "Recurso" column should show the player's username (e.g. arma3333) instead of the internal user ID; transactions keep their transaction codes.
2. Improve the Truco logo with more realistic traditional Spanish playing cards (reference image).
3. Main menu: add "JUGAR" above "MESA 1vs1" and "TORNEOS".
4. Terms section 3: "Cada Trucoin tiene un valor equivalente a G. 1.000 (mil guaraníes paraguayos). Es decir, 1 Trucoin = G. 1.000".
5. Rules section 4: "El Truco es un juego en el que predominan la habilidad, la estrategia y la toma de decisiones de los jugadores. No es un juego de azar".
6. Android package: change com.OctalGames.ArgentininanTruco to its own permanent name such as com.trucopy.game (for Android Developer Verification under the client's account), keeping backend, accounts and signing key.
7. Asked whether Terms/Rules/Policies can be edited by SuperAdmin from the web admin panel.

Adnan (Dec 16): point 7 is a new feature outside the current milestone. Point 6: package can change before launch; backend and accounts are not affected (email/password login); the same signing key can be used.

Unity side (Dec 18): points 3, 4, 5, 6 done in build 0.1 (versionCode 1), package com.trucopy.game. Points 1 (web admin) and 2 (logo artwork) pending.
