# Companion rework

Status: built and played through end to end (2026-11-29). Tested by `UnitTestsCompanion.cs` and the `companionrun` script (a real world, idle in the starting market). Code: `CompanionDirector.cs` (rules, discoveries, stuck clock, ideas, highlights), `NotesScreen.cs` (Notes), `Companion.cs` (the popup queue, unchanged pacing). Text: `companion.*` rows at the end of `Content/lang/English.xlsx`.

## The goal

Make the first two hours the best two hours of the game. Teach by doing, take the friction out, never tell the player what they *have* to do.

- **Stuck nudges.** It speaks only when the player has stopped making progress, and it watches the clock.
- **Firsts.** It reacts to what the player just did and opens one door.
- **An idea, always.** A small, clickable "Idea:" chip under the scene (above the bottom tabs) always shows one optional thing worth doing right now. Ignore it and nothing happens. Click it and the companion says exactly how, and the button or thing it means pulses.
- **Notes.** Full "how it works" explanations live on a Notes screen (menu, beside Paths). Unlocking one shows a small "Notes +1" marker, never a popup.
- **Nothing about the calamity or "beating the game".** That's an optional goal; the companion never pushes it.

## Rules every line follows

- **Concrete.** Every line names a real thing (a person, an item, a price, a direction, a level) and the action or button that does something about it. If the data isn't there, the line doesn't fire.
- **Silent once discovered.** Each nudge is tied to discoveries. Once the player has done the thing, that nudge never fires again.
- **Never the same text twice.** Escalation goes text, then more exact text, then the button pulses on screen. Fight help has two differently worded versions, the second one a reminder. After that it's silent.
- **Paced.** At least 8 s between popups (urgent lines skip the wait); the stuck clock pauses while a popup is up, so a nudge comes 10 s of *idle* after the last line closed. After 3 nudges in a row that led nowhere, every stuck threshold doubles until the player discovers something.
- **Short.** One or two sentences, in the flame's own voice.

## Settings

ESC menu, "Companion": **Guide me** (everything) / **Only when stuck** (stuck nudges and danger lines; no firsts, no ideas, no notices) / **Off** (nothing; the orb goes too).

## The stuck clock

Real seconds since the last progress, per context. It **pauses** while the game window isn't focused, while text is being read (exposition, messages), during a popup, and in states that aren't listed below. **Progress** is anything that changes the player's situation: a new block, room, structure or location; an item gained, lost, held or worn; a soul gained or spent; combat starting or ending; a command run; the map cursor moving; a click inside a menu.

| Context | When | Thresholds (s): level 1 / 2 / 3 |
|---|---|---|
| `market` | in a market structure | 10 / 10 / 10 |
| `trade` | the trade screen | 20 / 20 |
| `town` | outside, in a settlement | 25 / 25 |
| `outside` | outside anywhere else | 25 / 25 |
| `inside` | in any other structure | 40 / 40 |
| `fight` | your turn, a hostile here | 8 / 8 |
| `map` | the world travel map | 12 / 12 |
| `menu` | the game menu open | 30 |
| `paths` | the Paths screen open | 25 |

## The messages

`{}` slots are filled from the game when the line is shown. **Lvl** is the escalation step. **Pulse** is what glows on screen at that step.

### Opening

| Id | When | Line |
|---|---|---|
| `companion.intro` | after the opening exposition, if the character has a companion | "{companion}. I'll float behind you and speak up when it's useful. First things first: get yourself a weapon from these merchants. Then let's get moving." |

### Market

