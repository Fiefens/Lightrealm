# Code map

Where systems live. Method names, not line numbers — `grep -n "MethodName(" File.cs` to jump.
Big files (Game1, Architect, CommandProcessor, World): never read whole; grep, then read ±60 lines.

Folders: Core (Game1, Program, Entity, collections, commands, save), World, Society, Characters, Combat, Paths, UI, Art, Fx, Rig, Multiplayer (+Net), Ascendant, Quests, Drift, Realms, Tutorial, Localization, Diagnostics, Tests (all tests, stress runs, UIPreview harness).

Hot spots most systems funnel through:
- `Architect.UpdateSelfActionsAndSuch()` — per-architect tick: regen, bleeding, blindness, imbuement cap/conditions, Death revive.
- `Architect.CastSpell(Spell, Targets)` — every spell (`else if (Spell == "...")` chain).
- `CommandProcessor.RunCommandInner(...)` — every command (`else if (CommandID == "...")` chain).
- `Game1.Update(GameTime)` — giant `GameState == "..."` state machine.
- `Game1.UpdateNonPlayerWorld()` — off-screen/world tick.
- `Game1.CalculateAttackCore(...)` — attack resolution.

## Location leave / unload / arrive / load
Loading is per **District**, not Location (World/Location.cs has no load/unload logic).
| File | Symbol | Purpose |
|---|---|---|
| World/District.cs | `District.Load()` / `District.Unload()` | Bring a district live / tear it down; sets `IsLoaded` |
| Core/Game1.cs | `Game1.LastLoadedDistrict` | Currently loaded district handle |
| Characters/Architect.cs | `Architect.Move(direction)` | Walking off a district edge -> `LocationTransfer.LeaveLocation(Location, true)` |
| Core/Game1.cs | `Game1.TravelStep(DeltaX, DeltaZ)` | One step of the party cursor on the world/travel map |
| Core/Game1.cs | `Game1.Update` state `"switchtotravelexposition"` | Calls `LocationTransfer.Arrive()` |
| World/LocationTransfer.cs | `LeaveLocation(loc, toTravelMenu)` / `Arrive()` / `TransferParty(...)` | The shared leave/unload + arrive/load (edge walk and path transfers); `PendingArrival`, `Busy`, `HoldTurnLoop()` |
| World/LocationTransfer.cs | `Relocation.MoveWithin(a, b, s, r)` | Same-district move with Enter/Exit bookkeeping (phase, rewind) |
| Core/Game1.cs | `Game1.Update` state `"exposition"` | First load into world / arrive on an outskirts block, `District.Load()` |
| Core/Game1.cs | `Game1.Update` state `"deadsave"` | Unload `LastLoadedDistrict` on death-save |
| Core/Game1.cs | `Game1.LeaveToTitle()` | Leave game to title; clears tutorial/combat districts |
| Core/Game1.cs | `Game1.UpdateTravelButtons()` / `DrawTravelSections()` | Travel-map UI |
| Core/CommandProcessor.cs | `RunCommandInner` `"ascend"` | Ascend command unloads the party's district |
| Realms/RealmRuntime.cs | `RealmRuntime.OnEnterLocation(Location)` | Realm hooks on arrival |
| Multiplayer/GroupTravel.cs | `GroupTravel.AfterMove(actor, dir)` | MP: after a move, keep group-travel in sync |
| Multiplayer/TurnActions.cs | `TurnActions.InterceptMove()` / `InterceptEnter()` | MP: route moves/entering through turn actions |
| Multiplayer/MultiplayerGame.cs | `MultiplayerGame.ApplyBegin(chars)` | MP: initial district load for all players |
| Multiplayer/MultiplayerGame.cs | `MultiplayerGame.ResumeFromTransfer(extra)` | MP: reload district after host transfer |
| Multiplayer/MultiplayerGame.cs | `MultiplayerGame.UnloadDiag(seq)` | MP: unload diagnostics |
| Multiplayer/Multiplayer.cs | `Multiplayer.Leave()` | Leave the MP session (not a location) |

## Fractal
| File | Symbol | Purpose |
|---|---|---|
| World/Fractal.cs | `Fractal.Permanent`, `State(a)`, `PartyLost()`, `Rematerialize(a/o)`, overlay `Update/Draw` | S6 states, loss rule, room-gone fallback |
| Paths/PathEthereality.cs / Paths/PhaseScreen.cs | `Phase/Veil/Unveil/Crossing`, `PhaseScreen`, `CrossingScreen` | Path of Ethereality + its GUIs |
| Characters/Architect.cs / Characters/Object.cs | `FractalCycles` | Cycles left out of the world (0 = present; `Fractal.Permanent` never counts down) |
| Characters/Architect.cs / Characters/Object.cs | `RematerializeLocation` | (Location, District, Block, Structure, Room) to return to |
| Characters/Architect.cs | `Architect.Fractallize(Cycles)` | Pull an architect out; set cycles + return spot |
| Characters/Object.cs | `Object.Fractallize(Cycles, Executor)` | Same for objects |
| Core/Game1.cs | `Game1.UpdateNonPlayerWorld()` | Ticks `GameWorld.FractalObjects/FractalArchitects`; rematerializes when target district `IsLoaded` |
| Characters/Architect.cs | `CastSpell` `"intercept"` / `"expel"` | `Fractallize(999999)` — the de-facto **permanent** fractal (no `Fractal.Permanent` symbol exists) |
| Characters/Architect.cs | `CastSpell` `"extract"` | Bring target back: resets `FractalCycles`, sets `RematerializeLocation` |
| Characters/Architect.cs | `Architect.TemporarilyIncapacitated()` | Treats fractal as incapacitated |
| World/World.cs | `World.RelinkLostResidents()` | Skips fractaled architects |
| Characters/MultiObject.cs | `MultiObject(creator, objects)` ctor | Resets fractal state on combine |
| Fx/DiamondFxCatalog.cs | `FractalRift(...)` | Fractal FX |

