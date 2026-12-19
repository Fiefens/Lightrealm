# Combat feedback plan: death recap, threat rework, path suggestions

Status: built 2026-12-05 (all three sections). Written 2026-12-05.

## As built (differences from the design below)
- **Threat constants** (Docs/combat-balance-6-threat.txt, 6000 sim group fights): power = (level + 1) x (1 + gear + path);
  group weights came out at **1.0 / 1.0** (plain sum), not 0.6 / 0.4 - the sim gives numbers no diminishing returns
  (it would go above 1). Easy 97%, Even 68%, Risky 39%, Deadly 11% (target 15-35: missed by every candidate, the band
  1.5-2.5 is too wide for the sim), Beyond 0.6%. Path levels aren't simulated; the path bonus (+0.03/level) is by hand.
- **Local data**: FightLog is held in a static table (never saved or hashed). PlayNotes (affinity, recap retirements,
  abilities ever used) is a saved field on Architect listed in DeterminismTest.PresentationOnly; Party.KnownThreat and
  ThreatConfirmed likewise. Recap retirements live on PlayNotes, not SentCompanionMessages (that one is hashed).
- **Enter anyway?**: on the travel map's Visit (that's the door into a place), singleplayer only; a second Visit enters.
  Quest-step tier lines are singleplayer only too (the log is shared in multiplayer).
- **Pain bar** now fills at the knock-out point (PainTolerance), with the red mark at 70% (open question 4).
- **Exposure lesson** names "reposition" (the existing exposure control).
- **3.3 empty cells** filled with first guesses (user to confirm): Death <- raising/spectral bolts; Time <- quick/double
  strike, concentration, hold/intercept; Lore <- reading/recalling; Body <- unarmed hits, shove, carry, body slam/leg
  sweep; Storms <- heavy weapons; Reality <- aimed strikes, throws; Ethereality <- escapes, flees, expel/extract;
  Light <- successful reactions, backflip/deflect; Stars <- imbuing, conjuring; Void <- void commands, carrying.
- Not built: the optional post-fight companion line (open question 2). The first-level-up pointer to Paths is the
  existing LevelFlash pulse.
- Files: Threat.cs, FightLog.cs (FightLog, PlayNotes, Recap), PathSuggest.cs, CombatSimGroups.cs, CombatBalanceThreat.cs,
  UnitTestsCombatFeedback.cs; preview `LIGHTREALM_UITEST=feedbackshot` (+ LIGHTREALM_UISHOT, LIGHTREALM_SHOTDIR).
Goal (from the depth vs complexity discussion): make the game's existing depth readable. Teach through the
player's own fights, warn before danger they can't see, and help them choose a path from how they actually play.
All three are display/feedback work on systems that already exist. No new combat rules.

Build order: **2 (threat) first**, because the death recap's "beyond you" line and the potion-before-danger check
both read the new threat tiers. Then 1, then 3.

---

## 1. Death recap

### 1.1 Principles
- Silent during the fight. The companion's in-fight lines (`fight.exposed`, `pain`, etc.) stay as they are.
- After a death, show **one** lesson, never a list.
- Use real names and numbers ("your potion of stoneskin", "Shadowstep"), never generic advice.
- State facts and suggest an action. Never "you should have".
- A lesson the player has since shown they know is retired (see 1.5).
- If the fight couldn't be won, say so instead of blaming the player.

### 1.2 The fight log
A new `FightLog` per party member (new file `FightLog.cs`). It is reset when that character's `CombatCycles` goes from
0 to >0, sampled once per second (every 10 cycles) while in combat, and kept until the next fight starts. It is local
only and must stay out of MP sync and determinism hashes.

