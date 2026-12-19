# Lightrealm Realm Server — Architecture

The realm server is the one place on the internet where Realmwalker realms live. Players make realms in the Realm
Creator, upload them, and anyone can browse, download and play them. A player's party walks from a level 1 realm to a
level 2 realm to a level 3 realm, and so on. The characters carry over through the Realmwalker campaign. Those realms
can be one creator's multi-realm story or a mix of realms from different creators.

Multiplayer games never touch this server. Hosts send realms to joiners directly. The server only stores and serves
content, accounts, ratings and moderation.

This document describes the **target** design. Most of the content side is already built (see "What exists today").
[ONLINE_PLAN.md](ONLINE_PLAN.md) lists the phases that get from here to there.

---

## 1. What exists today (built during Realmwalker phase 6)

| Area | State |
|---|---|
| Stack | ASP.NET Core minimal API (.NET 8), SQLite (WAL), Newtonsoft + System.Text.Json |
| Shared code | Links the game's `RealmBlueprint`, `RealmPackage`, `RealmValidator(+Deep)`, `RealmBalance` and `Lumen`, so the server's validation is exactly the editor's |
| Accounts | **Steam ticket only** (`/api/auth`), opaque session tokens (SHA-256 hashed in DB, 30 days), unique lookalike-folded names, reserved words, 30-day rename limit |
| Roles | player / moderator / admin. Admin = `LR_ADMIN_STEAMID`. Admin can set roles (`PUT /api/admin/accounts/{name}/role`) |
| Lists | `unrated`, `published`, `official`. Moderator "send" sets `flagged`, admin "publish" moves it to `published`. Updating a published realm puts it in re-review, and players keep getting `published_version` until the update is cleared |
| Ratings | gameplay / lore / level_accuracy, **1–5**, only after completing the realm, none on Official |
| Moderation | remove, re-level, re-tag, ban from posting, remove a rating, reports, mod log, admin restore of deleted versions |
| Storage | `FileStorage` or `S3Storage` (SigV4, any S3-compatible store), CDN redirect (`LR_PACKAGE_BASE_URL`) |
| Scale knobs | `LR_ROLE` all/api/worker, upload validation queue (`upload_jobs`), read replicas (`LR_DB_READ`), per-IP rate limit, daily upload cap |
| Ops | hourly upkeep (quality ranking, job cleanup), backups (`/api/admin/backup` + timer) |
| Tests | `Tools/betatest.py` (72), `Tools/scaletest.py` (31), game-side `Tools/servercheck.sh` (34) |
| Client | `Lightrealm/Realms/Server/RealmServerClient.cs`, plus browser tabs in `RealmwalkerScreens.cs`. No in-game mod or admin UI. Official realms are pushed with `Tools/publish_official.py` |

**The gap against the new requirements:** email accounts with 2-factor, account recovery, remember me, an admin login
and panel, a renamed and formalized Featured flow, the new rating model (0–5 plus a balance slider), a recorded legal
disclaimer for Unrated, and series (multi-realm stories).

---

## 2. Component view

```
               ┌──────────────────────────── one VPS (launch tier) ───────────────────────────┐
 Game client ──┤ Caddy (TLS, HTTP/2, gzip) ──► LightrealmServer (Kestrel, LR_ROLE=all)        │
 (HTTPS JSON)  │                                   │        │         │                        │
 Browser ──────┤ /admin  (static admin panel) ─────┘        │         │                        │
               │                              SQLite (WAL)  │   data/packages/ (FileStorage)   │
               │                                   │        │                                  │
               │                          Litestream ───────┼──► object store (backup)         │
               └────────────────────────────────────────────┼──────────────────────────────────┘
                                                            └──► Email provider (SMTP / HTTP API)
 Growth tier: packages move to an S3-compatible bucket behind a CDN; more api processes behind a load balancer.
```

There is one binary in three roles (`LR_ROLE`): `all` for launch, then `api` and `worker` when the load calls for it.
All state lives in the database and object storage, so any api process can serve any request.

---

