# Multiplayer test suite v2: design

Status: design only (2026-11-28). Nothing below is built yet. It replaces "run the fuzz and see if the QuickPrints match" with a suite that **proves** each feature behaves the same on every copy, keeps the game live, and survives a resync or rejoin at any moment.

Facts marked **(code)** were checked in the source while writing this. Everything else is a hypothesis for a test to confirm or rule out.

---

## 1. What the current suite misses

| # | Gap | Why it matters |
|---|-----|----------------|
| G1 | **The oracle is too weak.** After each action only `QuickPrint` is compared (cycle / next ID / RNG count / entity count) **(code)**. `WorldHash` runs only at join and resume. | HP, cooldowns, opinions, charge, item levels, vote tallies and freeze timers can drift silently until they change a roll hundreds of actions later. By then the cause is gone. |
| G2 | **Shared state outside the world isn't hashed or carried.** `ResumeState` has no vote tallies (`DisturbanceVote`, `SweepVote`, `GatherVote`, `GroupTravel` yes-sets), no `GroupTravel.AskCrossDest/AskVoidDest/_crossDest/_voidDest`, no `LocationTransfer.PendingDest/PendingReason/Busy/QueuedCrossing` **(code)**. `Game1` has ~540 mutable statics. | A rejoin with a world transfer, or a resync, silently drops them. Crossing and Enter Void are new since the last audit and ride on these fields. |
| G3 | **No rejoin or resync in the middle of a state.** The drops fuzz did history catch-up only. A world-transfer rejoin is untested (memory: open gap). | Every "static not in ResumeState" bug only shows up here. |
| G4 | **The harness has drifted from the game.** `MpScenarios.TurnKinds` lacks `wait/phase/reforge/lorepick`, and it treats `imbue/party` as free while `TurnActions.TurnKinds` treats them as turn kinds **(code)**. `MpLocalCheck.LocalScreens` predates the path overlays (PathScreen, PhaseScreen, ReforgeScreen, Lore pick, Void destinations, SummonScreen, PersuadeScreen, LanguageScreen). | Scenario timing assumptions are wrong for the new actions. Local-input checks only run on the overlays because they sit on `partyturn`; that is luck, not design. |
| G5 | **Scenarios depend on order and share one world.** After `gather` the party is on the world map and later setups fail. Six scenarios also failed on the baseline (reaction, message, sweep, the cap's last step, settings, charedit). | A red result can't be trusted, so failures get ignored. |
| G6 | **There's no feature × context matrix.** Each scenario tests one feature in one context, usually with Timeline on, player A, target self. | Most MP bugs are combinations: an ability **on another player's character** while that player is **held** or has a **screen open**. |
| G7 | **The network is perfect.** LAN on localhost means no latency, reordering or loss. | Races between a claim and an in-flight action (bug 5 class) only show up when timing varies. |
| G8 | **Each new system lands untested in MP.** Localization (display text vs `Data`), the 8 new paths, CombatBrain and LocationTransfer have had no MP sweep beyond 8 path scenarios. | `liquify`-on-a-teammate is still an unexplained desync, and the "MP fuzz 450-turn stall (autoturn race)" is still open. |

---

## 2. Architecture: six layers

```
L0 static audits      (no game run, seconds)   statics, input sites, text-as-data, TurnKinds parity
L1 fork oracle        (1 process, minutes)     replay a recorded action log: straight vs save/load at action k
L2 scenario matrix    (2-3 processes)          each feature x context x perturbation, behavioral checks
L3 adversarial fuzz   (2-3 processes, long)    ability / state / clock / net-chaos / rejoin fuzzers
L4 soak               (hours)                  transient table, log trim, memory, drift over 10k+ actions
L5 human checklist    (manual)                 what only eyes catch: banners, art, prompts on the wrong screen
```

Every layer reports through the same **oracles** (section 3). Every run ends in one summary table (section 10).

---

## 3. Oracles (how a test decides it failed)

| ID | Oracle | Mechanism | Cost |
|----|--------|-----------|------|
| O1 | **Deep world print** | `LIGHTREALM_MP_DEEP=N`: every copy computes `WorldHash` after every Nth applied action (N=1 in scenarios), on every GameState change, and on every scenario CHECK. Each copy logs `DEEP #seq hash`. `mpcompare.py` diffs them. On the first mismatch both copies `Dump()` and the tool prints the first differing entity field. | O(entities). Fine for test worlds. Use N=25 in the long fuzz. |
| O2 | **Side print** | New `MpSidePrint.cs`: hashes every piece of shared, non-world state. This covers Timeline.Save(), the vote tallies, Persuasion.Waiting, GroupTravel.*, LocationTransfer.*, TurnActions' turn id/leader, `ArchitectIndex`, the Game1 load lists that are in ResumeState, `Fractal` lists, and the summon/illusion owner tables. Logged as `SIDE #seq hash` next to DEEP. | Tiny. |
| O3 | **Fork equivalence** | Run A applies actions 1..n. Run B applies 1..k, builds `ResumeState` plus the world exactly like a rejoin transfer, loads it in a **fresh process**, then applies k+1..n. The final DEEP and SIDE prints must match. Any shared state missing from ResumeState shows up here automatically, so you don't have to know where it lives. | One extra process per fork point. |
| O4 | **Liveness** | Invariant: within T seconds (5 s in scenarios, 20 s in fuzz) some copy's local player can act **and** that copy is at a wait point. When it fails, a stall classifier names who is blocking: turn holder, held character, screen open, vote waiting on X, LocationTransfer.Busy, in-flight action head. It replaces "STALL" with a cause. HangWatch stays. | Cheap. |
| O5 | **Per-frame invariants** | `MpInvariants.cs`, checked every frame in tests (section 3.1). | Cheap. |
| O6 | **UI isolation** | Another player's action must never open a screen, prompt, card or popup on my copy, or change my `GameState` away from the shared state. My screen-owner statics (`PhaseScreen._who`, `ReforgeScreen._who`, `PathVoid._who`, `SummonScreen.Arch`, `PersuadeScreen` arrays) must point at my own character or be null. | Cheap. |
| O7 | **Text parity** | `TextStorage.Data` / `Message.*` lists hash the same on every copy **even when the copies run different languages** (one copy runs `LIGHTREALM_LANG=Pseudo`). YOULINE stays. Any `Loc.T/Show` result reaching a comparison is a failure. Found by L0 plus a runtime tripwire in Pseudo: Pseudo strings carry a marker char, and the tripwire asserts no entity field or NetAction payload contains it. | Cheap. |
| O8 | **Time accounting** | For each party character: cycles fed to `Live()` must equal `ClockOf(a)` moved since it was last in the present. Snap, Unite **and Settle** must pay back owed time. Per-character timers must never tick on another player's input alone. | Cheap. |
| O9 | **Behavior checks** | The scenario's own `CHECK` lines: the feature did what it should, for the right player, and cost the right time. | — |

### 3.1 Invariants (O5)

- Exactly one turn holder in turn-based states. The holder is alive, in the party or turn order, **not held**, not `OutOfTime`, and (unless the state answers itself) conscious.
- Every party character is either in the turn order or held, never both and never neither.
- `ClockOf(held) <= World.Cycle`. `Lead <= Cap + largest single-action cost` (the allowed overshoot).
- `GameState` on every copy, mapped through `SharedState()`, is equal at each applied seq.
- No object in two containers or inventories. ContainedObjects are disjoint (`split` shallow copy). Every entity in a district list exists in the ledger.
- Every voter in a tally is in `Voters()`. A vote with quorum reached does not stay open more than 1 frame. A vote whose quorum can't be met (holdout dead or carried) closes or re-tallies.
- `Persuasion.Waiting` / pending messages reference live entities.
- Illusions, summons, undead, tamed animals, voids and phylacteries reference a live owner, or are torn down.
- `LocationTransfer.Busy` is false whenever the turn loop runs a turn.
- No transient entity ID is ever referenced from a world entity (the transient table clears at 5000).

---

## 4. Layer 0: static audits (`LIGHTREALM_UITEST=unittests LIGHTREALM_UT_ONLY=mpaudit`)

| ID | Audit | Fails when |
|----|-------|------------|
| A1 | **Statics census.** Reflect over every mutable static field in the game assembly. Each must be in `Docs/mp-statics.txt`, tagged `ui` (per player, never read by apply code), `shared:resume` (in ResumeState / SidePrint), `shared:derived` (recomputed from the world on load) or `test`. | A new untagged static appears. CI-style guard against the next GatherVote. |
| A2 | **Apply-path reads of UI statics.** Roslyn pass (LocTool already has the infrastructure): any method reachable from `TurnActions.Apply` / `CommandProcessor.RunCommandInner` / `CastSpell` that reads a `ui`-tagged static. | `PathVoid._who`-style "who opened this screen" leaks into gameplay. |
| A3 | **Input-site audit v2.** `input_audit.py` extended to the overlays. Every mouse/key read that leads to a world change goes through `Submit` / `Intercept*`. | Same class as bug 1 (local pick-up). |
| A4 | **Text-as-data.** Roslyn: `Loc.T`, `Loc.S(...).ToString()`, `.Display`, `*Shown`, `Name` (lazily refreshed), `Show()` used in `==`, `switch`, `Contains`, dictionary keys, sort keys or NetAction payloads. | Bug 4 class, and the loc lesson about item types and history. |
| A5 | **TurnKinds parity.** `MpScenarios`, `MpLocalCheck`, `MultiplayerFuzz` read the sets from `TurnActions` (make them public) instead of copying them. Also: every `case` in `TurnActions.Apply` is classified turn / free / vote / meta. | G4. |
| A6 | **Non-deterministic APIs in apply code.** `DateTime`, `Stopwatch`, `new Random()` without the world seed, `Dictionary`/`HashSet` enumeration feeding RNG or ID allocation, `float` accumulation across frames, `GetHashCode()` on strings. | Classic lockstep killers. |
| A7 | **Per-player field allowlist.** `PerPlayerFields` in MpLocalCheck and DeterminismTest's exclusions come from one list, and every entry has a reason. | Drift between detectors. |

---

## 5. Layer 1: fork oracle (`Tools/mpfork.sh LOG K1,K2,...`)

1. Any L2/L3 run records the applied NetAction stream with seqs and the starting world (`LIGHTREALM_MP_RECORD=file`).
2. `mpfork.sh` replays it single-process (copy "straight"), then for each K forks: replay to K, serialize as a rejoin transfer, start a **new process**, load, continue.
3. Compare DEEP and SIDE at every seq after K.

Choose K automatically at "interesting" seqs: every GameState change, every vote cast, every claim, every LocationTransfer, every screen open, every combat-mode change. This turns the G2/G3 class into a mechanical search, and runs without windows (the user watches only one game at a time).

Also run the replay **twice in one process** (reset statics in between). A mismatch means some static survives a world reload, which is the `Game1` 540-statics risk.

---

## 6. Layer 2: scenario matrix

### 6.1 Framework changes

- **Fresh world per scenario.** At session start the host saves a pristine snapshot. Each scenario begins with a `reset` test op that loads it **through the rejoin-transfer path on every copy**. That removes order dependence and exercises O3's load path hundreds of times.
- **Declarative scenarios.** A scenario is `Setup` + `Steps` + `Checks`, written once. A matrix expander runs it over the context axes below with a **pairwise covering array**, so every pair of axis values is hit without the full Cartesian blow-up. `LIGHTREALM_SCEN=phase*` runs every expansion of `phase`; `LIGHTREALM_SCEN_FULL=1` runs the Cartesian product overnight.
- Fix or quarantine the six baseline failures first. A scenario that fails on the baseline is marked `known` with a reason and doesn't count as red.

### 6.2 Context axes

| Axis | Values |
|------|--------|
| **Clock** | Timeline off · on, actor in present · on, actor held (behind) · on, actor at cap · on, **target** held · Transition · Combat · during group travel · during sweep · during auto-heal rest |
| **Actor** | host · joiner · 3rd player (3-player runs) · own companion · own summon |
| **Target** | self · own companion · **other player's main** · other player's companion/summon/illusion · hostile NPC · neutral NPC (trader, quest giver, persuasion target) · shared object (container, door, structure, block) · nothing |
| **Other player is…** | idle in partyturn · mid-action in flight · in a local screen (trade / craft / charedit / party / imbue / options / path / reforge / phase / summon / language) · in a prompt (reaction, reply, how-many, rupture) · voting · dead (spectating) · disconnected (carried) · alt-tabbed (input frozen) |
| **Perturbation** | none · claim races the action · resync right after · **rejoin with world transfer** right after · host autosave mid-action · one copy in Pseudo language · different resolution · different autosave setting · net chaos (section 8) |
| **Place** | same room · same block, other room · other block · other district (party spread) · world map |

### 6.3 Generic per-feature cases (applied to every feature in 6.4)

Every feature row below runs these automatically across the matrix:

- **F-agree**: O1/O2 agree after the action and 50 cycles later.
- **F-only-me**: O6. The screen or prompt appears only on the actor's copy. Others get the correct "waiting for them to …" banner.
- **F-time**: O8. The action cost the documented cycles on the actor's clock, in both present and held cases.
- **F-rejoin**: the actor's partner rejoins with a transfer at each step of the feature. O3 holds and the feature completes.
- **F-death**: the actor, then the target, dies (KILLONE op) at each step. No stall, no dangling screen owner.
- **F-race**: another player claims the turn on the same frame the action is sent. The action applies or is cleanly dropped (the `Stale()` path) on every copy, never on one.
- **F-lang**: run with copy B in Pseudo. Same DEEP hash.

### 6.4 Feature catalog

#### a) TurnActions ops (all 36, from `TurnActions.Apply`) **(code)**

| Op | Lightrealm-specific cases beyond the generic set |
|----|------|
| `cmd` | Every command family (142 `CommandID`s): see (d). Typed vs clicked versions of the same verb must match (pick_up typed vs click-pickup). |
| `move` | Edge push alone (LONEWALK). Move into a frozen room (`TimeFreeze`). Move while another player's illusion stands in the cell. Move during a 3 s `stop`. |
| `enter` | Enter a room another player is trading in. Enter a void (Deep travel). Enter during sweep. |
| `items` | Click pick-up / drop / take on nested pedestal containers while another player takes the same item on the same frame. Stack of 300 fragments vs 5-cycle cap. |
| `wait` | Wait N while held (catch-up). Wait across a `stop` expiry. Wait while a teammate is in `messagereply`. |
| `tlclaim` | Spam from 3 players. Claim while a prompt is open. Claim at cap. Claim while `LocationTransfer.Busy`. Claim during a phase return choice. |
| `autoturn` / `console` | **Not in TurnKinds, but applied only if Current is the sender (code).** Race them against a claim: the queue head must never be unappliable (the open 450-turn stall). |
| `autoheal` / `heal` | Resting forces strict turns. A rester attacked mid-rest. A rester goes held → never. Auto-heal while a teammate is in a local screen. |
| `quickescape` / `quickloot` | During Transition, from a held character, with the loot container being split by Reality. |
| `path` | Learning or levelling a path (PathScreen two-ring GUI). Level-up stat grants (Body +2 AGL once, Soul once-bonus) applied once on every copy, also after a rejoin mid-screen. |
| `phase` / `reforge` / `lorepick` | See (b): Ethereality, Forge, Lore. |
| `craft` / `trade` | 600-cycle craft from a held character. Trade with an NPC that a teammate blips, kills or persuades mid-trade. Two players trading with the same trader. |
| `imbue` / `party` / `charedit` | Classified as turn kinds in TurnActions, free in MpScenarios. Decide which is right, then test the claim-while-open path (bug 11 class). Imbuement cap (`Creativity + 3`) auto-turn-on (`Game1.AutoTurnOn`) is a per-copy setting, so its effect must still come from the action. |
| `dvote` / `dresolve` / `gvote` / `svote` / `wvote` / `gather` / `grouptravel` | Each vote: rejoin mid-vote (tallies not in ResumeState **(code)**). The holdout dies or gets carried mid-vote (quorum shrink). The vote is replaced by a new request. Two votes open at once (gather + sweep). Crossing / Enter Void consent (`AskCrossDest/AskVoidDest`). |
| `persuade` / `confront` | Rejoin during the minigame (`PersuadeScreen` arrays are static; `AutoChoice` is static). The target dies or is blipped. The persuader goes held mid-minigame. |
| `carryon` / `giveback` | Carry a character who is in a reaction prompt, held, in fractal, phased, projecting (Soul), or inside a void. Give back during combat. |
| `mapstep` | World map with a held player (Settle pays owed time? O8). Map step while a joiner is in options. |
| `input` | Raw input replay: confirm it never carries world changes (A3). |
| `test` | The harness itself: its ops must be deterministic (test ops are part of the trusted base). |

#### b) The 16 paths, MP and Timeline hazards

**Old 8** (per LVL 2/4/6/8 ability):

| Path | Abilities | What to try |
|------|-----------|-------------|
| Shadow | 10% unseen roll; `become one with shadow` invisibility + energy drain; items invisible (L6) | LogSight per player: does the invisible player's own copy still show their lines? Targeting an invisible teammate. Energy drain on whose clock while held? The unseen roll must use the world RNG on every copy. |
| Life | speak with races; `tame` / `pacify` (up to L animals); `augment` | Tamed animals = summons on the **world** clock (open gap). Tame an animal another player is fighting. Animal ownership after the owner disconnects. |
| Death | `raise` undead (≤ L); `spectralize`; drained foes rise; weekly revive | Undead on the world clock. Weekly revive (`RevitalizedDates`, world cycles) triggered while held. A revive inside `Snap()` during attack setup. Raise a dead **player character**. |
| Stars | 30–60% falling star on strike; destabilize; `starstrike`; `starsmite` | Star hits on teammates in the area. RNG count per strike must be equal on every copy. Destabilize a held teammate. |
| Heat | `flamestrike`; `sear`; more fire (L6); `inflame` / fire immunity (L8) | Fire spreading next to a held character (environment harm while frozen). `inflame` from a catch-up turn. Fire immunity on held vs present. |
| Body | stat grants; +3 body-part power; speed boost (L8) | **Speed changes cooldowns, so it changes how fast a clock runs.** L8 speed player vs normal: the cap and Lead math. |
| Light | sparks (≤ L); `evoke blindness/strike/healing/nexus` | Spark count at the limit across a rejoin. `evoke healing` "not in a fight" judged on Timeline combat mode vs the old check. Nexus = summon on the world clock. Blindness on a teammate (LogSight BlindPass per player). |
| Reality | modify object stats; `liquify`; `split`; `blip` | **liquify on another player (open desync).** `split` shallow-copies ContainedObjects (invariant). `blip` 3rd focus on a party member sets Energy −1000. `blip` non-party scrubs opinions across all historical architects: try it on a trader mid-trade or a persuasion target mid-minigame. |

**New 8** (path rework, 2026-11-28):

| Path | Abilities | What to try |
|------|-----------|-------------|
| **Time** | Quickened +5%; `mark` / `rewind` (12 s, once a day; a party death breaks it); `stall ~`; `stop` (everyone but you frozen 3 s, once a day) | **Highest risk.** `TimeFreeze` uses **world** `Cycle` **(code)**. `stop` cast by a **held** player: does the freeze expire before they even act, because world time is ahead? Does it freeze a teammate who is mid-reaction? `Timeline.OutOfTime` treats frozen as out of time **(code)**, so a party fully frozen except a held caster could stall. `rewind` across a Timeline snap, a district change or a group travel step. "12 s" on the personal or the world clock? Mark, then a teammate dies: the mark breaks on every copy. `stall` on a teammate's cooldown while they're held. Once-a-day on the world date. |
| Illusions | 8% miss; `mirror` doubles (1, then 2); `phantasm`; Displacement reaction | Illusions are entities: ID allocation order must match. A Displacement reaction is a prompt on the defender's copy only. It must also work while the defender is held (Snap). Doubles of a disconnected player. `Fooled()` lists per viewer must not depend on local player. |
| Ethereality | 10% pass-through; `phase` (5 s fractal + return-choice screen); `veil` / `unveil` a willing person; `crossing` (party via fractal to a visited place, once a day) | PhaseScreen is an overlay with static `_who`, `_scroll` **(code)**. Rejoin while it's open. Return choice while held. `veil` **another player's character**: what does "willing" mean in MP, and do they get a prompt? `crossing` uses GroupTravel consent and LocationTransfer statics, none in ResumeState **(code)**. Crossing with a held member or a member in a local screen. Crossing during Transition. |
| Void | `open void`; store; swallows spells; `eject`; `devour` / `disgorge` (a creature inside an object); The Deep: 4 linked permanent voids, `enter void` | **Devour a teammate**, then that player disconnects or rejoins. Who owns a creature held in a void? `PathVoid.Held()` relink after a transfer. `enter void` = cross-district LocationTransfer with `AskVoidDest`. Void swallowing a spell cast by a teammate. Void contents after the owner dies. |
| Storms | `thunderstrike`; `channel` into someone; overcharge 150, chain to 2; `stormform` 15 s; charge builds on its own | **Passive charge build-up is a timer.** On which clock, and does it build while held? Chain lightning picks 2 targets: tie-breaking must be deterministic and must not depend on list order from a local cache. Channel heal into a held teammate. Stormform stun immunity vs mindreave. |
| Forge | `temper` (duration); Artisan's Blessing item levels from kills; `reforge` screen (move/copy imbuements, ≤ 3 per item) | ReforgeScreen statics `_who`, `_dragging`, `_copy` **(code)**. Drag in progress when a claim lands. Reforge an item a teammate is trading for. Item level-up on a kill made by a teammate with the crafter's weapon. |
| Lore | choose 2 of 4 constellations per tier (`lorepick`) | The draw (`PathLore.Draw`) must be seeded identically. Rejoin between draw and pick. `OnMeleeHitTaken` effects on held victims. |
| Soul | once-bonus; harvest souls (hold 3) + `soulburn`; `project` (soul out 20 s); `phylactery` | **project**: whose turn is the soul body, is the real body targetable, and is the soul held/claimable by the Timeline? Soul-body illusions (`PathIllusions.Of(owner, soulBody)`). Phylactery saves from death inside `Snap()`. Phylactery item split by Reality, traded, or devoured by a void. Soul harvest when two players share a kill. |

Cross-path combos worth a dedicated scenario: **stop + phase** (a frozen world plus a fractal caster), **rewind + crossing**, **devour + blip**, **mirror + Displacement + void swallow** on one strike, **project + carryon**, **stormform + mindreave**, **split + reforge**, **liquify a container holding a phylactery**.

#### c) GameStates (53 found in `Game1`) **(code)**

Classify, then test each class with the generic set:

| Class | States | Required cases |
|-------|--------|----------------|
| Lobby / pre-game | mplobby, mpcharwait, joingame, choose*, pick*, findarchitect/architectfound/findstartlocation, generatingworld/generatehistory, worldgenscreen, decidecompanion, languageselect | Lobby chaos (exists). Language change in the lobby on one copy. Console checkbox toggled while a joiner connects. Host leaves during char creation. Seed and settings hash with mismatched languages. |
| Shared turn prompts (WaitStates) | partyturn, reaction, messagereply, trypickup/trydrop/trytake/tryplace, triggerrupture, travelmenu, gathering, exposition (disturbance choice) | Prompt owner only. The owner goes held / unconscious / dead / disconnected **while** in it. Claim while open. Rejoin while open (SharedState maps it). |
| Own-turn screens | tradegui, crafting, charedit, partymanagement, imbuementmanage + the path overlays | Claim closes them on every copy (bug 11). Usable at the cap. |
| Purely local | optionsmenu (background frames), savinggame, loadinggame, viewhistory, credits | **savinggame is not mapped in SharedState (code):** rejoin during the host's autosave. Options menu open for 10 min while others play (background frames). |
| Transitions | easein, exposition, switchtotravelexposition, intermediate, deadsave, dead | Rejoin mid-transition. Death screen for one player while the other continues (spectate banner). |
| Single-player only | ascendant, combatsim, chronicle | Assert unreachable in MP (O5). |

#### d) Commands (142 `CommandID`s)

Don't hand-write 142 scenarios. Generate them:

1. A **command table** auto-extracted from `RunCommandInner` (ID, target kind, required path/level/item).
2. Setup op `grant` (console `/learn path X 8`, `/learn spell all`, `/item`) makes every command reachable. Today most exotic commands exit early with "You don't know how to do that", so their success paths have never run in MP.
3. For each command × target-kind (self, teammate, NPC, object, structure, block, nothing), with the Clock axis: run, then O1/O2/O8. Use `LIGHTREALM_FUZZ_IMMORTAL=1` only for the reachability pass, then again without it.
4. **Typed vs clicked equivalence.** For verbs that have a click path (pick up, drop, take, enter, trade, examine), DEEP after typed == DEEP after clicked.

Known-sharp commands to start with: `blip`, `split`, `liquify`, `mindreave` (sets the target unconscious; 864000-cycle cooldown on the world date), `shapeshift` (`ArchitectILookLike` → then group travel / persuade), `carve` / `write` / title (free text), altar offerings (lightninggrenade, spatialgrenade, convertmaterialtodivine, divineartifact; `LastDivinationCycle`), `raze` / `dig` / `knock` / `repair` (structure actions that skip `BeforeCommand`'s snap-to-present), `ascend` (unloads the district), `conjure_spark`.

#### e) Timeline-specific scenarios (the temporal anomalies)

From the earlier analysis plus new paths. Each one is a scenario with a precise check:

| ID | Scenario | Check |
|----|----------|-------|
| T1 | Held character becomes unconscious or hold-stunned (mindreave, pain threshold, surrender, a drop puts them unconscious) | Liveness. Their timers must advance or the Timeline must skip them. Must not stall at the cap. |
| T2 | Held character is bleeding, then the party enters the map / gathers (Settle) vs reunites (Snap/Unite) | O8: the same owed time is paid on every path. |
| T3 | Held character with lethal bleed is attacked, and `Snap` kills them before `reaction` | No reaction prompt for a dead defender. Turn moves on. |
| T4 | Same verb, two routes: click-pickup vs `pick_up`, from a catch-up turn | Same snap-to-present behavior. |
| T5 | Held character stands in spreading fire, a trap, Blight, or under a thrown object | Pick a design: hurt with no turn, or immune until Live. The test pins whichever you choose. |
| T6 | Banked lag before an ambush (Transition gives catch-up turns, most behind first) | Document. Fail only if the ambushed player gets no turn before the laggards finish. |
| T7 | Combat flaps (escape task, stun, hide, summon timeout) while a prompt is open | Mode changes ≤ 1 per N cycles. No prompt is orphaned. |
| T8 | Turn thrash: 3 players spamming claims for 5 min | No lost input (each sent action applies or is reported dropped). No player starved > 10 s. |
| T9 | A message sent to a held player; a teammate kills or persuades the sender before it's due | The late reply is handled. `Persuasion.Waiting` is cleaned up. |
| T10 | Day-gated powers from a held character: mindreave, altar, split date, mark/rewind, stop, crossing, Death revive | One rule for "which clock" across all of them, enforced by test. |
| T11 | Rejoin during a catch-up turn, during Transition, at the cap | O3. |
| T12 | **stop** from present / held caster; frozen teammate mid-prompt; all-but-held frozen | Liveness + O8. |
| T13 | **rewind** after the world advanced past the mark (held vs present) | The position restores on every copy. The mark breaks if a party member died in between. |
| T14 | **project** soul while held; claim as the soul; the body is attacked | The turn goes to the right entity. Liveness. |
| T15 | Storm charge / temper duration / phase 5 s / stormform 15 s measured on held vs present | Each matches its documented clock. |
| T16 | Speed differences (Body L8, Time Quickened) between two players over 2,000 cycles | Cap math holds. No runaway Lead. |
| T17 | Summons, undead, tamed animals and illusions on the world clock act while the owner is held | Decide the rule (open gap). The test pins it. |
| T18 | A loaded MP save starts with the Timeline off (open gap) | The first key silently claims. The world doesn't run on. |

#### f) Connection and session lifecycle

| ID | Case |
|----|------|
| S1 | Joiner crash at every interesting seq (fuzz `FUZZ_REJOIN=1` picks them), then rejoin with a transfer. O3. |
| S2 | Host crash, then reload the autosave while joiners are ahead of it (`_hostSeq` / `_sent` reset, so seq reuse). |
| S3 | Rejoin during host autosave (savinggame not in SharedState). |
| S4 | A player leaves for good: `carryon` takes their characters. Votes re-quorum. Their summons, voids and illusions are cleaned up. |
| S5 | Mismatched per-machine settings: autosave interval (`LocationsSinceAutosave` is a world field driven by a local setting), language, resolution, auto-heal box, auto-turn-on. |
| S6 | Console on: `/spawn`, `/item`, `/learn` racing a claim (the "console" op isn't a TurnKind). Commands stay silent on every copy. |
| S7 | Realmwalker MP (`rwmprun.sh`): drop-while-held puts the character unconscious → T1. |

#### g) Localization in MP

| ID | Case |
|----|------|
| L1 | Host English, joiner Pseudo: full fuzz, DEEP equal (O7). |
| L2 | Switch language mid-game on one copy (`Loc.Reload`, the `Changed` event): DEEP unchanged, no entity touched. |
| L3 | Pseudo tripwire: no Pseudo marker char in any entity field, NetAction payload, save, or `Data`. |
| L4 | YOULINE + Pseudo: "Name …" conjugation runs on `Data` and then displays translated. |
| L5 | Free text (carve / name) with emoji, RTL, quotes, newlines, >200 chars, and strings equal to an English catalogue key (does `Loc.Show` swap a player's carved text?). |

---

## 7. Layer 3: adversarial fuzzers (new modes on `MultiplayerFuzz.cs`)

| Mode | What it does |
|------|--------------|
| `FUZZ_ABILITY=1` | Grants all 16 paths at L8, all spells, invocations. Each turn it picks a random known ability and a target **weighted toward teammates and shared objects**. Logs `ABIL id actor target clock-state`. Coverage line: abilities × target-kinds hit. |
| `FUZZ_CLOCK=1` | Adversary for the Timeline. One player maximizes lag (idles, then catch-up bursts). Others hammer claims at the cap. Random stop / rewind / phase / project. |
| `FUZZ_SCREENS=1` | The other players open and close random local screens and overlays every few frames while the actor plays. Extends `FUZZ_STATES` to the path overlays. |
| `FUZZ_REJOIN=1` | Kills and restarts a joiner at interesting seqs, using a transfer or history catch-up at random. |
| `FUZZ_NET=1` | Net chaos shim in `LanTransport`: latency 0–400 ms, jitter, reordering within the protocol's allowance, a 1% drop with resend, a 3 s freeze. |
| `FUZZ_LANG=1` | Random copy in Pseudo. |
| `FUZZ_KILL=1` | Random deaths and revives (Death L8, phylactery) at random states. Judge by STALL / identical lines, not a turn count (KILLONE never "finishes"). |

All fuzzers run with O1 (N=25), O2, O4, O5, O6 and `LIGHTREALM_MP_LOCALCHECK=1`, and record for L1 replay. **Every failure is auto-minimized**: replay the recorded log, bisect the action list, and keep the shortest prefix that still fails. The result is saved as a regression scenario under `Tests/mp-regress/NNN.log`.

## 8. Layer 4: soak

- 10k+ waits with a joiner idle on the action bar and character sheet (transient table at 5000; log trim at 400 with `AnnouncementsLastTick`).
- A 2-hour 3-player FUZZ_ABILITY + FUZZ_NET run with memory sampling. Pass: no growth > X MB/hour, DEEP equal throughout.

## 9. Layer 5: human checklist (keep short)

Banners say the right "waiting for them to …" for each new screen (phase choice, reforge, lore pick, void destination, crossing consent, persuade). Another player's illusions and invisibility look right on my screen. The Timeline bar over every overlay. Translated UI in a 2-player game.

---

## 10. Runner and reporting

`Tools/mpsuite.sh BUILD OUT TIER`, one game at a time (the user watches the windows):

| Tier | Contents | Time |
|------|----------|------|
| `smoke` | L0 audits + 1 expansion of every scenario + 5-min FUZZ_ABILITY | ~15 min |
| `full` | Pairwise matrix + every fuzzer 20 min each + L1 fork over all recorded logs | ~4–6 h |
| `night` | Cartesian matrix for Timeline + paths, soak | overnight |

Output: `OUT/summary.md` with one row per scenario expansion (PASS / FAIL / KNOWN / STALL-with-cause), a coverage table (ops × axes, abilities × targets, states × perturbations, with every never-hit cell listed), the first-divergence report for any O1/O2/O3 failure, and the minimized repro paths.

---

## 11. Build order

1. **Oracles first** (nothing else is trustworthy without them): O1 DEEP every N, O2 SidePrint, O4 stall classifier, O5 invariants, A5 TurnKinds parity. Then re-run the existing suite: every new failure here is a real bug the old oracle missed.
2. **L1 fork oracle + record/replay + auto-minimize.** This is the cheapest way to find the whole "not in ResumeState" class (votes, LocationTransfer, GroupTravel crossing/void, screen owners).
3. **Scenario framework v2**: reset-per-scenario via transfer, declarative steps, pairwise expansion, quarantine of the 6 baseline failures.
4. **Catalog batch 1 (highest risk)**: Time (stop / rewind), Ethereality (phase / crossing / veil a teammate), Void (devour a teammate / enter void), Soul project, votes + rejoin, autoturn/console race, T1–T3, liquify on a teammate.
5. **Fuzzers**: ABILITY, CLOCK, SCREENS, REJOIN, then NET (needs the transport shim), LANG.
6. **L0 Roslyn audits** (A1, A2, A4, A6), reusing the LocTool Roslyn setup.
7. Catalog batches 2+ (remaining paths, generated command table, states, lifecycle, loc), then soak.

Rulings (user, 2026-11-28) the tests check against:
- **Timed abilities run on the user's own clock** (`Timeline.ClockOf`). Used at 12:00, ready again when their own clock reads 12:00 the next day (rolling 24 h, not the calendar day). Applied to: `PathDaily` (rewind, stop, crossing, split), stall, phantasm, Displacement, the mark window, altar divination, mindreave, Death's weekly revive, storm idle self-damage. Not changed: durations stamped on the world cycle (temper, illusion life, project's 20 s, void life, Time "stop" freeze).
- **Frozen characters** (Timeline-held or Time "stop") take no tick damage; attacks and spells still hit them. This already held: both kinds skip their own update, which is where bleeding, fire, pain and storm build-up tick.
- **Imbuements, party management and the appearance editor take no time** and open on anyone's turn without claiming it (`FreeScreens.cs`: the game runs under them on background frames, like the settings menu).
- **Teammates can be targeted with anything.** The one hard refusal (tying up a party member) is gone; the surrender rule still applies.
