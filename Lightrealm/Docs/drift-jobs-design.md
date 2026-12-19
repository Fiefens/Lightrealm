# Drift campaign: planning doc

Draft 5, 2026-12-05. **This is the implementation plan for Drift.** Draft 5: the framework is complete and the batch-1 templates are purged (you're reworking which jobs can generate); see the status table. Draft 4 added your reward changes (section 5), hidden trust (section 6), and build status. Parts marked **✅ Built** exist in code; **🟡 Partly** means a first version; everything else isn't built yet. The 52 templates in section 8 can still be cut, merged and rewritten.

## 0. Status

| Part | Status | Where |
|---|---|---|
| Journey/Leg data, journey number, hidden trust | ✅ Built | `Drift/Journey.cs` (on `DriftState`) |
| Template base, registry, story context | ✅ Built | `Drift/StoryTemplate.cs`. Registry finds every `StoryTemplate` subclass by reflection (a new template = a new class in `Drift/Templates/`). Which templates may come up: `Roles`, `Gentle`, `MinJourney`, `MinTrust`, `Allowed(c)`, then `Bind`; pick order by `Weight(c)` with the world's dice (rested ones last). `StoryCtx.PlacesNear` / `PeopleNear` (district residents, not only named people) |
| Building a journey: charge, legs one at a time, distance limits, gentle filter, rested templates and rested people | ✅ Built | `Drift/Journeys.cs` |
| Ways: one step, several objectives, first one done wins (`QuestStep.Alternatives`, `way` value); a closed way doesn't fail the step while another is open | ✅ Built | `Quests/QuestCore.cs`, `Quests/QuestRuntime.cs`, `Persuasion.cs` |
| New objective `act`: the party did something to a person or thing (read, examine, tie, give, free, raze) | ✅ Built | `Drift/DriftState.cs` (`ActObjective`) |
| Ask For Work gives the journey's charge (the old board is only a fallback) | ✅ Built | `DriftDirector.OpenBoard` / `Accept`, `DriftScreen` (one card) |
| Leg done → next leg at once, no report between legs; last leg → home and debrief | ✅ Built | `Journeys.LegDone`, `JourneyFinale` ("journey") |
| A leg that becomes impossible resolves itself (next leg, or called home) | ✅ Built | `Journeys.LegFailed` (from `DriftDirector.Tick`) |
| Rewards by way: every kind in section 5 | ✅ Built | `Journeys.Reward` (gear, soul, potion) and `JourneyKit.cs` `RewardMore`: `buried[:slot]`, `skill[:prof]`, `spell[:name]`, `crystal`, `imbued[:effect]`, `store`, `greater[:effect]` (1.75x the top of the normal range), `stacked[:effect]` (**off**: `Journeys.StackedOn`, gives greater until balanced), `person:slot`. List: `StoryTemplate.RewardKinds` |
| Templates | ✅ **53 adventures (batches 1-8): every number in section 8 is written** | `Drift/Templates/Adventure.cs` (the shared shape, see "Adventure shape" below). Batch 1, `FirstAdventures.cs` (12-05): 6 The Robbed Grave (O, gentle), 4 The Stolen Orders (O/M, gentle), 36 The Raid (O/M/F, gentle), 29 Into the Lair (O/M, from journey 2; an opener since batch 3), 43 The Champion (F). Batch 2, `SecondAdventures.cs` (12-06): 1 The Informer (O, gentle: kin of a hostile faction near home, or one of theirs living among us; letters in their house), 9 The Turncoat (O: a hostile member with a grudge against their leader, a feud with one of their own, or kin among us; deal with the watcher, then hear them out), 16 The Stores (M, from journey 2: an enemy fort's stores - burn, empty, or talk the keeper round), 17 The Stolen Heirloom (M, gentle: a stolen thing carried near, or kept in the thief's house; back to its living owner when near), 38 The Hermit (M, from journey 2: a strong loner - spar, or bring three logs; teaches skill/spell), 44 The Fort (F, from journey 2: an enemy fort's commander - storm, burn the hall, surrender, or duel). Batch 3, `ThirdAdventures.cs` (12-06): 2 Dead Letter (O, gentle: a letter to a town head, someone means to take it; deliver or rewrite), 8 The Courier (O, gentle: a hostile faction's courier away from base; take or talk out the orders, which name the next stop), 10 The Scholar (O, gentle: a learned person's notes on a keep/lair/outpost near; read, trade a written account, or ask), 11 The Prisoner (O/M, gentle: a bound captive near, captor from Master and the kidnap event; free, or talk the captor round), 27 The Beast Road (O/M/R, gentle: a wild beast near; kill or tame), 48 The Burning (F: a rival house in its agenda targets; burn or claim). Batch 4, `FourthAdventures.cs` (12-06): 3 The Witness (O, gentle: a real deed near home whose doer lives close; get a witness to say it - ask or pay 3 fragments - then beat the doer or make them leave), 7 The Old Map (O, gentle: a cache buried at a place out of town near home, the map in your bag; dig it up, or take it from whoever dug it first), 15 Already Paid (M, from journey 2: someone who wronged a member, now old or poor; collect, or hear them out), 23 The Feast (M, from journey 2: a hostile faction eating together in one house; crash it, perform as a guest, or listen at the walls), 41 The Watchtower (M, gentle: a lookout at a stronghold or lair; take them, or peer from up high). Batch 5, `FifthAdventures.cs` (12-06): 19 The Toll (M, gentle: someone near takes a toll; fight past, pay fragments, perform, or talk it down), 20 The Locked Room (M, from journey 3: a hostile member's or outlaw's accounts locked in their house; break in and read, or talk them out of it; names their faction's home), 26 The Duel (M, from journey 3: a hostile faction's best fighter; duel, all together, or talk), 45 The Standard (F: a banner a hostile member carries, else one hung in their leader's house; take, burn the house, or shame a trophy-bearer into giving it back), 46 The Rival's Beast (F: a creature a hostile member is master of, or one living at their home; kill or tame). Batch 6, `SixthAdventures.cs` (12-06): 5 Loose Tongue (O, gentle: a hostile member away from home; talk, sing, buy drinks for 2 fragments, or take them in; what slips out names their home), 13 Both Sides (M: someone near with a grudge against one of ours, maybe both ways; fight, make them swear off it (confront), or make peace), 14 Protected Man (M, from journey 2: a hostile member or outlaw with a guard from their group, or a kept beast; beat them, turn the guard, pay a hired guard 4 fragments, or tame the beast), 28 The Tamer (M: a beast kept by anyone not ours guards a place; kill, tame, or beat its handler if there), 40 The Caravan (M/R, gentle: a trader squeezed by a hostile member or outlaw; fight, talk, buy the goods for 3 fragments, or rob the trader), 42 The Hostage Writer (M, from journey 2: a hostile faction's scribe/bard/musician; take the true account hidden in their house, talk them away, burn the study, or silence them; names their home), 47 The Meeting (F, from journey 3: a hostile leader with their people in one place; strike, face them (confront), or turn a head who resents the leader), 49 The Legend (F, from journey 2: a hostile faction's most famous member; beat, talk them out of it, or an honest duel that opens on arrival), 50 The Long-Lost (F: kin of one of ours living with a hostile faction; tell them to come, talk them round (they migrate home), or tie them up and bring them to the member), 51 The Agenda's Due (F, from journey 2: by agenda - order: outlaw brought tied to the leader; enlightenment: a learned person's writings; rogue: the richest house pays; vengeance/restoration: a hostile member answers for a deed; resistance/dominion: a town's head steps down). Batch 7, `SeventhAdventures.cs` (12-06): 4 The Ledger (O: a hostile member keeps their accounts at home; steal the ledger, pay 3 fragments for a look, or take the keeper; names their biggest supplier, the next stop), 12 Won't Come Home (M: one of ours away from home - held by a captor (free them, or talk the captor round), or gone with a grudge against our leader (tell them to come, talk the grudge down, or drag them to the giver); they go home on their own), 18 Old Ground (M: a big house that history says was one of ours or their kin's; drive out, talk out, or buy back for 4 fragments; a buried cache), 21 The Shrine (M, gentle: a town shrine; offer, clean or curse it, or drive off a hostile keeper), 22 The Broken Works (M: a broken device on the way; mend it with a part lying near, force it (shove), climb around, or catch the one who broke it), 24 Sickness (M, gentle: someone in a town falls sick when the leg begins; heal them, pay the healer, or kill the beast fouling the water), 25 The Burning House (M: someone's house catches fire as you arrive, its arsonist watching; catch them or put it out), 30 The Pirate Toll (M: a cove's captain; beat them, pay 3, turn a crewmate, or call in their debt to one of ours). Batch 8, `EighthAdventures.cs` (12-06): 31 The Shaft (M: a commune shaft fell in on a find; dig it out, climb down, or shore it up), 32 The Blame (M: one of ours blamed for a real deed of a hostile member or outlaw near; hand the culprit to the town head, make them own up, or pay the head), 33 The Bribe (M, gentle: a town head decides who passes; pay 3, talk, or shame them), 34 The Rival Recruiter (M: a hostile member recruiting in a town not theirs; run them off, warn them off the recruit, or out-talk them; leads to their home), 35 The Restless Dead (M: a tomb where the dead walk; clear the crypt, tend the grave, or bind them with raise_dead), 37 The Cursed Thing (M: an imbued thing with a long provenance kept in a house; take it, or talk its keeper out of it), 39 The Divided Town (M: a town head and a rival in town; fight for either, or make peace), 52 The Crystal (F, from journey 2: a wild or calamity place, tied to the leader when history does; clear it or hold it; a crystal). Framework for these: `QuestStep.GuardAs(objective)` (obstacles fit and spawn as if the step were another objective: Sickness's heal is guarded as a rescue, The Bribe's give as a confrontation, The Shaft's dig as a recovery, The Shrine's offer as a recovery); `heal` takes `sick` (the person falls sick when the step begins and stays sick until the party helps, then the cure takes); reveal effect `fire:slot` (the slot's building catches fire). Not built from the design: 12's "joins you", 25's rescue-from-inside, 30's boat of your own, 37's curse effects and cleansing, 52's "outlast" uses `hold` without waves (waves only fit a hold main). The adventures UT logs which openers fit near each home at 4/7/10 tiles ("openers near home"). Openers that need no enemy near home (Prisoner, Beast Road, Lair) are there because quiet homes had nothing to open with. Text: `drift.adv.*` rows. Test fixtures still in `TestFixtures.cs` (`[NotInGame]`). The real loop now plays two full journeys on seed 1122703004; journey 3 can still fall back to the old board when every opener near home is rested or unbound |
| Tests: binding, chain, ways, hidden ways, reveals, objectives, command hook, every reward, helpers, road legs, real loop | ✅ Built | `UnitTestsJourneys.cs` + `UnitTestsJourneyKit.cs` (`LIGHTREALM_UT_ONLY=journeys`, 15 tests, on the fixtures; sparse young worlds skip some, use `LIGHTREALM_AGE=150`), real loop `LIGHTREALM_UITEST=questplay LIGHTREALM_QP_JOURNEY=1` (fixtures unless `LIGHTREALM_JOURNEY_FIXTURES=0`) |
| Old job board | Fallback only | Used when no journey binds; `LIGHTREALM_JOURNEYS=0` brings it back (the old `QP_DRIFT=1` real-loop test sets this itself) |
| Twists with reveal lines | ✅ Built | `StoryTemplate.Reveal(leg, trigger, slot, line, speaker, effect)`; triggers `start`, `arrive`, `talk`, `untie`, `examine`, `read`, `done`, any how; effects `hostile:slot`, `way:name` (opens a `Hidden(...)` way), `lead:slot` (next leg's anchor). `Journeys.Heard` / `Tick` |
| New objectives | ✅ Built | `Quests/JourneyObjectives.cs`: `give` (item, or N of a type), `tame`, `perform` (place/building/listener), `heal` (needs the party's help), `write` (topic, optional reader), `dig_at`, `peer_at` (peer or climb), `claim`, `burn_one`, `duel` (a second striker closes it), `let_go` |
| Any command as a way | ✅ Built | `JourneyActs` (after every command runs: `QuestRuntime.Acted` records `by:<how>` on steps holding a subject or the doer's room/building/block/district/place; a performance reaches the audience). `act` objective reads it. Hits: `QuestRuntime.Struck` |
| Road encounters, messengers | ✅ Built | Road: a far next stop (over half the distance limit) gets an `R` leg near the middle first; the story leg waits in `Journey.Pending`. Messengers: `Journeys.Messenger(d, by, news, reward)` for templates; one in three later legs a runner brings a mending potion (none carried) or a word |
| Templates (the 52, reworked) | All 52 written to the new shape (53 adventures) | You're redoing which jobs can generate |
| Journey helpers leaving properly | ✅ Built | `Journeys.JoinHelper` (single player; group remembered), `Release` at the debrief or an early end (goodbye, back to their group, migrate home), `KeepHelper` when asked to join for good (Game1 ask_them_join) |
| Joining a faction from Chronicle/Ascendant | ✅ Built | `Drift/FactionJoin.cs`: Ask to Join button and wheel action at the core, refusals, leave, expulsion; see section 7 |
| Multiplayer journeys | 🟡 Runs; gaps | MP harness (`LIGHTREALM_MP_DRIFT=1`, 12-06): two whole journeys (charge, legs, rewards, debrief) identical on both copies (the host finishes steps with the test-only `testleg` console line). Rewards (12-06, user): every other player in the party gets their own copy too (`Journeys.Recipients`: one character per player, the first of theirs in the party); what exists once becomes something of their own (`ForOthers`: the beaten one's gear -> an imbued piece, a person -> a soul); debrief fragments per player. Gap: journey helpers are single-player only (PartyFollow) |

## 0b. Adventure shape (12-05, after the one-shot adventure book)

Every story has the same bones; the world fills them. `Drift/Templates/Adventure.cs`.

| Part | Where it shows | What it does |
|---|---|---|
| Premise | The leader's first telling (`Lines[0]`) | What's happening, and the faction's reason by its agenda (`drift.adv.<id>.why`) |
| Cast | "What?" (`Lines[1]`) | The real people, with a real deed from history when there is one (`Adventure.Deed`) |
| The way | "Huh?" (`Lines[2]`) | Where to go and what's known to be in the way, in prose (no numbered orders), plus a keep, outpost or spire on the way to get stronger first (`Adventure.Detour`). No step has a time limit |
| Scenes | Quest steps | One or two, each with its **own** obstacles (`Scene`: guards, traps, locked door with the key on a guard, beasts, a keeper at the door, waves, an ambush). The journey adds none of its own (`preset`). Early journeys: one guard and one trap at most |
| Secret | Reveals | Turns up on site (an epitaph, who paid the diggers, the orders naming the target), may open a hidden way (a duel) |
| Rewards | By way | As section 5 |

## 1. The goal

**Drift becomes a full campaign:** a quest-based mode that gives you immediate direction and immediate access to the world. Journeys **replace** the old Drift job board. **Chronicle** stays the "pave your own destiny" mode.

A Drift campaign should feel like a written adventure that could only have happened in *this* world. Today it's "go here, do one thing, come back." The plan:

1. **Journeys, not errands.** The faction leader sends you out on a long, multi-step journey. You don't go home between steps.
2. **Story templates filled from the world.** 52 short story shapes. The world supplies the people, places, items and reasons, and decides which stories can appear at all.
3. **Twists and choices.** Each step turns out a little different from what you were told, and can be solved several ways using the game's real commands.
4. **Meaningful rewards at every step**, coming out of the story itself.

## 2. Decisions (from you, 12-05)

| Question | Decision |
|---|---|
| Side jobs? | **Journeys only** for faction work. The small job board goes. |
| Failing on purpose? | **Completion is required**, but it can take many forms: every "way" in a template counts as completing it. |
| Standing / rank? | **None for now.** The faction's view of you doesn't go up or down. Journeys just get longer and harder. Maybe a small standing system later (section 6). |
| Does the campaign end? | **No.** Journeys keep coming. |
| Followers? | You can ask people to join you **permanently**. People who only follow you for a journey must have proper AI to **leave when it's over** (go home, carry on with their lives). |
| Death? | **If you die, you die.** |
| New | **Join a faction from Chronicle (or Ascendant)** by visiting its bastion or house and asking. That gives you journeys without starting a Drift game (section 7). |
| Reward kinds (round 2) | **Keep:** gear with a story; knowledge (where something is buried, skill knowledge, spell knowledge, an invocation crystal); souls; imbuement items; greater imbuements; fragments; specific potions. **Very rare:** people. **Removed:** places (safe houses) and leverage. **Maybe:** an item with several of the *same* imbuement (section 5). |
| Hidden trust (round 2) | **Yes**, a hidden count. The leader **never sends members** with you. |
| Faction joining (round 2) | Good as planned (section 7). |
| Drift vs Chronicle (round 2) | Journeys **replace** Drift's job board; Drift is the campaign, Chronicle the open mode. |

## 3. Words used in this doc

| Word | Meaning |
|---|---|
| **Journey** | One charge from the leader: 2–5 legs, ending with a return home. |
| **Leg** | One step of a journey: one place (or two close together), one problem, one reward. Built from a template. |
| **Template** | A story shape with empty slots. Filled with world entities it becomes one leg. |
| **Slot** | A blank in a template, like `{Holder}` or `{Place}`, filled with a real entity. |
| **Twist** | What's different on site from what you were told. Each template has 2–3; one is picked. |
| **Way** | One way of completing a leg. Every way completes it, but with different rewards and echoes. |
| **Lead** | What a leg's ending points to: the next leg's place or person. |
| **Echo** | Something a leg changes later: someone remembers you, a place changes hands, a new opening. |

## 4. Journeys

### Shape

```
Leader:  "The Reds hanged Oslo. Their captain Vey ordered it. Start at Lowfen: someone there sold him out."
  Leg 1  OPENER   Lowfen           finds out who/where         -> lead: Greywatch fort
  Leg 2  MIDDLE   Greywatch        a problem in the way        -> lead: Vey moved to Thorn
  (road)          on the way       a short road encounter
  Leg 3  FINALE   Thorn            the thing the journey was for
  Home            debrief, payment, the leader's reaction to HOW you did it
```

- **Every journey is opener → middle(s) → finale.** Templates are tagged with the role they can play (section 8).
- **The charge comes from the faction's agenda and real history:** a grievance, a rival, a lost place, a stolen thing.
- **Legs lead onward.** Each leg's ending names the next place. You never get sent back to a place you've already been, except home at the end.
- **Going home is its own leg** (built): when the last story leg is done you're told to go home; talking to the leader there is the debrief. So a finale's reward arrives the moment you finish it, not at home.
- **You don't report between legs.** The journey log in the quest screen holds the charge, the legs done and the current lead.
- **Messengers** from the faction can find you mid-journey with news, a small resupply, or a change of lead. This uses the existing message system.

### Keeping it fun, not a chore (your four points)

| Your point | Rule |
|---|---|
| **Sensible paths that lead to discovery, surprise and loot** | Every leg ends with a **lead** (where next, and why) and a **find** (loot or knowledge). A twist must be **true** in the world's history or state, never made-up flavour. |
| **Feels new with different actors, places and times** | Every template has **2–3 twists** and **3+ ways**. Slots are filled from real history, so the *reason* changes with the world, not just the names. A template is used at most once per journey, and is rested for the next few journeys. **The people a journey was about rest too** (built: the last 12 aren't the subject of the next charge), so you don't carry a second letter to the same person. |
| **Fun to fool around with, using all the commands** | Every template lists ways that use **different commands** (section 8 names them). Commands that rarely matter today (hide, sneak, peer, climb, dig, knock, tame, brew, carve, perform, write, recall information, ignite, heat/cool, shove, throw, curse, phantasm, mindreave, shapeshift, become shadow...) each have at least one template where they're a real answer. |
| **Not too hard, not menial** | **No "go there, knock, come back."** No leg is only travel. Legs sit close: the next leg is within a few tiles of the last (the limit grows with journey number). Long gaps get a **road encounter** so travel has something in it. Nothing is ever fetched back to the giver mid-journey. |

### Difficulty over time

There's no rank, so difficulty grows with the **journey number**:

| Journeys done | Legs | Distance between legs | Threat | Templates allowed |
|---|---|---|---|---|
| 0–1 | 2 (opener, finale) | ≤ 4 tiles | Easy (guards 1–2, one trap) | Gentle ones only (tagged) |
| 2–4 | 3 | ≤ 6 tiles | Easy–Fair | Most |
| 5–9 | 3–4 | ≤ 8 tiles | Fair–Hard | All |
| 10+ | 4–5 | ≤ 10 tiles | Hard–Deadly | All; finales against the rival's core |

The **first leg of the first journey always has one fight or one trap that springs** (gentle is low stakes, not nothing happening). *As built:* a template with a fight is preferred (Dead Letter looks further for its would-be thief); else one with a fight as one of its ways; else a trap when the step can hold one. A world with nobody to fight near home can still give a peaceful first leg.

### Completion

- Every way listed in a template completes the leg.
- If a leg becomes impossible (target died, place burned down), the leg **resolves itself**: a fallback lead from the connection table, and a debrief line. The journey continues.
- If no next leg can be built, a messenger calls you home and the journey counts as done.
- If you die, you die. No rescue.

## 5. Rewards

### Principle

**Every leg leaves you with something, and it comes out of the story.** You have the captain's sword *because* you beat the captain. You know where the old cache is buried *because* you let the courier go.

### Reward kinds (round 2: your list)

| Kind | Examples | Status |
|---|---|---|
| **Gear with a story** | The beaten captain's weapon, an heirloom, the stores' best armor. Provenance remembers where it came from ("Taken from Vey of the Reds, in Thorn"). | ✅ Built (fight ways: the beaten target's best weapon or armor, with a provenance line) |
| **Knowledge** | Where something is buried (a cache marked on the map); **skill knowledge** (a proficiency's XP, taught); **spell knowledge** (a spell learned); an **invocation crystal**. | 🟡 Partly (the next leg's place is marked; the rest not yet) |
| **Souls** | A soul to spend (`SpendableLevels` +1): you level faster and unlock new abilities sooner. | ✅ Built (talk/clever ways, and every finale) |
| **Imbuement items** | Imbuement materials, an imbuement store, an item that already carries an imbuement. | Not yet |
| **Greater imbuements** | Stronger than the standard imbuements, with higher limits (power, and the active cap they take). Only from finales. | Not yet |
| **Fragments** | From the leader at the end of a journey, scaled by journey number and legs done. Never a leg's reward alone. | ✅ Built (debrief) |
| **Specific potions** | A named potion that fits the leg ("potion of shadows" from the sneak way, "potion of mending" from a rescue). | ✅ Built |
| **People** | **Very rare** (at most one in several journeys): a freed captive or a spared enemy asks to come along. They join through the existing party system. | Not yet (the party side exists, see below) |
| *Maybe:* **Stacked imbuement** | One item with several of the *same* imbuement: strong, odd, a finale-only find. Needs a balance check first. | Idea only |

**Removed:** places (safe houses) and leverage. **Reputation** stays an *echo* (the world reacts), not a reward you pick up.

**People and the AI party system (it exists):** `PartyFollow.cs`, from the 11-29 playtest. In single player each party member is **Controlled** (you take their turns), **Following** (their own AI: keeps to the leader, fights what the leader fights or whoever is after the party, uses healing items) or **Stationary**. You switch with a click in Party Management. Recruits, tamed and raised creatures join as Following. **Gap:** multiplayer still has only the old Active / Resting toggle, so a journey follower in MP can't fight on their own yet. That needs doing before people are offered as a reward in MP.

### Rules

- **The reward matches the way chosen.** Fight → the enemy's gear. Talk → what they know (a soul, the next lead marked). Sneak → what was hidden (a potion, a stash). This makes the choice matter twice.
- **Pacing within a journey:** small and useful early (a potion, a mark on the map), knowledge in the middle, gear with a story or a soul at the finale.
- **At least one reward per journey changes how you play** (a soul, a spell, a greater imbuement, a rare follower).
- **The debrief names it:** "You came back with Garret's own blade. I'll remember that."

## 6. Hidden trust

**✅ Built** (a count only).

- A hidden **trust** count on the faction membership: +1 per journey finished.
- You never see it. It never changes how the faction treats you, and the leader **never sends members** with you.
- It only **unlocks bigger finales** (raids on the rival's core) and better debrief rewards. Not yet used by any template.

## 7. Joining a faction from Chronicle or Ascendant

**What:** in any mode, walking into a faction's bastion (or a loose faction's house) when you're not a member lets you ask to join. Members get journeys exactly like Drift. It's Drift's faction play without starting a Drift game.

**How it plays:**

1. At a faction's core, the leader (or whoever gives work) offers **"Ask to Join"** (a button like Ask For Work, shown when you're not a member).
2. They say yes if they aren't hostile to you and you're not in a rival faction. They say no, with a reason, if your reputation is too low or you're a member of their rival.
3. Once you're a member, **Ask For Work** at the core starts a journey. The rules are the same as Drift's.
4. **Leaving:** ask at the core, or just act against them (attacking members ends your membership and makes you an enemy).

**Implementation notes:**

- `DriftState` today is created by `DriftSetup.Prepare/Begin` for a new Drift game. Split it: a **membership** part (`Faction`, giver, core, journeys done, log) made when you join, and the **Drift game start** (recruit body, synopsis, room 1 purge) that only Drift uses.
- Membership adds the player's party architect to one of the faction's `SatelliteGroups`, so `FactionLife.Members` and `DriftDirector.Comrades` (intruder exemption) work unchanged.
- **Ascendant:** you lead your own association. Open question: can an Ascendant founder join another faction, or only their followers?
- **Multiplayer:** joining is a shared turn action (like the "drift" action today). Each player can join a different faction, or the same one.

**✅ Built (2026-12-06), `Drift/FactionJoin.cs`:**

- **Ask to Join:** a button in Ask For Work's spot, plus "Join their faction" on the interaction wheel and typed commands ("ask ~ to take me in", "join ~'s faction"). It shows in Chronicle and Ascendant at a faction's core when you aren't a member. The core is an organized faction's bastion location or a loose faction's house. The leader answers if they're there, otherwise any member.
- **No:** the faction can't take anyone in (`DriftSetup.Fit`), you're in their rival or another faction, the one you ask thinks badly of you (opinion below -20), or the faction is good and your reputation is below -40. Asking away from the core gets "ask us at {core}".
- **Yes:** `DriftSetup.JoinFrom` makes the same `World.Drift` membership a Drift game has, marked `Joined`: the giver, opinions, everyone knows you, and a history line. There's no new body, synopsis or room-1 start. Ask For Work then gives journeys as in Drift.
- **Leaving:** "Leave their faction" or "leave ~'s faction" at the core. Leaving is refused mid-journey or mid-job, and refused in a Drift game. Their opinion of you drops by 15. A member fighting the party (killtarget) or the faction dissolving ends it too. Opinion drops by 30, and the active job fails.
- **Different from the plan:**
  - The party is **not** added to a SatelliteGroup. Membership lives in `World.Drift`, the same as Drift, so `DriftDirector.IsMember`/`Comrades` work.
  - The **whole party joins together**, not each player separately.
  - An Ascendant founder **can** join.
  - Dying while joined uses the normal death path, not Drift's "a new recruit" restart. Restarting clears the membership.
- Test: UT "journeys: joining a faction from Chronicle ..." (in `UnitTestsJourneys.cs`).

## 8. The 52 templates

### Format

```
## N. Name                     role(s) · gentle?
Needs:     the world data that must exist (if not, the template can't be picked)
Setup:     what the leader or the last leg's lead tells you
Twists:    2-3 options, one picked; each is true in the world
Ways:      3+ ways to complete it, with the commands they use
Finds:     rewards, by way
Leads to:  how it points to the next leg
```

Slots are in `{braces}`. Common slots:

| Slot | Meaning |
|---|---|
| `{Faction}`, `{Leader}` | Your faction and its leader |
| `{Rival}`, `{RivalLeader}` | The rival faction and its leader |
| `{Member}` | A member of your faction |
| `{Target}` | The person the leg is about |
| `{Place}`, `{Town}`, `{Fort}`, `{Lair}` | Locations |
| `{Item}` | An object with provenance |
| `{Event}` | A real history event (year, actors, place) |

Roles: **O** = opener, **M** = middle, **F** = finale, **R** = road encounter (short, between legs).

### Openers: they start a journey and find the way

#### 1. The Informer · O · gentle
- **Needs:** someone in `{Town}` with a relation (family, employer, lover) to a `{Rival}` member.
- **Setup:** "Someone in {Town} has been talking to the {Rival}. Find out what they know."
- **Twists:** (a) they talk to protect a relative serving the rival; (b) they're paid, and the payment sits in their house; (c) they're a {Faction} member's kin.
- **Ways:** turn them (persuade); threaten them (confront with what you've learned); search their house while they're out (sneak, take_item_from); take them in (tie_up).
- **Finds:** turned → a spy who sends messages later; searched → the rival's letters (a map mark); taken → what they confess.
- **Leads to:** the rival place they report to.

#### 2. Dead Letter · O · gentle
- **Needs:** `{Leader}` has a reason to write to `{TownHead}` in `{Town}`, and the head died recently (history) or is held.
- **Setup:** "Take this to {TownHead} of {Town}. Wait for an answer."
- **Twists:** (a) the head is dead and the heir reads it; (b) the letter offers something the heir hates (a grievance in history); (c) the letter is a threat in polite words.
- **Ways:** hand it to the heir (give_item); read it first (read_object) and choose; rewrite it (write_about_topic) and deliver your version; burn it and tell the heir what they need to hear (persuade).
- **Finds:** the heir's reply: an alliance (a soul, and the heir's own gift), a feud (guards turn on you), or a map.
- **Leads to:** what the reply asks for or warns about.

#### 3. The Witness · O · gentle
- **Needs:** an `{Event}` (a death, theft or raid against `{Faction}`) with a living witness who wasn't involved.
- **Setup:** "Nobody knows who did {Event}. {Witness} was there. Make them talk."
- **Twists:** (a) the witness is afraid of the culprit, who lives nearby; (b) the witness was paid to stay quiet; (c) the witness saw *our* side start it.
- **Ways:** persuade; give them what they're afraid of losing (give_item); keep watch on their door until the culprit's people come (hide, then fight); take them somewhere safe (they follow you, it's their choice).
- **Finds:** the culprit's name and home; with (c), the truth about {Leader} (a debrief line, and the knowledge of where the proof is buried).
- **Leads to:** the culprit.

#### 4. The Ledger · O
- **Needs:** a `{Rival}` structure with an office or desk room (or a cove/market with a debt book).
- **Setup:** "The {Rival} keep their accounts in {Place}. I want to know who supplies them."
- **Twists:** (a) the ledger's locked in a chest; (b) the clerk keeps it on them; (c) half the names are your faction's friends.
- **Ways:** steal it (sneak, take_item_from, disarm_traps); copy it (read_object, then write_about_topic onto your own paper); bribe the clerk (give_item); take the clerk (tie_up).
- **Finds:** the ledger (a recoverdoc item), and suppliers marked on the map. Stolen → the rival notices; copied → they never know.
- **Leads to:** the biggest supplier.

#### 5. Loose Tongue · O · gentle
- **Needs:** a `{Rival}` member who is away from their base (a tavern, market or another town).
- **Setup:** "One of the {Rival}, {Target}, drinks in {Town}. Loosen their tongue."
- **Twists:** (a) they're unhappy in the rival and want out; (b) they're bait, watched by two others; (c) they know you.
- **Ways:** charm (persuade, perform_composition, give_item a drink); shame them (confront with a secret from history); mindreave (path magic); just follow them home (hide, sneak).
- **Finds:** what they know; with (a), a defector for a later leg.
- **Leads to:** what they let slip.

#### 6. The Grave · O
- **Needs:** a dead `{Member}` (or an ally) with a known grave, buried with something.
- **Setup:** "{Member} died knowing where the {Rival} keep {Item}. They took it to the grave."
- **Twists:** (a) the grave was already dug up (by whom: history); (b) the heirloom must be laid back afterwards or the dead don't rest; (c) the grave is in rival land.
- **Ways:** dig it up (dig), read what's there (read_object/examine), then rebury (bury_something) or keep it; ask the dead (raise_dead: path magic, it costs); ask the gravekeeper (persuade).
- **Finds:** a map scrap, a key, or the heirloom itself (lay it back → blessing; keep → a fine item and an unhappy echo).
- **Leads to:** what the grave revealed.

#### 7. The Old Map · O · gentle
- **Needs:** an `{Item}` in `{Faction}`'s keeping with provenance through a place the rival now holds.
- **Setup:** "This came from {Place} before the {Rival} took it. Something's hidden there."
- **Twists:** (a) the item is a key (fits a door at {Place}); (b) it's half of a pair: the other half is with `{Holder}`; (c) the markings are in a script only a scholar reads.
- **Ways:** examine/read it yourself (recall_information); take it to a scholar (persuade/give_item); find the other half (take_item_from, trade).
- **Finds:** the hidden spot marked on the map, plus the item, now known.
- **Leads to:** the marked spot.

#### 8. The Courier · O
- **Needs:** a `{Rival}` messenger sent recently (message system) or a rival member on the road between two of their places.
- **Setup:** "A {Rival} courier is camped at {Place} with orders. Get them."
- **Twists:** (a) the courier is a child or an old servant; (b) the orders are in code (needs a scholar or the courier's word); (c) the courier carries two letters, one to *us*.
- **Ways:** fight and take (fight, take_item_from); pickpocket while they sleep (sneak, take_item_from); swap the letter with yours (write_about_topic, give_item); talk them into handing it over (persuade).
- **Finds:** the orders (where the rival moves next); swapped → the rival acts on your lie (an echo the next leg uses).
- **Leads to:** what the orders say.

#### 9. The Turncoat · O
- **Needs:** a `{Rival}` member with a grievance against `{RivalLeader}` (history).
- **Setup:** "One of the {Rival} wants out. Meet {Target} at {Place}. Be careful."
- **Twists:** (a) they want proof you'll protect them (a task first); (b) they're watched; (c) they're lying, and it's a trap (true: they have no grievance, and the "grievance" was invented by the rival leader).
- **Ways:** earn their trust (do their small task: give_item, craft, carry); get them out (they follow you); expose the trap (examine the meeting place, disarm_traps, peer); turn the trap around (assemble_trap, hide).
- **Finds:** a defector's knowledge; with (c), the ambushers' gear.
- **Leads to:** what the defector knows, or where the ambushers came from.

#### 10. The Scholar · O · gentle
- **Needs:** a library or a learned person (high Intelligence, books written) within reach.
- **Setup:** "We need to know about {Topic}. {Scholar} in {Town} knows."
- **Twists:** (a) the scholar wants a book in return; (b) the scholar works for the rival; (c) the answer is in a book someone borrowed.
- **Ways:** trade knowledge (write_about_topic / write_composition and give it); recall_information yourself if you've read enough; read the scholar's notes (read_object, sneak); pay (give_item).
- **Finds:** the knowledge (map marks, a weakness of a creature or fort), maybe a path teacher contact.
- **Leads to:** what the knowledge points at.

### Middles: problems in the way

#### 11. The Debt · M
- **Needs:** a `{Member}` is held; the holder has a grievance against `{Faction}`.
- **Setup:** "{Member} is held at {Place}. Bring them out."
- **Twists:** (a) the holder wants a trade, not a fight, and says why they hate us (true); (b) the holder is the member's own kin; (c) the member is held as payment for a debt they truly owe.
- **Ways:** pay (give_item/fragments); fight through (fight, disarm_traps); expose the holder (confront with a secret); free them quietly at night (sneak, free).
- **Finds:** the member joins you for the journey (asks to stay permanently if you treat them well); fought → the holder's gear; exposed → what the holder hid (a potion or a stash).
- **Leads to:** what the member overheard in captivity.

#### 12. Won't Come Home · M
- **Needs:** a held `{Member}` with a grievance against `{Leader}`.
- **Setup:** "{Member} is held at {Place}. Free them."
- **Twists:** (a) they got caught on purpose; (b) they've joined their captors; (c) they're held for a crime they really did.
- **Ways:** persuade them; drag them (tie_up, carry); free them and let them go their own way (free, let_go) — that still completes it.
- **Finds:** their secret about {Leader} (knowledge: where it's buried); persuaded → they join you (people: rare).
- **Leads to:** where they were going when they were caught.

#### 13. Both Sides · M
- **Needs:** `{Member}` has a grievance against `{Target}`, and `{Target}` has one back (an old feud in history).
- **Setup:** "{Target} wronged {Member}. Make them answer for it."
- **Twists:** (a) their side is true too; (b) {Target} has a family who depends on them; (c) {Target} has already left their old life behind.
- **Ways:** subdue them (fight, tie_up); bring them to {Member} later (tie_up, then they travel to the faction with you at journey end); make them pay back what's owed (persuade); spare them (talk, let_go).
- **Finds:** their weapon; spared → an ally who turns up in a later leg.
- **Leads to:** what they say about who else was involved.

#### 14. Protected Man · M
- **Needs:** `{Target}` with a group, a follower, a pet beast or a garrison around them.
- **Setup:** "Get to {Target}."
- **Twists:** (a) never alone, even at night; (b) the protector is someone our faction wronged; (c) the protector is paid and fickle.
- **Ways:** fight them all; draw the target out (assemble_trap a noise trap, phantasm, throw_item_at to distract); turn the protector (persuade, give_item); slip in (become_shadow, hide, sneak).
- **Finds:** the protector's weapon, or the protector's loyalty (a follower).
- **Leads to:** the target's business.

#### 15. Already Paid · M
- **Needs:** `{Target}` (from a grievance) who is now crippled, poor, bound, or old.
- **Setup:** "{Target} owes us. Collect."
- **Twists:** (a) they've nothing left; (b) they've changed and others depend on them; (c) someone else already took revenge.
- **Ways:** finish it (fight); take what little they have (take_item_from); forgive it (persuade the giver later) and take their story instead (talk).
- **Finds:** fought → their last valuable; forgiven → they tell you something worth more.
- **Leads to:** who took revenge first, or what they confess.

#### 16. The Stores · M
- **Needs:** a `{Rival}` fort or storehouse with stock (garrison loot).
- **Setup:** "The {Rival} feed their fighters from {Place}. Take it from them."
- **Twists:** (a) the keepers would rather not fight; (b) the stores feed a nearby town too; (c) it's trapped.
- **Ways:** burn it (raze, ignite); steal it (sneak, carry, drop_haul); spoil it (heat_object, decrease_temperature, liquify); buy off the keeper (give_item, persuade).
- **Finds:** supplies (specific potions, imbuement materials); the keeper's best gear.
- **Leads to:** papers in the stores.

#### 17. Stolen Heirloom · M · gentle
- **Needs:** an `{Item}` stolen from `{Faction}` or a member (`StolenFromId`).
- **Setup:** "{Item} was ours. {Holder} has it."
- **Twists:** (a) the holder bought it honestly; (b) the holder needs it (a tool, a medicine); (c) it's been reforged into something else.
- **Ways:** take it (fight, take_item_from, sneak); buy it back (trade, give_item); trade something they need (craft, give_item); make them a copy (craft, carve, sculpt).
- **Finds:** the heirloom (an imbuement base); traded → goodwill.
- **Leads to:** who sold it to them.

#### 18. Old Ground · M
- **Needs:** a place `{Faction}` lost in history, now lived in.
- **Setup:** "{Place} was ours. See who's there."
- **Twists:** (a) a family lives there now, with nowhere else; (b) beasts nest there; (c) the rival uses it as a hideout.
- **Ways:** drive them out (fight); share it (persuade); buy it (give_item); claim it (claim_structure) when empty.
- **Finds:** the old place's buried cache (knowledge: marked on the map); or the hideout's stash.
- **Leads to:** what the old place still hides (a cellar, a buried thing).

#### 19. The Toll · M · gentle
- **Needs:** a gatekeeper or a bridge, ford or pass held by someone on the way.
- **Setup:** (from the last lead) "The only way to {Place} is past {Holder}."
- **Twists:** (a) the toll is something odd (a song, a story, an item); (b) the keeper is a former member; (c) the keeper is under orders and hates them.
- **Ways:** pay (give_item); perform (perform_composition); fight; go around (climb, swim the long way: a road encounter); fool them (phantasm, shapeshift).
- **Finds:** the keeper's goodwill (free passage forever) or their key.
- **Leads to:** onward.

#### 20. The Locked Room · M
- **Needs:** a structure with a locked door and a key holder.
- **Setup:** "What we need is behind a locked door in {Place}."
- **Twists:** (a) the key is with someone asleep; (b) there's no key, only a device; (c) the room has someone in it.
- **Ways:** take the key (sneak, take_item_from); knock and talk your way in (knock, persuade); break in (decrease_integrity, fight the door); dig under or climb in (dig, climb).
- **Finds:** what's inside (the next lead's item).
- **Leads to:** what's in the room.

#### 21. The Shrine · M · gentle
- **Needs:** a shrine, altar or pylon (ExtraPlaces) near the route.
- **Setup:** "Before you go further, you'll need {Deity}'s favour, or the ward at {Place} won't let you through."
- **Twists:** (a) the shrine wants an offering of a certain material; (b) the shrine is defiled; (c) the shrine's keeper is a rival.
- **Ways:** offer (offer objective, give_item); clean and repair it (clean, repair, polish); cast it out (curse, raze — a darker blessing).
- **Finds:** a blessing (a buff, a pylon key), or imbuement material.
- **Leads to:** the warded place.

#### 22. The Broken Works · M
- **Needs:** devices or a network (Quests/Devices.cs) near the route: a lift, sluice, gate or beacon.
- **Setup:** "The way into {Place} works by {Device}. It's broken."
- **Twists:** (a) it was broken on purpose (by whom: a person nearby); (b) it needs a part; (c) fixing it also opens something else.
- **Ways:** repair (repair, reinforce, craft the part); force it (shove, fortify_everything, heat_object); find another way (climb, dig).
- **Finds:** access, plus whatever the second door opened.
- **Leads to:** inside.

#### 23. The Feast · M
- **Needs:** a `{Rival}` gathering (several members in one structure) or a town celebration.
- **Setup:** "The {Rival} meet at {Place}. Be there."
- **Twists:** (a) guests must bring a gift; (b) someone recognizes you; (c) the feast is a trap for someone else.
- **Ways:** get in as a guest (perform_composition, give_item, persuade); listen from hiding (hide, peer); spoil it (brew a draught, ignite); crash it (fight).
- **Finds:** overheard plans; the host's gift; a guest who'd rather be your friend.
- **Leads to:** what was said.

#### 24. Sickness at {Town} · M · gentle
- **Needs:** a town with sick or injured people (energy low, bleeding, blight in history), or a lair nearby poisoning the water.
- **Setup:** (lead) "The person we need is in {Town}, but {Town} is sick."
- **Twists:** (a) the cure needs a plant from a dangerous place; (b) the sickness came from the rival; (c) the person you need is the sick one.
- **Ways:** heal (evoke_healing, give_item salves/bandages); brew a cure (gather, brew); find the source and end it (fight a beast, raze the source).
- **Finds:** the town's gratitude (free trade, an echo), the healer's potions.
- **Leads to:** the person you came for.

#### 25. The Burning House · M
- **Needs:** a structure that can burn (Fire.cs), with people or a thing inside.
- **Setup:** (lead) "{Target} is at {Place}." You arrive and it's on fire (set by the rival).
- **Twists:** (a) someone's still inside; (b) what you came for is inside; (c) the arsonist is still watching.
- **Ways:** go in (carry people out, unflame, decrease_temperature); save the thing first; catch the arsonist (fight, chase).
- **Finds:** whoever you saved (gratitude or a follower); the thing; the arsonist's orders.
- **Leads to:** the arsonist's orders.

#### 26. The Duel · M
- **Needs:** a champion in `{Rival}` (high level, a fighter path).
- **Setup:** "{Champion} stands between you and {Place}. They'll fight one-on-one."
- **Twists:** (a) they fight fair, and their friends won't; (b) they're hurt, and hiding it; (c) they'd rather not, and need a reason.
- **Ways:** duel (fight, alone); cheat (a trap in the ring, a curse, a phantasm — seen = their friends join); talk them out of it (persuade).
- **Finds:** their weapon and fame (reputation); or their respect (a future ally).
- **Leads to:** past them.

#### 27. The Beast Road · M/R · gentle
- **Needs:** beasts or a lair on or near the route.
- **Setup:** (lead) "The quick way to {Place} crosses beast country."
- **Twists:** (a) they guard something (eggs, a corpse with gear); (b) they're starving; (c) a hunter is already there.
- **Ways:** fight; go around (longer, a second road encounter); bait them (throw_item_at food, assemble_trap); tame one (tame_creature, pet).
- **Finds:** beast parts (crafting), a dead traveller's gear, or a **tamed beast** follower.
- **Leads to:** onward.

#### 28. The Tamer · M
- **Needs:** a lair beast that a rival or a hermit uses as a guard.
- **Setup:** "{Place} is guarded by {Beast}."
- **Twists:** (a) the beast is loyal to a person (kill the person, the beast goes wild); (b) the beast is chained, mistreated; (c) the beast is young.
- **Ways:** kill it; free it (free, let_go); win it (tame_creature, pet, feed); slip past (become_shadow, sneak).
- **Finds:** the beast as a follower; or its parts.
- **Leads to:** what it guarded.

#### 29. Into the Lair · M
- **Needs:** a lair holding something taken from a town or a member (a body, an item, a captive).
- **Setup:** "{Item} was carried into {Lair}."
- **Twists:** (a) a captive's still alive; (b) the lair's guardian is asleep; (c) another party's in there too.
- **Ways:** clear it (fight, waves); sneak in and out (sneak, hide, carry); smoke it out (ignite, raze the entrance).
- **Finds:** the item plus lair loot; a rescued captive (follower).
- **Leads to:** what the item or captive reveals.

#### 30. The Pirate Toll · M (needs a cove)
- **Needs:** a cove or pirate ship near a water crossing on the route.
- **Setup:** "You'll need a boat to reach {Place}. The pirates at {Cove} own the water."
- **Twists:** (a) the captain owes your faction; (b) the captain wants a job done; (c) the crew's ready to mutiny.
- **Ways:** pay (give_item, buy_vessel); do their job (a road encounter); take the ship (fight, board_vessel); turn the crew (persuade).
- **Finds:** passage, a boat of your own, or a pirate follower.
- **Leads to:** across the water.

#### 31. The Shaft · M
- **Needs:** a mine or shaft near the route.
- **Setup:** "{Target} went down {Shaft} and didn't come up."
- **Twists:** (a) a collapse traps them; (b) they found something and won't leave it; (c) something lives down there.
- **Ways:** dig them out (dig, carry, reinforce); climb down (climb); go with them (help them haul the find, carry).
- **Finds:** ore and gems (crafting), the find itself, a grateful miner.
- **Leads to:** what was found down there.

#### 32. The Blame · M
- **Needs:** a recent crime in `{Town}` (history), and a `{Member}` nearby who could be blamed.
- **Setup:** (lead) "{Member} is held in {Town} for {Event}."
- **Twists:** (a) the real culprit is a rival member (history knows); (b) the member did it; (c) the town head wants a bribe either way.
- **Ways:** prove it (confront with the history event); pay (give_item); break them out (free, sneak, fight); trade the real culprit (tie_up them and hand them in).
- **Finds:** the member (a follower for the journey); the town's view of your faction.
- **Leads to:** the real culprit, or where the member was going.

#### 33. The Bribe · M · gentle
- **Needs:** an official (town head, division leader, garrison captain) in the way.
- **Setup:** "{Official} decides who passes into {Place}."
- **Twists:** (a) they're honest, and a bribe offends; (b) they're greedy and want something specific; (c) they owe your leader.
- **Ways:** pay (give_item); remind them of a debt (persuade); shame them (confront); go around (climb, sneak).
- **Finds:** passage, and maybe the official's ear (a contact).
- **Leads to:** onward.

#### 34. The Rival Recruiter · M
- **Needs:** a `{Rival}` member recruiting in a town (FactionLife.RecruitNear).
- **Setup:** "The {Rival} are recruiting in {Town}. Stop it."
- **Twists:** (a) the recruits are desperate (poor, homeless); (b) the recruiter is a friend of a member; (c) they've already signed most.
- **Ways:** out-recruit them (persuade the recruits to join *you*); run the recruiter off (fight, confront); feed the poor (give_item) so they don't need the rival.
- **Finds:** new recruits for your faction (the faction grows), a follower.
- **Leads to:** where the recruits were to be sent.

#### 35. The Restless Dead · M
- **Needs:** a tomb or graveyard; a dead person tied to `{Faction}` or `{Rival}` history.
- **Setup:** (lead) "The way to {Place} goes past {Tomb}. People say the dead walk there."
- **Twists:** (a) the dead want an heirloom laid at their headstone; (b) someone is raising them; (c) one of them is a dead member with unfinished business.
- **Ways:** lay them to rest (lay objective, bury_something); destroy them (fight, flamestrike); bind them to you (raise_dead, phylactery: path magic).
- **Finds:** the tomb's goods; a dead follower; the raiser's notes.
- **Leads to:** past the tomb, or to the raiser.

#### 36. The Ambush · M
- **Needs:** a `{Rival}` party camped or patrolling on a known block.
- **Setup:** "A {Rival} patrol camps at {Place}. Make them regret it."
- **Twists:** (a) they're taking a prisoner somewhere; (b) they're expecting you; (c) they're tired and half asleep.
- **Ways:** trap their camp (assemble_trap, hide, wait); strike at night (sneak, fight); scatter them (ignite, phantasm, curse); take their leader alone (tie_up).
- **Finds:** their gear, their prisoner (a follower), their orders.
- **Leads to:** their orders.

#### 37. The Cursed Thing · M
- **Needs:** an artifact or enchanted item along the way, with a bad history (deaths of owners).
- **Setup:** (lead) "{Item} is the key to {Place}. Everyone who held it died."
- **Twists:** (a) the curse is real (an imbuement that drains); (b) the curse is a rumour spread by the last owner; (c) the curse lifts if returned to its maker's grave.
- **Ways:** carry it anyway (pay the cost); cleanse it (reforge, temper, polish); take it to the maker's grave (lay); use someone else to carry it (give_item).
- **Finds:** a powerful item, cleansed or not.
- **Leads to:** the place it opens.

#### 38. The Hermit · M
- **Needs:** a powerful loner (druid, a high-level architect living alone) near the route.
- **Setup:** "{Hermit} knows the old way into {Place}. They don't like visitors."
- **Twists:** (a) they want help with a chore first (gather, craft, repair); (b) they're the last of something (a path, a people); (c) the rival tried to kill them.
- **Ways:** help them (gather, craft, carve); earn respect in a spar (fight, they yield); force them (dangerous, they're strong); trade knowledge (write_about_topic).
- **Finds:** **a path teacher** (power), the old way, a rare item.
- **Leads to:** the old way.

#### 39. The Divided Town · M
- **Needs:** a town with two divisions or groups at odds (relations, history).
- **Setup:** (lead) "{Town} is the door to {Place}, and {Town} is split."
- **Twists:** (a) one side serves the rival; (b) both sides want you to fight for them; (c) the split was started by your faction long ago.
- **Ways:** pick a side (fight for them); make peace (persuade both heads, give_item); play them against each other (confront, write letters to both).
- **Finds:** the winning side's gift (gear with a story), or both sides' wary respect (an echo).
- **Leads to:** onward, with help or without.

#### 40. The Caravan · M/R · gentle
- **Needs:** traders on the road, or a market with outside traders.
- **Setup:** (road) "Traders on the road are being squeezed by the {Rival}."
- **Twists:** (a) the "rival" squeezers are your own faction's friends; (b) the traders carry something the rival needs; (c) the traders are smugglers.
- **Ways:** guard them past the squeeze point (fight at one place, not an escort); trade with them (trade); rob them yourself (fight, take_item_from) — it completes it.
- **Finds:** rare goods at a good price, a trader contact, or their cargo.
- **Leads to:** what the cargo was for.

#### 41. The Watchtower · M · gentle
- **Needs:** a tower, cliff or high block near `{Place}`.
- **Setup:** "Look over {Place} before you go in."
- **Twists:** (a) the tower's occupied by a lookout; (b) you see something worse than expected (more guards, a beast); (c) you see a way in nobody guards.
- **Ways:** climb up (climb, peer, mark); take the lookout (sneak, tie_up); send a familiar or shadow (project_soul, become_shadow).
- **Finds:** the next place marked on the map, guard counts known (threat tier), a secret way in.
- **Leads to:** the place below.

#### 42. The Hostage Writer · M
- **Needs:** a scribe, poet or author (works of culture) the rival keeps working for them.
- **Setup:** "{Writer} writes the {Rival}'s letters and lies. Silence them, or make them write for us."
- **Twists:** (a) they're forced; (b) they're proud of it; (c) they've written the truth somewhere, hidden.
- **Ways:** free them (free, they follow); take their pen (take_item_from, raze the study); make them write your lie (persuade, then write_about_topic together); find the hidden truth (examine, read_object).
- **Finds:** a writer follower (people: rare); the hidden truth (knowledge); a book (skill knowledge).
- **Leads to:** what they wrote about.

### Finales: what the journey was for

#### 43. The Officer · F
- **Needs:** a `{Rival}` officer or captain tied to the charge's grievance.
- **Setup:** "{Officer} ordered {Event}. End it."
- **Twists:** (a) they offer to defect, saying the order came from above (true: history names the rival leader); (b) they're guarded by people who'd rather not die for them; (c) they've a family with them.
- **Ways:** kill them; take them home (tie_up, carry, travel back with you); accept their defection (they join); humble them (beat them, let them go).
- **Finds:** their armor and weapon; or the officer as a follower; and the name above them (the next charge).
- **Leads to:** home.

#### 44. The Fort · F
- **Needs:** a `{Rival}` fort or outpost.
- **Setup:** "Take {Fort}, or break it."
- **Twists:** (a) there's a way in under it (a shaft, a cellar); (b) the garrison is mostly recruits who'd surrender; (c) the commander is away, and their second is weak.
- **Ways:** storm it (fight, waves); go in from below (dig, climb); make them surrender (beat a few, persuade the rest); burn it (raze).
- **Finds:** the fort's armory (gear with a story); prisoners freed; a greater imbuement from the commander's own kit.
- **Leads to:** home.

#### 45. The Standard · F
- **Needs:** a `{Rival}` standard (WarSim standards) or a banner in their hall.
- **Setup:** "Bring me their standard. Let them see it gone."
- **Twists:** (a) it's carried by a bearer in the field; (b) it's in a warded hall; (c) taking it insults a neutral party too.
- **Ways:** take it (sneak, take_item_from); take it in battle (fight the bearer); burn it where it hangs (ignite).
- **Finds:** the standard (a trophy at home, or a fine material); the rival's morale breaks (fewer guards next journey).
- **Leads to:** home.

#### 46. The Rival's Beast · F
- **Needs:** a named beast or construct the rival relies on (a pet, a guardian, a war beast).
- **Setup:** "The {Rival} keep {Beast} at {Place}. Without it they're nothing."
- **Twists:** (a) it's loyal to one handler; (b) it's suffering; (c) it's bigger than anyone said.
- **Ways:** kill it; steal it (tame_creature through the handler); set it on them (free it at the right moment, let_go).
- **Finds:** its parts (rare crafting), or the beast as yours.
- **Leads to:** home.

#### 47. The Meeting · F
- **Needs:** `{RivalLeader}` and others in one place (a council, a garrison visit).
- **Setup:** "The {Rival}'s heads meet at {Place}. Be there."
- **Twists:** (a) a neutral power is present (and watching how you act); (b) one of the heads wants the leader gone; (c) it's a trap for you.
- **Ways:** strike (fight); expose them in front of everyone (confront with history secrets); turn one head (persuade the one with a grudge); spoil the meeting (phantasm, ignite).
- **Finds:** a head's seal/ring (gear with a story); a split in the rival (fewer members later).
- **Leads to:** home.

#### 48. The Burning of {Place} · F
- **Needs:** a `{Rival}` place your agenda wants gone (FactionLife.AgendaTargets).
- **Setup:** "{Place} must burn."
- **Twists:** (a) people live there who've done nothing; (b) something precious is inside; (c) the rival will burn it themselves to deny it to you.
- **Ways:** burn it all (raze, ignite); clear the people first (persuade them out, carry); burn only what matters (raze one building); take it instead (claim_structure).
- **Finds:** what was precious; the people's gratitude or hatred (an echo).
- **Leads to:** home.

#### 49. The Legend · F
- **Needs:** a famous architect (legendary, high significance) linked to the charge.
- **Setup:** "{Legend} stands with the {Rival}. They must not, any longer."
- **Twists:** (a) they're old and tired of it; (b) they can be beaten only one way (a weakness learned earlier in the journey); (c) they want an honest fight, nothing else.
- **Ways:** beat them (fight, using the weakness); convince them to leave the rival (persuade); outwit them (traps, phantasm, stop_time: path magic).
- **Finds:** their legendary item; their blessing; a soul to spend.
- **Leads to:** home.

#### 50. The Long-Lost · F
- **Needs:** a `{Member}` presumed dead (history says "disappeared" or captured), alive at the rival's place.
- **Setup:** (from what the journey learned) "{Member} is alive, at {Place}."
- **Twists:** (a) they've built a life there; (b) they're held in the deepest room; (c) they don't remember who they were.
- **Ways:** bring them home (free, they follow); help them stay (persuade the giver later); fight them out (fight, carry).
- **Finds:** a returning member (follower, maybe permanent); the leader's deep gratitude (a personal gift at home).
- **Leads to:** home.

#### 51. The Agenda's Due · F
- **Needs:** the faction's agenda (order / resistance / enlightenment / rogue / vengeance / dominion / restoration) and its target.
- **Setup:** one line per agenda: order → "Bring {Outlaw} to justice"; resistance → "Free {Town} from {Ruler}"; enlightenment → "Bring {Knowledge} home"; rogue → "Take {Item} from the richest house in {Town}"; vengeance → "{Target} answers for {Event}"; dominion → "{Town} kneels"; restoration → "Raise {Place} again."
- **Twists:** (a) the target isn't what the agenda thinks (history shows it); (b) someone outside the faction wants the same thing; (c) achieving it costs a friend.
- **Ways:** depend on the agenda: justice (tie_up, deliver to court); freeing (fight the ruler, persuade the town); knowledge (recover, read, write); theft (sneak, take); vengeance (fight); dominion (persuade the head, fight the guard); restoration (repair, reinforce, craft, claim).
- **Finds:** the agenda advances (the world changes: a town changes hands, a place is rebuilt); the agenda's own reward (fragments, knowledge, a greater imbuement).
- **Leads to:** home.

#### 52. The Crystal · F
- **Needs:** a lair or ruin where a crystal can manifest (quest crystal), tied to a member's or the leader's old quest.
- **Setup:** "{Leader} tried to finish this {N} years ago. Finish it."
- **Twists:** (a) the leader failed because of a betrayal (true in history); (b) the place has changed hands since; (c) something else is drawn to the crystal too.
- **Ways:** clear the place (fight, clear objective); quiet it (offer, lay, repair the device); outlast what comes (hold).
- **Finds:** the crystal manifests (big reward: power, a soul, a unique item); the leader's old regret settled.
- **Leads to:** home.

### Road encounters (between legs, short)

Not part of the 52: small, one-scene things for long gaps. Any of the `R`-tagged templates (27 The Beast Road, 40 The Caravan), plus:

- **Lost traveller** wants directions (ask/tell directions; reward: a rumour that marks the map).
- **Bandit toll** (fight, pay, persuade).
- **Rival scouts** watching the road (hide, ambush, or let them see you and change the lead).
- **A dying member** of another faction with a last message (deliver at the next leg's town, no detour).
- **Weather / ruin shelter** (rest, find a stash: dig, examine).

## 9. Implementation notes

### Data model (✅ as built)

```csharp
// Drift/Journey.cs (on DriftState.Journey; the charge carries it in DriftJob.Journey until taken)
class Journey { int Number, LegsPlanned; List<Leg> Legs; List<int> Visited, Used; List<string> Log;
                bool CalledHome; string Proudest; Leg Current; }
class Leg     { string TemplateId, Role /*O M F H*/, TwistId, WayUsed, Title; string[] Lines /*3 tellings*/;
                Dictionary<string,int> Slots; int PlaceId, QuestId; List<QuestStep> Steps; List<string> Rewards; bool Failed; }

// Drift/StoryTemplate.cs; templates in Drift/Templates/*.cs (FirstTemplates.cs = batch 1)
abstract class StoryTemplate {
    string Id; int Number; string Roles; bool Gentle;
    Leg Bind(StoryCtx c, string role);                 // "Needs" + twist + steps with ways; null = can't here
    bool Prepare(StoryCtx c, Leg leg, Quest q, Architect by);   // make the letter, etc.
    IEnumerable<string> Rewards(Leg leg, string way);  // "gear[:slot]", "soul", "potion[:kind]"
    void Done(StoryCtx c, Leg leg, Architect by);      // story consequences (plan foiled, captive freed)
    string History(Leg leg);
    Location Lead(StoryCtx c, Leg leg);                // the next leg's anchor
}
// StoryCtx: anchor, MaxTiles, Gentle, Near/SafeAt/Fair/Open filters (Open skips used and rested people).
// Test commands: LIGHTREALM_UITEST=unittests LIGHTREALM_UT_ONLY=journeys;
//                LIGHTREALM_UITEST=questplay LIGHTREALM_QP_JOURNEY=1 LIGHTREALM_QP_N=4 (real loop, any LIGHTREALM_DET_SEED)
```

### Building a journey

1. **Charge:** pick from the faction's agenda, rival, grievances and lost places (the existing `DriftJobs.Candidates` code becomes charge-finding).
2. **Leg 1:** filter templates by role `O`, `Gentle` (early journeys), not recently used, `TryBind` succeeds within the distance limit. Pick with the world's dice.
3. **When a leg completes:** its `Lead` gives the anchor for the next leg. Pick the next template with role `M` (or `F` when it's the last leg) that binds *near that anchor*. If none binds: a finale (which ends the journey sooner); then an opener's story used as the next stop (a letter to carry on, someone to make talk); only then does a runner call you home. *(Built. With only 5 templates, sparse worlds still often end after 1–2 stops; more templates fix this.)*
4. **Road encounter** if the next anchor is far (above about half the distance limit): place one `R` encounter on a block between.
5. **Home:** the debrief reads `Log` and `WayUsed` per leg.

### Ways (branching)

- A leg's `QuestPlan` gets one step with **alternative objectives**: the first one completed wins and sets `WayUsed`. The quest runtime needs a small addition: `QuestStep.Alternatives` (a list of objective specs), checked together.
- Many ways are existing objectives: `free`, `capture`, `subdue`, `recover`, `persuade`, `confront`, `raze`, `repair`, `offer`, `lay`, `craft`, `gather`, `hold`, `mark`, `strip`, `recoverdoc`, `clear`, `deliver`.
- ✅ Built: `act` (the party did X to a person or thing: read, examine, tie, give, free, raze; from `QuestRuntime.Interacted`). Covers "read the letter", "examine the meeting place", "tie them up" ways.
- **New objectives needed** (rough list): `give` (a specific item to a person: bribe, gift, trade), `tame` (a specific creature), `perform` (perform_composition in a place or to a person), `brew/heal` (a person's energy or sickness restored), `write` (write_about_topic on a topic and give it), `dig_at` (dig on a marked block), `peer_at` (peer or climb with a place in view), `claim` (claim_structure), `burn_one` (raze one structure, not the place), `duel` (fight one-on-one, others hold back), `let_go` (free, then release).
- **Cheating detection** for the duel: helpers attacking, traps, or curses seen by the champion's friends make them join.

### Twists and reveals

- A twist changes the leg's plan (adds an alternative way, changes a person's opinion, places an extra person or item) and has a **reveal line**: who says it and when.
- Reveal triggers: arriving in the person's room (uses the arrival-timing fix from round 3), untying them, examining a note or item, or the person's first talk. The line names the real history event (`Event.Kind`, `ActorId`, year).
- Twist text lives in the language file (`drift.tpl.<id>.*`), with slot placeholders like everything else.

### Rewards

- ✅ Each template names its reward per **way** (`StoryTemplate.Rewards(leg, way)` → a list of reward kinds); `Journeys.Reward` makes them. Built kinds: `gear` (the beaten target's best weapon or armor, handed over, with a provenance line), `soul` (`SpendableLevels` +1), `potion:<kind>` (a specific potion), `mark` (the next leg's place marked).
- Not yet: `buried` (a cache placed in `BuriedObjects` and marked), `skill` (proficiency XP), `spell` (a spell learned), `crystal` (an invocation crystal), `imbuement` items, `greater` imbuements (a new imbuement tier with a higher power and cap), `person` (very rare follower offer).
- **Follower offers (very rare):** "May I come with you?" after the leg. Yes = a journey helper, joined as **Following** (`PartyFollow.JoinFollowing`). A permanent follower needs the player to *ask* (existing `ask_them_join` flow).
- ✅ **Fragments** only at the debrief, scaled by journey number and legs done (`Journeys.Debrief`).

### Journey helpers leaving properly

- Helpers join the party with a `JourneyHelper` mark and the journey id.
- At the debrief (or if the journey ends early), each helper says a goodbye line, leaves the party, and gets `NextMigrationLocation = their home` with a reason ("Back to my life."), like `DriftDirector.Tick`'s wandered-giver code.
- If they were asked to stay permanently, the mark is removed and they're a normal follower.
- **MP:** helpers belong to the player who did the leg; the leaving happens as a shared action.

### Distances and travel

- Distance limit by journey number (section 4). `FactionLife.Tiles` measures it.
- A leg's places are all within 1–2 tiles of its anchor (a leg never sends you across the map and back).
- No template step says "return to X" except finales that bring someone home, and then *home is the journey's end anyway*.

### Multiplayer

- Template choice, twist choice and slot binding use only the world's dice and world data (same on every copy). Legs are keyed by journey number + leg index (like `DriftDirector.Key`).
- `WayUsed` is set by the shared quest runtime.
- The job screen today opens only for the talker; the charge dialog does the same.

### Saving

- `Journey` lives on `DriftState` (or the new membership object). Old saves don't need to load (save-compat rule).

### Tests

- **Template unit tests:** for each template, on 2+ seeds: `TryBind` finds valid entities when the data exists, and refuses when it doesn't; every twist builds a plan that validates.
- **Journey solver** (like the quest solver): plays every way of every template to completion in the real loop; checks rewards appear, the lead binds, helpers leave at the end.
- **Distance check:** no leg anchor is more than the limit from the last; no step points backward.
- **MP:** the Drift MP run with a full journey, actions identical.

### Build order

1. ✅ Journey/Leg data, charge-finding, the debrief (the old job kinds wrapped as the first templates, so it plays end to end early).
2. ✅ `QuestStep.Alternatives` + the `way` value.
3. ✅ The new objectives (and any command as a way).
4. ✅ Twist/reveal plumbing.
5. ✅ Rewards by way (every kind; `stacked` off pending balance), journey helpers leaving.
6. Templates: batch 1 (2, 5, 11, 17, 43) was built, then purged 12-05 for your rework. Write new ones as classes in `Drift/Templates/`.
7. ✅ Road encounters, messengers.
8. Joining from Chronicle/Ascendant (section 7).
9. Remove the old job board once enough templates bind in every world (it is only a fallback now).

## 10. Open questions

1. **Ascendant:** can an Ascendant founder join another faction, or only their followers?
2. **Charges:** should the leader ever let you pick between two charges, or always give one?
3. **Breaks between journeys:** should there be a rest gap (the leader says "Rest. Come back in a few days."), or can you ask for the next journey straight away?
4. **The old Drift job kinds** (foil, outlaw, raze, reclaim, recruit, scout, message, grudge, rescue): fold them all into templates (most already map: grudge → 13/15, rescue → 11/12, message → 2, reclaim → 17), or drop the ones that don't fit?
5. **Templates to cut first:** which of the 52 don't feel right to you?