## Death LVL 8 revive (Characters/Architect.cs)
| Symbol | Purpose |
|---|---|
| `UpdateSelfActionsAndSuch()` | `PathOfDeathLevel >= 8`: revitalize if `RevitalizedDates` empty or last >= one week (6,048,000 cycles; day = 864,000) |
| `RevitalizedDates` | Cycle stamps of past revitalizations |
| `RaiseFromTheDead(executor, name, pathOfDeathLevel, ...)` | Raising others; resets Bleeding/Energy |
| Fx: `DiamondFx.Passive("revitalize", a)` / catalog `Revive(...)` | Visuals |

## Spark
| File | Symbol | Purpose |
|---|---|---|
| Core/CommandProcessor.cs | `RunCommandInner` `"conjure_spark"` | Creates `new Object(null, "spark", {GameWorld.Energy}, Executor)` |
| Characters/Object.cs | `Object(name, type, materials, creator)` ctor | Object creation used for sparks |
| Core/Game1.cs | `Game1.ItemIndex` (`Dictionary<string, Point>`) | Item type -> sprite cell in item sheet; filled in `LoadContent()` |
| Core/ConsoleCommands.cs | `KnownItemType(type)` | Valid item types (checks `ItemIndex`) |
| Fx/DiamondFxEffects.cs | `TestBody(name, me, others)` | FX test that spawns a spark |
| World/World.cs | `GameWorld.Energy` material | Spark material (type `"metaphysic"`) |

## Metaphysic dissipation
| File | Symbol | Purpose |
|---|---|---|
| Characters/Object.cs | `Object.Dissipating` | Flag |
| Core/Game1.cs | `Game1.HandleThrownObjects(objects, architects, b, r)` | Sets `Dissipating`; removes metaphysic/dissipating objects (sparks exempt) |
| Core/Game1.cs | `Game1.Clone(baseObject)` | Copies `Dissipating` |
| Characters/MultiObject.cs | `MultiObject` ctor | Dissipating on combined objects |
| Core/CommandProcessor.cs | `RunCommandInner` (object snapshot near `FractalCycles =`) | Carries Dissipating |
| World/World.cs | Spectre/Energy/Flame/Void materials | The `"metaphysic"` materials |

## DiamondFx catalog (Fx/DiamondFxCatalog.cs)
| Symbol | Purpose |
|---|---|
| `OnAnimate(a, id)` | Entry from animation ids |
| `MoreSpells(spell, caster, list)` | Spell -> effect dispatch |
| `Passive(kind, a, other)` | Passive triggers (revitalize, etc.) |
| `Imbuement(a)` / `LevelUp(a)` | Imbuement / level-up FX |
| `Ambient(sceneObjects)` | Ambient per-scene FX (sparks, fractal shimmer) |
| `FractalRift`, `Revive`, `Narrow` | Individual effect bodies |
See Docs/diamond-particles-plan.md.

## Party travel consent (MP)
| File | Symbol | Purpose |
|---|---|---|
| Multiplayer/GroupTravel.cs | `GroupTravel.ToggleRequest()` / `Answer(yes)` | Ask / answer to travel together |
| Multiplayer/GroupTravel.cs | `HostHandle(m, from)` / `ClientHandle(m)` | Net handlers; `Start()` when all yes, `End(why)` |
| Multiplayer/GroupTravel.cs | `AllTogether()` | Whether party is co-located |
| Multiplayer/GroupTravel.cs | `Apply(NetAction)` / `BeforeAction` / `AfterMove` | Apply leader moves to the group |
| Multiplayer/GroupTravel.cs | `UpdatePrompt` / `DrawPrompt` / `Receive` / `Draw` | Consent prompt UI, map pings |
| Multiplayer/TurnActions.cs | `ApplyGroupTravel`, `GroupTravelHost/Client` | Wiring into turn actions (`"grouptravel"`) |

## Imbuement active limit
| File | Symbol | Purpose |
|---|---|---|
| Characters/Architect.cs | `UpdateSelfActionsAndSuch()` | `ImbuementCap = Creativity + 3`; deactivates over-cap, auto-turns-on under cap (`Game1.AutoTurnOn`) |
| Characters/Imbuement.cs | `Imbuement.IsActive`, `EffectivePower(i)`, `GetDescription()` | Imbuement model |
| Characters/Object.cs | `Object.ApplyImbuements(Extra)` | Apply an item's imbuements |
| Characters/Architect.cs | `RememberImbuedItems()` | Track imbued items carried |

## Examine
| File | Symbol | Purpose |
|---|---|---|
| Core/CommandProcessor.cs | `RunCommandInner` `"examine"` | Examine command |
| Core/Game1.cs | `Initialize()` | Registers examine phrases in `RecognizedCommands` |
| Core/Game1.cs | `AbilitiesFor(architect)` | Examine on action list |

## Energy cost / regen
| File | Symbol | Purpose |
|---|---|---|
| Characters/Architect.cs | `Energy`, `MaxEnergy`, `ExtraEnergyRegen`, `PassiveRegen` | State |
| Characters/Architect.cs | `UpdateSelfActionsAndSuch()` | Resets regen mods at top; regen every 10 cycles (`Energy + PassiveRegen`); transience drain |
| Characters/Architect.cs | `CastSpell(...)` | Spell cost (`EnergyDec`) |
| Core/Game1.cs | `CalculateAttackCore(...)` | Attack energy cost |
| Characters/Architect.cs | `Bash()` | Bash cost |
| Core/Game1.cs | `HandleThrownObjects(...)` | Throw cost |

## Bleeding
| File | Symbol | Purpose |
|---|---|---|
| Characters/Architect.cs | `UpdateSelfActionsAndSuch()` | +Bleeding on missing vital parts; `Bleeding > 0` tick (decay via `EnemyScaling.Of`) |
| Characters/Architect.cs | `Shock(shocker)` / `CastSpell` / `RaiseFromTheDead` / `Move` | Other setters/clears |
| Society/Captives.cs | `Stabilize(t)` | Stops bleeding on captive |
| Combat/CombatSimEngine.cs | `Tick(fight, me)` | Sim bleeding |

