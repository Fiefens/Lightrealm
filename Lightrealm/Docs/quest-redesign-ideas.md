# Quests: implementation plan (revised 2026-11-16)

## Decisions

### The old system
- **The old quest system is removed.** It isn't kept alongside the new one.

### The loop
- **Hooks are living people who ask for help.** Now and then a hook is a real found document instead.
- **Talking to a hook in any way** starts the quest.
- **The hook gives plain directions.**
- **The next objective follows straight away.** There are no middleman towns.

### Seeds and links
- **Seeds come from typed history.** Nothing is guessed from text.
- **Links come from a connection table.** Every objective has fallbacks (A → B → C) before the quest ends early.

### Obstacles
- **Obstacles have to make sense for their objective.**
- **The core of every guarded objective is guards who know plus traps.**

### The finale
- **The invocation crystal manifests on its own** when the last objective is complete. There's no dig.

### Testing
- **Every link has to be completable.** A solver proves this headlessly before anything ships.
- **Spawned obstacles must come and go cleanly:** they spawn on district load, are removed on unload, and never touch worldgen.

### Modularity
- **Everything is modular.** The pieces of a quest are:
  - hooks
  - seeds
  - objectives
  - obstacles
  - connections
  - rewards
  - failure rules
- **Each piece is a registered module with an ID and parameters.** The procedural generator and the Realmwalker realm creator build quests from the same modules, and the same completion checks run for both.

---

## 1. Architecture: modules first

Everything below is a module. A quest is data: a `QuestSpec` that lists module IDs and their parameters. The runtime walks that spec. The generator is just one way of filling a spec; the realm creator is another.

```
QuestSpec
  Hook        : HookSpec        { Module: "person"|"document", Params }
  Steps       : List<StepSpec>
      Objective : ObjectiveSpec { Module: "recover", Params {item, holder} }
      Obstacles : List<ObstacleSpec> { Module: "knowingguards", Params {count, level} }
      Rewards   : List<RewardSpec>
      Failure   : List<FailureSpec> { Module: "targetdies", ... }
      Journal   : string template
  Finale      : FinaleSpec      { Module: "crystal" (default) | anything a realm wants }
```

### Interfaces
In a new `Quests/` folder:

- **`IObjectiveModule`**
  - `Id`, plus a `Params` schema (a typed parameter list the creator UI can draw).
  - `Validate(spec, world)` checks the step is completable now: the target exists, the item can be found, the place is reachable.
  - `Begin(step)` sets the step up.
  - `Check(step)` returns done, failed or ongoing. It's polled on the same events the current `Completed()` uses.
  - `Directions(step)` gives the plain-words journal line and the lead to put on the map.
  - `Touched(step)` returns the facts the step involved, which the next connection uses.
- **`IObstacleModule`**
  - `Id`, `Params`.
  - `FitsObjective(objectiveId, context)` encodes the "makes sense" rules (section 5).
  - `Spawn(step, district)` and `Despawn(step, district)`.
  - `Cleared(step)`, which is optional.
- **`IHookModule`**
  - `Place(spec)` and `Triggered(entity, interaction)`.
  - Any talk triggers it: greet, ask, offer assistance, examine, persuade, demand.
- **`IConnectionModule`**
  - `From` (a fact type), `Requires(fact)`, `Propose(fact, world)`.
  - `Propose` returns a ranked list of candidate next steps, not just one (A, B, C).
- **`IRewardModule`, `IFailureModule`, `IFinaleModule`:** the same pattern.

### Registry
`QuestModules.Register(...)` is called once at startup. Modules are found by ID, and both the generator and `RealmObjective.Kind` look them up there.

### Realmwalker
- `RealmObjective` gets `Module` and `Params` (a dictionary of strings).
- The existing `kill`, `reach`, `collect`, `talk` and `flag` kinds become modules in the same registry.
- `RealmValidatorDeep` calls each module's `Validate`.
- The creator UI draws the param schema: entity pickers, counts, levels.
- Realms can also place obstacles by module ID on a step.

### Saves
- `QuestSpec` and the step state are serializable, with `[OptionalField]` on everything new.
- Old saves keep running their old `Quest` objects. Nothing new is generated in the old format.

### Determinism
- Only the world's random stream is used.
- Modules are iterated in a fixed order (by ID).
- Obstacle spawning is seeded from the quest ID plus the step index, so every multiplayer copy spawns the same guards in the same place.

---

## 2. Seeds: reading history properly

The rule: **a quest exists only when history has a real, structured fact behind it.**

### Typed events
`Event` gets typed roles:

```csharp
[OptionalField] public string Kind;          // "theft", "plunder", "kidnap", "raid", "killing", "debt", "rivalry", ...
[OptionalField] public int ActorId, TargetId, ItemId, PlaceId, GroupId;   // whichever apply
```

- Every place that creates events sets these at creation:
  - `WorldActionInitiator`
  - `Homes`
  - `Relations`
  - `World` (wars, lairs, razing)
- No text parsing.
- Events without a `Kind` (old saves, flavour) are never seeds.

### Fact types and their seeds

| Fact type | Seed |
|---|---|
| Possession | the item's maker or owner is alive and has a grievance or a wish |
| Person: grievance | a wrong someone still holds (theft, debt, kidnap, killing of kin, rivalry) |
| Person: goal | their profession wants something (a smith wants ore, a scholar wants a book) |
| Faction | an outcast civ's representative and their standing enemies (section 6) |
| Place | a lair, garrison, spire or temple with a living authority nearby who cares |

