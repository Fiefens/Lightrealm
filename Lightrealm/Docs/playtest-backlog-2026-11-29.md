# Playtest backlog (2026-11-29)

From the user's playthrough notes (tutorial, playthroughs 1-3, ability testing). The **Done** section is the first
batch; the rest is open, grouped by system, roughly easiest/most-broken first inside each group.
Tests for the done batch: `LIGHTREALM_UITEST=unittests LIGHTREALM_UT_ONLY=playtest LIGHTREALM_DET_SEED=31337
LIGHTREALM_AGE=220` from bin/Test (UnitTestsPlaytest.cs). Without a fixed seed, some worlds crash in test setup at
`Association..ctor` (Association.cs ~line 223, `a.Location.HomeCivilization` null). Fixed in batch 2 (cloth fallback); not yet re-run unseeded.

## Done (first batch)

- **Crash: Architect.cs "epic ability"** (`Race.Powers[...]` guarded by the architect's own `Powers.Count`). It now picks
  from `Powers`. Cause of the photonexus with powers: the arena's Summon Architect screen kept the old race's innate
  powers when switching race (SummonScreen.NewArchitect). Now only powers the user picked carry over.
- **Crash: drop on a carried person**: `drop_item` fell into the `(Object)Subjects[0]` cast. Carried architects are now
  put down (shared `PlaceCarriedArchitect`, also used by `drop_haul`, which used to skip District/Location/Block).
- **Save list scroll snapping back**: the 2-second auto-refresh re-followed the selection. Now it only keeps the
  scroll in range.
- **Crafting recipe list scroll snapping**: it now follows the selection only when the selection or the list changes.
- **Items taken from containers going into empty hands** (potion next to a longsword, fragment in the off hand).
  Party members now put them in the bag; AI still grabs into a free hand (`Game1.StowTakenItem`). Floor pickup already
  went to the bag.
- **Typed "wait one second" text not clearing**: the wait cycles the world straight away, which moved `ArchitectIndex`,
  so the clear hit the wrong character. The fix captures who typed it first.
- **Flash Effects setting removed** from Options (button retired; options buttons moved up to close the gap).
- **"Ketara Avarne" renamed to "Mysterious Shiba Temple"** (code, LocSource/LocLabels maps, English.xlsx).
- **"The camp at X is yours..." message removed** (Clearings.Claim; row `clearings.claimed` is now unused).
- **Bound captives can't migrate with a calamity** (World migration step drops a bound architect's move).
- **Constructs feel no pain** (pain zeroed each tick for `ConstructRaces`).
- **Void**: "You can't devour yourself." message; `enter void` needs at least 50 energy (`PathVoid.EnterMinEnergy`,
  checked but not spent).
- **Autosave every 3 locations**: already the default (`Autosave.DefaultEveryNLocations = 3`); nothing to change.
- **Combat arena death -> "Return"** goes to the Play (mode pick) screen, not the worldgen screen.

## Done (second batch)

- **Ethereality Crossing**: no 10 s fractal passage any more (the overflow came from that path). `BeginCrossing` now
  queues a plain `LocationTransfer.QueuedTransfer` (reason "crossing"), as void travel does: leave, unload, arrive on
  an outskirts block. `QueuedCrossing` / `CrossingDest` / `CrossingCycles` are gone. Paths tests + MP CrossingFlow updated
  (MP scenario not re-run).
- **Phylactery**: the target list was held items only (`hand_object`), so after letting go nothing could be picked.
  It now takes `inventory` (hands + bag) and `PathSoul.Bind` accepts bag items.
- **Bind**: reading a bound object reads each bound part with writing (`MultiObject.ReadableParts`; the click-to-read
  shortcut uses `MultiObject.HasWriting`). Missing properties merged (map target, provenance, item level, blessing,
  temper, burnt, custom texture...). Art: `MultiObject.SpriteType` (first bound part with item art) at the item draw
  sites; the rig holds the first bound part with weapon art (`RigSeq.WeaponFor` splits "book-longsword").
- **Unconscious NPCs standing up** (void disgorge, also pain knockouts): the NPC get-up branch in
  `UpdateSelfActionsAndSuch` ignored `UnconsciousCycles`.
- **Devour wording**: "too strong" says the one-third-energy rule; a lost contest says it was the Strength + Endurance
  contest and you can retry; the Path screen line says both.