## Blindness cycles
| File | Symbol | Purpose |
|---|---|---|
| Characters/Architect.cs | `UpdateSelfActionsAndSuch()` | `BlindCycles = 500` when all eyes low integrity; decrements `BlindCycles--` |
| Characters/Architect.cs | `CastSpell` / `Shock` / `AddFire` / `RunFragmentCheck` | Other blind sources |
| Characters/Architect.cs | `BlindMessage()` / `BlindCause` | Text |
| Characters/Architect.cs | `CalculateSuccess...()` | Blind halves reaction success |
| Core/Game1.cs | `CalculateAttackCore`, `RestoreBlindAnnouncements()`, `DrawBlindMarker` | Combat/UI |
| UI/LogSight.cs | `BlindPass(lines, from)` | Hide log lines while blind |

## Reaction chance / low-light trigger
| File | Symbol | Purpose |
|---|---|---|
| Characters/Architect.cs | `CalculateSuccess(...)` (sustain/parry/block/duck/jump/roll/disarm/redirect) | Reaction chances; blindness x0.5, `ExtraWeaponReactionChancePercentage`, `ReactionBoostCycles` |
| Characters/Architect.cs | `UpdateSelfActionsAndSuch()` | Imbuement condition `"lowlight"`: `Room.Structure.LightLevelOf5 <= 3` |
| Characters/Imbuement.cs | `GetConditionDescription()` | `"lowlight"` text |
| Characters/Object.cs | `ApplyImbuements(Extra)` | Lists `"lowlight"` condition |

## AI relationship formation
| File | Symbol | Purpose |
|---|---|---|
| Society/Relations.cs | `Relations.Yearly()` | Per-location yearly pass forming `Mentors`, `Rivals`, `Debts`, `Rivalries` (logs HistoricalEvents) |
| Characters/Architect.cs | `SetOpinion` / `ChangeOpinion` / `GetOpinion` / `RemoveOpinion` | Per-architect opinions |
| Characters/Architect.cs | `Kin(x, y)` | Kinship check (also theft witness opinion) |
| Core/Game1.cs | `MessageWorldEdit(...)` | Opinion changes from dialogue |
| World/World.cs | `ProgressDays(...)` | Master/relation assignment (calamity recruiting) |
| Society/LairSuccession.cs | `Install(w, lair, a, date)` | Lair heir relation |

## Localization
| File | Symbol | Purpose |
|---|---|---|
| Localization/Loc.cs | `Loc.T/S/Label/LabelS/Cat`, `Loc.En/EnLabel`, `Load/Reload/Scan`, `LocString` | Runtime: language files, fallback to English, rendering. `Loc.En(id, args)` = English text for data the game builds (history, names, keys), read from English.xlsx |
| Localization/LocXlsx.cs / Localization/LocTemplate.cs | `LocXlsx.Read/Write`, `LocTemplate.Parse` | xlsx reader/writer; `{name}`/plural/select syntax (shared with the tool) |
| Localization/LocLabels.g.cs | `LocLabels.Map` | Generated: the few button labels that are also internal keys (code literal -> ID) |
| Localization/LocShow.cs / Localization/LocSource.g.cs | `Loc.Show`, `LocSource.Map` | Every DrawString/MeasureString passes through Show, which swaps English pieces (from `Loc.En`, plus the words in LocSource) for the current language. LocSource only holds words the code also uses as keys (item/material names, case labels, data-file words) |
| UI/LanguageScreen.cs | `LanguageScreen`, `MakeGlobe` | Globe button + "languageselect" state |
| Core/TextStorage.cs / Core/Message.cs | `Text`, `Display`, `*Shown` | Log lines/messages: English `Data` for logic, translated for display |
| UI/Button.cs | `LocId`, `LabelFn`, `HintId`, `Icon`, `DisplayText` | Localized labels; `Text` stays the code key |
| Tools/LocTool | `extract`, `new`, `sync`, `check`, `pseudo` | Extraction codemod (Roslyn) and file tool; Docs/TRANSLATING.md |
| Tests/UnitTestsLoc.cs | `LocTests()` | Loc unit tests |

## History simulation (world gen / off-screen years)
| File | Symbol | Purpose |
|---|---|---|
| World/World.cs | `ProgressDays(Days, ...)` | Monthly/daily history step: calamity, civs, rescues ("free your friends"), corpses to tombs, per-person actions (`EntityTuples` loop), groups, libraries |
| World/WorldActionInitiator.cs | `InitiateAction(world, action, initiator, related, ...)` / `CanStillAct` | Every history deed (theft, kidnap, free, marriage, childbirth...); `CanStillAct` blocks the dead/captive and dead targets, rescue cooldown |
| World/WorldSubgroupManager.cs | `ManageLegends`, `ManageFactions` | Legends' travels; faction plans (`Quests/Plan.cs` `Foiled()`) |
| Core/Entity.cs | `PissOffEntityOrPlace` | "X declared Y an enemy. ... followed suit." |
| Society/War.cs / Society/Division.cs | `Declare` (`NameFor`, `Muster`), `Recruit` (reinforce / `StandDown`), `Battle`, `Bury`, `CheckEnd` (weary peace), `CanDeclare` (rest + peace years), `Division.Fight` / `WinnerLosses` | Wars, battles, the fallen |
| World/World.cs | `SummonNewDivision(l)` | Squad size 6-16 (named ~35%), levy fallback with no named |
| Society/FactionGarrison.cs | `Ensure`, `Recruits` (`Able`) | Fort garrisons; never re-posts someone already a fort's |
| World/Rebuild.cs | `Rebuild.Yearly`, `Restore(s)` | Living towns rebuild burned buildings; burned library's students leave |
| Society/Relations.cs / World/Homes.cs | `Relations.Yearly`, `Homes.Assign` | Mentors, rivals, debts; house owners and heirs |
| Core/Event.cs | `Event.Stamp()`, `Cycle` | "(month/year)" prefix every history line uses; cycle it was recorded |
| Tests/HistoryAudit.cs | `LIGHTREALM_UITEST=historyaudit` | Report of history problems for a generated world |