## 3. Accounts and authentication (new)

### 3.1 Identity model

- **Username**: the public Lightrealm name. The existing rules stay: 3–20 characters, lookalike-folded uniqueness,
  reserved words and a 30-day rename limit. Users sign in with their username *or* their email.
- **Email**: private and never shown. It is unique by its normalized form (lower-cased and trimmed; Gmail dots are
  *not* folded). Most features need a verified email.
- **Password**: at least 10 characters, checked against a small bundled common-password list. Hashed with
  **PBKDF2-HMAC-SHA256, 600,000 iterations, 16-byte salt** (`Rfc2898DeriveBytes.Pbkdf2`, built into .NET, no new
  package). The hash is stored as `pbkdf2$600000$salt$hash` so the parameters can rise later; a rehash happens on the
  next sign-in.
- **Steam**: kept as an optional *link* (`accounts.steam_id`, nullable) behind `LR_AUTH=email|both`. The existing
  verifier code stays. The game does not depend on Steam for accounts.

### 3.2 Two-factor by email

- **When a code is required:** on every sign-in from a device that is not trusted, for every admin sign-in (admins
  never skip it), and for sensitive changes (email, password, deleting the account).
- **The code:** 6 digits, valid for 10 minutes, 5 tries, single use. Only its hash is stored (`email_codes`). Asking
  for a new code invalidates the previous one. There is a 60-second resend cooldown and at most 10 codes per hour per
  account.
- **The challenge:** sign-in returns `{ challenge: "<id>", sentTo: "m•••@g•••.com" }`. The client then posts the code
  with the challenge id. No session exists until the code checks out.

### 3.3 Sessions and "Remember me"

- **Session token:** the existing opaque 32-byte token, stored hashed. Without *Remember me* it lasts 12 hours and
  lives only in the game's memory.
- **Remember me:** issues a **device token** (32 bytes, hashed in `devices`, 30-day sliding expiry). The device token
  does two things. It skips the email code on that device, and it silently mints a new session on launch
  (`POST /api/auth/resume`). The client stores it encrypted with **Windows DPAPI** (`ProtectedData`, CurrentUser
  scope) in the save folder. It is never stored as plain text.
- **Revocation:** changing your password, changing your email or using "Sign out everywhere" deletes every session
  and device of the account. Accounts list their trusted devices (name, last seen, rough location from IP) and can
  revoke any of them.

### 3.4 Recovery flows

All of these return the same generic answer ("If an account matches, we've emailed it."), so they can't be used to
find out which emails or names have accounts. Each one is rate limited per IP and per target.

| Flow | Steps |
|---|---|
| Sign up | username + email + password + "I am 13 or older" + accept Terms → account `unverified` → 6-digit verify code emailed → verified. Unverified accounts can browse and play but can't upload, rate or report. They are purged after 7 days |
| Forgot password | email (or username) → 8-character reset code emailed (30 min, 5 tries) → new password → all sessions and devices revoked, plus a "your password was changed" email |
| Forgot username | email → the username is emailed to that address |
| Change email | requires the password + a code sent to the **current** address, then a code sent to the **new** one. The old address gets a notice with a support contact |
| Delete account | password + email code → realms are kept under "[deleted]" or removed (the user picks), ratings are anonymized, the email is erased |

Codes are typed **inside the game**, so there are no links to open and no web pages needed for recovery. An optional
web page can come later.

### 3.5 Lockout and abuse

- **Failed passwords:** after 10 per account in 15 minutes, that account needs an email code even on a trusted
  device. Per IP: 30 per 15 minutes, then HTTP 429.
- **Sign-in rate limits:** a separate rate-limit policy on `/api/auth/*`, much stricter than the global 600/min.
- **Disposable email domains:** optional deny list, off by default.

### 3.6 Email delivery

`IEmailSender`, with three implementations:

- `OutboxSender` (dev and tests): writes `data/outbox/*.json`, which the Python tests read.
- `SmtpSender`: any SMTP relay.
- `HttpApiSender`: optional, for a provider's HTTP API.