| Field | Recorded |
|---|---|
| `Start`, `End` | cycle stamps |
| `EnergySamples` | energy % per second (for the timeline) |
| `PainSamples` | pain / `PainTolerance` per second |
| `HighPainSeconds` | seconds with pain >= 70% of `PainTolerance` |
| `Faltered` | count of "falters in pain" rolls (Architect.cs, pain block ~6724) |
| `KnockedOutByPain` | times pain passed `PainTolerance` (unconscious), and the cycles lost to it |
| `PainReliefInReach` | seconds of high pain while a salve (or anything else that lowers pain) was in bag or hands |
| `ExposedSeconds` | seconds any part was at >= 70 exposure (same test as `CompanionDirector.Exposed`) |
| `KillingBlowPart`, `KillingBlowPartExposure` | the part hit last and its exposure then |
| `KillerId`, `KillerLevel` | for the "what happened" line |
| `Available` | every ability, spell, path power, reaction and consumable the character could use during the fight (snapshot at start, plus anything picked up) |
| `Used` | ids from that set actually used |
| `PotionsCarriedAtEntry` | potions in reach when the party entered a Risky-or-worse place (see 1.3) |
| `PotionsDrunk` | potions drunk before or during the fight |
| `ThreatTierAtStart` | tier from section 2 for the fight's enemies vs the party |

Hooks: one sampling call per second in `Architect.UpdateSelfActionsAndSuch()` when `CombatCycles > 0` and the character is
in the party. Pain events go in the pain block. Used abilities are recorded in `CommandProcessor.RunCommandInner` (one
line where the command is accepted, skipping move/look/talk) and `Architect.CastSpell`. The killing blow goes in the death
path, where `LastBlowById` is set.

### 1.3 The lessons (candidates, scored)
Each candidate scores 0–100. The highest goes on screen if it scores >= 30. If none does, show only "what happened".

**A. Pain knock-outs** (user rule: passing out from pain and losing turns is a mistake)
- Fires when `KnockedOutByPain > 0`, or high pain >= 20 s plus `Faltered >= 3`.
- Score: 40 + 15 per knock-out + seconds of turns lost / 2, +20 if `PainReliefInReach > 10`.
- Text, picked from what's true:
  - had relief: "You passed out from pain with a salve in your bag. A salve takes 35 pain off."
  - no relief: "Pain knocked you out for 12 seconds. Pull back or break off when it climbs past the red mark; Focus raises how much you can take."
- Needs: a visible pain bar with a mark at the knock-out point (check CombatView; add it if missing).