- **Colossal node camp**: travel-event locations are typed "clearing" too, so `Clearings.Ensure` gave them a camp.
  They're now marked `ClearingCamp = Clearings.NotAClearing` and `Clearings.Is` excludes them.
- **Test harness**: `Association` ctor's bandage falls back to a world cloth when the home has no civilization.

## Done (third batch)

- **Carry across districts**: `District.Unload` took a carried person off every list, so unloading neither re-filed them
  nor deleted them as unimportant (most NPCs were deleted, leaving the carrier holding a dead entity). `District.Load`
  re-adds them to `LoadedArchitects` with the carrier; `Arrive` puts them on the arrival block (`District.CarriedByParty`).
- **Carry drawing**: the carried person is drawn after the carrier, flat on their back (the death fall's last pose,
  `RigPlayer.DrawAsCarried`) across the carrier's arms. Unconscious people draw with eyes shut (rig and sheet).
  Tunable: `Game1.CarryLift` / `CarryShift` (`LIGHTREALM_CARRYLIFT/CARRYSHIFT`); UI test `LIGHTREALM_UITEST=carry`.
- **Save bloat (root cause)**: `District.Unload`'s room pass counted lair guardians / animals (`AddToNumberOnReload`) back
  into the respawn counters but never deleted them (the block pass did). Every visit to a lair respawned fresh ones and
  kept the old ones, body parts and loot in the save for good. Now deleted, dead ones too, with their unnamed inventory,
  and their names leave `UniqueNameCatalogue`. Measured (12 districts x 5 visits): ledger +7,200 -> +33, names
  +1,700 -> 0. Opt-in check: `LIGHTREALM_BLOAT=1` with the playtest tests (asserts the growth stays small).
- **Tutorial**: box moves up under Nearby Sentients while a command tab is unrolled; the "pin an action" step is skipped
  (step 15); step 9/18/19/20/21/24/32/36/37 text updated (open the menu before wielding, Return before the door, exit
  door by right-click, pinned actions on the right, type to search, exposure wording, click the Paths button, close it);
  companion "best odds" line reworded. Reaction "?" help is drawn last (over the HUD); not checked on screen.
- **Command arguments**: subjects are picked by clicking only (no 1-0/Q-P keys or labels); typing searches straight away
  (Control still works); X types instead of going back while picking (Go Back button still works); paging is arrows / buttons.
- **Return / Paths / Notes**: one row centred on the screen whatever is shown (`Game1.MenuRowX`).
- **Paths button pulse**: already there (pulsing ring + "Paths (n)" when souls wait).

## Done (fourth batch: UI / feedback)

- **Market**: "Receive Payment in Fragments" beside "Pay Debts" (`Game1.ReceivePaymentInFragments`): the market pays
  what it owes in vitalium, prisms then fragments, never over. Every market room keeps a till topped up to 40 fragments
  + 2 prisms on load (`District.Load`, no growth). Also: Lore's Debtshiba half price no longer applies to vitalium
  itself (sell + buy back fragments was an endless money loop).
- **Notes -> "Guide"** (button, "Guide (n)", "Guide +1", panel title; code is still NotesScreen). The "being spoken to"
  entry now reads in general terms ("When someone speaks to you...") instead of "Someone is speaking to you".
- **Potion pickup card**: what it does + "hold Tab and click it to drink it".
- **Item card doesn't block**: a click anywhere but OK closes it and goes on to the scene (pick up the next piece).
- **"Shadow of past self"** now says why: "(hard to see: Path of Shadow, sneaking)" (`Architect.StealthSources`).
- **Active potions**: a coloured diamond each in the path-meter strip (Character Info); hover says what it does.
- **No tips while blind** except blindness ones (they wait in the queue, or lapse).
- **"Your weapon won't do much in a bag"**: only in keeps, camps and worse, or places the travel map warns about.
- **Reposition / retract reminder**: companion fight rule `fight.exposed` (a part at 70+ exposure), pulses the chart.
- **Calamity surrender**: not hard-wired to refuse; the calamity-sworn only consider it under 12% energy, at 35% of
  the usual chance. The companion now suggests demanding surrender only when the chance is 10%+.