The templates are plain text plus simple HTML: verify, sign-in code, reset, username reminder, password changed,
email changed. The domain needs SPF, DKIM and DMARC records or the codes will land in spam.

---

## 4. Roles and administration

| Role | How you get it | Can |
|---|---|---|
| player | sign up | upload, rate (after completing), report, build series |
| moderator | appointed by admin | everything a player can + remove/restore unrated realms, re-level, re-tag, ban/pardon posting, remove ratings, handle reports, **nominate** realms for Featured |
| admin (one) | `LR_ADMIN_EMAIL` at boot, or the `bootstrap-admin` CLI | everything + feature/unfeature, Official uploads, appoint/demote moderators, reserved words, deleted-version recovery, backups, audit log |

- **Admin sign-in:** always needs the email code, sessions last 8 hours and there is no Remember me. Admin endpoints
  also check the session was created with 2FA (`sessions.mfa = 1`). Optional later: TOTP (authenticator app) as a
  second admin factor.
- **Admin panel:** static HTML/JS served at `/admin` by the same server, using the same JSON API. There's no separate
  backend. Pages: Nominations, Unrated queue, Reports, Featured, Official, Accounts and roles, Audit log, Server health.
  Moderators see the subset they can use.
- **Mod log:** every moderator and admin action, plus sign-ins to mod and admin accounts, go to `mod_log` with actor,
  target, detail and IP.

---

## 5. Realm lists and lifecycle

```
upload ──► UNRATED ──(moderator: Nominate)──► UNRATED + nominated ──(admin: Feature)──► FEATURED
              │                                        └──(admin: Decline, note)──► UNRATED
              └──(moderator: Remove)──► removed (owner sees why; admin can reinstate)
admin upload (official=true) ──► OFFICIAL
FEATURED realm updated by its creator ──► stays FEATURED serving the last approved version; new version waits in Re-review
```

- `realms.list` values: `unrated`, `featured`, `official`. Rename the existing `published` to `featured` (no
  production data exists, so a plain schema change is enough).
- `nominations` table: who nominated, when, why (a short note), and the admin's decision and note. Several
  moderators can back the same realm. The panel sorts nominations by the number of backers, then by quality.
- **Unrated disclaimer:** shown before the Unrated tab first opens and again when its text version changes.
  Acceptance is stored on the server per account (`legal_acceptances(account_id, doc, version, at, ip)`), plus a
  local flag for signed-out browsing. Draft text (**have a lawyer review it before launch**):

  > **Unrated Realms – Notice.** Realms in this tab are created and uploaded by other players and have **not** been
  > reviewed, screened, rated or approved by Revenant Entertainment or any content-rating authority (including the
  > ESRB, PEGI or similar bodies) under any standard of morality, decency, suitability or quality. They may contain
  > material that is offensive, inappropriate for some ages, inaccurate or otherwise objectionable. Such content is
  > the sole responsibility of the player who uploaded it and does not reflect the views of Revenant Entertainment.
  > By continuing, you acknowledge that you access Unrated realms voluntarily and at your own risk, and you agree to
  > the Terms of Service, including its content and reporting provisions. Report realms that break the Terms with the
  > in-game Report button.

- Terms of Service, Privacy Policy and Content Rules are served as versioned documents (`GET /api/legal/{doc}`).
  Signing up records acceptance of the current versions.

---

## 6. Ratings (new model)

- **Who can rate:** you can rate a realm once you've completed it (the existing `completions` rule). This covers all
  three lists, including Official. You can change your rating at any time; the latest one counts.
- **Fields:**
  - `lore` integer 0–5
  - `gameplay` integer 0–5
  - `balance` integer **−100 … +100**. The slider centre (0) is "just right for its level"; left (−) is too easy and
    right (+) is too hard. The client snaps it to the centre within ±5 so "just right" is easy to hit.
- **Aggregates**, recomputed when a rating changes and cached on `realms`: average lore and gameplay, rating count,
  average balance, and a 5-bucket balance histogram. Lists show stars only once a realm has 3 or more ratings.
  Balance shows a label once a realm has 5 or more: "Plays easier than level N" if the average is ≤ −25, "Just right"
  for −25 to +25, and "Plays harder" if it is ≥ +25.
