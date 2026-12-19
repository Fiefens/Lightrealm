# Multiplayer test round 2: party parity and "stuck" characters

Status: plan (2026-11-28). Companion to `mp-test-suite-v2.md`; uses its oracles (O1–O9) and harness plan.

**Premise (user's rule):** a multiplayer party is the single-player party with three differences:
1. each character has an owner, and only the owner gives it input;
2. the Timeline (players act independently outside combat);
3. party-wide decisions are votes, and screens and log lines are per player.

Anything else that behaves differently from single-player party play is a bug or an unmade decision. This round hunts for those differences, especially around characters who **can't act**.

Facts marked **(code)** were read in the source. Everything else is a hypothesis for a test to confirm.

---

## 1. Reference: how single-player handles a party member who can't act (code)

- **Who gets a turn.** In the turn loop (`Game1`, "otherturn"), a party member gets the party screen only if all of these hold: cooldown is 0, `FractalCycles` is 0 (`TemporarilyIncapacitated`), `PartyActive`, not Time-frozen, `UnconsciousCycles == 0`, `HoldCycles == 0`, alive. Otherwise their turn isn't skipped as such: their `UpdateSelfActionsAndSuch` runs, the timers count down (`Architect` around line 7200: dismissal, destabilized, unconscious, hold, plant, boosted...), and the world moves on. They get control back the moment the condition clears.
- **Prompts answer themselves.**
  - A message to someone unconscious or held gets "does not reply".
  - An attack on a held or unconscious defender is sustained with no prompt.
  - The reply and reaction screens aren't waits for them (`TurnActions.TrulyWaiting`).
- **Orders the game carries out for the player.** Before the player gets control, the party turn runs these by itself (`AutoStepPending`): escape the structure, the loot sweep, resting (`HealTryCycles`), queued move orders (`NextMoveOrder`, which mass-travel / group-travel use for followers), and follower/leader waits.
- **Leaving a district.** Every party member must be `TryingToTravel && PartyActive && AtEdge`, or fractal (`Architect` around line 11385). Note that this includes benched (inactive) members.
- **Party-leader assumptions.** `ActiveParty.Architects[0]` is used for unloads and companion tips (Architect, CommandProcessor, LocationTransfer). `MostRecentPartyTurnArchitect` decides: who triggers mass-travel orders on `Enter`, who "knows" an architect (`PlayerKnowsArch`), tutorial progress, and the "me/myself" names.

## 2. Method: differential runs (new)

**D1, strict parity.** Same seed, same scripted inputs, two runs:
- (a) single-player with a 2-member party, the script driving both members;
- (b) 2-player multiplayer with **Timeline off**, each player driving one member.

Compare the DEEP hash at checkpoints. Allowed differences come from one list: votes vs. instant choices, LogSight flags, owner tables, per-player UI fields. Anything else is a parity bug. This is the most direct test of the premise, and it needs no knowledge of where a bug lives.

**D2, Timeline parity of outcomes.** The same script with the Timeline on. Hashes will differ (clocks), so compare **outcomes**: who is alive, where everyone is, inventories, statuses, quest state, and the state of each "stuck" condition once everyone is in the present again (after a `Unite`).

**D3, invariant: an incapacitated character never blocks.** Within one frame of a character becoming unable to act, the game must be in one of three states:
- that character's own time is running (in the present, or living it out while held);
- they aren't counted by the cap;
- someone else can act.

This is checked every frame on top of O4/O5 in `mp-test-suite-v2.md`.

---

## 3. "Can't act" × situation matrix

Rows are the conditions. Every row runs in each of these columns:

| Column | Situation |
|---|---|
| P | in the present, strict turns (Timeline off): should match single-player exactly |
| Pt | in the present, Timeline on |
| H | already **held** when the condition starts |
| D | the character is the **Driver** (the last one in the present to act) |
| C | in the middle of their own **catch-up turn** |
| T | during Transition / Combat |
| G | during group travel / sweep / rest |

| # | Condition | How to cause it in a test | Single-player reference |
|---|---|---|---|
| K1 | Unconscious | mindreave by a teammate, pain threshold (`Max(50, …)`), disgorge (`DisgorgeUnconscious`) | turns pass, counts down |
| K2 | Hold | the "hold" spell (`40 + Focus*5`), cast by a teammate | turns pass, counts down |
| K3 | Long cooldown | craft (600), `stall` by a teammate, rest | world runs to their turn |
| K4 | Fractal, bounded | `phase` (5 s, then a return-choice screen), `veil` by a teammate | no turn until they rematerialize |
| K5 | Fractal, **permanent** | **devoured** by a teammate's or an NPC's void (`Fractallize(Fractal.Permanent)`), `intercept` / `expel` (999999) | no turn until disgorged; `Fractal.PartyLost` rule |
| K6 | Time-frozen | an NPC or teammate with Time 8 casts `stop` | turn skipped, frozen |
| K7 | Projecting | Soul 6 `project` (20 s): soul body active, real body still | — |
| K8 | Bound / dragged | tied up by a teammate (allowed since 2026-11-28) after surrendering to them | — (party members couldn't be tied before) |
| K9 | Benched | Party Management (free, any time, since 2026-11-28) | never gets a turn |
| K10 | Resting / escaping / sweeping | auto-heal, Quick Escape, sweep vote | the game takes their turns |
| K11 | Waiting on a prompt | `TryPickUpItemType` etc. stored on the character, `MessagesNotRespondedTo`, `PhaseChoicePending`, `RuptureMode` | prompt on their next turn |
| K12 | Dead, then back | Death 8 weekly revive, phylactery | party plays on |
| K13 | Owner disconnected | carryon (the host carries the characters) | — |

Every cell checks D3, O1/O2 (copies agree) and O8 (time accounting), plus the cell-specific expectations below.

### Expected rules (to confirm with the user where marked **decide**)
- Pt/H: a character who can't act must not hold the party at the cap. Their own time runs forward (the "drift toward the present" proposal). **Decide** whether idle-but-able players drift too.
- D: when the Driver can't act, the others must not be held "behind a driver who isn't driving".
- K9: a benched character is never held and never counted by the cap.

---

## 4. Suspected bugs to target first (from reading the code)

| ID | Suspect | Why (code) | Test |
|---|---|---|---|
| **B1** | **Held, then knocked out or stunned → permanent stall** | Held characters' timers don't run. A catch-up advances their clock by their cooldown, which is 0, then `BeginTurn` gives the same turn again. `ClaimCandidate` checks alive / active / `OutOfTime`, not conscious (`Timeline.InterceptCycle`, `ClaimCandidate`) | A is held at lead 100; B mindreaves A (or casts hold). Expect: no stall within 30 s, A's unconscious cycles count down, the copies agree. Repeat with K2 and K6. |
| **B2** | **Benched while held → the cap blocks everyone, and nobody can claim** | `DropStale` drops held characters only when dead / not in the party / not loaded, **not when inactive**. `ClaimCandidate` skips inactive characters, so the slowest clock is frozen and no one may act past the cap. | A's companion is held; A benches it on the free Party Management screen. Expect: it leaves `_held` at once and the lead drops. Variants: bench during its catch-up turn, bench the turn-holder. |
| **B3** | **Driver can't act → everyone else is held, and the world runs on alone** | `HoldInsteadOfStop` checks only that the Driver is alive and in the party. `LoopTop`'s "nobody left in the present" counts a Driver who is unconscious, fractal or frozen as present. With a **permanent** fractal (devoured), the world can run indefinitely at frame speed while everyone is held. | B is the Driver. A devours B (A has Void 6, B weakened); the next turns are A's companion and a hostile NPC. Expect: no runaway (world cycles per real second stay bounded), and A is not held. Variants: Driver phased, Driver projecting, Driver Time-frozen by an NPC, Driver unconscious (bounded, so measure the wasted lead). |
| **B4** | **A party member who joins outside an action gets the wrong owner** | At the end of **every** applied action, any party member with no owner becomes the acting player's (`TurnActions.Apply` tail). A member who joins during the world loop is owned by whoever acts next, possibly the other player. | A (Death 8) has undead whose spectral bolts drain a foe, which rises as A's undead during the world loop. Next, B acts. Expect: A owns it. Also try: tamed/recruited via a replayed reply or persuasion resolve, a Light nexus, a phantasm, a Death L4 drained rise from A's bolt hitting during a held catch-up. |
| **B5** | **The party can never leave a district** | Leaving needs every party member, including benched ones, to be active, trying to leave and at an edge, or fractal. Unconscious, bound-and-dragged, projecting and benched members can't push. Single-player has an inactive-member warning flow (`GaveInactiveWarningMessage`); its multiplayer counterpart is unknown. | Both players at the edge with one member unconscious / bound / benched / projecting (soul at the edge, body inside). Expect: a defined outcome (wait, carried along, or warned), never a silent lock. |
| **B6** | **A stale prompt on a catch-up turn** | `BeginTurn` opens trypickup / trydrop / trytake / tryplace from fields stored on the character, and messagereply only if `MessageDue`. A prompt interrupted by a claim, a snap, a free screen or a rejoin can reopen much later, or on only one copy. | Open "how many?", get claimed away, wait 60 s, catch up. Expect: the same prompt on every copy, or none. |
| **B7** | **Phase return choice is never made** | `PhaseChoicePending` is set for party members, to be answered "on their turn". | Phase, then get held / knocked out / Time-frozen / devoured before the 5 s end. Expect: the choice comes on their next turn, or a default return. Never "fractal forever". |
| **B8** | **Revive or phylactery inside a Timeline catch-up** | `Snap` / `Live` runs `UpdateSelfActionsAndSuch` for the whole lag, which can kill and revive (Death 8) inside an attack setup, after the "fallen" banner. | A (Death 8, lethal bleed) is held. An NPC attacks A. Expect: one revive, the banner retracted, a reaction prompt only if A is alive, D3. |
| **B9** | **Carried characters stop the world for the host** | `HoldInsteadOfStop` returns false for characters of the Driver's own owner ("stop as usual"). After a carryon, the host owns the leaver's characters, so they stop the world every time instead of being held. | 3 players; one leaves; the host carries their characters. Expect: the host isn't forced to play them turn after turn, or that's a deliberate rule. |
| **B10** | **Same player, several characters** | A player's own characters stop as usual among themselves but are held for others. `ClaimCandidate` picks the lowest held clock, else the viewed character. | A has a main, a companion, a tamed animal and 2 undead. B drives. Mash claims on A. Expect: each of A's characters gets catch-ups in order, none is starved, and none runs ahead of the cap. |

---

## 5. Party-system behaviors to check for parity (not only "stuck")

**Team-on-team (targeting teammates was opened up on 2026-11-28):**
- **PvP and combat mode.** `Engaged` only counts hostiles **not in the party** (`Timeline.Engaged`). A player attacking a teammate enters Transition through `OnAttacked`, but nothing is "engaged", so combat may flap Explore → Transition → Combat → Explore every 30 cycles. Test sustained teammate-vs-teammate combat. Check that strict turns hold, the reaction prompt goes only to the victim, and nothing flaps.
- **Hostility UI.** `CombatView.IsHostile` excludes party members, so a teammate attacking you shows as an ally. Check the targeting UI, the facing rules, and companions' AI response. In single-player, does a companion defend you from another party member?
- **Killing a teammate.** Their player goes to spectate, and their companions follow the carryon / fallen rules. Kill credit (souls, Forge levels, undead rising) goes to the killer: a teammate's corpse raised as **your** undead becomes yours, and party membership must be right (B4 overlap).
- **Teammate-only verbs:** tie up (after a surrender to a teammate), devour/disgorge, blip (3rd focus = Energy −1000), mindreave, shapeshift into a teammate (`ArchitectILookLike`, then group travel / persuasion), stall, veil/unveil, channel heal, evoke strike, split / liquify a container a teammate holds, Offer Item to a teammate (whose screen shows the prompt?), message a teammate (the reply screen on the teammate's copy, `MessageDue` when held), persuade / confront a teammate.

**Party-scope effects that count the party** (each must count every player's characters the same way on every copy, held ones included):
- Lore party counts (`PathLore` around line 146);
- Light `evoke healing` ("every friendly not in a fight": judged by whose fight state?);
- Storms discharge target weighting (teammates weight 1, so they're hit too);
- illusions never fooling party members (`PathIllusions.Fooled`);
- a rupture killing every party member in the area;
- Time `stop` exempting only the caster;
- `PartyDiedSinceMark` breaking a teammate's rewind.

**Turn-holder used as "the player"** (`MostRecentPartyTurnArchitect`):
- mass-travel orders on `Enter` (`Architect` around line 2060: under group travel the leader's enter queues orders for **everyone**, other players included). Check a follower who is bound, benched, phased or projecting.
- `PlayerKnowsArch` (`Architect` around line 5488): names known to the turn-holder only, so the same NPC's name could differ by whose turn it is. Check that display only, never logic.
- "me / myself" referred names (around line 5603): typed commands with "me" while it's someone else's turn.
- `Architects[0]` used for district unloads (`LocationTransfer` line 60, `CommandProcessor` line 1615). If member 0 is in another district or fractal, the wrong district unloads. Test with member 0 phased, projecting, or left behind on the world map.

**Auto-orders vs. a player's own input** (`AutoStepPending`): a player's action arriving on a turn the game takes by itself. Cover escape, sweep steps, rest, `NextMoveOrder` and follower waits, each with a claim racing it and a free screen open on that player's copy.

**Free screens on a character who can't act** (new): toggling imbuements on a held, unconscious or devoured character. The imbuement cap and auto-turn-on run in the character's own update, which doesn't run while they're held. Check what applies, when, and on every copy. Benching your own held companion is B2.

---

## 6. Harness additions this round needs

- `test` setup ops: `knockout(who, cycles)`, `holdspell`, `devour(by, who)`, `phase(who)`, `project(who)`, `tie(by, who)` (forcing the surrender), `bench(who)`, `makedriver(who)`, `lag(who, cycles)` (put a character N cycles behind deterministically), `undeadrise(owner, nearFoe)`.
- A **"wasted world time" counter**: world cycles that pass while no party member is in the present and able to act. B3 fails if it grows without bound.
- The D1 differential runner: run the single-player party script and the 2-player script from one scenario definition, then diff the DEEP dumps against the allowed-difference list.
- Scenario names: `stuck_<K>_<column>` (for example `stuck_K5_D` = Driver devoured), plus `b1`…`b10`, `pvp`, `partyscope`, `leaderuse`.

## 7. Order

1. B1, B2, B3: the likeliest full lockups or runaways, all cheap to set up.
2. D1 differential runner, then the K × P column (should match single-player exactly).
3. B4–B10.
4. The Pt/H/D/C/T/G columns for the remaining K rows.
5. Section 5 parity sweeps (PvP first, since teammate targeting just opened).
