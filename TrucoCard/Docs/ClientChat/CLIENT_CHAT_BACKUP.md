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
