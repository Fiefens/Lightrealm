# Path rework: implementation specs (per phase)

Source of truth for design: `Docs/path-rework-plan.md`, **section 7 overrides everything above it**.
This file is the build spec: concrete hooks for each phase. One implementer works at a time; each phase ends with
`dotnet build -v q` clean + its unit tests green before the next starts.

Conventions for every phase
- Big files (Game1.cs, Architect.cs, CommandProcessor.cs, World.cs): never read whole. `grep -n`, then read ±60 lines.
  `Docs/code-map.md` lists where systems live.
- All randomness: `Game1.GameWorld.rnd` (determinism + MP).
- New player commands: register phrases in `Game1.Initialize()` `RecognizedCommands.Add(id, ...)` (see `"leave_structure"`),
  implement in `CommandProcessor.RunCommandInner` as `else if (CommandID == "...")`, gate by path level, and make sure the
  MP path goes through `TurnActions.InterceptOp`/the existing "cmd" turn kind like other commands do.
- Energy costs: one helper `PathCosts.Spend(Architect a, decimal cost)` (added in P0) that applies The Archancient (-25%)
  and refuses with a message if energy is too low. Every activated path ability calls it.
- FX: every ability gets a DiamondFx entry (`Fx/DiamondFxCatalog.cs`, `MoreSpells`/`Passive` dispatch). Scale with drama.
- Tests: `UnitTests.cs` style, names prefixed `paths:` so `LIGHTREALM_UT_ONLY=paths` runs them. Run the built game from
  `bin/Test` (copy the fresh build output there) with `LIGHTREALM_UITEST=unittests LIGHTREALM_UT_ONLY=paths`.

---

## P0 — registry, two-ring GUI, HUD scaffold, /learn

### Architect.cs
- After `PathOfBodyLevel` (~line 1102) add `PathOfTimeLevel, PathOfIllusionsLevel, PathOfEtherealityLevel, PathOfVoidLevel,
  PathOfStormsLevel, PathOfForgeLevel, PathOfLoreLevel, PathOfSoulLevel` (`int { get; set; } = 0`, same style; saves use
  System.Text.Json so old saves load them at 0).
- Path-state scaffolding used later (all default "off", serialized):
  - `decimal StormCharge`, `int HarvestedSouls`
  - `double TimeMarkCycle = -1` (cycle the mark was made; -1 none)
  - `Dictionary<string,double> PathDailyUses` (ability id -> cycle last used) — S4
  - `List<int> LoreConstellations`, `List<int> PendingLoreDraw` (P7)
- Path summary (~4537 `paths.Add($"Shadow LVL ...")`): add the 8 new paths.
- Clone (~10876 `ArchitectClone.PathOfShadowLevel = Base.PathOfShadowLevel;`): copy the 8 new levels too.

### PathScreen.cs (registry + GUI)
- `PathInfo`: add `int Ring` (0 = inner original 8, 1 = outer new 8). Keep everything else.
- Add 8 `PathInfo`s after Light (order = outer ring order, clockwise from top-right gap):
  | Name | Stat | Key | Color | RaiseStat |
  |---|---|---|---|---|
  | Time | FOC | T | (120,210,200) | Focus++ |
  | Illusions | CHA | I | (220,130,230) | Charisma++ |
  | Ethereality | DEX | E | (160,120,210) | Dexterity++ |
  | Void | CRE | V | (130,70,190) | Creativity++ |
  | Storms | STR | S | (170,210,255) | Strength++ |
  | Forge | END | F | (235,130,60) | Endurance++ |
  | Lore | FOC | O | (120,120,230) | Focus++ |
  | Soul | END | U | (110,230,240) | Endurance++ |
  Before using these keys, grep Game1 for Ctrl+<key> handling while `InInventory`; if one clashes, pick a free letter and
  note it here.