## Boats (party vessel, pirates)
| File | Symbol | Purpose |
|---|---|---|
| World/Pirates.cs | `Vessel` (`X/Z` travel tile, `BlockId` district block), `Aboard(p)` (travel), `OnBoat(a)` (district: outdoors on `VesselBlock`) | The party's boat |
| World/Pirates.cs | `PlaceOnArrival(d, arrival)` / `OnLeave(l)` | Placed on arrival at its tile (water arrival = aboard, else moored nearest water); forgotten on leave |
| World/Pirates.cs | `AfterBlockMove(a, from)` (from `Architect.Move`), `Disembark`, `Board`, `CanDisembark/CanBoard` | Sails only over water, crew aboard come along; land/structure steps off, at sea Disembark goes over the side |
| World/Pirates.cs | `ShipFight(a, t)` (from Architect melee decision) | AI across water fires the cannon instead of closing in |
| World/Pirates.cs | `DrawTravelBoat` (Game1 travel map, after phase 2), `DrawBoats` / `AdjustRect` / `Art` (scene: pre-scaled bow sprite, crew on deck spots, face-off layout with pirates) | Drawing; district minimap marks `DistrictRects["ship"]` |
| World/Pirates.cs | `Captain`, `Crew`, `SteerRefused` (Architect.Move), `ForcedDistance` (Architect distance methods), `Gate` (CommandProcessor) | Aboard: only the captain sails; 0 to boat-mates, 4 to other boats/water; land actions refused |
| World/Pirates.cs | `HullTakes` (hull line), `Repair` (`repair_vessel`, 200 cycles), `Debtshibas` / `IsCoveDebtshiba` / `DrawHat` | Cove cave keeps a debt book (`Structure.KeepsBook`): ship bought on debt, paid by dropping fragments |
| World/Pirates.cs | `Fire(by, target, say, aimed)`, `CanFireAt`, `DamageHull`, `CannonHullDamage` (15/120), `UnaimedHitChance`; `Unit.VesselDamage` | Cannons hit ships' hulls (pirates' too: sunk at HullMax); unaimed shots are chance |
| Combat/CannonGame.cs | `Begin` (CommandProcessor, before multiplayer), `Update`/`Draw` (Game1), `HitTag`/`MissTag` | Your own "fire cannon" is aimed in a timing game; the result rides on the typed text |
| Fx/DiamondFxEffects.cs | `CannonShot(from, to, hit, ours)` | Muzzle blast, arc, hull explosion or splash; test with `LIGHTREALM_UITEST=fight LIGHTREALM_FX=cannonhit,<frames>` |
| Core/Game1.cs | `ApproachTravelEvent()`, `TravelStep` (swim x10 with no vessel/raft at sea) | Travel encounter approach (also at sea) |
| Tests/UnitTestsBoats.cs | `LIGHTREALM_UT_ONLY=boats` | Real-path boat tests (arrive/unload, moves, structures, commands, hull break, pirates, frames) |
| Tests/BoatPlaytest.cs | `LIGHTREALM_UITEST=boatplay` (+ `LIGHTREALM_DET_SEED`, `LIGHTREALM_AGE`, `LIGHTREALM_UITEST_LOG`) | Real game loop: cove, Buy Vessel button, sail, every sea encounter kind, sinkings, hull break, swim |
| Core/Game1.cs | `BuyVesselButton` (with Trade Menu / Craft / Ask Directions) | Shown where a Ship Catalog is; runs `buy_vessel` -> `Pirates.Buy` |

## Ordering and determinism
| File | Symbol | Purpose |
|---|---|---|
| Core/EntityCollections.cs | `OrderBy` / `OrderByDescending` / `ThenBy` / `ThenByDescending` / `Sort` | All stable; `ThenBy` refines the preceding `OrderBy` (`_ordering`) |
| Core/Game1.cs | `Game1.r` (= world dice), `FxRandom` (visual only) | `Game1.r` is the saved world generator, safe for game logic |

## Quests: givers, leads, guards (round 4)
| File | Symbol | Purpose |
|---|---|---|
| Quests/QuestRuntime.cs | `HookPost(q, h)` / `QuestPlan.HookBlockId` | A waiting giver's fixed outdoor block (never a well); Architect's task update keeps them there (`questwait`) |
| Quests/QuestRuntime.cs | `Say` | Speaker must be alive and in the district; first time introduces themselves (known by name); else "A new lead" / "Among X's belongings" |
| Quests/QuestRuntime.cs | `OfferHere` | One-time pink-marker hint (`Party.QuestMarkerHintSaid`) |
| Quests/BuiltInObstacles.cs | `KnowingGuards.MaxFor(level)` | Guard cap by party level; one guard speaks |
| Quests/MoreSeeds.cs | `Relic` (cultist), `Claim` guards; no Shade seed | Seeds |
| World/Structure.cs | `Called()` | "the forge Ironhall" in directions |
| Characters/SpeechBubbles.cs | `TurnedHostile(speaker, target, reason)` | First-sight hostility shout |
| World/Fire.cs | `Flees` | NPCs leave a burning room |

## Combat, items, structures (planning doc round 5)