- **Fit hint:** the browser uses the balance average to suggest party levels. For example, a level 3 realm that plays
  hard is also listed under "Your party (level 4) might enjoy". The server only provides the numbers.
- **Ranking:** the quality score (existing `RefreshQuality`) uses a Bayesian average of (lore + gameplay)/2 with a
  prior of 2.5 weighted as 5 ratings, plus the existing completion signal. A realm whose balance average is far from
  0 loses some score.
- **Moderation:** moderators can remove abusive ratings (existing). Rating text comments are out of scope.

---

## 7. Series and level progression (new)

The level system already works: each realm has a `Level`, and the Campaign queues realms and carries characters. The
server adds discovery and story grouping.

- **Series:** an ordered list of realms by one creator that tells one multi-realm story. It has a title, a
  description and its entries (a realm and a position). Positions normally follow levels 1, 2, 3…; gaps are allowed
  and so are two realms at one level (branches). A realm belongs to at most one series.
- **Visibility:** each realm keeps its own list. A series page shows only the entries the viewer may see, so unrated
  entries are hidden until the disclaimer is accepted. Featuring is per realm, but the admin panel offers "feature the
  whole series".
- **Next-step queries:**
  - `GET /api/realms?level=N&list=…` (exists): pick the next realm for a party at level N.
  - `GET /api/realms/{id}/next`: the next entry in its series, then other realms at level+1 that this realm's
    finishers rated highly.
  - `GET /api/series/{id}` and `GET /api/series?q=…&startsAt=1`.
- **The client:** the Campaign setup screen gets a "Continue the story" panel when the realm you just finished is in
  a series, and the browser defaults its level filter to the party's current level.

---

## 8. Data model changes (SQLite)

```sql
-- accounts: steam_id becomes nullable; add
email TEXT, email_key TEXT UNIQUE, email_verified_at TEXT, password_hash TEXT,
age_ok INTEGER NOT NULL DEFAULT 0, failed_logins INTEGER DEFAULT 0, locked_until TEXT, deleted_at TEXT
-- sessions: add  mfa INTEGER NOT NULL DEFAULT 0, device_id INTEGER, created_ip TEXT
CREATE TABLE devices (id INTEGER PRIMARY KEY, account_id INTEGER NOT NULL, token_hash TEXT UNIQUE NOT NULL,
  label TEXT, created_at TEXT, last_seen_at TEXT, last_ip TEXT, expires_at TEXT NOT NULL);
CREATE TABLE email_codes (id TEXT PRIMARY KEY, account_id INTEGER, purpose TEXT NOT NULL, -- verify, signin, reset, change_old, change_new, delete
  code_hash TEXT NOT NULL, target_email TEXT, tries INTEGER DEFAULT 0, expires_at TEXT NOT NULL, used_at TEXT);
CREATE TABLE auth_events (id INTEGER PRIMARY KEY, account_id INTEGER, kind TEXT, ip TEXT, at TEXT);   -- rate limits + audit
CREATE TABLE legal_acceptances (account_id INTEGER, doc TEXT, version INTEGER, at TEXT, ip TEXT, PRIMARY KEY (account_id, doc, version));
CREATE TABLE nominations (realm_id TEXT, moderator_id INTEGER, note TEXT, at TEXT, decision TEXT, decided_by INTEGER, decided_at TEXT, decision_note TEXT, PRIMARY KEY (realm_id, moderator_id));
CREATE TABLE series (id TEXT PRIMARY KEY, owner_id INTEGER NOT NULL, title TEXT, description TEXT, created_at TEXT, updated_at TEXT);
CREATE TABLE series_entries (series_id TEXT, realm_id TEXT UNIQUE, position INTEGER, PRIMARY KEY (series_id, position));
-- ratings: replace level_accuracy with  balance INTEGER NOT NULL  (−100..100); gameplay/lore CHECK 0..5
-- realms: list 'published' → 'featured'; cached agg columns: avg_lore, avg_gameplay, avg_balance, rating_count, balance_hist TEXT
```