### Checks at seed time
All of these are re-checked on load:
- the person asking is alive, free (not part of another quest), not in the party, and lives somewhere reachable;
- the thing named exists: the item locator below finds it;
- the target is alive (or for "recover from a dead person", their grave or house is known).

### The item locator
This replaces every "where is it" guess. `QuestLocate.Item(item)` scans, in order:
1. each structure's `HistoricalObjects`,
2. each room's objects in loaded districts,
3. every historical architect's inventory (worn and carried),
4. district architects' inventories,
5. blocks' `BuriedObjects`,
6. lair hoards.

It returns `(holder, place)`. Directions are written from that result. It runs again when the hook speaks and on each district load, so if the item moved, the journal updates ("It's not here any more. Word is {holder} has it now, in {place}.").

---

## 3. Hooks
- **Person hooks** (most quests) are the seed's own person, found at home when possible (homes already place notables at home two times in three).
  - Any interaction triggers them: talk, examine, offer assistance, demand, persuade, greet.
  - They speak once: who, what, where, said plainly, with a short reason from the seed.
  - The place goes on the map as a lead, and the first step begins.
- **Document hooks** (about 1 in 8):
  - A letter, ledger page or will, found in the house or on the body of someone tied to the seed.
  - It's written by a real person about the real fact.
  - Reading it triggers the quest.
  - Its directions are vaguer on purpose ("...hidden somewhere in {location}").
- **Outcast representatives** (section 6) are person hooks, dressed in their civ's attire.

---

## 4. Objectives (the catalogue)
- Each one is a module.
- **"Exists"** means machinery is already in the game; it gets rewrapped as a module.
- **Escort, ashes, decoys, finding a missing person and the antagonist's clock are dropped.**

| Module | What you do | Done when | Fails when | Status |
|---|---|---|---|---|
| `recover` | take an item from a holder, house, lair or tomb | the item is in a party inventory | the item is destroyed | exists (steal x) |
| `recoverdoc` | take a ledger, letter or will from a house | it's in the party; reading it reveals the next lead | — | new |
| `return` | give the item to its owner | given | the owner dies before you return it | exists (plot) |
| `capture` | defeat the target; they surrender; bind them and drag them to the asker | the bound target is in the asker's block or room | the target dies | new (see 7.1) |
| `kill` | kill a named person | dead | someone else kills them first: the step still completes, but the reward is reduced | exists |
| `free` | free a captive | they're unbound and out of the holding place | the captive dies | exists |
| `confront` | approach the target; a demand menu opens | they pay up, return the item, or fight and lose | the target dies before the demand (unless the asker wanted them dead) | new (see 7.2) |
| `persuade` | the `persuade X` action, then the minigame | the minigame is won | 3 losses: the target turns hostile or refuses for good | new (see 7.3) |
| `deliver` | carry an item that's **in the same location** as the step's giver to the target | given | the item is lost or the target dies | exists, restricted |
| `device` | turn a device on or off; it takes several attempts, each with a time cost | the device is in the wanted state | the device is destroyed | exists (rework, see 7.4) |
| `repair` | bring a part (material or crafted piece) to a device and use it | repaired | — | new |
| `network` | 2 or 3 devices of one network, all in the wanted state | all set | — | new |
| `clear` | kill everything in one building or block | none left alive | — | exists (scope it down) |
| `hold` | stand at a ward or door while waves come | survive N cycles in the area | you leave or are downed | new |
| `mark` | plant a banner or beacon on a roof or spire top | placed | — | new |
| `raze` | set every room of a building on fire with `raze` | every room is burning or burnt | — | new (see 7.5) |
| `craft` | make a specific item at a forge from given materials | it's in the party inventory and matches | — | new |
| `gather` | bring N of a resource from a biome | N in inventory | — | new (reuses gathering) |
| `offer` | offer items at a temple or shrine to receive a converted piece | the converted item is in the party (`convertmaterialtodivine` exists) | — | new wrapper |
| `strip` | take everything from a structure without dying | the structure's objects are emptied into the party | you die | new (anarchists) |

A step may also be a sequence of two modules at one place (confront, then recover) when the connection says so.

---

## 5. Obstacles and what they fit

### Rules
- Each module declares `FitsObjective`.
- Each step picks 1 to 3 obstacles, weighted by level and place.
- **Guards who know are the core** of any guarded objective. Traps add to them and are rarely the only obstacle.
- Every fighter is level-matched: party level ±1, with the toll keeper higher (below).