| Id | Lvl | Context / condition | Silenced by | Line / pulse |
|---|---|---|---|---|
| `companion.market.weapon.1` | 1 | `market`, no weapon carried or held | `has_weapon` | "Everything in here is for sale. Open "Trade", take what you want, then pay in fragments. You've got {fragments}." |
| `companion.market.weapon.2` | 2 | same, an affordable weapon is in stock | `has_weapon` | "The {item} is the cheapest weapon here: {price} fragments. You can afford it." |
| `companion.market.weapon.2b` | 2 | same, nothing affordable | `has_weapon` | "Nothing here fits your purse ({fragments} fragments). Your fists will have to do for now." (and the weapon nudges stop) |
| | 3 | same | `has_weapon` | pulse: Trade button |
| `companion.market.debt` | 1 | `market` (not on the trade screen), you owe the market | debt paid | "You owe {debt} fragments. Walk out without paying and the debtshibas will take it out of your hide. "Trade", then "Pay Debt"." |
| | 2 | same | debt paid | pulse: Trade button |
| `companion.market.wield` | 1 | any context, a weapon carried, hands empty, not in a fight | `wielded` | "Your {weapon} won't do much in a bag. Open the menu and click it to hold it." |
| | 2 | same | `wielded` | pulse: Open Menu (then the item) |
| `companion.market.leave` | 1 | `market`, a weapon held, no debt | `left_market` | "That's what you came for. The way out is the {door}." |
| | 2 | same | `left_market` | pulse: the exit door |
| `companion.trade.idle` | 1 | `trade`, nothing taken yet | `took_from_trade` | "Click anything on the merchant's side to take it. You pay for it after, with "Pay Debt"." |

### Out in the world

| Id | Lvl | Context / condition | Silenced by | Line / pulse |
|---|---|---|---|---|
| `companion.town.help` | 1 | `town`/`outside`, a quest hook person in this district | `offered_help` | "{giver} looks like they've got a problem. They're {where}. Right-click them and "offer assistance"." |
| | 2 | same | `offered_help` | pulse: them |
| `companion.town.read` | 1 | a quest hook item to read in this district | `read` | "That {item} {where} has something written in it. Pick it up and "read" it." |
| `companion.town.examine` | 1 | a quest hook thing to examine in this district | `examined` | "That {item} {where} doesn't look like it belongs. Right-click it and "examine" it." |
| `companion.town.leave` | 1 | `town`/`outside`, no hook left here | `left_district` | "There's more out there than {place}. Walk off any edge of the district map to step out into the world." |
| | 2 | same | `left_district` | pulse: the move pad arrow toward the nearest edge |
| `companion.inside.exit` | 1 | `inside`, nobody hostile here | leaving the structure | "Nothing more for you in here, I think. "Path to exit" takes you straight out." |
| `companion.loot.sweep` | 1 | `inside`, loot here, nobody hostile | `swept` | "There's loot lying around. "Sweep Structure Loot" carries it all outside, room by room." |
| `companion.map.move` | 1 | `map`, the cursor hasn't moved yet | `map_moved` | "Click a tile next to you to walk there." |
| `companion.map.clearing` | notice | the map opens and an unclaimed clearing is within 6 tiles (once) | `claimed_clearing` | "See the tent {n} tiles {dir}? A camp in a clearing. Claim it and you'll earn your first level." |
| `companion.map.nearby` | notice | the map opens, no clearing; a place not much tougher than you within 6 tiles (once) | | "{place} is {n} tiles {dir}. Nothing there is much tougher than you." |
| `companion.danger` | notice | arriving somewhere with someone 2+ levels above the party (first 2 times) | | "Careful. Someone here is level {lv}; you're {party}. You can always walk back off the edge." |
| `companion.clearing.claim` | 1 | in a clearing, its camp not claimed, nobody holding it | `claimed_clearing` | "Nobody's holding the camp now. Stand on its block ({where}) and it's yours." |
| `companion.rest` | 1 | not in a fight, energy under 60% or pain over 20 | `rested` | "You're hurt. Click your energy orb (top left) to rest until you're whole." |
| | 2 | same | `rested` | pulse: the energy orb |

### Fights (help in the first fights only; two wordings, then silent)