The `flagged` column is replaced by `nominations`. The Schema string stays `CREATE IF NOT EXISTS`, plus a
`schema_version` table with numbered migrations from now on, because **production data will exist after launch**.

---

## 9. API surface (target)

New endpoints are marked **new**, renamed ones **ren**, changed ones **chg**; everything else exists today.

```
AUTH (strict rate limit)
POST /api/auth/signup            new  {username,email,password,ageOk,acceptTerms}
POST /api/auth/verify-email      new  {code}  (signed-in, unverified)       POST /api/auth/resend new
POST /api/auth/login             new  {login,password,remember,deviceLabel} → {session}|{challenge,sentTo}
POST /api/auth/login/code        new  {challenge,code}  → {session, deviceToken?}
POST /api/auth/resume            new  {deviceToken} → {session}
POST /api/auth/forgot-password   new  {login}           POST /api/auth/reset-password new {login,code,newPassword}
POST /api/auth/forgot-username   new  {email}
POST /api/auth/logout            new  (this session)    POST /api/auth/logout-all new
POST /api/auth                   (Steam, only with LR_AUTH=both)
ACCOUNT
GET  /api/me                     chg  + email(masked), verified, devices count, legal versions accepted
PUT  /api/me/name | /api/me/password new | /api/me/email new (2-step) ; GET/DELETE /api/me/devices[/{id}] new ; DELETE /api/me new
LEGAL
GET  /api/legal/{terms|privacy|content|unrated} new ; POST /api/legal/{doc}/accept new {version}
REALMS
GET  /api/realms?list=official|featured|unrated|mine&level&q&creator&minStars&sort   chg (featured)
GET  /api/realms/{id} | /package | /next new ; POST /api/realms ; DELETE /api/realms/{id}
POST /api/realms/{id}/complete ; POST /api/realms/{id}/rating chg {lore,gameplay,balance}
POST /api/reports
SERIES   new
GET /api/series?q&startsAt ; GET /api/series/{id} ; POST /api/series ; PUT /api/series/{id} ; DELETE /api/series/{id}
MODERATOR
GET /api/mod/queue ; POST /api/mod/realms/{id}/nominate ren(send) {note} ; .../remove ; .../restore new ; PUT .../level|tags
POST /api/mod/accounts/{name}/ban|pardon ; DELETE /api/mod/ratings/{rid} ; GET/POST /api/mod/reports[/{id}/handle] new
ADMIN (session.mfa required)
GET /api/admin/nominations ren(flagged) ; POST /api/admin/realms/{id}/feature ren(publish) | unfeature new | decline new | official | reinstate
PUT /api/admin/accounts/{name}/role ; GET /api/admin/log ; GET /api/admin/deleted/{id} ; PUT /api/admin/reserved ; POST /api/admin/backup
GET /api/admin/stats new (accounts, uploads/day, downloads/day, queue sizes, email failures)
STATIC
/admin/*  admin & moderator panel
```

---

## 10. Security checklist