| Module | What it is | Fits | Never on |
|---|---|---|---|
| `knowingguards` | 2 to 5 guards who attack only people who know the objective (the quest's party and anyone told). They know where the traps are and never trigger them. | recover, capture, free, device, network, strip, raze, kill | gather, craft, offer |
| `traps` | Traps in the objective's rooms, armed against anyone who doesn't know them (the current rope-trap rule). The mix depends on place and level. | items in rooms, devices, captives, strip, raze, tombs (traps alone are fine in tombs) | hold, persuade, deliver |
| `shockmines` | mines on the objective, or across a whole building | recover in houses and prisms, tombs, devices, strip | captures in the open |
| `lockeddoor` | the objective room is locked; a guard *outside* carries the key; bashing it down works but is slow and loud | recover, free, device, recoverdoc | open-air places |
| `pylons` | the objective can't be touched (the item won't move, the device won't toggle, the target is shielded) until the district's pylons are destroyed; reuses `District.PylonBlock1/2/PylonRoom` and the map drawing | device, network, kill (warlock/sorcerer), recover from lairs | small houses, early-level quests |
| `interloper` | a hostile rival party starts at the district edge when you arrive, heading for the objective; if they get it, the step moves to "take it from them" | recover, capture, device, strip | persuade, offer, deliver |
| `ambush` | reinforcements after you finish; they say who sent them; about 1 time in 4, and only when the antagonist has people (a group, a lair, a garrison) | recover, capture, free, kill, strip | when nobody could have sent them |
| `beasts` | a lair beast or construct in the room; the type varies by place (construct at a fortress, beast at a lair, shade at a garrison) | lairs, fortresses, garrisons, spires | houses in town |
| `gatekeeper` | a higher-level keeper (+2 to +4) in better materials blocks the way and demands something: a toll, your weapon, your armour, or "go in with nothing". Comply, persuade, or fight (fighting is meant to be hard). If you comply, what you handed over is stored and given back afterwards. | any guarded place in a settlement, outpost, temple, spire | lairs (nobody to bargain with) |

### New trap types
Each trap is a furniture object with its own texture in the item grid, triggered on room entry by anyone who doesn't know about it, which reuses the rope-trap trigger code:

| Trap | Effect |
|---|---|
| `rope trap` | bound (exists) |
| `caltrops` | bleeding plus slowed movement |
| `flash trap` | blinded for N cycles (uses BlindCycles and the blind animations) |
| `snare pit` | held (HoldCycles) and takes damage |
| `noise trap` | alerts every knowing guard in the district to your room |
| `gas trap` | pain and nausea (whatever conditions fit) |
| `spark trap` | small burn; can light the room in raze steps |

- Knowing a trap is stored per architect (`KnownTraps`, a set of trap IDs).
- Guards spawned by `knowingguards` know every trap the quest placed.
- Disarming works as rope traps do now.

---

## 6. Faction and place quests

### Seeds
Each outcast civ has a representative (in that civ's attire) who seeds quests about its standing enemies:

| Civ | Quest | Seed rule |
|---|---|---|
| Pirate (cove) | "There's a {warlock or sorcerer} in a spire off our waters. Kill them." | an ocean spire within 15 tiles of the cove's pier, with a living warlock or sorcerer inside; obstacles: pylons, beasts, knowingguards, traps |
| Druid | late game: exterminate all life in a Shade garrison, or at the Shadeheart | the party is high enough level and a garrison exists (Shadeheart not slain); module: clear (or kill the Shadeheart) |
| Cultist | go to the nearest Nightfell or Luminarch temple; offer items to get shadesteel or prismite | the nearest such settlement with a temple; module: offer; the representative says how value matters |
| Anarchist | strip a capital's prism of everything, and live | a capital prism (already shock-mined); add knowingguards, a locked vault, an ambush |
| Scavenger | a shiny piece: the most valuable item in a lair, ruin or tomb within reach | the locator finds a high-value item (gold or gem materials) |
| Isofractal *(suggested)* | recover an isofractal artifact stolen by someone (artifact-theft events) | artifact-theft event with a living thief |
| Photonexus *(suggested)* | reactivate a beacon device in a settlement that went dark | a device with a beacon purpose in a reachable settlement |
| Shade *(suggested)* | persuade a town's guard captain to leave a gate unwatched | a settlement bordering the Shade, with a captain |

### Device purposes
Every console gets a `Purpose` and an optional `Network`:
- shield ward
- water pump
- beacon
- tomb seal
- signal relay
- ember forge
- lightning rod
- pylon link

Each purpose gets its own furniture texture; one shared district-map texture for all of them is fine. Text uses the purpose ("the shield ward over Resonance's hometown is dark").

---

## 7. New mechanics

### 7.1 Capture and drag
- **Surrender.** A `capture` target always surrenders once defeated: low energy, or knocked out and then woken.
- **Binding.** `bind` gets a person form (`bind X`) when X has surrendered, is unconscious, or is held. It needs rope or straps from your inventory. It sets `Bound`. The existing `Bound` flag already stops them acting and talking.
- **Dragging.** A bound person you bound (or picked up with `drag X`) follows you one step behind: blocks, rooms and district edges. They travel with you between locations as a carried entity, **not a party member**.
  - The rig draws them with tied arms (a "bound" pose).
  - A rope line runs from the captive's wrists to your hand.
- **Letting go.** `release X` lets go. If the dragger is downed, the captive stays where they are, bound.
- **Multiplayer.** The captive belongs to the dragger. Drag and release are NetActions.

### 7.2 Confront
- **Approach.** When you approach the target, a demand menu opens:
  - give the item back,
  - pay what's owed,
  - leave the asker alone,
  - come with me (leads to capture).
- **Outcome.** It depends on the target's level vs yours, their charisma, and whether guards are near: comply, refuse (persuade or fight), or flee.
- **Uses `demand item` where it fits.**

### 7.3 Persuade
- **The action.** `persuade X`, with no other subject.
- **Picking the ask.** Your character matches the active persuade objective with X automatically and says the line ("Mistborn! You must let go of this grudge against Ilsa!"). With no persuade objective, it's a general "persuade X to calm down / let me pass" (works on gatekeepers and confronted targets).
- **About 20 asks**, each with its say-line and its result:
  - drop a grudge
  - forgive a debt
  - release a captive
  - leave a gate unwatched
  - hand over a key
  - testify against someone
  - return an item
  - step down
  - leave town
  - stop a raid
  - lower a toll
  - reveal a lair
  - lend a device part
  - call off guards
  - share a secret
  - take back an accusation
  - let you pass
  - tell you where something is
  - stop following someone
  - make peace with a rival
- **The minigame.** Stacked bars (like gathering), each with a moving cursor; click each bar in its window.
  - The number of bars and their speed scale with the target's level and opinion.
  - Charisma widens the windows.
  - Win sets the result. Three losses end it badly.
- **Multiplayer.** Only the persuader plays; the result is one NetAction.

### 7.4 Devices that fight back
- Toggling or repairing a quest device takes **3 to 5 attempts**. Each costs time (cycles).
- Each attempt can fail, by Smarts.
- During the attempts, guards or an interloper converge.
- `pylons` can lock the device until they're destroyed.

### 7.5 Raze
- **The command.** `raze` sets the room you're in alight.
- **Burning rooms:**
  - deal burn damage each cycle to anyone inside (you included),
  - set fire to people who stay,
  - spread to neighbouring rooms over time,
  - end up burnt.
- **Particles.** Ash and flame, a lot of them (Diamond FX), plus smoke at the doors.
- **Quest steps.** A `raze` quest building is full of traps and knowing guards. You must reach and light each room.
- **Multiplayer.** A NetAction; fire spread is deterministic.

### 7.6 The crystal manifests
- When the last objective completes, the crystal appears in the hands of the one who completed it (or at their feet, if their hands are full).
- It comes with a short line ("Stability gathers in the air and hardens into an invocation crystal.") and a particle burst.
- The finale is a module (`crystal`), so realms can swap in their own.

---

## 8. Connections

Each entry has:
- `From`: a fact type,
- `Requires`,
- a ranked list of next-step proposals, each with its module and journal template.

The generator tries the proposals in order; each is validated through the module's `Validate` and the item locator. **It falls through at least three alternatives before ending a quest early.** The goal is about 40 links at launch, each with 2 to 4 proposals.

| From | A | B | C |
|---|---|---|---|
| Recovered item | maker's town: repair it at their forge (repair or craft) | owner's family: return it | thief's group leader ordered it: confront them |
| Heirloom recovered | its home's ward: reactivate the device (the heirloom is the key) | family grave: return it to the headstone | rival family wanted it: persuade them to drop the claim |
| Captive freed | kidnapper's base: clear it | whoever paid: confront them | captive's family: they know where the kidnapper went (capture) |
| Guard defeated | their master's lair: kill the master | their group hall: recoverdoc (orders) | their key opens a vault: recover |
| Debt collected | the crafted piece bought with it: recover from its new holder | the creditor's rival: persuade them | — |
| Thief captured | their fence: recover the rest of the haul | their employer: confront them | — |
| Rival theft | the rival's house: recover | the rival: persuade them to make peace | the rival's mentor: confront them |
| Raid on a town | raiders' camp: clear it | town's stolen goods: recover | raid leader: capture |
| Killing | killer's home: capture or kill | victim's kin: return the victim's possession | — |
| Document read | whatever it names (any fact) | — | — |
| Device set | another device in its network | who it protects: their reward, plus a lead | who it harms: confront them |
| Hunter fight death | victim's headstone: something buried there (recover) | hunter's lodge: return the trophy | — |
| Extra-race place | their core or garrison: free a prisoner of theirs | their trade partner: deliver (local item only) | — |
| War declared | division officer: kill or capture | battle site: recover a standard | — |
| Consoles falling | the next console in the network | — | — |

If no proposal validates, the quest ends at the current step and the crystal manifests then. A shorter quest is better than a fake link.

---

## 9. Spawning: in and out cleanly

- **When.** Obstacles spawn in `District.Load` and only for active steps whose place is this district. The objective is placed at quest creation (or is already real). Only obstacles are transient.
- **Marking.** Spawned guards, beasts, keepers and interlopers are marked `Transient` with a `QuestSpawn = (questId, step)` tag.
  - Never added to `AllHistoricalArchitects`, civilizations, groups or population counts.
  - Never chosen by history actions.
  - Traps and mines get the same tag.
- **On unload.** Spawned entities are removed if their step is complete or failed. If the step is still active, the district keeps a small record (who's still alive, which traps are disarmed). Next load, it respawns only what's left, so clearing guards sticks.
- **On step completion.** Leftover hostiles stand down unless an `ambush` is due.
- **History running while the party travels** never sees quest spawns. A unit test checks that every quest spawn is gone after unload and that world counts are unchanged.

---

## 10. Failure
- Each step lists failure modules:
  - the target dies (capture, persuade, confront, return),
  - the item is destroyed,
  - the asker dies,
  - the party dies in a "strip" step.
- **On failure:**
  - the journal says so, plainly;
  - the asker's opinion drops;
  - the quest ends without a crystal.
- If a fallback connection still fits ("{asker} is dead, but their daughter still wants it back"), the quest can continue instead.

---

## 11. Removing the old system
- **Delete** the classic `Quest(World)` generator, its task tables and hook tables, and the history bursts that call it.
- **Keep** the `Objective` runtime only for old saves (behind `IsLegacy`).
- **Delete the library-research step** for quest leads. Leads go straight to the map.
- **Replace** dig-site crystals with `crystal` manifesting, for new quests only.

---

## 12. Build order (each phase ends with tests passing)

1. **Module framework.**
   - Registry, QuestSpec, the interfaces, the runtime walker, saves.
   - Rewrap recover, return, kill, free, deliver and device as modules.
   - Map RealmObjective kinds to the same registry.
2. **Typed history and the locator.**
   - Add `Kind` and roles to every event that's created.
   - The item locator, with directions written from it.
   - The seed scanner.
3. **The generator.**
   - Hooks (person and document; any talk triggers).
   - Connections with A/B/C fallbacks, about 40 links.
   - Direct chaining, the crystal manifesting, failure.
   - Remove the old generator.
4. **Obstacle framework and spawning.**
   - Spawn and despawn, the persistence record.
   - knowingguards with trap knowledge, traps, shockmines, lockeddoor, ambush, beasts.
5. **New traps.** Caltrops, flash, snare, noise, gas and spark, each with a texture.
6. **Capture.** Surrender, `bind X`, drag with the rope line and bound pose, release, multiplayer.
7. **Confront and persuade.** Demand menu, the 20 asks, the persuade action and minigame.
8. **Devices.** Purposes and networks with textures, multi-attempt toggling, repair, network, pylons as a ward.
9. **Places.** clear (scoped), hold, mark, raze (command, fire spread, particles), strip, offer, craft, gather.
10. **Faction quests.** The outcast representatives (section 6).
11. **Interloper and gatekeeper.**
12. **Realm creator exposure.** Param schemas drawn in the creator UI, validator hooks, an example realm quest using new modules.

---

## 13. Testing (major)
- **Solver test** (`LIGHTREALM_UITEST=questsolve`):
  - Generate every quest a world makes across several seeds and ages.
  - For each step, a scripted solver runs the real commands: travel, take, bind and drag, toggle, persuade (auto-won), raze.
  - The solver asserts `Check` returns done, reaches the crystal, and records any step that can't be completed, with its reason.
  - **Goal: 100% of generated quests completable.**
- **Spawn hygiene test:** load and unload every quest district many times; world counts, history lists and fingerprints are unchanged; no quest spawn survives unload.
- **Obstacle fit test:** every generated step's obstacles pass `FitsObjective`; no gatekeeper in a lair, no guards on gather.
- **Determinism:** two copies with the same seed generate identical specs and spawns (fingerprint).
- **Module unit tests:** one per module. Validate, Begin, Check and failure, each tested in isolation on a fixture world.
- **Scenarios** (MpScenarios, real interface, single and multiplayer):
  - capture and drag across a district edge
  - persuade minigame
  - raze a room
  - trap knowledge (guard walks through, player triggers it)
  - gatekeeper comply and return
  - crystal manifesting
- **Realm test:** a blueprint quest using `capture`, `device` and `knowingguards` validates and completes in a realm.

## Already built
- **Homes:** named houses, heirs, owners at home, keepsakes.
- **Item history** (`Object.Provenance`).
- **Lair plunder**, with grievances against the thief.
- **Relationships:** mentors, rivals, debts, rival thefts.
- **Artifact-theft history.**
- **Headstones.**
- **Plot quests v1** (`PlotQuests.cs`): becomes the first seed (possession grievance → recover → return).

## Progress (2026-11-16)

Built and tested:
- **Framework** (`Quests/QuestCore.cs`): QuestPlan, QuestStep, ObstacleSpec, ParamDef, StepCtx; the objective, obstacle, connection and finale interfaces; the `QuestModules` registry. Quest.Plan holds a new quest. The old generator is deleted (Quest.cs went from 1585 lines to 463), and so is PlotQuests.cs. Old saves keep their legacy objectives.
- **Objectives** (`BuiltInObjectives.cs`): recover, return, deliver (local items only), collect, kill, free, capture, talk, reach, device, clear. Each has Validate, Check, Place, Touched and Solve.
- **Obstacles** (`BuiltInObstacles.cs`):
  - knowingguards: level-matched and transient. They attack only the party, know the quest's traps, stand down when the step is done, and stay cleared across loads.
  - traps (rope traps for now).
  - shockmines (on the item, or the whole building).
  - ambush (after the fact, only sometimes, names who sent it).
  - Each obstacle declares what it Fits.
- **Connections** (`BuiltInConnections.cs`):
  - item.ward, item.thief.capture, item.thief.kill
  - thief.haul, target.home, target.group, target.captives, target.grievance, target.rival
  - captive.captor, captive.others
  - device.network
  - asker.rival
  - belongs.return (the generator adds this at the end).
  - Devices get a fixed purpose (shield ward, beacon...).
- **Seeds** (`QuestGen.cs`): possession, captive, debt, ward, vengeance (from typed kill events), rival, grudge, inheritance. Chains run 2 to 5 steps, falling back through connections. Obstacles are picked to fit each step.
- **Typed history**: `Event.Kind` and `Event.ActorId`, set by every world action and by plunder and rival theft.
- **Item locator** (`QuestLocate.cs`): directions always say where the thing really is.
- **Runtime** (`QuestRuntime.cs`):
  - Any talk (any message, or examining someone) starts a waiting hook's quest.
  - The hook says it plainly, the journal gets one line, and the place is marked on the map.
  - The next step comes straight away, spoken by whoever you just dealt with.
  - The crystal manifests in the finisher's hands.
  - Failure lowers the asker's opinion of you.
  - Obstacles spawn on district load and leave on unload.
- **Realms** (`RealmQuestBridge.cs`):
  - A realm objective can name any module, with `Params` (blueprint IDs) and `Obstacles`.
  - The validator checks parameters, references and whether each obstacle fits.
  - The realm runtime checks the objective with the module, and its obstacles run through QuestRuntime.

Tests (`LIGHTREALM_UITEST=unittests`):
- Generation is checked to be whole.
- The **solver completes every generated quest** to the crystal: 25 of 25 on seed 31337 (age 220) and on seed 777 (age 260).
- Any talk starts a quest.
- A dead asker's quest dissolves.
- Obstacles: they spawn, guards know their traps, a downed guard stays down, everything leaves on unload, and nothing joins history.
- Realm suite: 42 passed, 0 failed.

Not yet built: phase 5 onward (new traps, capture/drag, confront and persuade, device textures and multi-attempt toggling, pylon wards, raze, hold, mark, strip, offer, craft, gather, faction quests, interloper and gatekeeper, the creator UI for module parameters). Also more seeds and links for variety: grudges dominate today, and many chains are only 1 or 2 steps.

## End-to-end verification (2026-11-16, later)

**Real-game test** `LIGHTREALM_UITEST=questplay` (Quests/QuestPlayTest.cs) plays generated quests in the real game loop:
- It travels with the world map, so districts really load.
- It greets hooks with a real command, checks that each target is really where the directions say, and does every objective with real commands through the turn engine: pick up, fight, free, toggle, give.
- Guards really fight.
- Shortcuts:
  - the player is set down beside the target instead of walking the blocks;
  - the player can't die;
  - days pass when chasing someone on the road (the map cursor jumps instead of travelling).

**Results:** 0 failures on seeds 31337, 777, 4242 and 9001 (8 quests each, 104-139 checks). Running the same seed twice gives the same results.

**Multiplayer:** `LIGHTREALM_SCEN=quest LIGHTREALM_MP_FUZZ=60 LIGHTREALM_FUZZ_IMMORTAL=1 bash Tools/mprun.sh BUILD OUT 2` runs a quest built from the modules, with guards, through lockstep. All checks pass on both copies, and the world fingerprints match.

**Fixed along the way:**
- Rules:
  - A capture target always yields once beaten.
  - Someone carrying the quest item drops it once beaten.
  - Recover items must be carriable.
  - Askers and holders must really be settled somewhere (on their district's list).
- Following:
  - A person who flees or travels is followed: "Word reaches you: X fled, heading for Y". The journal and the map update.
  - Someone who vanishes for good fails the quest after a while.
- Credit: freeing and giving tell the quest who did it, so the crystal goes to the right player.
- Obstacles:
  - Shock mines can sit on a block (open-air devices).
  - Guards anchor on what the objective is about, not the key the player carries.
  - Guards are always people, never raceless bodies.
- Crash: a null-hand crash in Architect.cs.

**Game behaviors noticed (not quest code):**
- `take_item_from` works only on containers, never people.
- Someone who arrives in a district you're standing in only appears after the district loads again.
- The "how many of a stack" pickup prompt treats a named item as identical to plain items of the same type and material.
- The weapon used by attack commands is read from `LoadedArchitects[Game1.ArchitectIndex]`, not the command's executor.

## Phases 5-6 built (2026-11-17)

**Traps** (`Traps.cs`). There are seven kinds, each with its own sprite (item grid, row 14):

| Trap | Effect |
|---|---|
| rope trap | destabilizes, sometimes binds |
| caltrops | bleeding and pain; they stay on the floor, and whoever stepped on them now knows they're there |
| flash trap | blinds |
| snare pit | holds you and hurts you |
| noise trap | everyone who knows about the trap comes for you |
| gas trap | pain and reeling, for everyone unaware in the room |
| spark trap | sets you alight |

- Traps spring on anyone who doesn't know about them.
- "Disarm traps" takes every kind apart.
- Quest traps are picked by party level: the nastier kinds come later. People already living in the room know about them.
- Realms can place every kind.

**Capture and drag** (`Captives.cs`):
- **Tie up:** "tie up X" (also on the interaction wheel) works on someone beaten (yielded, knocked out, held, or under 30% energy).
- **Following:** they follow you on a rope across blocks, rooms, districts and world travel. They're not a party member.
- **Drawing:** they're drawn with wrists tied, and a rope runs from them to your hand.
- **Let go / untie:** "let go" leaves them tied where they stand; "free"/"Untie" unties them. If you're knocked out, you drop the rope.
- **Wounds:** tying someone binds their wounds, so they don't bleed out on the way.
- **Bring them in:** a capture step can name who wants them brought. After they yield, the journal says to tie them up and bring them; the step is done when they stand there, tied, on your rope, and they're handed over.
- **Yielding:** capture targets yield the moment they're beaten (checked every update) and stay where they knelt.

**World fixes found by real play:**
- **Leaving by the edge:** someone who walked off the edge but stayed in the same district fell out of every list. They now go back on their district's list.
- **Daily list update:** removals are applied before additions, so someone moving within one district no longer vanishes.
- **Safety net:** a daily sweep puts anyone left on no list back on their district's list. Traders are left to their caravans.
- **Crash:** a crash on conjuring a spark after its district unloaded is fixed.
- **Quest askers:** traders never ask for quests.

**Tests:**
- New unit tests: every trap kind; disarming; capture (tie, follow, travel, let go, untie).
- Real-play results: 0 failures on seeds 31337 and 4242 (128 and 132 checks).
- Determinism: identical across runs.
- Multiplayer quest scenario: all checks pass on both copies.

## Phase 7 built (2026-11-17): persuade and confront

**Persuade** (`Persuasion.cs`, `PersuadeScreen.cs`):
- **The action:** `persuade X` (on the wheel too). Your character picks the ask a quest step wants from X, else "calm down" in a fight, else "let us through", and says it.
- **The asks** (20): drop a grudge, forgive a debt, release a captive, look the other way, hand it over, testify, return an item, step aside, leave town, stop a raid, lower a toll, reveal a lair, lend a part, call off guards, share a secret, take it back, let us pass, tell where, stop following, make peace. Each has its say-line, an answer and an effect.
- **The minigame:**
  - A stack of 3-5 bars, each with a moving marker and a lit window. Click or press Space to stop each one.
  - More bars and faster for a tougher target or one who dislikes you; wider windows with charisma.
  - Win if you hit all bars (one miss is allowed at 4+).
  - Esc counts as a failed try. Three failures: they refuse for good (a quest's persuasion fails) and turn on you.
- **Multiplayer:** the minigame shows only on the persuader's screen. The verdict is one shared action.

**Confront:**
- **The menu:** standing with a confront target opens a demand menu: the demand (give it back, pay up, leave them alone, come with me), persuade them, fight, or walk away (1-4).
- **The odds:** they give in by your level against theirs, your charisma, and whether their people stand around. Someone already beaten always gives in.
- **After a refusal:** they fight, and the menu reopens once they're beaten.
- **Multiplayer:** the choice is one shared action.

**Quests:**
- New objective modules: `persuade` (target, ask, other, item) and `confront` (target, demand, item, other).
- Seeds: debt (confront, pay); possession whose thief still carries the item (confront, item); rival (persuade, make peace); grudge (confront, leave).
- Links: target.grievance (persuade them to drop the grudge); asker.rival (persuade them to make peace).
- Guards who know can stand around a confrontation.

**World and game fixes found by real play:**
- **Loading a district** now takes only placed people off its list. Clearing the whole list dropped people listed with another town on record, and people about to migrate, out of the world.
- **Migration** never moves party members. The player, a historical character, could become a map traveller with no location, which crashed the side panel.
- **Fingerprints:** the "last command" interface memory is left out of the world fingerprint (it holds a per-copy placeholder).

**Tests:**
- Unit tests: persuasion (win, three losses, refusal, hostility); confront (menu, beaten, gives it up, quest done).
- Real play: 0 failures on seeds 31337, 4242 and 777 (148, 167 and 160 checks). Five persuasions won; a debtor refused, was beaten, and paid.
- Multiplayer: the `persuade` scenario passes (the minigame only on A's screen; quest done and crystal on both copies), the world is identical, 33 of 33 actions match.
- Determinism: identical.
- Realm suite: 42 passed.

## Phases 8-12 built (2026-11-17)

### Phase 8: devices (`Quests/Devices.cs`)
- **Purpose and network.** Every fallen console has a purpose (shield ward, water pump, beacon, tomb seal, signal relay, ember forge, lightning rod, pylon link), stored on the object once worked out from its id (no worldgen dice). Consoles of one purpose that chain within 8 tiles of each other form a network.
- **Textures.** Each purpose has its own furniture sprite (two new rows in the furniture sheet). The district map keeps the one console icon.
- **Devices that fight back.** Toggling a quest device takes 3 to 5 good attempts. Each costs time and can fail (focus and creativity), and every attempt brings the step's guards (and interlopers) running.
- **Broken devices.** A broken device needs its part first: an item of the part's type and material, fitted by working it.
- **New objectives:**
  - `repair` (device, part)
  - `network` (2-3 devices of one network; the journal moves on to the next one as each is set)
- **Pylons as a ward** (obstacle `pylons`). While a pylon stands in the step's district:
  - a device won't answer;
  - a carried objective won't move;
  - a kill target's wounds close.
  
  The district's own pylons count; otherwise two are raised for the step. Striking them down frees it.

### Phase 9: places (`Quests/PlaceObjectives.cs`, `Fire.cs`)
- **`raze`** and the `raze` command. A burning room:
  - scorches everyone inside and sets alight anyone who lingers;
  - spreads through its doors after 200 cycles;
  - burns out after 600.
  
  When every room has burnt, the building stands razed (the game's own burned-out shell). Fire state lives on the structure by room index, so a half-burnt building stays half-burnt. It runs on the world clock only (lockstep-safe).

  Flames, embers, smoke at the ceiling and a lot of ash fill the field while you're in a burning or burnt room (Diamond FX).
- **`hold`.** Stand in a building (or place) for N cycles. The `waves` obstacle sends a wave from the district's edge for each part of the hold. Leaving starts it over.
- **`mark`.** You're handed a banner and drop it in a top-floor room. The new item types `banner` and `key` have their own sprites.
- **`strip`.** Done when nothing carriable is left in the building, judged while you're inside.
- **`offer`.** Give metal or gems to the altar of a shrine in the named town and pick up what the god makes of it. A quest offering always takes (metal or gems), even past the shrine's daily limit. *Game bug fixed:* the shrine's own god was never used, and offering outside a building crashed (`Structure == null && Structure.Type`).
- **`craft`.** The crafting routine tells the quest what was made.
- **`gather`.** N of a raw resource from the nearest wild tile that really yields it (ore only on snowy peaks, stone in mountains, logs in forests...), marked on the map.
- **`recoverdoc`.** Take a letter or ledger and read it; reading is what counts.
- **Found notes** (document hooks). A letter lying in a building can be a quest's hook: reading it starts the quest.
- **Obstacles:**
  - **`lockeddoor`:** the building is reinforced; a guard outside carries the key, which falls from them when beaten. The key opens the door when you enter. Bashing it down still works, slowly.
  - **`beasts`:** a beast, construct or shade in the objective's room, only in lairs, tombs and strongholds.

### Phase 10: faction and history seeds (`Quests/MoreSeeds.cs`)
- **History:**
  - **raid:** a typed assault on a town, so hold its hall against the raider's waves;
  - **razed:** a typed razing, so burn the razer's home;
  - **repair:** a broken device, with a real part lying in a building nearby;
  - **network:** wake a dark network;
  - **letter:** a found note naming a grudge;
  - **commission:** a forge wants ore (gather, then smelt a bar);
  - **claim:** plant a banner on a nearby tower.
- **Factions:**
  - **pirate:** kill the warlock or sorcerer of a spire within 15 tiles of the cove; pylons, beasts and guards;
  - **druid:** at level 6 or above, clear a Shade garrison or kill the Shadeheart;
  - **cultist:** offer at the nearest Nightfell or Luminarch temple;
  - **anarchist:** strip a capital's prism; guards, a locked door and an ambush;
  - **scavenger:** the most valuable thing in a lair or tomb within reach;
  - **isofractal:** recover what was taken from them;
  - **shade:** persuade a border town's captain to leave the gate unwatched.
- **Rules:**
  - A town's quests are asked by its leader, or by one of its people when the leader is spoken for.
  - Askers must share a language with the party.
  - No seed floods the world: at most 3 of one kind waiting at once, and commissions and claims one at a time, only now and then.
- **Links** (`Quests/MoreConnections.cs`), 16 more, about 30 in all:
  - target.home.raze
  - target.letter (recoverdoc)
  - target.mentor
  - target.debt
  - target.employer
  - raider.capture
  - raider.home
  - doc.lead
  - item.offer
  - forge.craft
  - craft.repair
  - asker.debt
  - asker.claim
  - asker.forge
  - asker.ward.repair
  - hold.mark
- **Heirs.** If the asker dies mid-quest, their spouse or child takes the quest over ("still wants it done") instead of it failing.

### Phase 11: interloper and gatekeeper (`Quests/MoreObstacles.cs`)
- **`interloper`.** A rival crew comes in at the district's edge when it loads and walks a block at a time toward the objective, fighting you on sight. If they get there first, they take the item (the step becomes "take it from them": beat the carrier and it drops) or set the device against you. Whatever they carry of the quest's is dropped when the district unloads.
- **`gatekeeper`.** A keeper 2 to 4 levels up, in better gear, blocks the door of the objective's building and names a price: a toll, your weapons, your armour, or everything. A menu (the confront menu's sibling) offers comply, persuade, fight or walk away. What you hand over is kept and given back when the step is done. They block "enter" until they're paid, talked round or beaten. In multiplayer, the choice is one shared action.

### Phase 12: realm creator
- **Module objectives.** A realm objective's Kind lists every shared module. A module objective draws one field per parameter from its schema:
  - people, things, places and buildings picked from the realm;
  - numbers, yes/no, asks, demands and trap kinds with their own controls;
  - an obstacle list, with each obstacle's parameters.
- **Validation.** A note says whether the objective checks out (the bridge's validator), and an obstacle that doesn't fit is called out.
- **Realms can place consoles.**

### Game fixes found along the way
- **Shrine offerings:** the shrine's own god was never used, and offering outside a building crashed (`Structure == null && Structure.Type`).
- **Escaping:** people escaping danger fled to *any* location, Shade garrisons and lairs included, where the district never places them, so they fell out of reach. They now flee to a settlement.
- **Fresh loot:** a quest's own item is never thrown away as "untouched fresh loot" when a district unloads.
- **Realm consoles:** realms can place consoles (the realm builder makes them the way fallen consoles are made).

### Tests (2026-11-17)
- **Real-game play** (`questplay`, 12 quests each):
  - seed 31337: 161 passed, 0 failed;
  - seed 4242: 187 passed, 0 failed;
  - seed 777 (age 260): 204 passed, 0 failed.

  These played everything new for real:
  - devices (several tries each), repair with a fetched part;
  - hold with waves, mark, raze (fire spreading through doors), strip;
  - offer at a shrine, gathering ore on the real gathering screen, then smelting at a forge;
  - locked doors (beat the keyholder, take the key), beasts, interlopers, gatekeepers.

  The test player brings a pickaxe, coin and chalices, and can't die (healed every world cycle).
- **Unit tests:**
  - devices: purpose, network and texture; pylons lock; tries; repair with a part;
  - fire: lights, hurts, spreads, burns down;
  - hold (waves, leaving resets), mark, strip, offer, craft and gather, found notes and recoverdoc;
  - gatekeeper (blocks, comply, returned), locked door and key, interloper (takes it, drops it on unload);
  - beasts and keepers fit only where they should;
  - realm validator for module objectives;
  - every seed makes a valid first step.

  The solver completes every generated quest (19-22 of 19-22).
- **Realm creator run:** a module quest built through the new parameter fields (a device with a knowing guard) completes inside a realm (112 passed). Realm check: 42 of 42.
- **Determinism:** identical (seeds 777 and 31337).
- **Multiplayer** (`LIGHTREALM_SCEN=quest,persuade,raze,gate`): every quest check passes on both copies (the room burns, the building razes, the keeper keeps and returns the weapon, crystals), and all actions compare identical. A 3-player hostile fuzz has 0 failures and is identical.

### Known gaps
- **Multiplayer timeline cap.** In the raze and gate scenarios, the harness's "lead never runs far past the cap" check fires (lead about 852 cycles against a limit of cap + 700). Cause: `Timeline.MayAct` lets a character *held at the present* act like one catching up, so a front-runner who keeps reclaiming the turn can run ahead. A first attempt to fix it froze both copies (a claim loop), so `Timeline.cs` is left exactly as it was. It needs a decision on the rule.
- **Not built:**
  - links needing data nobody has wired up (war officers, extra-race prisoners, hunter deaths, returning heirlooms to headstones);
  - the interloper taking a capture target or a strip haul;
  - place-wide `clear` (druids, level 6+) is in the solver but not in real play.
- **Older failures, unchanged:** the creator test's elder cape comes out undyed (attire); old district unit failures (commune, monastery, core, conservatory, tomb ledger) and the flaky walk-to-edge test.