| Id | When | Line |
|---|---|---|
| `companion.fight.approach.1` | `fight`, 8 s, nobody in reach (only the Approach button is up), or a strike from too far | "{enemy} is out of reach. Click "Approach" under Nearby Sentients to close in, then strike." (+ pulse Approach) |
| `companion.fight.approach.2` | same, a later fight | "Too far again. Approach first, then swing." |
| `companion.fight.strike.1` | `fight`, 8 s with no strike this fight, a strike button is up | "Hold a strike button under Nearby Sentients and drop it on a body part of {enemy}." (+ pulse the strike button) |
| `companion.fight.strike.2` | same, a later fight | "Same as before: drag a strike onto {enemy}. Aim where they're exposed." |
| `companion.fight.react.1` | the reaction screen opens | "{enemy} is swinging at you. Pick how you take it; each percentage is your chance it works." |
| `companion.fight.react.2` | same, a later fight | "Another one coming. Go with whatever has the best odds." |
| `companion.fight.flee.1` | in a fight, energy under 40% | "You're fading. You don't have to win this one: walk off the edge of the district to get away." (in a structure: ""Path to exit" gets you out.") |
| `companion.fight.flee.2` | same, a later fight | "Running low again. Finish it fast, or leave and come back stronger." |
| `companion.fight.surrender.1` | an enemy is faltering (old `surrender` trigger) | "{enemy} is about done. "Demand surrender" and they might drop their weapons instead of dying." |
| `companion.fight.surrender.2` | same, later | "{enemy} is wavering. Demand their surrender." |
| `companion.fight.outmatched.1` | a hostile 3+ levels above the party is here | "{enemy} is level {lv}; you're {party}. This is a fight you're allowed to walk away from." |
| `companion.fight.outmatched.2` | same, later | "{enemy} outclasses you ({lv} to your {party}). No shame in leaving." |

### Firsts (Guide me only; held until a fight ends)

| Id | Discovery | Line |
|---|---|---|
| `companion.first.kill` | your first kill | "{enemy} is down, and their things are on the floor. Pick up anything you like." |
| `companion.first.kill.clean` | first kill, nothing dropped | "{enemy} is down. Your first. Catch your breath." |
| `companion.first.kill.better` | first kill, and they dropped a better weapon | "{enemy} is down. That {item} they dropped hits harder than your {weapon}." |
| `companion.first.soul` | first soul (`SpendableLevels` up) | "You took a soul. Souls are how you grow: open the menu and press "Paths"." (+ pulse Paths) |
| `companion.first.channel` | first soul channelled | "Path of {path}. One more soul there and you'll have this: {next}" |
| `companion.first.captive` | someone yields to you | "{enemy} yielded. Tie them up, let them go, or ask them something. They'll talk now." |
| `companion.first.yielded` | you yield | "You yielded. They took your gear, but you're alive. That's a start." |
| `companion.first.claim` | first clearing claimed | "The camp's yours. Rest by the fire, then see what's next." |
| `companion.first.imbued` | first imbued item picked up | "That {item} is imbued. Hold it or wear it and you'll feel the difference." |
| `companion.first.potion` | first potion picked up | "A {item}. Drink it before a fight (Tab, then click it). It lasts until you leave the district." |
| `companion.first.clothing` | first clothing picked up | "New clothes: {item}. Open the menu and click it to wear it." |
| `companion.first.readable` | first written item picked up | "That {item} has writing in it. "Read" it; books here hold leads." |
| `companion.first.quest` | first quest started | "{giver} is counting on you now. Your Intrigue keeps track of what they asked." |
| `companion.first.quest_done` | first quest finished | "Done. People remember who helped them." |
| `companion.first.death` | first death (replaces `alldeath`) | "That's how it goes, sometimes. Resume as a new vessel; the world remembers what you did." |

### Menus