- `Ladder` entries for the 8 (odd levels "+1 STAT", 9 "LVL 9+: +1 STAT"):
  - Time: 2 "Quickened: +5% speed." 4 "\"mark\" a moment, then \"rewind\" within 12 s to return to that spot. Once per day. A party death after the mark breaks it." 6 "\"stall ~\": lengthen a target's cooldown." 8 "\"stop\": everyone but you freezes for 3 s. Once per day."
  - Illusions: 2 "\"mirror\": an illusory double of you that draws attacks. One at a time (two from LVL 4)." 4 "Shifting body: 8% of strikes miss you entirely. You can keep two doubles." 6 "\"phantasm\": an illusory beast that fights for you (its blows do nothing)." 8 "Displacement reaction: trade an incoming strike to one of your illusions."
  - Ethereality: 2 "Thinning: 10% of physical strikes pass through you." 4 "\"phase\": slip into the fractal realm for 5 s, then choose where you return nearby." 6 "\"veil ~\" / \"unveil ~\": send a touched object or willing person into the fractal realm and bring them back." 8 "\"crossing ~\": once per day, take your party through the fractal realm to a place you've visited."
  - Void: 2 "\"open void\": a void in this room. Store items in it; it sometimes swallows spells and things aimed at you." 4 "\"eject ~\": fire what the void holds at a target." 6 "\"devour ~\" a weakened creature; \"disgorge ~\" spits it out prone and senseless." 8 "The Deep: voids are permanent and linked (up to 4). Travel between them with \"enter void\"."
  - Storms: 1 "+1 STR. You carry a storm charge that builds and discharges on its own." 2 "\"thunderstrike ~\": spend charge and energy on a lightning strike." 4 "\"channel ~\": pour charge into someone else to heal them, or set flammables alight." 6 "Overcharge: charge holds up to 150 and strikes harder; discharges chain to 2 targets." 8 "\"stormform\": 15 s of arcing lightning, immune to stun and prone. Leaves you spent."
  - Forge: 2 "\"temper ~\": a held weapon hits harder for a while; at a forge it also mends." 4 "Artisan's Blessing: weapons you craft gain levels by killing stronger foes." 6 "\"reforge\": open the Reforge screen and move imbuements between your items (at most 3 per item)." 8 "Expand Reforge to allow copying imbuements."
  - Lore: 1 "+1 FOC" 2/4/6/8 "Choose 2 of 4 constellations." 9 "LVL 9+: +1 FOC"
  - Soul: 2 "Inner light: +1 FOC, CRE and CHA (once)." 4 "Harvest a soul from each kill (hold 3); \"soulburn\" spends one for a surge." 6 "\"project\": your soul leaves your body for 20 s to scout." 8 "\"phylactery ~\": bind your soul to an object; it saves you from death until it breaks."
- Add `public static IEnumerable<(int Level,string Text)> LadderFor(string name)` so help text can reuse it.
- GUI:
  - `NodePos(i)`: inner (i<8) radius 240, angle `-90° + i*45°`; outer (i>=8) radius 470, angle `-90° + 22.5° + (i-8)*45°`.
  - Node sizes: inner 92/100/108 (normal/hover/sel), outer same; pip arc radius 70; level text uses `UITheme.Small` if Large overflows.
  - Spokes: inner from 0.30 to 0.80 of the way; outer from 0.30 to 0.88 (they pass between inner nodes). Mote travels the whole spoke.
  - Hover hit radius 62. Labels below nodes (already). The souls core: shrink to ~80/90 so inner nodes don't overlap it.
  - Bounds check: outer nodes span y 206..1254, x 276..1324 — inside Panel (250..2310 x, 120..1320 y) and left of Detail (x 1360).
  - `NodeCenter`/`DebugSelect` keep working (ring-aware via NodePos).

### Game1.cs
- Non-MP Ctrl+letter channelling (~14868, the long `if (KeysNewlyPressed.Contains(Keys.X))` chain): **before** that chain,
  add a generic branch for `PathScreen.Paths.Where(p => p.Ring == 1)`: if its key was newly pressed, `PathScreen.Channel(a, p)`.
  Don't refactor the old chain.
- `GetUnlockedPathAbilities` (~3706, `AddIf(a.PathOfShadowLevel, 2, ...)`): add AddIf rows for the 8 new paths, same text as the ladder.
- HUD: new file `PathHud.cs`, `PathHud.Draw(SpriteBatch, Architect)` called right after the energy bar is drawn for the
  current party-turn architect. Shows a compact strip only for meters that apply:
  - Storms (PathOfStormsLevel>=1): charge bar `StormCharge / max` (max 100, 150 at LVL 6).
  - Soul (>=4): `HarvestedSouls` pips (3).
  - Time (>=4): mark countdown while `TimeMarkCycle>=0` and within 120 cycles.
  - Void (>=2) / Illusions (>=2): counts via `Func<Architect,int>` hooks `PathHud.VoidCount` / `PathHud.IllusionCount` (default 0, set in later phases).

### EnemyAI.cs
- Lines ~97 (`hasPath` sum), ~104 (switch), ~144 (`Check(...)`), ~366/369 (reset/set): include the 8 new paths (no abilities yet).

### Shared helpers (new file `PathCommon.cs`)
- `PathCosts.Spend(Architect a, decimal cost)` → bool. Applies Archancient (`a.HasLore(18)` → ×0.75). If `a.Energy < cost`:
  tell the player "Not enough energy." and return false.
- `PathDaily.Used(Architect a, string id)` / `PathDaily.Mark(a, id)` — once per in-game day, same day math as Death LVL 8
  (`Architect.UpdateSelfActionsAndSuch`, `PathOfDeathLevel >= 8`; 1 day = 864000 cycles; day index = `(int)(Cycle/864000)`).
- `Architect.HasLore(int id)` → `LoreConstellations?.Contains(id) == true`.