- **Conditions guide** drawn at the end of the frame (over the action diamonds).
- **Abilities hover list**: lines wrap to the column; the columns split by line count.
- **Soulburn text**: "burns one for 8 s of +10% damage and reaction chance".
- **Damaged items**: a small red-to-green durability bar left of the name in the inventory (phylactery = its health).
- **Time**: when the 12 s mark lapses, the party is told ("...'s mark in time fades") (`PathTime.Tick`).
- **"This place is beyond you"**: isofractals don't count unless the party stole from them (`Threat.LocationLevel`).
- **Arena colossal races**: they were there, at the end of the race list (no scroll hint). Screenshot aid:
  `LIGHTREALM_UITEST=summon LIGHTREALM_SUMMON_RACEEND=1`.
- **Blind rule change**: all abilities work blind; only throwing and shoving are refused. Texts updated (tip, conditions
  guide, help, blind panel).

- **General attack diamond**: a race with no hands or feet (photonexus spheres, fins...) gets an impact-burst diamond,
  "Attack with your <main / off interaction appendage>", dragged onto a body part like any strike (`ActionBar`).
- **Blind strike**: while blind, dragging a strike diamond shows one box per target in reach with "(you can only make
  basic attacks)"; dropping on it strikes a random body part. Not seen on screen (the preview can't hold a drag).
- **Combat front (single player)**: whoever has the turn stands in front, nearest the middle; the leader steps back.
  The rest of the field is still seen from the leader (`SoloFieldViewer`). Multiplayer unchanged. Preview:
  `LIGHTREALM_UITEST=fight LIGHTREALM_FIGHTALLY=<race>` (an ally of that race who has the turn).
- **Debtshiba reworked**: "+3 Charisma", given once when picked (`PathLore.Pick`). The half-price market and chromaweaver
  discounts are gone.

## Done (fifth batch: balance)

- **Imbuement bolt** ("fire a bolt"): at most one per 3 s (`Architect.ImbuementBoltCooldown`) and half damage like a
  construct's (`Object.IsImbuementBolt`). The item text still reads "fire a bolt at the nearest hostile".
- **Constructs**: energy bolts 1-3 a cast (was 2-4). The other powers got real numbers: cloaking 3-6 s (was 0.5-1.5),
  slow ray holds 1.5-3 s (was 0.2-0.5), shockwave destabilizes 3-5 s and -3 energy, pulse bash goes off on its 2nd
  charge (was 4th), harvest -8 / +8 (was -4 / +5), magnetic field also jolts anyone holding metal (-4 energy,
  destabilized). Fixed: pulse bash / harvest set the construct's own death cause instead of the target's.
- **Thrown hit power** (daggers, rocks, bolts): DEX + 1.5 x throwing (was 2 x (DEX + throwing), about 1.5x a sword
  swing from range). Not measured in a sim (the sim has no throwers): watch throwers and bolt constructs in play.
- **Loot tiers**: `EnemyAI.CapGearToPlace` (when the kit rolls): metal capped by place, clearing 4 (tin/copper),
  keep/outpost 8 (iron), tower 10, fortress 12, monument 14, elsewhere uncapped.
- **Sorcerers / warlocks**: double cast only one turn in three (they cast 2 spells every turn).
- **Potion of vigor**: +2 energy every 3 s (was +3).
- **Heat**: wave hit power 5 + Heat (was 4 + 2 x Heat), wave fire 8-20 / 12-25 at 6 / 15-35 inflamed at 8 (was up to
  105 inflamed), `Architect.WaveHitPower/WaveFire`. New report `LIGHTREALM_COMBATBALANCE=fire:<file>`: a Heat pather
  using it every turn, win% vs baseline L2/4/6/8 went 58/66/86/85 -> 53/52/76/76, vs a steel veteran L8 51 -> 35
  (Docs/combat-balance-6-fire-before.txt / -after.txt). Still ~2.6-3 strikes a kill: fights are ~5-6 s anyway.
- **"level down"** resets all 16 paths and takes back exactly the stat points levels gave (`Architect.LevelStatRaises`:
  channel raises, Body/Soul gifts, Debtshiba) and the Lore constellations.
- **Stars**: star hit power 1 + Stars (was 2 +), destabilize 0.8-2 s a star (was 1-3). **Evoke strike** (Light): -10 to
  -4 x Light integrity (was 5x), bleeding 4..4+Light.
- **Evoke nexus** lasts ~8 s (`Architect.TransientDrain`). Found on the way: every Transient creature drained 4
  energy/s, including town critters and quest-obstacle fighters (they faded away in ~8 s); those now have no drain.