| File | Symbol | What |
|---|---|---|
| Characters/Architect.cs | `NoteBlowBy` / `LastBlowById`, death essence block | Energy flux: only the last hitter heals `EssenceHeal` (45); Fx "essence" (DiamondFxCatalog `EssenceFx`, colour by the dead's race) |
| Characters/Architect.cs | `Enter`/`Move` -> `EvenFootingOnArrival` | Hostiles in the room you arrive at wait at least as long as you |
| Characters/Architect.cs / Core/Game1.cs | `StrikeXP`, `LastStrikeXp*`; Characters/Object.cs finale block | Finale: +15% power, a lethal hit gives 12x the strike's proficiency XP |
| Society/Surrender.cs | `YielderStrikes` | A yielder who hits the victor breaks terms; the one struck attacks |
| Core/CommandProcessor.cs | dash skill branch; `ItemPickupPopup` | Dash closes distance + destabilize; pickup popup shared with chest takes (`Game1.StowTakenItem`) |
| Core/Game1.cs | `RestWatchdog` | Rest gives up after 300 cycles or 10 real s without gain |
| Core/Game1.cs | sweep (`Party.SweepScouted`) | Sweep scouts every room before looting; pedestals looted; loot breaks surrender terms |
| Core/Game1.cs | `CraftMaterialTypes` | Crafted materials stay unnamed |
| Paths/PathForge.cs / UI/ReforgeScreen.cs | `EnsureStore`, `StoreCap` | Imbuement store (5, inert); Object type "imbuement store" |
| Characters/Imbuement.cs | `RegenScale`, strike rolls | Conditional strike imbuements buffed |
| UI/PersuadeScreen.cs / Society/Persuasion.cs | grace 0.35 s, `Needed` | Opening click no longer fails bar 1; easier windows |
| Quests/QuestRuntime.cs | `InActiveQuest(Structure)` | Quest houses named in the block structure list (Game1 `questHouses`) |
| World/District.cs | Unload ground-item stash | Goes to a standing structure (liquified ones skipped) |
| World/WorldWedges.cs | `MonumentLo..RingsEnd`, `TowerLo`, `RingCandidates` | Tight calamity rings (1-1.75 / 1.75-2.5 / 2.75-3.5 units), lairs spread round each ring |

## UI, UX, companion (planning doc round 6)

| File | Symbol | What |
|---|---|---|
| Core/Game1.cs | `UpdateDebtButtons` | Pay Debts / Receive Payment in Fragments share one spot; at most one shows (receive only when owed > 9) |
| UI/SceneFade.cs | `LevelFlash.Draw` | Unspent level: flashes the menu button, then Paths; fast, slowing over 12 s |
| Characters/Architect.cs / Core/Game1.cs | `RememberPrompt`, Up/Down in the prompt | Up history: every line (typed waits too), newest last, cap 100 |
| Core/Game1.cs | `PlaceSubjects`, `CommandIdForPhrase` | Subject -> "~" swap; exact command phrases ("open void") stay literal; a phrase keeping one word wins |
| Combat/Threat.cs | `WouldFight` | Travel-map "beyond you" counts only residents who would fight the party (tags/opinion) |
| Characters/CompanionDirector.cs | `first.heal` (after first fight, pulses orb), `first.heavy` (`HeavyPct` >= `HeavyFrom`) | New companion firsts; rest rule waits 6 s |
| Tests/UnitTestsUiRound.cs | `LIGHTREALM_UT_ONLY=uiround` | Tests for the above |

## Visuals (planning doc round 7)

| File | Where | What |
|---|---|---|
| UI/ActionBar.cs | `TorsoIcon` | Body slam button: rig torso made solid, gaps filled, dark border, whole-number scale at 42 px (no blur) |
| Rig/RigRenderer.cs | `dualGuard`, `OffGrip`, `bFront` override | Two one-handed blades: paired guard at idle/ready/walk; in actions the off blade follows its forearm and stays behind the body |
| Rig/RigParts.cs | `Item`, `Dress` regex | Skirt / kilt carried whole by the hips (no split hem); capes were already whole. Robe = original two-leg art (restored 12-09) |
| Characters/Architect.cs | `MatchPairDyes`, `WornPairOf`, knight kit | Pairs of one material share a dye; knight gauntlets/boots rolled as pairs |
| Core/Game1.cs | `CharEditApply` | Dyeing one of a pair dyes both |
| World/ExtraPlaces.cs | `DressInVines`, `IsDruid`, `OnDistrictLoad` | Every druid NPC wears only the vines (old clothes packed); players untouched |
| Core/Game1.cs | `ClothingTint`, `RigLookFor`, static clothing draw | Vine outfit -> cells "vine outfit male/female", always lime green |
| Tools/art/paint_vines.py, paint_robe.py | sheet cells (7,11) (8,11); robe (4,10) (5,10) | Art scripts (robe one NOT applied: user wants the original robe) |
| Content/gui/actionicons.png | cell 1 | Fist icon without finger lines |
| Tests/UnitTestsVisuals.cs | `LIGHTREALM_UT_ONLY=visuals` | Tests for the above; `LIGHTREALM_RIGDUMP` also dumps dual/robed/skirted/kilted/vines |

## Drift (default mode; Docs/drift-plan.md)

| File | Symbol | What |
|---|---|---|
| Drift/FactionLife.cs | `Tend` (monthly, from ManageFactions) | Succession, dissolve, agenda/rival, loose-faction house (`Settle`), recruiting (`RecruitNear`), bastion rebuild |
| Drift/FactionLife.cs | `Core` / `CoreStructure` / `FoilNow` | Faction home location/building (no room-count check: rooms exist only after load); plan foiled + logged |
| Quests/Plan.cs | `Foiled()` / `Sabotage` / `DevisedById` | Foil reasons: sabotage, surrender, dead head, dead/held target, ashes |
| Drift/DriftSetup.cs | `Prepare` / `Begin` / `Synopsis` / `PlaceAtStart` | Faction + role pick, recruit body, intro text, room 1 + gear purge |
| Drift/DriftJobs.cs | `MakeBoard` / `Build` | 2-4 job kinds within `DriftState.Radius`; gentle early obstacles; job -> Quest with finale "drift" |
| Drift/DriftDirector.cs | `Talked` / `Accept` / `JobDone` / `Insulted` / `Tick` | Giver talk hook (QuestRuntime.Interacted), job lifecycle, I'm sorry? attack |
| Drift/DriftScreen.cs | `Update` / `Draw` / `Choices` / role screen | Board + three-level dialog overlay; "driftrole" state |
| Characters/Architect.cs | intruders check | `DriftDirector.Comrades` exempts the recruit from faction-home intruder hostility |
| World/District.cs | faction-house placement | Loose-faction members load idle in their house's rooms |
| Multiplayer/MultiplayerGame.cs | `ApplyDriftPrep` / `DriftRolePicked` / `TryBeginDrift` / `ApplyDriftBegin` | MP Drift start: shared faction+roles, picks via host ("driftrole" msg), one recruit per player (`DriftSetup.BeginParty`) |
| Drift/DriftDirector.cs | `Do` / `ApplyNet` / `Key` | Job-screen choices (pick/more/take/sorry) as the shared "drift" action in MP; the screen opens only for the talker's player |
| World/WorldActionInitiator.cs / Ascendant/AscendantOps.cs | "recruitment", `ElevateCommoner` | Player squads: any free person in town (random), else an ordinary townsperson is elevated |

## Text effects, names, Drift round 2 (2026-12-05)

| File | Symbol | What |
|---|---|---|
| UI/RichText.cs | `RichText.Draw/Parse/Strip/HasMarkup` | Inline tags in any text: [wave] [shake] [wobble] [bounce] [pulse] [rainbow] [flicker], colours [gold] [red] [blue] [violet] [ally]... or [#rrggbb]; close [/] or [/name]. Draw wraps words; Strip for logs. `RichText.DrawLine` = one unwrapped line (plain DrawString when no tags). Used by: Game1 "exposition" draw (`ExpositionParagraphs` = Drift opening as wrapped paragraphs, else per-line), travel-map Exposition lines, `DrawCenteredText`. Markup lives in English.xlsx rows (structure entry, arrival, bio, disturbance, tips, death/collapse). Preview: `LIGHTREALM_UITEST=richtext` |
| World/Naming.cs | `Naming.Unique(w, Kind, e, rand)`, `Compose`, `Root` | Non-people names (Place, District, Building, Faction, Plan, Squad, Realm, Item, Port, Thing): sayable root + familiar shape; `Rude` blocklist. Replaced GenerateUniqueName at those call sites (people unchanged) |
| Core/Game1.cs | `ModeCard`, `Button.CustomDraw` | Game mode screen as three cards (ScreenKit.Card) |
| Realms/CharacterCreator.cs | `ChoosableClothing`, `Validate` | No armor in the creator (helmet, chestplate, gauntlets); boots allowed |
| Drift/DriftScreen.cs | `DrawRoles` | Role stats: +top three green, middle gray, -bottom three red |
| Drift/DriftSetup.cs | `Synopsis`, `StarterGear`, `PlaceAtStart` | Short tagged opening; start room's own loot cleared, a few weapons/armor/healing placed; members known by name |
| Drift/DriftDirector.cs | `AskForWork` ("ask_for_work"), `WorkGiverHere`, `Talked` | Only ask_for_work opens the board (Game1 `AskForWorkButton`); other talk is normal. `Tick` sends a wandered giver home |
| Drift/DriftJobs.cs | message job | Twist: a rival member or thug near the town must be subdued first (dropped at Build if gone) |
| Quests/QuestRuntime.cs | `WordSource` | "X brings word: Y has left, heading for Z" names who told you |
| Core/Game1.cs | `MarkDirections`, `DirectionsMarkBlockId` | "Yes, they're in ... to the north" pulses that block on the district minimap (45 s) |
| Tests/UIPreview.cs | `LIGHTREALM_UITEST=driftshot` (+ `LIGHTREALM_UISHOT`, `LIGHTREALM_SHOTDIR`) | Screenshots: mode cards, role cards, Drift opening |

## Playtest fixes (2026-12-05, later)

| File | Symbol | What |
|---|---|---|
| Core/Game1.cs | `ModePicked` (gamedata "ModePicked:1") | Mode screen marks Drift "Start here" until a mode has been picked once |
| Core/Game1.cs | `SwallowInputForModal` / `HoldModalSwallow` | Persuasion and the Drift job dialog are modal: no mouse reaches anything behind |
| Drift/DriftJobs.cs | `Grievance(raw, off)` | History's grievance tails ("caused a war... your life") said as a sentence by the wronged person |
| Core/EntityCollections.cs | `Where`, `ToList`, `Exists`, `Distinct`, `Except` | Skip dangling ids like enumeration (deleted structures stay in `Location.AllStructures` until their district loads) |
| Tools/LocTool | `remove ID... (ID* = prefix)` | Drop English rows |

Guide/Notes screen (NotesScreen.cs) removed: its tips are gone (CompanionMessage drops ids not in `KeptTips`).

## Tutorial (2026-12-12: open camp, six goals in any order)

| File | Symbol | What |
|---|---|---|
| Tutorial/Tutorial.cs | `Goals` (arm, trade, path, spell, shiba, bandit), `Meet` | Each goal works out its line and pulse (`Beat`) from the world's state; focus = where you stand, else the clicked row, else the next |
| Tutorial/Tutorial.cs | `Lesson`, `Advance`, `FightBeat`, `Floor` | The fight: react, strike, reposition, aim, retract, finish; the bandit can't drop past each floor, falters at 35% in the last; a lesson ignored for 5 strikes is skipped |
| Tutorial/Tutorial.cs | `Protect`, `Struck`, `Reacted`, `Cast`, `Acted`, `Talked` | Damage rules (x0.35, x0.6 on an open part, floor 30%) and hooks from Object/Game1/Architect/CommandProcessor/DriftDirector |
| Tutorial/Tutorial.cs | `InfoNow`, `DrawList`, `TryLeave` | Queued "what you learned" lines; the goal list (click a row to be guided there); leaving early asks once |
| Tutorial/Tutorial.cs | `StepLog` | Documents/.LightrealmData/tutorial_log.txt per-line time/hints/clicks |
| Tutorial/TutorialWorld.cs | `Build`, `OneRoom`, `Clear`, `Leftovers` | The camp: storehouse, stall, reading room, cave (shiba), shrine (bandit); removed from the world at the end |
| Tests/TutorialRun.cs | `LIGHTREALM_UITEST=tutorialrun` (+ `LIGHTREALM_UISHOT`, `LIGHTREALM_SHOTDIR`) | Real-loop run from the Tutorial button to the role cards, a screenshot per line |
| Tests/UnitTestsTutorial.cs | `LIGHTREALM_UT_ONLY=tutorial` | Six goals in three orders, opening, early leave, every lesson, energy floor |
| UI/CompanionPanel.cs | `Draw`, `DrawPulse` | Shared companion popup/pulse drawing (Companion + Tutorial) |
| Core/Game1.cs | `TutorialButton`, intro card (`tutorial.intro.*`) | Main menu replay; first-Play intro card |

## Onboarding round (2026-12-12)

| File | Symbol | What |
|---|---|---|
| Combat/Escape.cs | `Odds`, `Against`, `EaseOf`, `Line` | Getting away: the one enemy best placed to stop you decides it (level, agility, size, speed); Trivial = always |
| Combat/EnemyPaths.cs | `Free` (off switch), `For`, `Give`, `Omens` | Enemies on paths past their own level (cap 6, 8 from level 9); settled by ID so a place can hint at it before entry |
| Combat/EnemyAI.cs | `TryPath`, `TryNewPath`, `TryReality`, `Warp` | What each path does in a fight |
| Combat/Threat.cs | `FightPower`, `Warning`, `WarningLine`, `ArrivalLines` | Nothing / risky / likely death, against the party; never blocks |
| World/Tomes.cs | `Shelve`, `Carry`, `Make` | Spell tomes on bookcases and on casters |
| Characters/Companion.cs | `ReadTime`, `Critical`, `Waiting` | Lines stay 27 s+, queue ("Next (n)"); critical ones go first |
| Characters/CompanionDirector.cs | `fight.exposed`, `fight.forgot`, `Acted`, `Hit`, `KnowsStance` | Repositioning taught until done twice while something was open |
| Tests/UnitTestsEnemies.cs | `LIGHTREALM_UT_ONLY=enemies` / `tomes` | Tests for the above |

## Combat feedback (2026-12-05, Docs/combat-feedback-plan.md)

| File | Symbol | What |
|---|---|---|
| Combat/Threat.cs | `Power`, `GroupPower`, `TierOf`, `Survey`/`Hearsay`, `Note`/`Known`/`KnownTier(Cached)`, `Ominous`, `ConfirmEnter` (always true: never block), `VersusOne` | Old-style threat: only level 5+ places get a red "threat.ominous" line (travel panel, Drift cards); one-time "threat.first_warning" on first sanctum/spire/fortress/bastion below party level 3 (ArrivalLine); turn-order names no longer tier-coloured |
| Combat/FightLog.cs | `FightLog.Tick/Command/Spell/Drank/Hit/OnFaltered/PassedOut/OnDied/Entered` | Per-fight local record (hooks: Architect pain block + death, CommandProcessor.RunCommandInner, CastSpell, Object.TakeDamageFromObject, Potion.Drink) |
| Combat/FightLog.cs | `Recap.Build/Draw/Update`, `PlayNotes` | Death screen: what happened, one lesson (A pain, B potion, C exposure, D unused, E beyond), "Show fight" timeline; retirements on PlayNotes |
| Paths/PathSuggest.cs | `Suggest`, `StatScores`, `Command/Cast/Landed/Reacted/FightBegan` | Affinity per stat (x0.7 per level), three suggested paths + reason; drawn in PathScreen |
| Combat/CombatSimEngine.cs / Combat/CombatBalanceThreat.cs | `RunGroup`, `LIGHTREALM_COMBATBALANCE=threat:<file>` (+ `LIGHTREALM_THREAT_TRY`) | Group fights; tier calibration report |
| Tests/UnitTestsCombatFeedback.cs | `LIGHTREALM_UT_ONLY=threat` / `recap` / `pathsuggest` | Tests |

## Drift journeys (2026-12-05; Docs/drift-jobs-design.md)

| File | Entry | What |
|---|---|---|
| Drift/Journeys.cs | `Charge` / `Begin` / `StartLeg` / `LegDone` / `LegFailed` / `NextLeg` / `Debrief` / `Reward` | Journey lifecycle: charge from the giver, legs bound one at a time near the last lead, home leg "H" -> debrief (fragments, hidden Trust). `LIGHTREALM_JOURNEYS=0` = old board |
| Drift/JourneyBrief.cs | `Prime`, `NameLead`, `Dangers`, `Road`, `Taught`, `Teach`, `Announce` | Whole-leg brief: names obstacle leads up front, DriftScreen.DrawBrief side panel (road ahead, spell taught, "In the way"), StartLeg announce; Teach gives a pre-reward spell |
| Drift/Templates/SpellAdventures.cs + Quests/SpellObjectives.cs | the_banishing/the_raising/the_liar; objectives banish/raise/truth | Spell jobs: teach Expel/Resurrect/Truthfulness, then use it |
| Core/Game1.cs | `HistoryBudgetMs`, `_drawMs` | Worldgen sim budget = 15.5 ms - smoothed Draw time, so frames don't overrun and MonoGame doesn't skip Draws (stutter) |
| Drift/StoryTemplate.cs | `StoryTemplate`, `StoryCtx`, `StoryTemplates.All` | Template base + binding filters (Near, SafeAt, Fair, Open) |
| Drift/Templates/*.cs | any `StoryTemplate` subclass (found by reflection) | Templates. None in game now (batch 1 purged 12-05); `TestFixtures.cs` = `[NotInGame]` fixtures (fx_word/trouble/reckoning/road), on with `StoryTemplates.Fixtures` |
| Drift/StoryTemplate.cs | `MinJourney`, `MinTrust`, `Weight`, `Allowed`, `Home`, `Reveal`, `Hidden`, `RewardKinds`; `StoryTemplates.Eligible`; `StoryCtx.PlacesNear/PeopleNear` | Which templates may generate; template helpers |
| Drift/JourneyKit.cs | `Road`/`StartPending`, `Heard`/`Tick`/`ApplyReveal`, `Messenger`, `JoinHelper`/`KeepHelper`/`Release`, `RewardMore`, `ImbuedItem`, `StackedOn` | Road legs, reveals, messengers, helpers, reward kinds past gear/soul/potion |
| Drift/JourneyKit.cs | `JourneyActs.Pending/Flush/Heard`, `How` | Every party command -> `QuestRuntime.Acted` (`by:<how>` on steps holding a subject or the doer's room/building/block/place) |
| Quests/JourneyObjectives.cs | give, tame, perform, heal, write, dig_at, peer_at, claim, burn_one, duel, let_go | Journey way objectives; `QuestRuntime.Struck` (Object.TakeDamageFromObject) feeds duel |
| Quests/QuestRuntime.cs | `Acted`, `Struck`; hidden alternatives (`Vals["hidden"]`, state "hidden") | Way plumbing |
| Tests/UnitTestsJourneyKit.cs | `JourneyFrameworkTests` | Registry, objectives, command hook, reveals, rewards, road legs (part of `journeys`) |
| Drift/Journey.cs | `Journey`, `Leg` | Saved journey state (DriftState.Journey) |
| Drift/DriftState.cs | `ActObjective` ("act"), `JourneyFinale` ("journey") | Act = party did X (Interacted `by:<how>`); finale calls Journeys.LegDone |
| Quests/QuestCore.cs, QuestRuntime.cs | `QuestStep.Alternatives` / `Way` / `Or` / `AllWays`; Tick ways | One step, several ways; first done wins -> Vals["way"] |
| Tests/UnitTestsJourneys.cs | `JourneyTests` | `LIGHTREALM_UT_ONLY=journeys` |
| Tests/JourneyPlayTest.cs | `JourneyLoop` | Real loop: `LIGHTREALM_UITEST=questplay LIGHTREALM_QP_JOURNEY=1` |

## Playtest fixes (2026-12-09, evening)

| File | Symbol | What |
|---|---|---|
| UI/ArenaLook.cs | `ArenaLook.StartCycle/Update/Draw/SetRace` | Combat arena, before the first move: sex toggle (shows the other sex's symbol) and race flame (next of archaix -> luminarch -> nightfell) at the right edge; race swap rebuilds body parts in place |
| UI/SummonScreen.cs | `TabOrder`, `_hunt`/`HuntRect`, `UpdateBasic/DrawBasic`, `SummonBasic(race, tier, hunt)`, `TierMetals`, `Arrive` | Basic Enemy tab (race, then tier 1-7 = arena metal pair + proficiency tier*2; random sex); one "They hunt you down" toggle for basic/custom/squad |
| Drift/Journeys.cs | `Show` | Job dialog = the leader's words only: agenda + leg line + obstacles (JourneyBrief.Dangers) + spell taught; no side panel, no "A journey:" title, no ominous line, no "Word is" log lines |
| Drift/JourneyKit.cs | `ImbuedItem` (named, stronger metal), `MeetOnArrival` (leg Val "meet" = slot) | Journey prizes are named artifacts; the_toll keeper walks to the party's arrival block |
| Quests/JourneyObjectives.cs | `GiveObjective.Check` | Counts what arrives ("given"), not the total held (fragments got spent/absorbed: toll never paid) |
| Quests/QuestRuntime.cs | `IsActiveTarget(a)` | People an active step is about: district map "!" in deep magenta (255,0,200) |
| World/Traps.cs + Core/Game1.cs tick loops + CommandProcessor drop_item | trap location refresh, drop clears `Room`, dropped traps known to those present | Dropped/placed traps spring on the first load (stale Room kept them inert until a reload) |
| Characters/Architect.cs | `UnconsciousFor` | Knocked out on their feet for 30 cycles -> slump prone |
| Characters/Companion.cs / CompanionDirector.cs | `Pending.Live`, `LiveRelevant`, `Hurt`, `Arena` | A shown line goes as soon as it stops applying; rest/heal only when hurt, safe, not resting; no "leave" advice in the arena |
| Localization/LocShow.cs / Loc.cs | `EnsureShowIndex`, `_newSources` | Show's index no longer rebuilds on every first-seen English line (in-game stutter since the 12-08 sweep) |
| Diagnostics/FrameLog.cs | `LIGHTREALM_FRAMELOG=<file>` | Per-state frame ms (update+draw) every 300 draws + hitches >50 ms split by GC generation |

## Chronicle playtest round (2026-12-11)

| File | Symbol | What |
|---|---|---|
| UI/WaitControl.cs | `Open/Close/IsOpen`, `QuickRect` | Wait menu (presets, typed length) and the `<1s>` quick wait button |
| UI/UnusedItems.cs | `drop_unused`, `Money` | Unused-item list + Drop Unused Items on the Imbuements screen; fragments and vitalium prisms stay; MP op `dropunused` |
| UI/HudToggles.cs | `Update`, `Draw` | Automation menu: the "A" button under the abilities lens, with the auto heal / auto pick up / energy checkboxes |
| Core/Game1.cs | `Game1.beta` | true = beta build: hides Drift, Ascendant, Discord, faction work, the automation menu; music 0; no path/arrival comments; tutorial ends at world gen |
| Core/Game1.cs | `DrawOptionsPanels`, `SortCommandTabs` | Settings in Sound/Display/Playing panels; command tabs A-Z |
| Paths/PathSuggest.cs | `Mode`, `Wanted` | Suggestions: Drift only / Always / Never; none once a path is picked |
| Characters/Architect.cs | `PlayerXpGain`, `PlayerLevelWorth`, `ProficiencyEffect` | Players learn 2.5x, levels past 2 count 0.9 |
| Combat/Surprise.cs, Combat/CombatBrain.cs | `WildFleeBelow`, `WildFleeAt` | Surprise; beasts rarely flee |
| Society/Persuasion.cs | | Winning makes lasting peace; only on hostile people |
| Society/Caravans.cs | | Caravans replace captive/dead members |
| Society/Party.cs | `PortSailing` | Sailing from a port without a raft |
| Drift/FactionJoin.cs | `Seal`, `SealHere`, `TakeSeal` | Take Faction Seal in a bastion/fort = join |
| Tests/UnitTestsChronicleRound.cs | `RoundShots` | `LIGHTREALM_UT_ONLY=chronicle:`; pictures: `LIGHTREALM_UITEST=roundshots` + `LIGHTREALM_SHOTDIR`, `LIGHTREALM_UISHOT` |
