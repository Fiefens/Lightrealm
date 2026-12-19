# Lightrealm Online — Implementation Plan

This plan takes the existing realm server (Steam accounts, unrated/published/official lists, 1–5 ratings) to the
design in [ARCHITECTURE.md](ARCHITECTURE.md). There are seven phases, and each one ends in a **gate**: work stops
there until the gate passes and you've signed it off. The server phases (S1–S3) don't depend on the game client, so
the client work (S4) can start once S1's API is fixed.

Test conventions follow the existing ones. The Python suites live in `LightrealmServer/Tools/`, and the game-side
checks run through `Tools/servercheck.sh`. Email codes in tests are read from `data/outbox/` (`LR_EMAIL=outbox`).

---

## S1: Email accounts and 2FA (server)

**Build**
- Schema: the new `accounts` columns, and the `devices`, `email_codes`, `auth_events` and `legal_acceptances` tables.
  Add a `schema_version` table with numbered migrations; this is the first one.
- `Passwords.cs`: PBKDF2-SHA256 hashing at 600k iterations, rehash on sign-in, a bundled list of the 10k most common
  passwords to refuse.
- `Email.cs`: `IEmailSender` with Outbox, Smtp and HttpApi senders, plus the templates (verify, sign-in code, reset,
  username reminder, password changed, email changed). Config: `LR_EMAIL=outbox|smtp|api`, `LR_SMTP_*`,
  `LR_MAIL_FROM`.
- `Accounts.cs`: signup, verify, login (password → challenge or session), code check, device tokens and resume,
  forgot password and reset, forgot username, logout and logout-all, change password, change email in two steps,
  device list and revoke, delete account.
- `/api/auth/*` rate-limit policy (per IP and per target), lockout escalation, generic recovery answers.
- Admin bootstrap: `LR_ADMIN_EMAIL` makes that account admin once its email is verified. `--bootstrap-admin <email>`
  CLI for a fresh box. Admin sessions are always `mfa=1`, last 8 hours, and have no device token.
- `LR_AUTH=email|both`: Steam `/api/auth` only with `both`. `steam_id` becomes nullable.
- Existing tests: `betatest.py` and `scaletest.py` move to email sign-in through a helper (`dev` mode keeps a
  shortcut: `LR_AUTH_DEV_SKIP_CODE=1` for the scale test only).

**Gate S1:** a new `Tools/authtest.py` passes all of these:
- signup → verify → login on a new device asks for a code; a trusted device doesn't
- wrong code ×5 kills the challenge; an expired code is refused
- resend cooldown; reset password revokes sessions and devices; forgot-username emails the right name
- recovery answers are identical for an existing and a missing account; the rate limits trip
- admin sign-in always asks for a code, and admin endpoints refuse a session without `mfa`
- email change notifies the old address; account delete erases the email
- `betatest.py` and `scaletest.py` still pass

## S2: Lists, moderation and ratings (server)

**Build**
- Rename `published` → `featured` (`list` values, endpoints `publish`→`feature` and `flagged`→`nominations`; the old
  routes are removed, since there is no production client yet).
- `nominations` table: moderator nominate with a note, several backers, admin feature / decline with a note,
  unfeature, "feature whole series" (once S3 lands). Moderator restore of their own removals. Reports list and handle
  endpoints.
- Ratings: `lore` and `gameplay` 0–5, `balance` −100…+100. Allowed on all lists after completion. Cached aggregates
  on `realms` (averages, count, 5-bucket histogram), updated in the same transaction as the rating.
- Quality score: Bayesian average plus the balance penalty (ARCHITECTURE §6), recomputed by the existing
  `RefreshQuality` timer.
- Legal documents: `GET /api/legal/{doc}` (versioned text files in `data/legal/`), `POST /api/legal/{doc}/accept`.
  Signup records Terms and Privacy. `/api/me` reports accepted versions, so the client knows when to re-show the
  Unrated notice.
- `GET /api/admin/stats`.