- **Death**: at most 2 undead (`Architect.MaxUndead`), 30 energy (was 50), they unravel over ~45 s (Transient), hit at
  x0.55 attack power (x0.8 from the maker's LVL 6, the new LVL 6 bonus). Ladder text: "may fire spectral bolts".
- **Time**: stop 6 s (was 3), stall 1.5 s + Focus/10 (was 1 s).
- **The Archancient**: also +1 to every proficiency (sim duel 58.5%, top with Serpent 57% / Shobe 56%).
- **Shove**: 4 energy, a Strength contest (55% + 8%/point over theirs, 20-90%), pushes 2 (3 at STR 6+); was free,
  certain, 3-4.
- **Keeps**: 1-2 per tower (was 2-5, ~95 a world); revealed from 1 tile again (was 2).
- **Interactable events**: twice as common (2/5 of the original rate, was 1/5).

## Done (sixth batch: AI, paths, arena)

- **Evoke nexus** corrected to ~8 s as asked (batch 5 had made it ~30 s): drain MaxEnergy / 80 a cycle.
- **Void tests**: a thrown knife and a conjured spectral bolt go through the real `Game1.HandleThrownObjects` at a void
  owner, are swallowed (item stored / "ability:fire_spectral_bolt" charge), ejected back at the thrower and land.
  Spell swallow + recast was already covered (paths tests). Eject still fires the oldest thing stored: there's no way to
  pick a stored spell from the list yet (typing only names items).
- **Carried person wakes up**: they wriggle free and are put down beside the carrier (`CommandProcessor.WakeWhileCarried`).
- **Surrender broken by you**: striking someone who yielded to you or your party (`Surrender.StruckAfterYield`, from
  `CalculateAttackCore`) ends the surrender; they fight back, cornered (`CombatBrainState.Cornered`: no fleeing, no
  yielding again, demands at 0%).
- **Quest givers**: only 16 waiting quests in 94 towns, and a town's arrival offer worked in 7 of 40 towns (world-wide
  seed caps; the forge/banner seeds skipped 2 times in 3; some seeds picked askers in other places). The arrival offer
  (`QuestGen.TryMakeAt`) now ignores the world caps, asks only people living there (`QuestGen.Here`), and tries the
  town's own stories before the forge/banner fallback: 30 of 40 towns. The "word around town" line now also names a
  giver in another district of the town. Info test: "quest givers".
- **Phylactery rework**: at 0 energy or below you don't die while it's whole (`PathSoul.Sustains`): energy floors at
  -max, the phylactery loses 1 integrity every 2 cycles (~20 s from whole). Back above 0: it lets go (damage stays).
  Breaking at 0 or below kills; breaking above 0 still kills. One phylactery ever (`Architect.PhylacteryMade`). Leaving
  by the district edge with it lying in the district (floor, chest, someone else's hands): "Are you forgetting
  something?" and you stay (`PathSoul.BlockLeaving`). Orb: deep indigo, brighter the further below 0. Sim updated.
  Walking out, the crossing and void travel to another district check it; quest/realm transfers don't.
- **Veil is asked**: a player-run target gets an Accept / Decline prompt (`VeilPrompt`, commands `accept_veil` /
  `decline_veil`, answered on their turn); anyone else accepts only under 50 energy and not hostile. Veiling your own
  party in single player is still instant. Enemy AI no longer veils foes. MP scenario FractalFlow answers the prompt
  (not re-run).
- **Arena**: every potion kind (20 each) on the consumables block, plus 10 books (`ArenaBooks.cs`): potions, healing
  items, reactions, exposure/strikes, conditions, shove/throw, grenades, mercy, imbuements, invocation consoles.
- **Party modes (single player)**: Party Management cycles each member Controlled -> Following -> Stationary
  (`PartyFollow.cs`; someone always stays controlled). Following = AI: keeps to the leader's block/room, fights the
  leader's last target or whoever is after the party (`EnemyAI.TryAct` for skills/spells/throws, else a plain strike),
  uses salves/bandages/vials when low. Stationary does nothing. Both travel with the party (no longer block the edge)
  and react to hits on their own (no reaction prompt). Conjured creatures (`EnemyAI.JoinSide`), raised undead, bound
  beasts and recruits join as Following. Multiplayer keeps Active/Resting. Unit-tested only; not seen in a real fight.
- **Outcast places** (`ExtraPlaces.cs`, stocked on `District.Load`, topped up to a fixed count, never more):
  - Monastery: up to 4 "Cult shrine" altars around the monastery, each with 3 of the civ's elixir (one of fervor /
    the unseen / iron faith, by civ). Taking from one in a cultist's sight sets every cultist here on you. Cultists
    are disarmed on load (fists only).
  - Preserve: "Grove altar" on the centre block of the first district: 3 potions of the grove (every 4 s, a free
    emergent growth on someone here after you) and one vine outfit the first time. Druids wear vine outfits. Vine
    outfit: worn alone (refused with other clothing either way), +2 Agility, Focus doubled inside `CastSpell`, 5%
    coverage on torso/arms/legs, no underwear drawn; drawn with the wraps + kilt + wristwrap cells tinted (no art of
    its own). No preserve in the seed-31337 / 777 test worlds: the altar isn't verified in a loaded district.
  - Hoard: 3 traps per room, 2 per block, plus a little loot per room (a fragment, a potion, a low-tier weapon).
    Locals know every trap (`ExtraPlaces.KnowsTrap`, nothing stored).
  - Commune: 2 traps per room, 1 per block; top rooms of commune/tower structures hold 4 lightning, 2 spatial, 4 fire,
    4 vine grenades. About every 40 s a lightning/fire/vine grenade is thrown at an occupied block (often yours):
    "You see a grenade thrown down from up top...", lands ~10 s later. Fire = everyone there catches fire; vine =
    held 15 s. The new grenades reuse the lightning grenade's sprite.
  - Fixture altars/traps stay on their block through unloads (`Object.Fixture`; before, unload moved block objects
    into a structure stash and a new set appeared each visit).