### Tests (UnitTests.cs, prefix `paths:`)
- 16 paths registered, unique keys, ring 0 ×8 / ring 1 ×8.
- `Channel` on each new path: level +1, stat +1 on odd levels.
- `/learn path all 8` sets all 16 (ConsoleCommands already loops `PathScreen.Paths`).
- `PathCosts.Spend` with and without Archancient; refuses when short.
- `PathDaily` same-day refusal, next-day allowed.
- Visual: `LIGHTREALM_UITEST` screenshot of the path screen if a harness for it exists (grep `PathScreen.DebugSelect`).

---

## P3 — S4 daily (done in P0), S5 avoidance, S9 freeze, then Time, Storms, Soul (LVL 2/4/8)
Soul LVL 6 `project` moves to **P4** (it reuses the illusion-Architect machinery). Energy costs are *(tune)* starting values.

### S5 pre-roll avoidance (`PathCommon.cs`: `PathAvoid.Check(Architect attacker, Architect target, bool physical)`)
- Called at the very start of `Game1.CalculateAttackCore(...)` when the target is an Architect, before reactions/modifiers.
  If it returns true: announce ("The strike passes through X." / "X's body shifts and the blow finds nothing."), play a
  subtle DiamondFx, and return with no damage.
- Rolls (each independent, `GameWorld.rnd`): Illusions LVL>=4 → 8% any strike; Ethereality LVL>=2 → 10% physical only
  (`physical` = weapon/body-part strike, not spells). Spells/abilities that route elsewhere (CastSpell bolts) call it with
  `physical:false` if they have a single-target hit point; grep the spectral bolt / starstrike hit code.

### S9 room/block freeze (`TimeFreeze` in PathCommon.cs)
- Fields: `Room.FrozenUntilCycle`, `Block.FrozenUntilCycle` (double, default 0) and `FreezeExemptId` (int, Architect.ID).
- `TimeFreeze.IsFrozen(Architect a)`: the room (or the block when `a.Room == null`) has `FrozenUntilCycle > Cycle` and
  `a.ID != FreezeExemptId`.
- Skip frozen architects: top of `Architect.UpdateSelfActionsAndSuch()` (return early: no cooldown/bleed/fire/fractal ticks),
  the AI in `EnemyAI` (TryAct), and the party-turn selection in Game1 (grep where `MostRecentPartyTurnArchitect` is chosen /
  advanced: a frozen party member's turn is skipped; in MP the frozen player sees a "Time is stopped" overlay and can't act).
