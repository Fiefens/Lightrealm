# Path Rework + Combat AI Rework: Implementation Plan

Status: design approved in conversation (2026-11-24), nothing implemented yet. Numbers marked *(tune)* are starting values to
check with CombatSim, not decisions.

Goal: grow from 8 paths to 16, and rework how architects choose and fight targets at the same time. Several new paths
(Illusions, Void, Time) only work if the AI understands them.

---

## 0. What exists today (the starting point)

| System | Where | Today |
|---|---|---|
| Path registry | `PathScreen.cs` `Paths[]` + `Ladder` | 8 hard-coded `PathInfo`s, ladder is display text only |
| Path levels | `Architect.PathOf*Level` (Architect.cs ~1093) | one `int` property per path |
| Channelling | `PathScreen.Channel` | stat up on odd levels and 9+; Ctrl+letter shortcut |
| Path GUI | `PathScreen` | one ring of 8, `RingRadius = 370`, centre (800,730), detail panel on the right |
| Fractal state | `Architect.Fractallize(cycles)`, `FractalCycles`, `RematerializeLocation`, ticked in `Game1` ~10188 | expel = `Fractallize(999999)`; extract sets `FractalCycles = 0` |
| Loss | `Game1` ~9672 | game over only when **every** party member is dead; fractal members aren't considered |
| Reactions | `Game1` ~6071 / ~16236 | sustain, duck, jump, roll, disarm, redirect, parry, block (keys S D J R N C P B) |
| AI targeting | `Architect` ~7960 | scan `Block.Architects` by opinion; the **last** match becomes `TargetArchitect`; task locked for 1000 cycles; invisible targets lost every 10 cycles |
| Once-per-day | Death LVL 8 revive (Architect.cs ~5877) | reuse its day-tracking pattern |
| Testing | `ConsoleCommands` (`/learn path`), CombatSim (`LIGHTREALM_COMBATBALANCE`), MpScenarios, DeterminismTest, `LIGHTREALM_UITEST` | |

A cycle is 0.1 s; 10 cycles = 1 s.

---

## 1. Shared systems (build these first)

### S1. Path registry v2
- Extend `PathInfo` with `Ring` (Inner/Outer) and a structured ladder: `(Level, Text)` stays for display, plus the
  abilities' command names, so the screen, `/learn` and the help text all come from one place.
- Add `PathOfTimeLevel`, `PathOfIllusionsLevel`, `PathOfEtherealityLevel`, `PathOfVoidLevel`, `PathOfStormsLevel`,
  `PathOfForgeLevel`, `PathOfLoreLevel`, `PathOfSoulLevel` as `int` properties, matching the existing style so old saves load
  with them at 0. *(Check the save serializer picks new properties up with defaults.)*
- Update `Architect` ~4524 (path summary), `/learn path`, the AI ability list (~417) and CharacterSheets.

| Path | Stat | Shortcut *(check for Ctrl conflicts)* | Colour idea |
|---|---|---|---|
| Time | FOC | Ctrl+T | pale teal / clockwork brass |
| Illusions | CHA | Ctrl+I | iridescent pink-violet |
| Ethereality | DEX | Ctrl+E | ethereal biome violet (160,120,210) |
| Void | CRE | Ctrl+V | near-black with a violet rim |
| Storms | STR | Ctrl+S | electric blue-white |
| Forge | END | Ctrl+F | ember orange on iron grey |
| Lore | FOC | Ctrl+O | starfield indigo + gold |
| Soul | END | Ctrl+U | spectral cyan |

Stat totals across all 16 paths: AGL 2, CHA 2, STR 2, DEX 2, CRE 2, FOC 3, END 3.

### S2. Path GUI: two rings
- **Inner ring**: the original 8 at a smaller radius (~240), with short spokes from the souls in the centre.
- **Outer ring**: the new 8 at ~470, rotated 22.5° so each sits in the gap between two inner nodes. Their longer spokes run from
  the centre *between* the inner nodes.
- Centre (800,730) with an outer radius of 470 spans y 260 to 1200, which fits inside the panel (120 to 1320). Shrink the node
  size slightly.
