# Multiplayer testing: findings and fixes (2026-11-15/16)

All of this is uncommitted on `realmwalker`. Everything below is fixed in the source unless marked **open**.

## Bugs found and fixed

### Real multiplayer bugs (would hit players with or without the Timeline)
| # | Bug | Fix | Where |
|---|-----|-----|-------|
| 1 | Clicking an item in the scene / Objects list picked it up, dropped it or took it **on the clicking copy only** | Routed through a new `items` action | `Game1.PickUpItems/DropItems/TakeItems`, `TurnActions.InterceptItems` |
| 2 | A stale "trying to leave" flag (set by an earlier push at the edge, never cleared) let **one player drag the whole party out** of a district | Walking back in / any other action clears it; leaving also requires everyone to stand on an edge block, outside | `Architect.Move`, `TurnActions.Apply` |
| 3 | The **rupture map softlocked** multiplayer (nobody's turn, nobody could act) | It's now a replayed screen like the other prompts | `TurnActions` Replay/Turn/Wait states |
| 4 | "Pick up" / "drop" decided whether to show the "how many?" prompt by **comparing display names**, which are refreshed lazily and from local-only code, so one copy opened the prompt and another didn't (turn split between copies) | Compare type + materials (what the prompt then picks) | `CommandProcessor.SameStack` |

### Timeline bugs (found while testing it)
| # | Bug | Fix |
|---|-----|-----|
| 5 | A claim ordered before an in-flight action **deadlocked the queue** | Overtaken actions take the turn back (same point on every copy), dropped only when they can't |
| 6 | With 3 players acting, input kept getting thrown away (party never left its first district) | Same as 5 |
| 7 | Group travel handed turns to frozen characters → **world ran on with nobody acting** | Timeline steps aside during group travel; a frozen character that acts is put back in the present |
| 8 | The party screen hands the turn to the next character without the turn loop → frozen characters could get it | `Timeline.AfterStep` |
| 9 | **World-map softlock**: a catch-up turn swallowed every map cycle; frozen players came back weeks "behind" | Leaving a district settles everyone into the present; Timeline is off on the map |
| 10 | At the cap, a **prompt (message, reaction, "how many?") couldn't be answered** and nobody could catch up → permanent lock | The cap only blocks picking a new action on the party screen |
| 11 | A claim landing while the turn-holder had their **own screen open** (trade, crafting, editor, party management, imbuements) fit on one copy and not the others → turn desync | Own screens count as the party screen for claims; the claim closes the screen |

## Open
- **`liquify` aimed at another player** (and one similar case after crafting): the command's cooldown differed on the sending copy. Not reproduced since; it may share bug 4's cause (local name/prompt state). The command-apply trace (`trace: cmd #N ... returned ... cd a->b`) is in every build now, so if it happens again both copies' logs show where.
- Summons/companions still run on the world clock (not their owner's timeline).
- Loading a multiplayer save starts with the Timeline off.

## Known harmless per-player fields
Typing a command writes `Architect.Prompt`, `SavedPrompt`, `PreviousPrompts`, `PromptIndex` and `Association.RanCommands` on the typing copy only. They are UI/history (the command itself travels as an action), so they differ between copies by design; the detector ignores them.

## Test tools added
- `LIGHTREALM_MP_LOCALCHECK=1` (`MpLocalCheck.cs`): fails any input that changes the shared world on one copy without an action. ~15,000 inputs checked across all sweeps: the only real catch was bug 1's class; everything else was the harmless fields above.
- `LIGHTREALM_FUZZ_SWEEP=1`: every key, button, click-grid point and entity right-click on every screen reached; `SWEEP coverage` line in the log.
- `LIGHTREALM_FUZZ_STATES=1`: tours every non-party-turn screen (prompts, trade, crafting, editor, party/imbuement management, options, rupture, world map, gathering).
- `LIGHTREALM_FUZZ_TRAVEL=1`: town districts, disturbances, gathering, leave/arrive-together checks.
- `LIGHTREALM_FUZZ_LONEWALK=1`: one player pushes at the edge alone; the party must never leave.
- `Tools/tlsuite.sh BUILD OUT [TURNS]` runs every mode; `Tools/input_audit.py` lists all 466 input sites by screen (`Docs/mp-input-audit-raw.txt`).
- `MPRUN_TIMEOUT=seconds` for longer runs; `LIGHTREALM_RESOLUTION=WxH` for resolutions.

## Coverage reached
Swept at 1280×720, 1366×768, 1280×800, 1600×900, 1920×1080, 2560×1440 and 3440×1440: party screen, reactions, world map, gathering, party management, imbuements, and the drop/place/take/pick-up prompts. Trading and crafting were entered (crafting needed a forge placed) but not fully swept; the appearance editor was not reached before the session ended.

## Round 2 (play-style testing, 2026-11-16)
Fixed:
- **Freeze:** the turn loop's `continue` on an attack from a dead attacker re-ran the same character forever (no crash report). Now the attack is dropped and the loop moves on. `HangWatch.cs`: a frame stuck 10 s, or a turn loop past 2,000,000 passes, writes `LightrealmData/crashreports/hang_*.txt`.
- **Facing** in combat no longer depends on who is looking: anyone with a target on screen faces it; engaged party faces the enemy side, hostiles the party.
- **Other players' prompts** (reaction, reply, "how many?", rupture map) aren't shown on your screen any more: you see your own normal view with a "waiting for them to ..." banner.
- **"You ..." lines** from another player's action read "Name ..." on your screen (verb conjugated; "you/your" later in the line become "they/their"). Done where every log line is created (`TextStorage`), so no path is missed.
- **One player's game menu / item popup opened on everyone's screen** (`game_menu`, item pickup popups). Now only on the acting player's screen (`Game1.LocalUi`).
- **Single-player party tips** ("each member takes turns", the lock, dismissing members) no longer show in multiplayer.
- **Turn-order strip** stays over the scene (chips narrow) instead of running over the log and objects panels with many fighters.
- Test harness: clicks are injected before the wheel and action bar read the mouse (they never saw test clicks before); PLAY mode targets what's drawn in the scene.

Noticed, not changed:
- Combat anywhere puts every player into strict turns, even players on other blocks (the original Timeline design).
- ~~Party narration (e.g. a friend's fight on another block) fills everyone's log~~ - fixed in round 3.
- A held shock mine shocks every 10 cycles (+200 blindness each) - huge blindness if carried long; same in single-player.

New test tools: `LIGHTREALM_FUZZ_PLAY=1` (plays through the real UI: wheel, strike diagram, spells, pad, doors, travel) with `LIGHTREALM_PLAY_SHOTS=dir` (every copy screenshots the same moments); `Tools/pair_shots.py SHOTS OUT` puts the players' screens side by side; `YOULINE` lines in test logs flag second-person lines from other players' actions.

## Round 3: who sees which log line (multiplayer only)
Every log line is a `TextStorage` in the one `Game1.Announcements` list (via `Game1.MakeObservation`, `CommandProcessor.MakeObservation`, `AnnounceToParty` on characters and objects, or a direct `new TextStorage`). Every copy still writes every line (tests and "recently mentioned" read the list), but `LogSight.cs` marks a line `Unseen` on a screen when it happened where none of that player's characters are, and the log skips it. Single-player and party mode are unchanged.
- Where a line happened: the announcing entity (AnnounceToParty) > the command's executor > the multiplayer action's player > the character the turn loop is updating > the line's first subject with a place. No place (votes, the map, notices) = everyone sees it.
- Seen: same block and the same side of a room's walls; a character that just moved is also seen from where it was (so people in a room see someone leave). A line whose source or subject is your own character always shows.
- Blindness in multiplayer goes by your own characters (all blind), not by whoever has the turn; the lines are flagged and come back when you can see, as in single-player.
- Also fixed: trimming the log past 400 lines left `AnnouncementsLastTick` past the end, so new lines skipped the blind check for a while.
- Test trace: `SIGHT hidden/shown ...` lines in multiplayer test logs. Two play runs: a fight on another block was hidden from the other player, a merchant's chatter inside a room was hidden from the player outside, and a room exit showed to both.

## Round 4: per-screen scenario tests (2026-11-16)
`MpScenarios.cs` (`LIGHTREALM_SCEN=name,name,...` or `all`, inside a `LIGHTREALM_MP_FUZZ` session): each scenario plays one situation through the real interface and checks behaviour, not just agreement. World setup goes through a `test` action so every copy applies it at the same point. Output: `CHECK <scenario> PASS/FAIL: ...` and `SCEN results` lines. Scenarios: reaction, message, cap, pickup, party, trade, craft, rupture, charedit, gather (gather also checks the host's autosave and that the save reads back).

Game bugs found and fixed:
- **Crafting took no time in multiplayer** (single-player: 600 cycles). The craft action now costs the minute and shows the crafted item's card on the crafter's screen only.
- **"Pick up all" cost a cycle per item** (300 fragments = 30 s ahead). A stack pick-up or drop now takes at most 5 cycles.
- **Messages reached a player behind in time immediately.** A message now waits until the receiver's own clock reaches the moment it was said (`Message.SentCycle`, `Timeline.MessageDue`).
- **Gathering was the host's call alone.** It's now a vote (`GatherVote.cs`): S / Stop and Gather to ask to gather, X / Leave to ask to leave; it happens when every player has asked; asking again takes it back.
- **At the cap, nothing could be opened** (the menu, Manage Imbuements, Manage Party, Edit Appearance were greyed). These take no time, so they stay usable at the cap.
- **The Timeline bar disappeared on trade/crafting/editor/party/imbuement screens.** It's drawn over them now.
- **The rupture aimed at the map's corner** (0,0, void) in any game that hadn't used the world map, so it hit nothing. The aim now starts where the caster stands (single-player too).
- **A rupture that consumed the caster's own region locked the game on the rupture screen** with a dead caster; every Enter set it off again (and an empty party crashed on `Architects[0]`). The game now moves on (or to the death screen). Single-player too.
- Banner: other players now see "waiting for them to choose how many" / "to aim the rupture".
- Test windows read the real mouse and keyboard even off-screen (your clicks elsewhere took turns in tests). Test runs now ignore real input.
- Saves: the new per-player log flags are `[NonSerialized]` (old saves would otherwise fail to load).

Verified working: reaction only for the defender, others covered with "waiting for them to react" (both Timeline on and off); reply screen only for the receiver; party management can't touch another player's characters, own companion can be rested/restored, own main can't be benched; trading takes no time; the cap holds against mashing and the catch-up with "wait" works; editor with dyes/fragments/clothes kept the copies identical; travel fuzz (10 arrivals, events, gathering by vote) clean.

Not done: loading a multiplayer save into a new game; summons on the player clock.

Follow-up (your calls, done):
- Debtshibas: an instakill by design - unchanged.
- **A rupture destroys every party member in the area it consumes** (it took only the caster). Tested: a rupture at the party's feet killed both characters and both players went to the death screen together.
- **The settings menu no longer stops the game** in multiplayer: every other frame runs the screen under it with the player's input held for the menu (`Game1.BeginBackgroundFrame`). Tested: the host sat in the settings while the joiner played; the host's copy applied #3 -> #12 and the world moved 71 cycles; closing it went back to the game; copies identical.

Still open: in Explore, a message waits silently until its receiver acts (nothing tells them it's there).

## Round 5: from your two-client playthrough (2026-11-16)
- **New-item card** (pike etc.): every copy built it, but only part of it showed; the OK button appeared on both screens and only worked on the picker's own turn. Now the card is made on the picker's screen only, drawn over everything, and OK / Space closes it at any time (`Game1.ShowItemCard/DrawItemCard/CloseItemCard`). Scenario `itemcard`: passes.
- **Approach Cautiously greyed** for whoever wasn't the host (the generic lock); the vote buttons stay live until you've answered (`TurnActions.ButtonLocked`). The travel fuzz now fails if they're ever greyed for someone who hasn't answered.
- **Sweep Structure Loot** is a party vote now (`SweepVote.cs`): only when every player's character is in the same room, it starts once all have asked, and while it runs the Timeline steps aside (everyone into the present, strict turns) like group travel; afterwards exploring resumes in the present. Scenario `sweep`: passes.
- **Kick animation**: `kick` added to the rig lab (Attacks), exported; a strike with a foot or leg plays it instead of the arm's jab (`RigItem.Kick`).

## Round 6: from your single-player run (2026-11-16)
Fixed:
- **Fourth inspiration button**: buttons register themselves for good; each new pick left the last pick's three drawn underneath. Old ones are removed now.
- **Shields** sort under Weapons, not Tools.
- **Music restarting**: the Play and New Game (Chronicle / Ascendant / Realmwalker) screens had no song, so the theme faded and restarted. They play the title theme now (so do the lobby screens).
- **Character search** tries 30 times (about two years of the world) instead of 10 before giving up.
- **F3**: a "SPLIT VIEW ON ... (F3 to turn off)" label at the top while it's on.
- **Clicks going through**: a button's click is used up for that frame (Offer Item's list no longer picks the item under the same click), and the scene's click-to-enter/pick-up ignores clicks while a command is being built.
- **Pedestal items**: containers are searched at any depth; an entry for something already gone says so instead of "no matching items"; the Objects list refreshes when anything inside a container changes. Scenario `nested` (list, right-click "Take from", left-click take, list updates): passes.
- **Items on surfaces** (pedestal, table, altar, racks, bookcase) are drawn on top of the furniture, spread evenly, and can be right-clicked there.
- **Blind**: animations aren't queued while you're blind (they all played at once afterwards).
- **Swipe overlay on hits**: rigged characters play the rig's "hit" recoil (synced to the strike's contact) instead; skipped if they're already reacting to that strike.
- **Shield and hand**: an off-hand shield is drawn over the body and the other arm (the hand showed through it).
- **Whip floating**: whips, scourges and chains hang from the hand (their guard angle) unless being swung, at rest and in the held/idle art.
- **Adventurers' gear in their bags**: NPCs arm themselves from their packs (weapon, shield; two-handed rules) when their kit is rolled and when they go for a target.
- **Isofractal theft**: taking anything in an isofractal place or a garrison, seen by an isofractal (you not hidden), marks you as an isofractal thief and that isofractal comes for you.
- **Consoles** never drop at fortresses, monuments or strongholds, and quests never pick a console that's at one.
- **Fortress guards**: fortresses get 3 construct guards, monuments 4 (they stay when the master is away).
- **Energy orb**: hovering it shows "Wait until healed" and "[ ] Auto heal after fights". Auto heal starts resting when a fight ends (no one after you), resting stops if you're attacked again, and in multiplayer the box is an action every copy applies. While anyone rests, the Timeline keeps everyone together in strict turns (resting is up to 1000 rest steps - it could otherwise carry the rester half an hour ahead). Scenario `heal`: 7/7.

Answers:
- **Beasts in lairs** (procgen structures): 3-5 per lair, one per room, level 2, a wild race of size miniscule..humanoid (at most humanoid-sized, so never more energy than a normal person), natural armor 0-3, no weapons or kits (beasts skip the enemy kit). One is a fair fight for a starting character; the danger is several at once, and a "wild creatures" disturbance brings 4-7 together.
- **Quests**: ideas in Docs/quest-redesign-ideas.md.