- DiamondFx: emitters anchored in a frozen room stop updating (grep DiamondFx update loop); draw the room desaturated
  (simplest: a translucent grey-blue overlay over the play area while the viewer's room is frozen).

### Path of Time
- LVL 2 Quickened: in `GetSpeed` (where `bodyPathBonus` is applied) multiply by 1.05 when `PathOfTimeLevel >= 2`.
- LVL 4 `mark` (cost 5): store `TimeMark = (Location, District, Block, Structure, Room)` + `TimeMarkCycle = Cycle` +
  `TimeMarkPartyDead = count of dead party members`. FX: faint afterimage at your spot until it expires (120 cycles).
  `rewind` (cost 10, `PathDaily` id "rewind"): only if within 120 cycles, same District as the mark, and no party member died
  since (`dead count` grew → "The thread snaps." and clear the mark). Restores **position only** (ruling): move yourself to the
  marked Block/Structure/Room using the same list bookkeeping as `Architect.Enter`/`Exit`/`Move` (Room.Architects /
  Block.Architects / Structure). No energy/health/status restore. FX: ghost trail pulled back. Clear mark afterwards.
- LVL 6 `stall ~` (cost 8, own cooldown 150 cycles via `PathDailyUses`-style last-use cycle): `target.CooldownCycles += 10 + Focus`.
  FX: clock ring over target.
- LVL 8 `stop` (cost 25, daily id "stop"): freeze your Room (or Block) for 30 cycles, exempt = you. FX: big desaturation
  pulse, frozen particles, ticking.

### Path of Storms
- Charge tick in `UpdateSelfActionsAndSuch` (every 10 cycles = 1 s): `+1`, or `+3` while `CombatCycles > 0`; Overcharge
  (LVL 6) ×1.5. `+5` when you take a hit (hook in CalculateAttackCore after damage lands on a Storms target).
  Max 100 (150 at LVL 6). Only while `PathOfStormsLevel >= 1`.
- NPCs on Storms build charge and discharge out of combat too, same as players (user ruling: keep it).
- Auto-discharge at max: pick a random other living architect in your Room/Block, weighted 3:1 toward hostiles (opinion < -50
  or `TargetArchitect == you`), 2 targets at LVL 6. Each target: energy damage `10 + Strength` and `UnconsciousCycles = max(current, 15)`
  ("stunned"). Charge → 0. **Self-damage**: `4 + level`; but when `CombatCycles == 0` cap it at what natural regen restores in
  the time since the last discharge × 0.5 (so idle auto-heal still nets positive). FX: big lightning arc + flash.
- Body crackle: DiamondFx passive emitter on the architect, intensity ∝ `StormCharge/max` (visible to all).
- LVL 2 `thunderstrike ~` (25 charge + 15 energy): energy strike `12 + Strength*1.5` (×1.25 at LVL 6), resolved like
  starstrike (grep "starstrike" in CastSpell/CommandProcessor and mirror it). FX: bolt from sky.
- LVL 4 `channel ~` (all charge, min 20, + 12 energy): **not on yourself** (message). Living target: heal `charge * 0.6`
  energy (cap at their MaxEnergy). Object/flammable target: set it alight (`AddFire`, or the object fire path used by Heat).
  FX: arc from you to them.
- LVL 6 Overcharge: passive as above.
- LVL 8 `stormform` (30 energy): 150 cycles: no overflow, arc at a random hostile every 20 cycles (as discharge, no self-damage),
  immune to stun (`UnconsciousCycles` from storms ignored) and prone (`OnGround` forced false). After: charge 0, lose 20% of
  MaxEnergy ("spent"). FX: full-body storm aura, biggest of the path.

### Path of Soul (LVL 2/4/8)
- LVL 2 Inner light: mirror Body LVL 2 (`if (PathOfBodyLevel >= 2) { if (!RecievedBodyPhysicalStatIncrease) ...`) with a new
  `ReceivedSoulStatIncrease` flag: +1 Focus, Creativity, Charisma once.
- LVL 4 Harvest: in the death-essence block of `UpdateSelfActionsAndSuch` (`"has absorbed some of their essence!"`), any
  architect present with `PathOfSoulLevel >= 4` gets `HarvestedSouls = min(3, +1)`. Not tied to SpendableLevels.
  `soulburn` (5 energy, needs a soul): `SoulburnCycles = 80`: +10% damage dealt (damage calc), +10% reaction chance
  (`CalculateSuccess`). FX: wisps orbit you (count = souls); soulburn flares them inward.
- LVL 8 `phylactery ~` (20 energy, held object, one at a time): `Object.PhylacteryOf = architect ID`, `Architect.PhylacteryId`.
  On death (the `else { IsAlive = false; ...}` branch after the Death LVL 8 revive check): if Death's revive didn't fire and the
  phylactery exists, isn't broken, and is still in the world: object loses 35% of its max integrity; you revive with 30 energy
  where you fell (same as the Death revive branch). If that breaks the object → you die for real. If the object breaks at any
  other time → you die wherever you are (check in the object-destroyed path / integrity <= 0 tick).
  `Object.CanRestoreIntegrity` (false when `PhylacteryOf != 0`): add the guard to every integrity-raising path — grep
  `.Integrity +=`, `Integrity = Math.Min`, Reality's integrity increase, temper/forge repair (P6 must call it too).
  FX: object pulses faintly with your heartbeat.

### Tests (`paths:`)
- avoidance rolls deterministic with a seeded rnd; freeze skips UpdateSelfActionsAndSuch; rewind position-only + daily + broken
  by a party death; channel refuses self; out-of-combat discharge never nets negative vs regen over 60 s; harvest caps at 3;
  phylactery integrity lock on every repair path; phylactery revive then break kills.

---

## P2 — S6 fractal rework, location transfer, Path of Ethereality

### LocationTransfer (new `LocationTransfer.cs`) — the ONE way path abilities change location
Ruling: transfers must run the normal leave → unload → arrive → load sequence. So **extract, don't copy**:
- Move the body of `Architect.Move`'s chronicle leave branch (the block starting `Game1.SwitchState("travelmenu", false);`
  … `District.Unload();` … autosave check) into `LocationTransfer.LeaveLocation(bool toTravelMenu)` and call it from Move
  with identical behaviour. Same for the non-chronicle ("ascendant") branch only if trivially shareable; otherwise leave it.
- Move the body of Game1's `"switchtotravelexposition"` arrival state into `LocationTransfer.Arrive(Location, District)`,
  called from that state with identical behaviour. Add an optional `PendingArrival` (Block, Structure, Room) that, when
  set, replaces the random outskirts block: architects are placed at that block (and entered into that structure/room using
  the same list bookkeeping as `Architect.Enter`), then cleared.