**B. Potion not drunk before a dangerous place** (user rule: potions don't heal; the mistake is not drinking one *before* going in)
- Fires when `PotionsCarriedAtEntry` is non-empty, none were drunk before the fight or within its first 10 s, and the place's
  tier was Risky or worse.
- Score: 30 + 10 per tier above Even + 10 if the potion fits how they died (stoneskin/deflection/swiftness for a heavy-hit
  death, mending for bleeding, vigor for running out of energy, shadows for being surrounded).
- Text: "You walked into a Deadly place carrying a potion of stoneskin. Potions last until you leave the area; drink them at the door."
- Potions end when `District.ID` changes (Potion.Apply), so the advice is "at the door", not "on the map".

**C. Exposure**
- Fires when the killing blow hit a part at >= 70 exposure, or `ExposedSeconds` is over 40% of the fight.
- Score: 35 + 25 if it was the killing blow + the exposed share of the fight / 2.
- Text: "The blow that killed you hit your left leg at about 80% exposure. Guarding or turning moves exposure off a part."
- The exact action to name needs checking against the current exposure controls when it's built.

**D. Unused abilities, spells and powers**
- `Available` minus `Used`, each weighted:
  - defensive or recovery (reactions, heals, shadows, phase, veil, time): ×3
  - crowd control or escape: ×2
  - plain damage: ×1
  - anything the character never used in *any* fight yet: ×1.5 (they may not know it exists)
- Score: 20 + the top unused item's weight × 10, capped at 70. Only the one best item is named.
- Text: "You never used Shadowstep this fight. It moves you out of reach." The second clause is the ability's existing
  short description, so no new text per ability.
- Skip items that couldn't actually be used (no energy, blinded for throws, cooldown, missing material).

**E. Out of their depth** (overrides blame)
- If `ThreatTierAtStart` is Beyond, or Deadly with all other scores < 50, the lesson becomes:
  "This fight was beyond you: a level 9 against your 4. The map marks places like this red."
- Lesson B can still appear alongside E as a second line, because B is about preparing for exactly this.

### 1.4 What the player sees
On the death screen, under the existing text:
1. **What happened** (always): "Killed by a level 7 Ashen Hand veteran: a heavy blow to your left leg."
2. **Next time** (0–1 lines): the top lesson.
3. **Fight timeline** (folded; "Show fight" button): energy and pain lines over time, the knock-out stretches shaded,
   hits marked, and greyed potion/salve icons where one was in reach.

Optional, smaller (decide later): a survivor dropping under 15% energy, or waking from a pain knock-out, gets the same
lesson as one companion line after the fight ends. This uses CompanionDirector's queue and its "never repeat a line" rule.

### 1.5 Retiring lessons
Per save (on `Architect.SentCompanionMessages`, with a new `recap:` prefix):
- A: retired after the player uses a salve in high pain, or pulls back above 70% pain without passing out, twice.
- B: retired after the player drinks a potion within 10 s of entering a Risky+ place, twice.
- C: retired after two fights in which exposure was brought down from >= 70.
- D: never retired as a category. Each named item is retired once it's been used in a fight.
- The same wording is never shown twice in a row. Each lesson has 2 variants, like the companion rules.

### 1.6 MP
Each player sees the recap for their own character only. The log is local; nothing is sent over the network.

### 1.7 Text
New `recap.*` rows appended to English.xlsx with `LocTool addtsv`. Every line has ids for item/ability/part names.

### 1.8 Tests (`LIGHTREALM_UT_ONLY=recap`)
- Pain KO with a salve in the bag → lesson A, salve variant.
- Potion carried into a Deadly place, not drunk, death → B.
- Killing blow on an exposed part → C.
- Unused defensive ability vs unused damage ability → the defensive one is named.
- Beyond-tier fight → E, with no blame lesson.
- Retired lesson isn't shown again; the next-best one is.
- Determinism hash unchanged with the log on (`DeterminismTest`).

---

## 2. Threat rework

### 2.1 Problems today (`Threat.cs`)
- `LocationLevel` = the single strongest hostile resident. Numbers, gear and paths are ignored.
- Guardians are a flat 5 and animals a flat 2.
- `Ominous` is yes/no at party max + 2.
- It counts residents the party has never seen or heard of.
- Callers: `CompanionDirector` (DangerousPlace, danger rule ~672), `Game1` world-map draw (~25896), the clearing/playtest/UI unit tests.

### 2.2 Power score
`Threat.Power(Architect a)` = level × (1 + gear bonus + path bonus):
- gear bonus: weapon and armour tier, about +0.05 to +0.3
- path bonus: +0.03 per path level

Calibrate both with CombatSim (2.6).

Group power = the strongest member + 0.6 × the second + 0.4 × each one after that, which gives numbers diminishing
returns. The party uses the same formula over living members.

`Ratio = hostile group power / party power`.

### 2.3 Tiers
| Tier | Ratio | Colour |
|---|---|---|
| Easy | < 0.6 | grey |
| Even | 0.6–1.0 | green |
| Risky | 1.0–1.5 | yellow |
| Deadly | 1.5–2.5 | orange |
| Beyond you | > 2.5 | red |
| Unknown | not known | "?" |

Isofractals keep their current rule (not counted unless the party has stolen). `WouldFight` is kept as is.

### 2.4 Knowledge
- Visited this save: full tier, from the last visit (a stored snapshot), refreshed on each visit.
- Heard of (Drift job, rumour, map, quest giver): tier from what the source would know, i.e. the location type plus
  guardians/animals; can be one step off.
- Otherwise: "?", or a type hint ("lairs are usually Deadly").
- Needs a per-save `KnownThreat` dictionary (location id → tier, reasons, date).

### 2.5 Where it shows
- **World map tile**: a coloured ring (replaces the `Ominous` draw at Game1 ~25896).
- **Tooltip / travel panel**: tier plus 2–3 reasons, e.g. "About 8 hostiles · strongest level 9 · guardians in the halls".
- **Drift job cards and quest offers**: one tier line.
- **Entering through a door or district edge** into Deadly or Beyond: one "Enter anyway?" prompt per place per save. Easy
  to Risky: a short message only.
- **Inside a place**: enemy name colour by that enemy's own ratio vs the player character.
- Old warning messages removed. The companion's danger rule reads the tier instead of `Ominous`.

### 2.6 Calibration
New CombatSim mode `LIGHTREALM_COMBATBALANCE=threat:<file>`: random party vs random hostile groups across ratios, giving
the win rate per tier. Targets:

| Tier | Party win rate |
|---|---|
| Easy | ≥ 90% |
| Even | 65–85% |
| Risky | 40–60% |
| Deadly | 15–35% |
| Beyond | < 10% |

Adjust the gear/path bonuses and the group weights until the targets hold.

### 2.7 Tests (`LIGHTREALM_UT_ONLY=threat`)
- Port the existing Clearings, playtest and UI-round threat expectations to tiers.
- Same leader with 1 vs 12 followers gives different tiers.
- An unvisited place shows Unknown; a visit updates it.
- A peaceful level-9 town veteran doesn't raise the tier (existing rule).

---

## 3. Path suggestions

### 3.1 Why "pick from 3" works with stats
Each path raises one stat, and each stat has 2–3 paths:

| Stat | Paths |
|---|---|
| STR | Body, Storms |
| DEX | Reality, Ethereality |
| AGL | Shadow, Light |
| END | Heat, Forge, Soul |
| FOC | Death, Time, Lore |
| CHA | Life, Illusions |
| CRE | Stars, Void |

Suggesting works in two steps: work out which stat the character's play points to, then show that stat's paths. A
two-path stat fills the third slot with the best path from the second-ranked stat, which also shows the player a
direction they hadn't thought of.

### 3.2 Behaviour signals (user rule: current build and knowledge, not background)
A per-character `Affinity[7]` (one per stat). Each action adds points; on every level-up all values ×0.7, so recent play
counts most.

| Stat | Feeds it |
|---|---|
| FOC | each known spell (+3 once), spell cast (+1), channelling (+1) |
| CHA | surrender demanded or accepted (+3), persuade/trade/recruit (+2), fight talked down (+3) |
| STR | melee hit (+0.5), heavy weapon wielded in a fight (+2), shove/carry (+1) |
| DEX | thrown or ranged hit (+0.7), disarm (+2), precise strike (+1) |
| AGL | dodge/roll/duck success (+1), seconds in stealth (+0.1), successful flee (+2) |
| END | damage taken and survived (+0.02/pt), heavy armour worn in a fight (+2), fight longer than 60 s (+1) |
| CRE | imbue/edit imbuement (+2), craft (+1), conjure (+1), reforge (+2) |

Score per stat = Affinity + 2 × stat value + 5 per level in that stat's paths already learned.

### 3.3 Within a stat
| Stat | Signal → path |
|---|---|
| CHA | healed or revived allies → Life; deception, surrenders, stealth talk → Illusions |
| END | crafting/forging → Forge; souls collected → Soul; fire dealt or taken → Heat |
| FOC | **user to fill**: Death / Time / Lore |
| STR | **user to fill**: Body / Storms |
| DEX | **user to fill**: Reality / Ethereality |
| AGL | stealth time → Shadow; **user to fill**: Light |
| CRE | **user to fill**: Stars / Void |

Ties: paths already learned first, then the in-stat signal, then registry order.

### 3.4 Early levels
For the first 1–2 level-ups there's too little behaviour, so stat values carry the score, plus a small Drift-role
nudge (+5) only while Affinity is under 10 total.

### 3.5 Display
- PathScreen: three paths highlighted with a ring and a "Suggested" tag. Each has one reason line built from the top
  signal: "You've cast 14 spells: Focus paths." "You've demanded 3 surrenders: Charisma paths."
- All 16 stay selectable. Nothing is locked.
- On the first level-up the companion idea chip points to the Paths button (existing pulse system).

### 3.6 Risks
- Self-reinforcing: suggestions push play, play strengthens suggestions. The off-stat third slot and the ×0.7 decay counter this.
- MP: display only. Affinity is local, kept out of hashes and sync.

### 3.7 Tests (`LIGHTREALM_UT_ONLY=pathsuggest`)
- 15 spells cast → FOC paths suggested.
- 3 surrenders demanded → CHA paths, plus one off-stat third.
- Decay: an old habit loses to a new one after 2 level-ups.
- A level-1 character with no history → highest stat's paths.

---

## 4. Open questions for the user
1. Path-specific signals for the empty cells in 3.3.
2. A post-fight companion line for close survivals (1.4 optional): yes or no?
3. Should an "Enter anyway?" prompt also appear on the travel map before setting off, or only at the door?
4. Pain bar knock-out mark: is pain shown in combat today in a way that makes "the red mark" true, or is a new HUD element needed?