- Hover highlights the spoke; the soul mote already travels along the selected spoke, so it now travels further for outer paths.
- Detail panel unchanged, except for Lore, which gets a constellation sub-view (see the Lore section).
- Update `NodeCenter` (used by tests and the trailer) and `NodePos(i)` to be ring-aware.

### S3. Path HUD meters
One small strip beside the energy bar, showing only meters you have:
- Storms **Charge** bar
- Soul **harvested souls** (0 to 3 pips)
- Time **mark** countdown (12 s) and daily-use pips
- Void count of open voids
- Illusions count of active illusions

### S4. Daily-use tracker
A generic `PathDailyUses` record (ability to the last day used), using Death LVL 8's day logic. Used by Time rewind, Time stop
and Ethereality crossing.

### S5. Pre-roll avoidance hook
A single function, called in hit resolution **before** reactions and every other modifier, that returns "avoided entirely":
- Illusions LVL 4 *shifting body*: X% of any strike
- Ethereality LVL 2 *thinning*: Y% of physical strikes

Both roll from `GameWorld.rnd` for determinism and both announce the dodge. They stack as two independent rolls.

### S6. Fractal state rework (needed by Ethereality, Void, expel/extract)
Make the fractal realm a proper state with clear outcomes.

**States** (computed, not stored):
- *Present*
- *Fractal, returning*: `FractalCycles` is finite, or the member is held in a void whose owner can disgorge them
- *Fractal, stranded*: permanent, with nobody present who can extract, unveil or disgorge them
- *Dead*

Replace the magic number `999999` with a `Fractal.Permanent` constant.