- `LocationTransfer.TransferParty(Location dest, District d, Block b, Structure s, Room r, string reason)`:
  `LeaveLocation(...)` → set `ActiveParty.MapCursorX/Z/District` to dest → `PendingArrival = (b,s,r)` →
  `SwitchState("switchtotravelexposition", true)` (skip the travel menu, but keep the autosave rule: if the autosave fires,
  `StateToSwitchToAfterSave = "switchtotravelexposition"`). The exposition text says the reason ("You step out of the
  fractal realm at …").
- Same-location moves (phase within the district, rewind) do NOT use this; they only re-home Block/Structure/Room lists.
- Fractal architects are skipped by the arrival loop (`if (!(architect.FractalCycles > 0))`) — keep that; they rematerialize
  via `RematerializeLocation` when its district `IsLoaded`.
- MP: transfers are triggered from commands that already go through turn actions, so every peer runs the same sequence.
  Check `MultiplayerGame.ResumeFromTransfer` / `TurnActions.HostScreen` don't assume travel only starts from the edge.

### S6 fractal states (`Fractal` static class in `Fractal.cs`)
- `public const int Permanent = 999999;` replace the literal in `CastSpell` "intercept"/"expel" (`Fractallize(999999...)`).
- `Fractal.State(Architect a)` → Present / Returning / Stranded / Dead (computed): Returning if `FractalCycles` finite
  (< Permanent) or `HeldByVoidOwnerId != 0` with that owner alive (P5), or `VeiledById != 0` with that veiler alive & present.
- `Architect.Fractallize(int cycles, bool keepInventory = false)`; same for `Object.Fractallize`. Hostile expel keeps
  dropping inventory; phase/veil/crossing pass `keepInventory: true`.
- Rematerialize (`Game1.UpdateNonPlayerWorld` fractal loops): if the target Room no longer exists in its Structure, fall
  back to the Block. Clear `VeiledById`.
- Loss rule: replace the "all party dead" game-over checks (grep in Game1 for the game-over / `"deadsave"` trigger, two
  places) with: lose when no party member is Present-and-alive **and** none is Returning. Reason text when fractal is the
  cause: "Your party is lost to the fractal realm."
- Fractalled player character UI: full-screen overlay "You are in the fractal realm" with soft violet DiamondFx motes, no
  world view. Single player: their turn is skipped. If every alive party member is fractal-returning, the overlay shows a
  **Wait** button that fast-forwards cycles (reuse the existing wait/fast-forward mechanism — grep `"wait"` turn kind) until
  someone rematerializes. MP: overlay per player; Timeline treats them as absent.

### Path of Ethereality
- LVL 2 Thinning: done by `PathAvoid` (P3).
- LVL 4 `phase` (cost 15): `Fractallize(50, keepInventory:true)` (5 s) with `PhaseReturnPending = true`. On rematerialize
  with that flag, the player gets a **Phase GUI** (new `PhaseScreen.cs`, modal, same look as other small UITheme panels):
  - Outside (Room == null): "Enter <structure>" for each structure on the current block and the 4 adjacent blocks
    (enter its entrance room); "Go to block <dir>" for each adjacent block; "Stay here".
  - Inside: "Leave through the exit" if the room has an exit to outside (grep how `Exit()` decides); "Go through the door to
    <room>" for each adjacent connected room; "Stay here".
  Applying a choice re-homes lists like Enter/Exit/Move (same district, no LocationTransfer). Escapes combat (clear
  `CombatCycles`/targets on you), captivity (`Captives` let go), locked doors (ignores locks). AI-controlled phasers pick at
  random. MP: the choice is sent as a turn action. FX: violet tear-in on leave, ripple-out on return.
- LVL 6 `veil ~` (cost 20) / `unveil ~` (cost 10): touched object (in your room / held) or willing party member, or a hostile
  under 1/3 energy (resist roll like expel — reuse its formula). `Fractallize(Fractal.Permanent, keepInventory:true)`,
  `VeiledById = you`. `unveil ~`: bring a veiled target back to **your current** room/block (same location: re-home lists;
  different location: they rematerialize there because their RematerializeLocation is set to your spot and your district is
  loaded). Reuse `Expel`/`Extract` SFX. Quests: treat veiled like captive "held" (grep Quest code for captive checks).
- LVL 8 `crossing` (cost 35, daily id "crossing"): opens a list of explored locations (`Location.Explored`). Party consent:
  MP uses the GroupTravel consent flow (`GroupTravel.ToggleRequest/Answer` pattern — add a "crossing" request kind);
  single player: immediate. Then every party member `Fractallize(100, keepInventory:true)` with a `CrossingDest`, and
  `LocationTransfer.TransferParty(dest, its first district, an outskirts block, null, null, "crossing")` runs once the 10 s
  pass (they rematerialize at the arrival block). Also: ethereal regions become passable on the world map for parties with
  a Ethereality-8 member (grep world-map passability, e.g. raft logic in `TravelStep`). FX: big — `EtherealRupture` SFX,
  screen-wide violet rift.

### Tests (`paths:`)
- Fractal.State for each case; loss rule (all stranded → loss; one returning → no loss); room-gone fallback; keepInventory;
  phase GUI options inside/outside; veil/unveil same location; TransferParty unloads old district and loads new one
  (`IsLoaded` flags), party lands on the requested block; crossing daily limit.

---

## P5 — Path of Void

### The void object
- An `Object` of type `"void"` (like `"spark"`: `Object.cs` type switch near `case "spark":` — weight 0, not a weapon,
  description "A hole in the world that holds what falls into it."). `VoidOwnerId` (Architect ID), `VoidExpiresCycle`
  (0 = permanent). Placed in the caster's `Room.Objects` or `Block.Objects`.
- Texture: give it its own icon. Find a free cell in `Content/playarea/items/itemgrid.png` (no `ItemIndex` entry uses it),
  paint a near-black disc with a violet rim there (Python+PIL script under `Tools/`, back up the PNG first), and add
  `ItemIndex["void"]`. In-world, also attach an inward-pulling DiamondFx emitter (opposite of sparks).
- **Never** lost as an item: add `"void"` to District.Unload's keep list (`if (o.Type == "shadow fountain" || ... ) continue;`)
  and check every other object pass in Unload/Load (rooms, stash-to-Prism, historical objects, `Delete()` sweeps);
  exclude from dissipation (`HandleThrownObjects`: `o.Type != "spark"`), pick up / loot / steal / trade / gather / Clone.
- `VoidStore` per owner on Architect: `List<Object> VoidItems`, `List<string> VoidCharges` ("spell:<name>" /
  "ability:<command id>"), `List<int> VoidHeldIds` (devoured architects). One store per owner; before LVL 8 it's reachable
  only at a void in your room.

### Abilities
- LVL 2 `open void` (cost 15): before LVL 8 max 1 void, lifetime 1800 cycles (3 min); opening a new one closes the old.
  On expiry: items spill onto the floor if loaded (else stay in the store). `put ~ in void` / `take ~ from void` (no cost).
  **Eating** (`VoidStore.TryEat(Architect target, string kind, string id, Architect source, Object item)` → bool):
  20% while the target owns a void in the same Room/Block (rnd). Hooks: thrown items (`HandleThrownObjects` when the
  thrown object would hit the void owner), spells (top of `CastSpell` per target — **all** spells incl. non-projectiles like
  flash flame), and path/combat abilities that hit a target (flamestrike, starstrike, starsmite, spectral bolt, thunderstrike,
  evoke strike — grep each command). Melee is never eaten. Eaten = no effect on that target, announce "The void swallows …",
  store it. FX: inward gulp.
- LVL 4 `eject ~` (cost 10): pick the oldest stored thing (or `eject <item/spell> at ~`). Item → thrown at the target via the
  normal throw path; damage scales with weight. Spell → `CastSpell(name, target)` as the owner with a `VoidEjecting` flag that
  skips spell-known / energy / cooldown checks. Ability → run the command with the owner as executor and the same flag.
  FX: reversed collapse burst.
- LVL 6 `devour ~` (cost 20): living target in your room under 1/3 energy; contest `you STR+END+d20` vs `their STR+END+d20`
  (rnd); on success `Fractallize(Fractal.Permanent, keepInventory:true)` with `HeldByVoidOwnerId`; added to `VoidHeldIds`.
  `disgorge ~` (cost 5): rematerialize at your room/block, then `OnGround = true` (prone) and `UnconsciousCycles = 200`.
- LVL 8 The Deep: voids permanent (`VoidExpiresCycle = 0`), up to 4, one shared store reachable at any of them.
  `enter void` (cost 15) at a void in your room → list of your other voids (location / district / block) → party consent
  (MP: GroupTravel consent flow, a "void" request kind; SP: immediate; the party members in the room go) → same district:
  re-home lists; otherwise `LocationTransfer.TransferParty(dest location, district, block, structure, room, "void")`.
  Arrival is the destination void's exact block/structure/room.
- HUD: `PathHud.VoidCount = a => count of a's voids`.

### Tests (`paths:`)
- void survives District.Unload + Load in place with its store; can't be picked up; eating rate ~20% over 500 seeded rolls and
  covers a non-projectile spell; eject re-casts; disgorge → prone + 200 unconscious; LVL 8 travel lands on the void's room
  with old district unloaded / new loaded.

---

## FX gaps carried into P4 (found in the FX audit after P2)
- Time LVL 2 Quickened: subtle teal time-shimmer trailing the architect while moving (Ambient).
- Storms LVL 6 Overcharge: when `StormCharge > 100`, the body crackle turns denser/whiter than the normal storm crackle.
- Soul LVL 8 phylactery: the bound object faintly pulses with a heartbeat (Ambient over scene objects, `PhylacteryOf`).

## P4 — S7 illusions, S8 Displacement, Path of Illusions, Soul LVL 6 `project`

### Illusion entities
- `Architect.IsIllusion`, `IllusionOwnerId`, `IllusionExpiresCycle`, `IllusionHasAI`, `HashSet<int> SeenThroughBy`.
- Rendering: wherever architects/clothes/held items are drawn (grep the invisibility checks around `look.Invisible &&
  look.PathOfShadowLevel >= 6` in Game1 draw code), multiply color alpha by ~0.55 when `IsIllusion`. Same for the rig path.
- No physical effect: in `CalculateAttackCore`, if the **target** is an illusion: the hit "lands" (illusions never react —
  skip the reaction prompt/roll), deals nothing, and the attacker is added to `SeenThroughBy` ("X's blow passes through —
  an illusion!"). Same for a spell/ability landing on it. If the **attacker** is an illusion: the swing lands and does nothing.
  Can't be grabbed, captured, looted, talked to or traded with; leaves no corpse. Never counts for party loss, quests, souls.
- AI: never targets an illusion it has seen through; `ConstructRaces` never target illusions. (Until P1 lands, hook the
  existing target scan in Architect's killtarget/opinion scan.)
- Dissolve: at `IllusionExpiresCycle`, or once every hostile in the room has seen through it → remove from lists + `Delete()`,
  prism-mote FX.

### Path of Illusions
- LVL 2 `mirror` (cost 12, lifetime 300 cycles): a copy of you made with the existing clone code (`ArchitectClone` in
  CastSpell, ~10876) → `IsIllusion`, `IllusionHasAI = false` (skip its `UpdateSelfActionsAndSuch` except expiry),
  `ArchitectILookLike = you.ArchitectILookLike` so hostiles' opinions of you apply to it. Max 1, **2 from LVL 4**.
- LVL 4 Shifting body: `PathAvoid` (P3).
- LVL 6 `phantasm` (cost 20, cooldown 450 cycles): spawn a random procgen beast of a WildRace near your size (grep how lairs /
  beasts are created and drawn by CreatureArt), `IsIllusion`, `IllusionHasAI = true`, lifetime 450 cycles. Hostiles to you in
  the room get opinion -200 of it; it gets Task `killtarget` at a random one. Same reveal rule.
- LVL 8 Displacement reaction: add to the reaction set (grep the reaction list: sustain/duck/jump/roll/disarm/redirect/parry/
  block, keys S D J R N C P B; key **I** if free, else pick one). Available if Illusions >= 8 and one of your illusions is in
  your room. Cost 10 energy; always avoids the strike; destroys one of your illusions; shares the reaction cooldown; cap 3
  per fight (reset when `CombatCycles == 0`). Animation: reuse roll frames with a pink tint; illusion bursts into motes.
- HUD: `PathHud.IllusionCount`.

### Soul LVL 6 `project` (cost 15, 200 cycles)
- Swap approach (reuses all movement + camera): leave a **body stand-in** at your spot (clone like mirror: `IsIllusion`,
  `IsSoulBody`, no AI, `ArchitectILookLike = you`). You become the soul: `IsProjecting = true`, `Invisible = true` (constructs
  too), drawn translucent cyan. While projecting you may only move/enter/leave/look (other commands refused with a message),
  locks and closed doors are ignored, and you can't leave the District. Snap back when the time runs out, when you choose
  `return`, or when the stand-in takes any landed hit: you return to the stand-in's block/structure/room, it's removed.

### Tests (`paths:`)
- weapon hit on mirror reveals to that attacker only; mirror cap 1 then 2 at LVL 4; illusions deal 0; construct ignores them;
  displacement consumes an illusion and is capped; projection snap-back on stand-in hit; illusions leave no corpse.

---

## P6 — S10 item levels + Path of Forge (no codex, no masterwork, no MP features — ruling)
- `Object.ItemLevel` (0 = unblessed), `Object.BlessedById`, `Object.TemperUntilCycle`.
- LVL 2 `temper ~` (cost 8): held weapon +5% damage for 600 cycles (damage calc in CalculateAttackCore). If a forge object is
  in the room (grep the forge/anvil object type used by crafting) also restore integrity to max — only if
  `Object.CanRestoreIntegrity` (P3). FX: ember sparks on the blade.
- LVL 4 Artisan's Blessing (passive): weapons you craft (grep crafting completion) get `ItemLevel = 1`, `BlessedById`. When a
  blessed weapon kills an Architect with `Level > ItemLevel`, `ItemLevel++` (**no cap**). Damage +1.5% per level. Tooltip /
  examine shows "Blessed, level N, made by X"; small glowing mark on the icon. FX on level-up: forge flare.
- LVL 6 `reforge` (no arguments; opens `ReforgeScreen.cs`): up to ~15 compact columns, one per item **you carry**
  (inventory + worn + held) that has imbuements; under each, its imbuements as small boxes (short name + power, tooltip =
  `Imbuement.GetDescription()`). Drag a box to another column to move it (cost 5 energy per move). Refuse a drop that would
  put the destination above **3** imbuements (items that already have more just can't receive). Esc/close button.
  Affects `ImbuementCap` bookkeeping exactly like equipping changes do (re-run whatever recomputes active imbuements).
- LVL 8 (ladder text "Expand Reforge to allow copying imbuements"): in the Reforge screen a **Copy** toggle — dragging copies
  instead of moving, costs **10 fragments** (grep the fragment currency, e.g. `RunFragmentCheck` / `Fragments`), same 3-cap.
  And a small ✕ on each box deletes that imbuement (confirm click).
- Tests: 3-cap on move and copy; fragments deducted; delete works; blessing levels up only on higher-level kills; temper at a
  forge blocked for a phylactery.

---

## P7 — Path of Lore
- Data: `LoreConstellations` (owned ids 1..24), `PendingLoreDraw` (offered ids). Names/effects: plan section 7 table.
- Draw: when Lore reaches 2/4/6/8 in `PathScreen.Channel`, draw 4 distinct ids from `GameWorld.rnd` among those **not owned**
  (skipped ones can come back). Pending survives closing; MP pick = turn action `"lorepick"` with the id.
- Star chart sub-view (selecting Lore in PathScreen replaces the ladder panel): 24 constellations, each 4–7 stars joined by
  lines, shapes generated from a **fixed seed** (not world rnd) so they're stable — irregular, almost-recognisable shapes
  nobody can name. Owned: lit gold; offered: pulsing; others: dim. Click an offered one to claim (2 per draw). Hover shows
  name + effect text.
- Effects (each a small check at an existing hook; group by hook):
  - MaxEnergy calc (`int max = (Endurance * 4) + 100;` block): Prism +5%, Day +5%, Night -2%.
  - Speed (`GetSpeed`): Quetzal ×1.05, Day ×0.99. Travel Mode / overworld speed: Quetzal ×2 (grep travel speed).
  - Damage dealt (CalculateAttackCore + spell damage): Wyrm +15% vs larger `Race.Size`, Resistant +5%/ally in room (cap 3),
    Calamity +10% when Energy < 50% MaxEnergy, Night +6% attack power.
  - Damage taken: Photonexus body-part integrity damage ×0.8; Guardian ×0.85 for effects/attack power from construct races
    and construct abilities.
  - Reactions (`CalculateSuccess`): Shade bonus in low light (night or `LightLevelOf5 <= 3`, the same test as the
    `"lowlight"` imbuement condition) ×1.15; Felae +5 percentage points to roll and duck.
  - Opinions: Shiba — where a hostile **first** forms its opinion of you from opposition tags (grep `OppositionTags` +
    SetOpinion when no prior opinion), 35% (rnd) set it to 0 instead.
  - Debtshiba — +3 Charisma, given once when picked (was half price; reworked 2026-11-29).
  - Bleeding: Serpent — each bleed tick's energy drain ×0.7 (duration unchanged).
  - Blindness: Nightfell — add `Architect.InflictBlind(int cycles, string cause)` and route every `BlindCycles =` inflict
    site through it; it halves for Nightfell. Ladder/UI text stays "Blindness on you lasts half as long".
  - Imbuements: Isofractal — `ImbuementCap` (`Creativity + 3`) +1. Reforge item cap unchanged.
  - Status: Cnidriarch — when a melee attacker lands a hit on you, 5% they get `UnconsciousCycles = 15`. Moari — leg/foot
    integrity threshold to stand halved. Cassartrae — arm/hand integrity threshold to keep holding a weapon halved.
  - Healing items (eat/apply code for salve/bandage/potions): Luminarch ×1.3.
  - Examine (`RunCommandInner` "examine"): Archaix shows all stats, level, path levels, energy/max, race, opinion of you.
  - Archancient: `PathCosts` ×0.75 (P0).
  - Shobe: +3 energy per second in the regen tick. Run CombatSim with and without it and report the impact.
  - Lair: proficiency XP ×1.5 (grep proficiency XP gain).
- Tests: draws deterministic, never offer owned, skipped can return; each effect at its hook (one assert each).

---

## P1 — Combat AI rework (plan section 2, A1–A7; **no enemy item-throwing** — that's part 2)
- Today's targeting: the opinion scan in Architect (grep `TargetArchitect =` in the killtarget/opinion scan of
  `UpdateSelfActionsAndSuch`) picks the last match and locks for 1000 cycles; `EnemyAI.TryAct` chooses actions.
- New `CombatBrain.cs`: `Score(self, target)` per A1 (hostility from opinion, threat = damage dealt to self/allies over last
  50 cycles — add a small per-architect ring buffer `RecentDamageFrom`, opportunity, same-room bonus, crowding via A2 slots,
  illusion suspicion via `SeenThroughBy`, role bias A3). Re-score every 10 cycles; switch only if new score > current × 1.3.
- A2 slots: 2 melee attackers per target (bosses/calamities ignore); no slot → ranged/abilities/another target/wait.
- A3 roles from profession/race/stats (table in plan); A4 situations; A5 morale (flee / surrender via
  `ArchitectsWhoISurrenderedTo` / fight on); constructs & undead no morale.
- A6 awareness: Void (switch after 2 eaten), Storms (avoid near-full charge), fractal targets dropped, frozen do nothing and
  re-score on thaw with the time-stopper's threat up.
- A7: all rnd from `GameWorld.rnd` in fixed order; `CombatSimEngine` mirrors A1–A5; run the balance sim before/after and
  write `Docs/combat-balance-4-ai-rework.txt`.
- Tests: hysteresis, slots, morale breakpoints, determinism (DeterminismTest stays green).