- **Illusions check**: `LIGHTREALM_COMBATBALANCE=paths` (Docs/combat-balance-7-paths-2026-11-30.txt): Illusions is ~45%
  vs the baseline at every level, and with the NPC kit at LVL 6/8 it falls to 38% (the same fighter with no path: 61%),
  so its LVL 6+ abilities cost more than they give in a duel. Void (34%) and Forge (35-39%) are also low. No numbers
  changed: your call.

## Crashes / broken

- [ ] Save bloat, leftovers: ~30 loose objects per 60 visits (gauntlets, scrolls, cups) still accumulate; minor.

## UI / feedback

(UI group done; see the fourth batch.)

## Balance

(Balance group done; see the fifth batch.)

## Companions and controlled creatures (design change)

(Done in the sixth batch, single player. Open: followers in multiplayer.)

## Paths, reworks

- [ ] Illusions balance: the sim says its LVL 6+ abilities hurt (see the sixth batch). Needs a decision.

## Extra-race places (content)

(Done in the seventh batch, below. Not yet checked in a real playthrough.)

## Done (seventh batch: pirates, anarchist towers, new-item art)

- **Art** (`Tools/paint_new_art.py`, `NewItemArt.cs`): potion flask, cult elixir, grove gourd, fire / vine grenades, vine
  outfit, Ship Catalog, cannonball (item grid rows 15-16, tinted per type), cartography table (furniture), cave / shaft /
  bridge structures. Originals backed up as `*.png.bak`.
- **Pirates** (`Pirates.cs`): the cove centre is a Cave; its first room holds a cartography table with a treasure map to
  the world's one buried invocation crystal (every cove points at the same block; reading the map says where to dig) and a
  Ship Catalog ("buy vessel", 25 vitalium fragments, one per party). The vessel waits on the nearest ocean tile once you
  leave; the party can step onto its tile and sail on over water. Aboard, outdoors on water: the deck is drawn along the
  left edge, the crew takes 20% of damage and the hull (120) the rest, then it sinks (no repair). "fire cannon" (energy 8,
  reach 2 blocks, power 30). Each cove keeps up to 3 orange pirate units on nearby water (topped up daily, they don't
  wander); in their events pirates on boats fire cannons now and then.
- **Anarchists**: communes get 2-4 shafts two blocks out, each tied to the commune's top floor by a bridge (tether doors),
  re-tied on load. Commune shaft tops are stocked with grenades like the towers.
- Tests (UnitTestsPlaytest.cs): cove stock + revisits, buying / waiting / sailing, hull share + cannon, pirate unit
  counts, shaft tethers + revisits.
- Not done: crystals as general quest rewards (only the one pirate crystal), vessel repair, pirate units on the
  multiplayer map not checked.