**Point of no return (loss rule):** the party loses when no member is Present and alive, **and** no fractal member is
returning. This replaces the "all dead" check at Game1 ~9672 and ~9859; the reason text names what happened ("lost to
the fractal realm").

**A fractalled player character:**
- can't act or see; their screen shows a full overlay, "You are in the fractal realm", with soft particles and no world view
- in single player their turn is skipped
- in multiplayer the overlay is per player, and the Timeline treats them as absent (snapped to the present on return)

**Only returning members left:** the overlay shows **Wait**, which fast-forwards cycles until someone rematerializes. The world
keeps running, so a timed effect, a void owner or an ally's unveil can bring them back. If no return is possible, the game is lost.

**Edge cases:**
- The rematerialize location is unloaded (the code already checks `IsLoaded`).
- The room was destroyed: fall back to its block.
- Inventory is dropped on fractallize today. Keep that for hostile expel, but **not** for voluntary phase, veil or crossing.
  Add a `keepInventory` flag.

**Tests:** a unit test for each state transition and for the loss rule, and an MP scenario `fractal` (one player veiled while
the other plays on; the host stranded, so a loss).

### S7. Illusion entities + suspicion
- An illusion is an `Architect` with `IsIllusion = true`, an owner, a lifetime and **no physical effect**: zero damage, can't
  be grabbed or looted, and leaves no corpse.
- Each hostile keeps its own **suspicion** of each illusion:
  - hit it with a weapon: it's revealed to that attacker at once
  - hit it with a spell or ability: revealed after 2 hits
  - once revealed, that attacker ignores it from then on
- Constructs never fall for illusions, matching the Shadow rule.
- The illusion dissolves when its lifetime ends, or when every hostile in the room has seen through it.

### S8. New reaction: Displacement
- Added to the reaction set (key **I** *(check it's free)*, plus a button beside redirect).
- Available only when you have Illusions LVL 8 **and** at least one illusion of yours exists.
- It always avoids the strike completely and destroys one illusion (you "were never there"). There's no real repositioning,
  because the world has no positions inside a room.
- Shares the reaction cooldown so it can't be chained more than once per X cycles *(tune: 30)*.
- Animation: you fade into a shimmer, and the illusion bursts into motes. Add it to `CharacterRectsCombat` (or reuse roll
  frames with a tint for now).

### S9. Room time-freeze + cooldown manipulation
- Add `Room.FrozenUntilCycle` and `Room.FreezeExempt` (the caster).
- `UpdateNonPlayerWorld` and the party turn loop skip frozen architects in that room. Their cooldowns, bleeding, fractal and
  fire timers also pause.
- DiamondFx pauses emitters in that room, and the room is drawn desaturated.
- MP: other players in the room are frozen too, with an overlay. This is scoped to the room so the Timeline's world clock is
  untouched (it counts as a world-based effect).
- `Stall`: `target.CooldownCycles += N`.

### S10. Item levels + imbuement codex (Forge)
- `Object.ItemLevel` (0 means unblessed) and `Object.BlessedBy`.
- `Architect.ImbuementCodex`: the set of imbuement types learnt via Reforge.
- `Object.Masterworked` flag.

---

## 2. Combat AI rework

The problem today: each architect scans the block, takes the last hostile it sees, and focuses that one target for 1000
cycles. Everyone piles onto one party member, and nothing about the fight (who's hurting me, who's weak, illusions,
numbers) changes their mind.

### A1. Target scoring (replaces the last-match pick)
Every **10 cycles** *(tune)*, score each hostile in the block or room:

```
score = hostility                 (from opinion: < -100 kill, < -50 disable)
      + threat                    (damage this target dealt to me / my allies in the last ~5 s)
      + opportunity               (low energy, prone, unconscious-soon, disarmed, mid-cast)
      + sameRoomBonus
      - crowding                  (how many of my allies are already on this target, see A2)
      - suspicion                 (illusion I'm unsure of; revealed illusion = excluded)
      + roleBias                  (see A3)
```

Only switch target if the new score beats the current one by at least 30% *(tune)*. This hysteresis stops flickering.
Invisible targets are still lost as they are today.

### A2. Engagement slots (many attacking one)
Each target has **attack slots** *(tune: 2 melee, plus unlimited ranged)*. An architect that can't get a slot picks another
target, uses ranged attacks, buffs or heals allies, or waits for an opening. Fights become readable, and a lone player isn't
stunlocked by six guards. Bosses and calamities can ignore slots.

### A3. Roles (from profession, race and stats)
| Role | Who | Behaviour |
|---|---|---|
| Bruiser | high STR/END, mercenaries | holds one target, rarely switches; stays on whoever hits back |
| Skirmisher | high AGL/DEX | picks off the weakest or most exposed; switches readily |
| Caster | spell users (FOC/CRE) | prefers abilities; targets clusters with room-wide effects; goes for casters |
| Protector | guards, bodyguards, loyal companions | covers allies: attacks whoever is hitting its ward, intercepts (reuse the Intercept action) |
| Wild | WildRaces | the nearest or most recent attacker; flees when hurt |
| Construct | ConstructRaces | cold logic: highest threat, ignores illusions and fear |

### A4. Situations
- **1 vs 1 (duel):** use the whole kit. Cycle abilities on cooldown, vary reactions instead of repeating one, and back off at
  low energy. Surrender is allowed (`ArchitectsWhoISurrenderedTo`) for people who would rather live; wild beasts flee instead.
- **1 AI vs many:** a morale check each time an ally falls or energy crosses 50% / 30%. When badly outnumbered: flee,
  surrender or fight to the death, depending on role and courage. Prefer room-wide abilities, and prefer the most dangerous
  attacker over the nearest.
- **Many AI vs 1:** engagement slots apply. The rest harass at range, guard exits, or go for the player's summons, animals or
  illusions (and can be fooled by them).
- **Many vs many:** disciplined groups (guards, divisions, anyone with `Group.Leader`) focus-fire the leader's mark;
  undisciplined groups score targets independently. Protectors peel attackers off weak allies.

### A5. Morale
`morale = courage(profession, race) + allies standing / enemies standing + energy fraction - recent heavy hits`.
Breakpoints: hold, back off (more defence, fewer attacks), flee, surrender. Constructs and undead have no morale.

### A6. Path awareness
- **Illusions:** handled through suspicion (S7).
- **Void:** after 2 of an architect's projectiles or spells have been eaten, it switches to melee or a different target.
- **Storms:** when a target's Charge bar is near full, Skirmishers and Casters keep away (they target others for a while).
- **Ethereality / fractal:** fractal targets are dropped; when they return, they're re-scored from scratch.
- **Time stop:** frozen architects do nothing. On thaw they re-score, with the time-stopper's threat jumped up.
- **Soul phylactery:** a smart foe that knows of it may steal the object (low priority, later).

### A7. Constraints
- All randomness comes from `GameWorld.rnd`, in a fixed order (DeterminismTest and MP must stay in sync).
- CombatSim's AI must mirror A1 to A5, or balance reports will lie. The memory note already says "CombatSimEngine mirrors the
  rules by hand".
- Performance: scoring is O(hostiles in the block) every 10 cycles, which is cheap. Don't scan districts.

---

## 3. The eight new paths

Odd levels (and 9+) raise the path's stat, the same as today. Commands follow the existing `verb ~` style.

### Path of Time (FOC): *bend the order of things*
| LVL | Ability |
|---|---|
| 2 | **Quickened** (passive): +5% Speed *(tune)* |
| 4 | **`mark`** / **`rewind`**: mark a moment. Within 12 s (120 cycles) `rewind` returns your body to it: the room you were in, energy, body-part health, bleeding and statuses. **Once per day.** If any party member dies after the mark, the mark breaks ("the thread snaps") and you can't rewind to before they were dead |
| 6 | **`stall ~`**: the target gains +N cooldown cycles *(tune: 10 + FOC)*; cooldown 15 s |
| 8 | **`stop`**: everyone except **you** freezes for 3 s (30 cycles), allies and other players included. Once per day. Uses S9 |

- Snapshot: self only. Inventory isn't rewound; dropped items stay dropped.
- FX: the mark leaves a faint afterimage that stays until it expires; rewind pulls you back along a ghost trail; stall puts a clock
  ring over the target; stop desaturates the room, freezes particles, and shows a ticking sound/visual.
- MP: rewind only touches your own state, which is safe. Stop is room-scoped (S9).

### Path of Illusions (CHA): *deceive and outwit*
| LVL | Ability |
|---|---|
| 2 | **`mirror`**: an illusory double of you. Hostiles may target it (A1 scoring with suspicion). Max 1, then 2 from LVL 6 *(tune)*. Lifetime 30 s |
| 4 | **Shifting body** (passive): you completely avoid X% of strikes *(tune: 8%)*, before any other factor (S5) |
| 6 | **`phantasm`**: an illusion of a **random procgen beast** (CreatureArt draws it) with **its own AI**. It attacks enemies (unsuccessfully: swings land and do nothing) and draws their attention. Revealed by one weapon hit or two spell/ability hits, per attacker (S7). Cooldown *(tune: 45 s)* |
| 8 | **Displacement** reaction (S8): avoid an incoming strike entirely by trading it to one of your illusions, which is destroyed |

- Phantasm needs procgen beast stats for scoring (pick a WildRace at a size like yours) but deals 0 damage.
- FX: illusions have a faint chromatic shimmer, visible only to the owner and their party. They shatter into prism motes
  when revealed.

### Path of Ethereality (DEX): *step between the world and the fractal realm*
| LVL | Ability |
|---|---|
| 2 | **Thinning** (passive): Y% of physical strikes pass through you *(tune: 10%)*. No trade-off (S5) |
| 4 | **`phase`**: you enter the fractal realm for ~5 s, keeping your inventory, then come back in this room or an adjacent room or block of your choice. This escapes fights, captivity (Captives.cs) and locked structures |
| 6 | **`veil ~`** / **`unveil ~`**: send a touched object or a willing person (or an enemy below 1/3 energy, resisted like expel) into the fractal realm; `unveil` brings them back to your current location. Veiled allies are **returning** (S6) while you live |
| 8 | **`crossing ~`**: once per day, take your whole party through the fractal realm to any location you've visited. The party spends ~10 s fractal on the way (using S6, so it doubles as a live test of the rules). Ethereal regions also become passable on the world map |

- `veil` reuses the expel/extract code paths and SFX (`Expel` / `Extract`); crossing uses the `EtherealRupture` SFX.
- AI: a veiled enemy is a "stranded" enemy. Quests that need them alive should treat veiled as "held", like captive.

### Path of Void (CRE): *nothing that holds everything* (absorbs Path of Space)
| LVL | Ability |
|---|---|
| 2 | **`open void`**: a void tied to this room for 3 minutes *(tune)*. `put ~ in void` / `take ~ from void`. While it's in your room it **sometimes eats things targeted at you** *(tune: 20%)*: thrown items, projectiles, spell bolts. Eaten items are stored; eaten spells are stored as a charge |
| 4 | **`eject ~`**: fire something the void holds at a target. Item damage scales with the item's weight (Reality's weight changes combo with this); a stored spell is re-fired as yours |
| 6 | **`devour ~`**: pull in a creature below 1/3 energy; it may struggle free *(STR/END contest)*. **`disgorge ~`** spits it back out. Held creatures are in the fractal state (S6), flagged `HeldByVoid` |
| 8 | **The Deep**: voids are permanent and all linked. One shared store, up to 4 open voids *(tune)*. Anything devoured or stored at one void can be disgorged or taken at any other, so you can move creatures and items across the world. **`enter void`** / **`emerge at ~`** moves you (and willing party members in the room) between your voids |

- FX: the opposite of Light's sparks. Particles pull inward, and the void's rim is black with a violet edge. Eject is a reversed
  inward-collapse burst.
- Space ideas are folded in: voids are the beacons, and devour + disgorge is the "move things across places" ability.

### Path of Storms (STR): *carry a storm you can't fully hold*
**Charge meter** (S3), 0 to 100. It rises constantly *(tune: +1/s, +3/s in combat, +5 when you're hit)*. When it hits max,
it **discharges on its own**: a stunning thunderstrike at a random architect in the room other than you. It's weighted toward
hostiles, but allies can be hit. Charge resets to 0.

| LVL | Ability |
|---|---|
| 2 | **`thunderstrike ~`**: spend 25 charge for an energy strike. Damage scales with STR |
| 4 | **`channel ~`**: spend charge into a target: **heal** a person or construct, or **set flammables alight** |
| 6 | **Overcharge**: max 150, charge rises faster, thunderstrike hits harder; the automatic discharge chains to 2 targets |
| 8 | **`stormform`**: for ~15 s you can't overflow, you arc at a hostile every 2 s, and you're immune to stun and prone. Afterwards you're **spent**: charge 0 and an energy drain |

- The meter is visible to everyone at a glance (crackle intensity on the body scales with charge), so the AI (A6) and other
  players can read it.

### Path of Forge (END): *your work carries your name*
| LVL | Ability |
|---|---|
| 2 | **`temper ~`**: give a held weapon a temporary damage bonus *(tune: +5% for 60 s)*. At a forge it also restores integrity |
| 4 | **Artisan's Blessing**: weapons you craft are blessed at item level 1. When a blessed weapon kills an enemy of **higher level than the weapon**, it gains a level. +1.5% power per level *(tune)*, cap 10 |
| 6 | **`reforge ~ into ~`**: move one imbuement from one item to another; the source loses it. The imbuement type joins your **codex** (S10) |
| 8 | **`masterwork ~ with ~`**: at a forge, add an imbuement of your choice **from your codex** to an item. Limits: once per item, it costs materials of the item's rarity, and you can hold at most (Forge LVL - 5) masterworked items at a time (3 at LVL 8) |

- Multiplayer: you can temper, reforge and masterwork other players' items (with a trade-style accept).
- The blessed item's level shows in its tooltip with a small glowing maker's mark on the icon.

### Path of Lore (FOC): *the constellations*
Not a ladder. At LVL **2, 4, 6 and 8**, draw **4** unclaimed constellations from the 24 and **pick 2**, so you end up with 8 of
the 24. Picks are saved; a pending pick survives closing the screen. The draw comes from `GameWorld.rnd` (deterministic). LVL 9+
only raises FOC.

GUI: channelling Lore opens a star-chart sub-view with all 24 constellations drawn as linked stars. Owned ones are lit; the 4
offered ones pulse; click 2.

The 24 minor abilities ("jack of all trades"). All are *(tune)*. Several are named after races I only know by name; rename if the
lore doesn't fit.

| # | Constellation | Minor ability |
|---|---|---|
| 1 | The Prism | +5% max energy |
| 2 | The Photonexus | Your hits reveal invisible targets for 3 s |
| 3 | The Wyrm | +10% damage against creatures larger than you |
| 4 | The Shiba | Wild animals are less likely to attack you on sight |
| 5 | The Debtshiba | 10% better prices with merchants |
| 6 | The Serpent | Bleeding on you stops 30% faster |
| 7 | The Shade | Slightly harder to see in dark rooms |
| 8 | The Nightfell | Blindness on you lasts half as long |
| 9 | The Guardian | Constructs deal 10% less damage to you |
| 10 | The Isofractal | Time spent fractal is 25% shorter; you sense fractalled allies |
| 11 | The Quetzal | +10% overworld travel speed |
| 12 | The Cnidriarch | Melee attackers have a 5% chance to be stunned when they hit you |
| 13 | The Moari | Get up from prone faster |
| 14 | The Cassartrae | 25% less likely to be disarmed |
| 15 | The Felae | +5% roll and dodge chance |
| 16 | The Luminarch | +15% healing received |
| 17 | The Archaix | Inspecting someone shows their level and strongest stat |
| 18 | The Hypernexus | Conjured things (sparks, voids, illusions, undead) last 10% longer |
| 19 | The Shobe | Resting and eating restore 20% more energy |
| 20 | The Keep | +3% damage for each ally in the room (max +9%) |
| 21 | The Calamity | +10% damage below 30% energy |
| 22 | The Lair | Beasts and lairs drop one extra item sometimes |
| 23 | The Bell | Hostiles entering an adjacent room are announced (RoomWatch) |
| 24 | The Prismite Shard | Gathering yields +1 occasionally; crafting uses 10% fewer materials |

Implementation: `Architect.LoreConstellations` (a set of ids) plus a `PendingLoreDraw`. Each effect is a small check at an
existing hook (damage calc, bleed tick, prices, RoomWatch, GatherScreen, and so on). Build them in groups that share a hook.

### Path of Soul (END): *the soul as a tool*
| LVL | Ability |
|---|---|
| 2 | **Inner light** (passive): +1 FOC, CRE and CHA (all non-physical stats), mirroring Body LVL 2 |
| 4 | **Harvest**: killing anything (any level) gives you a **harvested soul**, max 3 held (S3 pips). **`soulburn`** spends one for a short combat surge *(tune: +10% damage, +10% reaction chance, 8 s)*. Harvested souls are separate from the souls used to channel paths, so they can't level paths |
| 6 | **`project`**: your soul leaves your body for ~20 s. You can see, pass through walls, and move into adjacent rooms and blocks. Your body is helpless, and if it's hit you snap back |
| 8 | **`phylactery ~`**: bind your soul to an object you hold (one at a time). When you die: the object takes heavy integrity damage *(tune: 35% of max)* and you revive where you fell with low energy. **Hard rules:** the object can **never regain integrity by any means** (temper, forge repair and Reality integrity increases are all blocked); it's damaged on every death; **when it breaks, you die**, wherever you are. It can be stolen or destroyed |

- Order with Death LVL 8 (daily revive): Death's revive happens first; the phylactery only triggers if that's used up.
- The integrity lock needs one central check, `Object.CanRestoreIntegrity`, used by every repair path.
- FX: harvested souls are small orbiting wisps; soulburn flares them into your body; the projection is a translucent cyan
  silhouette; the phylactery object faintly pulses with your heartbeat.

---

## 4. Build order

Each phase ends with a build, unit tests and a short in-game check before the next starts.

| Phase | Content | Depends on |
|---|---|---|
| P0 | S1 registry, S2 two-ring GUI, S3 HUD strip scaffold, `/learn` for 16 paths; new paths channel and raise stats but have no abilities yet | none |
| P1 | **AI rework** A1 to A5 + CombatSim mirror; a before/after balance report | none |
| P2 | S6 fractal rework + **Ethereality** | P0 |
| P3 | S4 daily tracker, S5 avoidance hook, S9 freeze, then **Time**, **Storms**, **Soul** (self-contained) | P0 |
| P4 | S7 illusions, S8 Displacement, then **Illusions** + A6 awareness | P1, P3 (S5) |
| P5 | **Void** (devour uses S6) | P2 |
| P6 | S10, then **Forge** | P0 |
| P7 | **Lore**: draw/pick UI, then the 24 effects in hook groups | P0 (some effects touch P2/P5) |
| P8 | Balance pass (CombatSim, all 16 paths at LVL 2/4/6/8), MP scenario pass, trailer and node-click hooks | all |

P1 and P3 can run in parallel; they don't touch the same code.

## 5. Testing per phase
- **Unit tests** (`LIGHTREALM_UITEST=unittests`, new `UT_ONLY=paths`): every command parses; LVL gates; daily limits; rewind
  broken by a death; phylactery integrity lock on every repair path; void store shared at LVL 8; Lore draws are deterministic
  and never repeat a constellation.
- **Fractal rules**: one test per state and the loss rule (S6).
- **CombatSim**: AI before/after; each path's combat abilities at LVL 2/4/6/8 against a baseline fighter.
- **Determinism**: DeterminismTest with a path user in a fight (Storms discharge targets, illusion suspicion and Lore draws all
  use `GameWorld.rnd`).
- **MP**: new MpScenarios `timestop`, `fractal`, `voidlink`, `displace`; all new commands route through `TurnActions.InterceptOp`.
- **Visual**: `LIGHTREALM_UITEST` shots of the two-ring screen, the Lore star chart, the HUD meters and the fractal overlay.

## 6. Open questions
1. Illusions LVL 4 (any strike, X%) and Ethereality LVL 2 (physical only, Y%) are both full-avoid passives. Is that enough of
   a difference, or should one become damage reduction?
2. Storms' automatic discharge: should it be able to hit allies (more chaos) or hostiles only?
3. Ethereality LVL 8: crossing (party fast travel) is the proposal. An alternative is *sanctuary*: on lethal damage, slip
   into the fractal realm and return after 10 s, once per day.
4. Time stop in MP freezes other players in the room. Is that fine, or should party members be exempt in MP?
5. Lore constellation names and effects for races whose lore I don't know (moari, cassartrae, shobe, cnidriarch, archaix).
6. Ctrl shortcuts for the new paths: confirm T, I, E, V, S, F, O, U don't clash with other Ctrl bindings.

---

## 7. User rulings (2026-11-27): THESE OVERRIDE ANYTHING ABOVE

Scope: P0 to P8 in full (registry, two-ring GUI, HUD, AI rework, all 8 paths, all levels, Lore). No localization yet.

### Global
- **Every path gets DiamondFx particle effects**, scaled with how dramatic the ability is (passives: subtle; Stop/Stormform/The Deep/crossing: big).
- **Almost every activated path ability costs energy.** Keep costs fair (scale with power; passives free). The Archancient (Lore) cuts these costs 25%.
- **Location transfers** (phase, crossing, void travel, unveil to another location) must run the normal leave/unload/arrive/load sequence, exactly as walking out of a location does. No shortcuts that skip unload/load.

### Time
- `rewind` restores **only your position** (location/block/room at the mark). No energy, health, bleeding or status restore.

### Illusions
- Illusions (mirror double and phantasm) carry an `IsIllusion` tag: body, clothes and held items render slightly translucent.
- `mirror`: max **1** double until Illusions LVL 4, then **2**. The double is technically an Architect with **no AI**; it never reacts (hits on it always land) and the hit does nothing. When an AI lands **any** hit on it, that attacker sees through it and never targets it again.
- `phantasm`: same reveal rule (one landed hit reveals it to that attacker), keeps its own AI otherwise.
- Making illusions costs energy. **Displacement** costs energy and has a limit (shared reaction cooldown plus a per-fight or per-time cap).

### Ethereality
- `phase`: fractal realm for **5 s**, then a choice GUI.
  - Outside: enter a nearby structure, teleport to a nearby block, or stay in the current block.
  - Inside: go out the exit door (if the room has one), go through a nearby door (adjacent room), or stay in the room.

### Void
- Voids are **Objects like sparks** (with their own texture in the item sheet / a drawn sprite). They must **never** be unloaded, deleted, picked up, looted or garbage-collected as ordinary items during location unload/load.
- Voids eat **non-projectile spells too** (e.g. flash flame), not just projectiles/thrown items.
- `eject`: re-casts the stored spell, uses the stored ability, or spits the stored thrown item at the target. (Enemy item-throwing AI is a LATER phase (part 2): do NOT add it now. Eject just needs to handle stored thrown items.)
- `disgorge`: the spat-out creature is **prone and unconscious for ~200 cycles**.
- Void travel (LVL 8): a player may travel to any of their other voids; the party must agree (same consent flow as group travel); arrival is at the destination void's location/block/room; full unload/load.

### Storms
- `thunderstrike` and `channel` cost **considerable player energy** on top of charge (great power at a price).
- `channel` **cannot target yourself**.
- Natural discharge also hurts the stormcaller. **Out of combat**, that self-damage must not exceed what natural regeneration heals, so auto-heal still works.

### Forge
- Artisan's Blessing: **no level cap**.
- LVL 6 `reforge` is a plain command (no arguments) that opens a **Reforge GUI**: ~15 compact columns, one per inventory item that has imbuements, with its imbuements as boxes below it. Drag boxes between items to move them. A reforger may never push an item **above 3 imbuements** (items may naturally have more; you just can't add to them).
- LVL 8 replaces Masterwork. Ladder text: **"Expand Reforge to allow copying imbuements"**. In the Reforge GUI: spend **10 fragments** to copy an imbuement onto another item (same 3-cap), and **delete** imbuements.
- No multiplayer forge features; you must hold the items yourself. Drop the codex and Masterworked concepts.

### Soul
- As planned.

### Lore
- Draw 4 at LVL 2/4/6/8, pick 2 (as planned). You are never offered one you own; ones you skipped can be offered again.
- Star chart: arbitrary, mysterious constellation shapes that look like they *should* be something, but nobody knows what.
- Constellations (replaces the table in section 3):

| # | Name | Effect (code) |
|---|---|---|
| 1 | The Prism | +5% max energy |
| 2 | The Photonexus | 20% less body-part (integrity) damage taken |
| 3 | The Wyrm | +15% damage vs creatures larger than you |
| 4 | The Shiba | Hostiles won't attack you 35% of the time: only when a hostile **first forms** its opinion of you with opposition tags, 35% of the time that opinion is set to 0 instead |
| 5 | The Debtshiba | +3 Charisma (reworked 2026-11-29; was half price) |
| 6 | The Serpent | Bleeding drains 30% less energy from you (each bleed tick reduced; bleed duration unchanged) |
| 7 | The Shade | +reaction chance in low light (existing low-light trigger: night or dark room) |
| 8 | The Nightfell | Text: "Blindness on you lasts half as long". Code: when blindness is inflicted, halve its cycles |
| 9 | The Guardian | Constructs and all construct abilities deal 15% less effect and attack power to you |
| 10 | The Isofractal | +1 to how many imbuements you can channel (have active) at one time. Does NOT change the reforge 3-imbuement item cap |
| 11 | The Quetzal | +5% speed, 2x Travel Mode speed |
| 12 | The Cnidriarch | Melee attackers have a 5% chance to be stunned when they hit you |
| 13 | The Moari | Leg/foot integrity required to stand is halved |
| 14 | The Cassartrae | Arm/hand integrity required to keep holding your weapon is halved |
| 15 | The Felae | +5% roll and dodge chance |
| 16 | The Luminarch | Healing items are 30% more effective |
| 17 | The Archaix | Examine shows all stats, level and other hidden info |
| 18 | The Archancient | Path abilities that cost energy cost 25% less |
| 19 | The Shobe | Regenerate 3 energy per second (balance-test in CombatSim, report the impact) |
| 20 | The Resistant | +5% damage per ally in the room (cap 3 allies) |
| 21 | The Calamity | +10% damage below 50% energy |
| 22 | The Lair | 1.5x proficiency XP |
| 23 | The Day | +5% max energy, -1% speed |
| 24 | The Night | +6% attack power, -2% max energy |