**Gate S2:** `betatest.py` extended and passing on all of these:
- full nominate → feature → update → re-review → approve cycle
- decline returns the realm to unrated with the note visible to moderators
- a moderator cannot feature, appoint, or touch the admin
- ratings: 0 is accepted, 6 and −101 are refused; you can't rate before completing; aggregates match a recompute from
  scratch; balance labels appear at 5+ ratings
- disclaimer acceptance round-trips and a version bump re-requires it

## S3: Series and progression (server)

**Build**
- `series` and `series_entries` tables. CRUD for the owner (only their own realms, each realm in one series), plus
  moderator removal.
- `GET /api/series`, `GET /api/series/{id}` (filtered by what the viewer may see), `GET /api/realms/{id}/next`.
- Realm meta includes `series { id, title, position, count }`.
- `RealmBlueprint` gets **no** server-only fields. Series membership is server-side, so the shared validator is
  unchanged.

**Gate S3:** tests cover all of these:
- build a 4-realm series at levels 1–4; `/next` walks it in order
- an unrated entry is hidden from a viewer who hasn't accepted the disclaimer
- deleting a realm leaves a gap but the series stays valid
- another account can't add your realm

## S4: Game client

**Build** (`Lightrealm/Realms/Server/` and `RealmwalkerScreens.cs`)
- `RealmServerClient`: replace the Steam ticket sign-in with email flows. Session in memory; device token encrypted
  with DPAPI in the save folder (`System.Security.Cryptography.ProtectedData` package). Auto-resume on launch.
  Handle 401 by re-resuming once and then showing sign-in.
- Account screens, matching the existing UI style (UITheme, Loc strings for everything, so `LocTool extract` picks
  them up):
  - Sign In (username or email, password, ☐ Remember me)
  - Enter Code (6 boxes, resend with countdown, masked "sent to")
  - Create Account (username, email, password ×2, 13+ checkbox, Terms link)
  - Verify Email
  - Forgot Password → Reset
  - Forgot Username
  - Account (change name / email / password, trusted devices, sign out everywhere, delete account)
- Browser tabs: Official / Featured / Unrated / Mine. The Unrated notice uses the server's legal text and version and
  posts the acceptance; signed-out players get a local-only acknowledgement. Level filter defaults to the party's
  level, with a "might also fit" row from the balance data.
- Rating screen after completing a realm: two 0–5 star rows (Lore, Gameplay) and a balance slider (Too easy ←
  Just right → Too hard) with the centre snap. It can be skipped and you can rate later from the realm page.
- Series:
  - The Realm Creator gets an "Add to series" picker on upload.
  - The realm page shows "Part N of M".
  - Campaign between-realms shows "Continue the story" (from `/next`).

**Gate S4:** all of these:
- `servercheck.sh` extended to sign up through the outbox, remember me, restart and resume, rate with balance, accept
  the disclaimer, and walk a series