| Id | When | Line |
|---|---|---|
| `companion.menu.idle.1` | `menu`, 30 s without a click (first time) | "Esc takes you back to the world." |
| `companion.menu.idle.2` | same, second time | ""Return", top middle, or Esc." |
| `companion.paths.idle` | `paths`, a soul to spend | "Click a path to see what it gives, then "Channel"." |

### Ideas (the optional goal, a chip under the scene)

The first one that applies is shown as "Idea: ...". Clicking it shows the matching nudge's line at once (the most specific level). It never mentions the calamity.

| Id | Applies when | Tag |
|---|---|---|
| `companion.idea.fight` | in a fight | "Fight {enemy}, or walk away" (click: approach or strike, whichever applies) |
| `companion.idea.weapon` | in a market, no weapon | "Buy a weapon" |
| `companion.idea.debt` | in a market, owing money | "Pay what you owe" |
| `companion.idea.wield` | a weapon carried, hands empty | "Hold your {weapon}" |
| `companion.idea.leave_market` | in a market, armed, no debt, never left | "Head out" |
| `companion.idea.paths` | a soul to spend | "Channel your soul" |
| `companion.idea.rest` | hurt, not fighting | "Rest up" |
| `companion.idea.flee` | in a fight, under 40% energy | "Get out alive" |
| `companion.idea.help` | a quest hook in this district | "Talk to {giver}" |
| `companion.idea.read` | carrying a written item never read | "Read the {item}" |
| `companion.idea.wear` | carrying clothing not worn | "Wear the {item}" |
| `companion.idea.claim` | in a clearing whose camp is free | "Claim the camp" |
| `companion.idea.clearing` | an unclaimed clearing within 6 tiles | "Claim the camp {n} tiles {dir}" |
| `companion.idea.explore` | otherwise, a place within 6 tiles not visited, not 2+ levels above you | "Explore {place}" |

### Danger lines (kept, shown at once, any setting but Off)

`fallendown`, `blind`, `unconscious`, `bleeding`, `pain`, `paindropweapon`, `fire`, `debtshibadeath`, `bodyslamready`, `switchingimbuements`, `haul`, `rafttravel`, `grenade`, `freebound`, `device`, `wearcritter`, `enchromalite`: the existing texts, unchanged.

## Triage of the old tips

| Old id | Now |
|---|---|
| `alldeath` | replaced by `companion.first.death` |
| `askaround`, `hookrequiresofferassistance` | replaced by `companion.town.help` |
| `hookrequiresread` | replaced by `companion.town.read` |
| `hookrequiresexamine` | replaced by `companion.town.examine` |
| `shopping` | replaced by the market nudges |
| `advisemarketleave`, `leavedistrict` | replaced by `companion.market.leave` / `companion.town.leave` |
| `explaintravel` | replaced by `companion.map.move` |
| `dangerousapproach` | replaced by `companion.danger` |
| `orbheal`, `lowenergy` | replaced by `companion.rest` / `companion.fight.flee` |
| `strikediagram` | replaced by `companion.fight.strike.*` |
| `reactions` | replaced by `companion.fight.react.*` |
| `surrender` | replaced by `companion.fight.surrender.*` |
| `captive` | replaced by `companion.first.captive` |
| `paths` | replaced by `companion.first.soul` |
| `wear`, `consume`, `imbuements`, `reading` | replaced by `companion.first.clothing` / `.potion` / `.imbued` / `.readable` |
| `explainloot` | replaced by `companion.loot.sweep` |
| `explainquickexit` | replaced by `companion.inside.exit` |
| `attacksuccess`, `repositionorretract`, `combatlens`, `spelldata`, `explaingather`, `harvest`, `shadowstorage`, `fortify`, `claimstructure`, `tabintrigue`, `messagetoyou`, `shrine`, `craft`, `invocationcrystal`, `leavedistrictonmapupdate` | **Notes** |
| `calamityinfoafterreturn`, `superiorarmor`, `pylondefense` | **cut** (calamity) |
| `buystuff`, `howtoenter`, `howtoleave`, `chromaweaver`, `lootplsfrags`, `pinkexclamation`, `trymakeattack` | **cut** (no text) |