- HTTPS only (Caddy, automatic certificates), HSTS, and the API refuses plain HTTP outside localhost.
- Every token and code is stored hashed. Codes are compared in constant time.
- Generic answers on the recovery endpoints, strict rate limits on auth, and lockout escalates to an email code
  rather than a hard lock (so an attacker can't lock out a user).
- Secrets (SMTP credentials, S3 keys) live in `/etc/lightrealm/env` with mode 600 and are never in git.
- Uploads keep the existing 16 MB cap, the daily cap, validation through the game's own validator, and Lumen scripts
  that are checked and never executed on the server.
- The admin needs 2FA every time and gets short sessions. Moderator actions are logged with their IP.
- Backups: Litestream streams the database continuously plus a nightly snapshot. Packages live in object storage
  with versioning, or the nightly tarball when using `FileStorage`.
- Privacy: collect email, IP (kept 90 days in `auth_events`) and the username, nothing else. Account deletion
  actually erases the email.

---

## 11. Hosting plans

Size estimate: a realm package is a JSON blueprint with small pixel textures, roughly 50 KB–2 MB. Even 10,000 realms
× 3 versions is under 30 GB, and early on it will be a few hundred MB. Traffic is bursty but small: one download per
realm played, plus list queries. One small VPS covers the launch tier with a lot of headroom; `scaletest.py` already
exercises the scale-out paths.

Prices are approximate as of late 2026. Check them before buying.

### Plan A: Launch (recommended start), about $8–12/month

| Piece | Choice | ~Cost |
|---|---|---|
| Server | **Hetzner Cloud CX22** (2 vCPU, 4 GB, 40 GB SSD, 20 TB traffic) in Ashburn or Hillsboro (US) or Falkenstein (EU); alternative **DigitalOcean** basic droplet 1–2 GB | €4–6 / $6–12 |
| OS / runtime | Ubuntu 24.04 LTS, self-contained `linux-x64` publish (no .NET install needed), systemd unit | – |
| TLS / proxy | Caddy (auto Let's Encrypt) | free |
| Database | SQLite on the VPS disk | – |
| Packages | `FileStorage` on the VPS disk | – |
| Backups | Litestream → Cloudflare R2 or Backblaze B2, plus a nightly package tarball to the same bucket | ~free (R2 10 GB free) |
| Email | Amazon SES (~$0.10 per 1,000) or a provider free tier (Resend / Brevo / Postmark dev tier); SPF + DKIM + DMARC on the domain | $0–1 |
| Domain | e.g. `realms.<yourdomain>` | ~$12/yr |
| Monitoring | UptimeRobot or Better Stack free tier pinging `/api/health`; journald logs | free |

This handles roughly thousands of daily players. The bottleneck would be upload validation CPU, and
`LR_VALIDATE_WORKERS=1` moves validation off the request.

### Plan B: Growing, about $20–35/month

- Move the VPS up to CX32 (4 vCPU, 8 GB).
- Packages go to **Cloudflare R2** (`LR_STORAGE=s3`) behind a Cloudflare CDN domain (`LR_PACKAGE_BASE_URL`). R2 has
  no egress fees, so downloads stop costing bandwidth.
- Put the API behind Cloudflare's proxy as well (free DDoS protection and caching of `GET /api/realms` for 30 s).
- Run validation in a separate worker process on the same box (`LR_ROLE=api` + `LR_ROLE=worker`).

### Plan C: Big, about $60–150/month

- 2+ API VPSs behind a load balancer (Hetzner LB ~€6) and one worker VPS.
- Database: SQLite with LiteFS replicas (already supported through `LR_DB_READ`), **or** port `Db.cs` to managed
  Postgres (~$15–30). The `Db.Exec/Scalar/Rows` helpers keep that port small, but it is real work: SQL dialect
  details and `ON CONFLICT` checks.
- Only worth it if Plan B's single box runs out. Revisit when sustained CPU on the box is above 60%.

**Alternative to the VPS: Fly.io** (one machine plus a volume, ~$5–10/month). It means less server administration,
but SQLite on a single volume needs care, and LiteFS adds moving parts. The VPS is simpler to reason about, and the
code already assumes "one box with a disk".

---

## 12. Open decisions (defaults used in the plan)

1. **Steam:** email-first, with Steam as an optional link later (`LR_AUTH=email`). Change this if the game ships on
   Steam and you'd rather have one-click sign-in.
2. **Rating Official realms:** allowed (the spec says "after playing a realm"). Today the server forbids it.
3. **Stars:** whole stars 0–5. Balance is a −100…+100 slider with the centre snap.
4. **Minimum age:** 13+ self-attested at signup (keeps US COPPA out of scope). Legal review is still needed for
   GDPR/UK users: Privacy Policy, data export and deletion.
5. **Admin panel:** a web page at `/admin` rather than in-game screens. Moderating from a browser is faster, and the
   game stays free of admin code.