- `rwmprun` unaffected (multiplayer doesn't touch the server)
- you playtest every account screen in the real game at 1080p and 1440p

## S5: Admin and moderator web panel

**Build**
- Static `wwwroot/admin/` (plain HTML, CSS and vanilla JS, no build step) served by the server, so `/admin` works
  with no separate deployment.
- Sign-in page (password, then email code), with the session kept in memory or sessionStorage only.
- Pages:
  - Nominations: backers and notes, feature / decline
  - Unrated queue: by quality, with auto-flags
  - Reports
  - Featured: unfeature, re-review diffs (version metadata and validator report)
  - Official: upload a package file, which replaces `publish_official.py`
  - Accounts: search, roles, bans
  - Audit log
  - Stats
- Moderators see their subset. Every action calls the existing JSON API.
- CSP header, no inline scripts, and anti-CSRF by design (Bearer token in a header, never cookies).

**Gate S5:** a scripted walk passes and you've used it once yourself. The scripted walk drives the panel in a
headless browser and checks that:
- the admin features a nominated realm
- a moderator can't see the Accounts → role controls
- the log records both

## S6: Deployment (Plan A hosting)

**Build** (`LightrealmServer/deploy/`)
- `publish.sh`: `dotnet publish -c Release -r linux-x64 --self-contained -p:PublishSingleFile=true`, then rsync to
  the box and restart the service.
- `lightrealm.service`: systemd unit with its own `lightrealm` user, `EnvironmentFile=/etc/lightrealm/env`,
  `ProtectSystem=strict` and `Restart=always`.
- `Caddyfile`: `realms.<domain> { reverse_proxy localhost:5080 }` + HSTS.
- `litestream.yml`: continuous database replication to R2 or B2. Nightly cron tarball of `data/packages` + `legal`.
- `env.example`: every `LR_*` with comments. `RUNBOOK.md` covers first-time box setup (firewall: 22, 80 and 443
  only; SSH keys only; unattended-upgrades), restoring from backup, rotating secrets, bumping game versions
  (`LR_VERSIONS`), and emergency read-only mode.
- `LR_READONLY=1` flag: refuses writes with a friendly message, for maintenance.
- Email: SES or another provider account, domain DKIM, SPF and DMARC, and a test send.
- Uptime monitor on `/api/health`.
- Game build points `RealmServerClient.BaseUrl` at the production URL by default. `LIGHTREALM_SERVER` still
  overrides it.

**Gate S6:** all of these:
- a fresh VPS goes from nothing to serving over HTTPS by following RUNBOOK.md alone
- a **restore drill**: destroy the box, restore from Litestream and the tarball to a new box, and the realms and
  accounts are intact
- codes arrive in Gmail and Outlook inboxes (not spam)
- `authtest.py` and `betatest.py` pass against the live URL with a test domain

## S7: Legal and closed beta

**Build**
- Terms of Service, Privacy Policy, Content Rules and the Unrated notice (draft in ARCHITECTURE §5), **reviewed by a
  lawyer**.
- DMCA: designate an agent with the US Copyright Office (small fee) and add a takedown contact address in the Terms.
- An in-game Report button on every realm and rating (exists; verify it is reachable from the play screen).
- Appoint the first moderators. Write a short moderator guide: what to remove, what to nominate, and how to note
  decisions.
- Closed beta: invite-only signups (`LR_SIGNUP=invite`, with invite codes made in the panel) for 2–4 weeks. Watch
  `/api/admin/stats`, email bounce rates and validation times.
- Seed the server: upload the Official level 1–N realms so a new player can walk a full campaign on day one.

**Gate S7 (launch):** all of these:
- the legal documents are live and versioned
- beta feedback triaged
- no open security items
- backups verified within the last 7 days
- invite gate switched off

---

## Order and effort (rough)

| Phase | Depends on | Size |
|---|---|---|
| S1 Accounts + 2FA | – | large |
| S2 Lists, ratings | S1 schema | medium |
| S3 Series | S2 | small |
| S4 Client | S1 API (S2/S3 for their screens) | large |
| S5 Admin panel | S2 | medium |
| S6 Deploy | S1–S2 minimum | medium |
| S7 Legal + beta | S4–S6 | ongoing |

S5 and S6 can run alongside S4. The earliest point a public test server makes sense is after S2 + S6, with the
client on S4's account screens.

## Risks to watch

- **Email deliverability** is the most likely launch failure: codes landing in spam means nobody can sign in. Set up
  DKIM, SPF and DMARC early (S6) and test with real inboxes.
- **Losing the admin account:** the admin's email account becomes the key to the server. Protect that email account
  with its own strong 2FA, and keep the `--bootstrap-admin` CLI as a recovery path that needs SSH.
- **Legal exposure from Unrated content.** The disclaimer helps but doesn't replace moderation, a working report
  flow and DMCA handling.
- **Schema migrations** become mandatory at launch. Unlike game saves, server data must survive every update.
- **Server and game version skew:** keep `LR_VERSIONS` and the per-version package storage. Never remove a game
  version from the server while players still run it.