## Testing

- `UnitTestsCompanion.cs` (`UT_ONLY=companion`): each rule's line with and without its data; silencing; never the same id twice; two-wording fight help; the slow-down guard; ideas order; no `companion.*` text mentions the calamity.
- `LIGHTREALM_UITEST=companionrun LIGHTREALM_UISHOT=<dir>/x.png`: a real world; a new character in their town's market with fragments and no weapon idles, buys the cheapest weapon at 55 s, holds it at 80 s. Writes `companion_run.txt` (every line with its time) and a shot per line. Last run: intro 0 s, weapon.1 21 s, weapon.2 ("lead battle axe ... 61 fragments") 40 s, wield 63 s, leave 92 s.
- Prices and purses are said in fragments (the market's `*` value / one fragment's value, rounded up).

## Found while testing (2026-11-28, second pass)

- **Clearings.Holders ignored a loaded district's people** (they move from `DistrictArchitects` to `LoadedArchitects` on load), so a camp counted as unheld, and claimable, with its beast standing in it. Fixed: both lists are checked.
- **Striking from too far** only said "You wave your hands around, but you aren't close enough". The first fight starts out of reach, with no strike button yet; the companion now says to approach and pulses the Approach button (`fight.approach`, shared with the too-far hook in CommandProcessor).
- **The world is frozen while the player idles** (time moves when they act), so the stuck clock is real seconds, not game time. A fight never "starts without them".
- `companionrun` now goes market -> town -> world map -> the nearest clearing -> its holder, and stops after two swings. Last run: intro 0 s, weapon.1 21 s, weapon.2 40 s, wield 63 s, leave 92 s, town.help ("Aurorior Qorn ... 4 blocks north-west") 131 s, map.clearing 161 s, map.move 178 s, fight.approach 195 s.
- Unrelated, seed-dependent unit test failures seen: wars "division has no real soldiers", ai "hysteresis". Both pass on other seeds.

## Third pass (2026-11-29): the whole first stretch, played

- `companionrun` now plays market -> town -> world map -> clearing -> the first fight to the kill -> the menu (Paths pulses) -> channelling -> the camp claim -> hurt, the rest nudge (orb pulses) -> notes unlock ("Notes +1") -> the Notes screen -> the settings button. Shots of each.
- **Test speed:** `CompanionDirector.Speed` scales the companion's clocks (stuck timers, popup reading time, the gap between lines). It is 1 in the game, so every wait in the tables above is the real one; `companionrun` sets it to 6 (`LIGHTREALM_COMPANION_SPEED`), and logs times in game-equivalent seconds. A full run takes about 70 s instead of 6 minutes. A unit test checks the game's value stays 1.
- **Firsts re-check before they're said:** a first waits for the fight to end and for the gap between lines; by then it can be stale. "You took a soul... press Paths" is dropped if the soul's already spent; clothing / potion if they're gone from the bag; a captive if they've been tied up.
- **First kill was never said:** a death zeroes everyone's combat timer that same tick, and the fight was called over before the dead were checked. Fixed.
- **"Their things are on the floor"** only when the foe dropped something new (not the player's own pain-dropped weapon); otherwise `first.kill.clean`.
- **Settings button** always shows the current setting (it used to keep the text it had when the options file loaded); its words are in the language file (`companion.setting`, `companion.mode.*`).
- **The Exposure note** has its own general wording (the tip it came from named one body part).
- Last run (game seconds): intro 0, weapon.1 20, weapon.2 39, wield 63, leave 92, town.help 134, map.clearing 162, map.move 179, fight.approach 199, fight.react 216, first.kill.clean 285, Paths pulse 296, first.claim 320, first.channel 338, rest 359 (+ orb pulse). Unit tests: 195 passed, 0 failed (companion: 15).
