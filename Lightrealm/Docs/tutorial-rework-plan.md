# Tutorial rework

Status: plan (2026-12-05). Nothing built yet.

## The goal

The tutorial is three minutes of real play. It teaches how to **read** the world, **move** through it, and **do things to things**. Then it drops the player into Drift. Everything else is the companion's job.

**The rule:** if the companion can teach it, it isn't in the tutorial.

- **Show, don't explain.** Each step is one short line, and the thing it means pulses on screen. Lines like "Click X (top left)" go away; the pulse shows where X is.
- **Same voice as the companion.** The tutorial speaks through the companion popup (flame portrait, dark panel, same font). It is the player's first meeting with their companion, not a separate system.
- **It's a small job, not a lecture.** The player takes a job from a camp head, arms up, deals with a bandit, and walks out into the world. That is a Drift job in miniature, so the first thing they do in Drift is something they have already done.
- **Real combat, rigged to be won.** The fight uses the real rules, and the player takes much less damage.
- **About 3 minutes.** 12 steps, each settled by what the player does, never by "Continue".

## What's wrong with the current one

From `Game1.TutorialSteps` (40 steps, 34 shown after `TutorialSkipped`):

| Problem | Examples |
|---|---|
| Teaches things the companion already covers | Paths and channelling (`companion.first.soul`), the character screen, holding a weapon (`companion.market.wield`), energy and rest (`companion.rest`) |
| Teaches things nobody needs in minute one | Pinned actions, Examine, Pet, Ask name, Ask directions, Ask about X, Reposition, energy gained on kills |
| Too much text, too little showing | "Open your pinned actions, click "ask directions", then [NAME], then type "Mysterious Shiba Temple" and pick it." |
| Its own look | `gui/tutorial` texture box with centred text, 90-character wrap, a separate "Continue" button |
| Brittle progress | `ProgressTutorial(n)` is called from 60 places in 5 files; one missed input path and the player is stuck (`TutorialWatch` was added to patch the movement steps) |
| Slow to start | A full world gen plus 12 months of `ProgressDays`, then a hand-built camp. After that the player goes back to the title and generates **again** for a real game. |
| Ends nowhere | Step 40: "That is the tutorial. In a new game, turn on the companion for more help." |
| Fake combat | `TutorialSickness`: the mercenary has 5 max energy and always "sustains", so one hit ends the fight and no real reaction or exposure is ever seen |

## The entry: on Play, first time

The code already routes the first **Play** to `"tutorialask"` (`Game1.Update`, `mainscreen` branch) while `TutorialDone` is false. But `TutorialDone` sits in `gamedata.txt`, so after one "No" it never shows again, and the only other way in is a "Play Tutorial" button on the world-gen screen (`TutorialFromWorldGenScreen`). That is the "nested deep in the menus" part.

The new flow:

1. **Play**, with no `TutorialDone` in gamedata, goes to the intro card before anything else, before the world-gen screen and the mode screen.
2. The intro card (same backdrop, centred):
   - "Lightrealm is a complex game with hundreds of commands and systems."
   - "A brief 3 minute simulation is advised to assist with the absolute basics."
   - Buttons: **Play the simulation (3 min)** / **Skip, I know what I'm doing**
   - Small line under them: "You can replay it from the main menu."
3. Either button sets `TutorialDone`. Skip goes on to the world-gen screen as now.
4. A small **Tutorial** button on the main menu (beside Credits) replays it. The `TutorialFromWorldGenScreen` button is removed.

New text ids: `tutorial.intro.1`, `tutorial.intro.2`, `tutorial.intro.start`, `tutorial.intro.skip`, `tutorial.intro.replay`. Old `game1.lightrealm_is_a_complex_game_with` / `game1.a_brief_simulation_is_advised_to` are removed.

## The script

The place is **a camp at the edge of the plains**: a firepit block, a **storehouse**, the camp head, a sleeping shiba, and an **old shrine** two blocks east with a bandit in it. Names come from the world (`[camp]`, `[head]`, `[bandit]`, `[weapon]` below).

Each step has: a line, what pulses, what finishes it (checked every frame from the world's state, like `TutorialWatch`, so any input path works), and a hint if the player is stuck.

| # | Teaches | Line (companion voice) | Pulses | Done when | Stuck hint (12 s idle) |
|---|---|---|---|---|---|
| 1 | Who's talking, the scene | "I'm the flame that follows you. That's you in the middle, and that's [camp] around you. [head] runs it." | the player, then `[head]` | auto, after 5 s or Got it | none |
| 2 | Moving | "Use the arrows by the map to walk over to [head]. Every step takes a moment." | move pad toward `[head]` | on `[head]`'s block | "One step east." |
| 3 | Commands at things | "Right-click [head] to see what you can do with them." | `[head]` | the interaction wheel opens on `[head]` | "Right-click, not left." |
| 4 | Talking, job dialog | "Ask for work." | the "ask for work" option | a job accepted in the real Drift job dialog | "Pick whichever answer you like. They all work." |
| 5 | Entering | "Your gear's in the storehouse. Click it to go in." | the storehouse | inside it | "Click the storehouse in the scene, or in the list on the right." |
| 6 | Objects, choice | "Take one. Click it in the Objects list on the right." | the weapon rack items | any weapon carried | "Click a weapon's name on the right." |
| 7 | Holding | "Carried isn't held. Open Menu, then click the [weapon]." | Open Menu, then the item | weapon held | pulse again |
| 8 | Leaving a building | "Path to Exit takes you straight out." | Path to Exit | outside | "Top right." |
| 9 | Moving to a goal | "The shrine is two blocks east. Walk there and go in." | move pad east, then the shrine | inside the shrine | "Follow the glow." |
| 10 | Reactions | "[bandit] is swinging at you. Pick how you take it. Each number is your chance it works." | the reaction buttons | a reaction picked | "Any of them. Go with the biggest number." |
| 11 | Striking | "Hold your [weapon] button and drop it on [bandit]. Glowing parts are exposed." | the strike button, the exposed part | first strike landed | "Drag, don't click." |
| 12 | Leaving the district = the world | "Job done. Walk off any edge of the map. That's how you step out into the world." | move pad toward the nearest edge | off the edge: the tutorial ends | "Any edge works." |

Notes on the script:

- **One info line during the fight**, shown once, not a step: the first time the player is hit, "That orb's your energy. If it runs out, you're done. It comes back after a fight." (pulse the orb).
- **A choice at the end of the fight.** When `[bandit]` drops to 35% they falter (scripted), and the existing surrender line fires: "[bandit] is about done. "Demand surrender", or finish it." Both end the fight. If they yield, the companion says the existing `first.captive` line and the player can leave them. This is the one decision that matters, and the player makes it.
- **The weapon rack is a choice too:** a shortsword, a spear and a mace. Nothing explains the difference. The player just picks.
- **The shiba is a secret.** Nothing mentions it. Right-click it and "Pet" is there. It's the only thing in the camp that rewards poking around, and it shows the world holds more than the steps.
- **The camp head's job dialog is the real `DriftScreen`** with one fixed job, so "Say no more" / "What?" / "What else can I do..." is learned here and recognised in Drift.
- Step 7 stays because combat follows right away and an unheld weapon would ruin the fight. If the auto-hold question below is answered "auto-hold", step 7 goes and it's 11 steps.

### Cut, and who teaches it now

| Old step | Now |
|---|---|
| Pinned actions (CTRL-click) | Nobody needs it in the first hour. Companion idea or Notes later, if anything. |
| Examine | `companion.fight.exposed` (exposure is pulsed in step 11) |
| Pet the shiba | The secret above |
| Ask name, Ask directions, Ask about X | Drift's directions mark the minimap. **Check:** is there a companion nudge for "can't find the job's target"? If not, add `companion.drift.directions` ("Ask anyone here for directions to [place]."). |
| Observations Log (3 steps) | Step 1's pulse only; the log speaks for itself |
| Reposition | Companion fight lines. **Check:** add `companion.fight.reposition.1` if none exists. |
| Energy on kill | Cut |
| Character screen, Paths, channelling | `companion.first.soul`, `companion.first.channel` |
| Travel map | `companion.map.move` |
| Resting | `companion.rest` |

## Looks: the companion popup, made sticky

Companion popups go by themselves after reading time (`Companion.ReadTime`). Tutorial steps need to stay up until they're done.

- Pull the drawing out of `Companion.Draw` into a shared `CompanionPanel.Draw(sb, text, fade, showGotIt, timerFraction)`. `Companion` and the tutorial both call it.
- Tutorial steps draw with no timer bar and no "Got it" (except step 1). They fade to the next line when done.
- The hint replaces the line in place (a short flash on change), never a second popup.
- While the tutorial runs, ordinary companion popups are held, except the fight lines it uses (surrender, captive). The orb line is the tutorial's own.
- The pulse renderer in `CompanionDirector` (`Pulse` keys and `PulseAt` entities) becomes callable from outside (`CompanionDirector.Highlight(key)` / `Highlight(entity)`). The tutorial adds keys it needs: `wheel:<option>`, `object:<id>`, `pathexit`, `reactions`.
- `gui/tutorial` texture, `TutorialContinue` button and `TutorialLogic()` are deleted.

## Code plan

### 1. `Tutorial/Tutorial.cs`: the step machine

Replaces `TutorialPhase`, `TutorialSteps`, `TutorialSkipped`, `ProgressTutorial`, `TutorialWatch`.

```csharp
class Step {
    string Id;                      // "tutorial.step.move"
    Func<Architect, string> Line;   // filled from the world (names, weapon)
    Func<Architect, Highlight> Pulse;
    Func<Architect, bool> Done;     // read from world state every frame
    string HintId; double HintAfter = 12;
}
```

- `Tutorial.Update(me)` runs every frame (where `TutorialWatch` runs now): checks `Done`, moves on, runs the stuck clock (real seconds, paused while a menu or popup is up, same as the companion's).
- **No `ProgressTutorial(n)` calls anywhere.** All 60 current call sites go. Every step is finished by state ("on the head's block", "weapon held", "inside the shrine"), so nothing depends on which button the player used.
- `Tutorial.Active` replaces `TutorialActive`; `TutorialDone` stays (gamedata).

### 2. `Tutorial/TutorialWorld.cs`: the camp

Moves the setup out of `Game1.Update` (`generatingworld`, the `if (TutorialActive)` block).

- One district: the player at the west edge, `[head]` one block east, the storehouse on the head's block (weapon rack: shortsword, spear, mace), the shiba by the fire, the shrine two blocks east.
- Uses the generated world's races and materials. Tutorial-only things (the shrine's name, its history line, the name catalogue entries) are removed when the tutorial ends (see step 6).
- `[head]` gets a fixed job through `DriftJobs.Build` (or a small `DriftJobs.Fixed(...)`) so the real dialog runs.

### 3. Combat: real, but safe

- Remove `TutorialSickness` from the bandit (it forces "sustain" and sets max energy to 5). The bandit fights with the real AI.
- `Tutorial.Protect(player)`, checked where damage lands on the player:
  - incoming damage x0.35;
  - energy never drops below 30% of max;
  - no limb loss, no blindness, no pain weapon-drop, no bleeding.
- The bandit: level 1, a plain weapon, ordinary max energy, so the fight lasts about 3 to 4 exchanges. At 35% energy they falter (`Surrender` faltering state), which brings up the surrender choice.
- Morale off for the bandit (no fleeing out of the tutorial).

### 4. Entry and exit

- `mainscreen`: first Play goes to the intro card (today's `"tutorialask"`, new text and buttons).
- Main menu gets the **Tutorial** button; `TutorialFromWorldGenScreen` goes.
- **The end:** walking off the camp's edge shows one line, "You're ready. Into the Drift.", then goes straight into Drift (see the decision below). `TutorialDone = true`; `ModePicked` is left alone, so the mode screen still marks Drift "Start here".

### 5. Companion gaps

For each cut step whose row above says **Check**, confirm the companion line exists and fires in Drift. Add any missing lines to `CompanionDirector` with `companion.*` ids, following the companion rules (concrete, silent once discovered, never the same text twice).

### 6. Language file

- New `tutorial.*` rows at the end of `Content/lang/English.xlsx` (`LocTool addtsv`): intro (5), steps (12), hints (12), the orb line, the end line.
- Remove the 40 old step labels and the two intro ids (`LocTool remove`), then `LocTool check`.

### 7. Tests

- `UnitTestsTutorial.cs` (`LIGHTREALM_UT_ONLY=tutorial`):
  - every step's `Done` is reachable by at least two input paths (button, typed command, wheel, double-click) where they exist;
  - the player's energy never drops below 30% across 200 simulated fights with the bandit;
  - the bandit always falters before dying;
  - both surrender answers end the fight and step 12 starts;
  - after the end, no tutorial entity, name or history line is left in the world.
- `LIGHTREALM_UITEST=tutorialrun` (like `companionrun`): plays it through the real loop at human pace, a screenshot per step, writes `tutorial_run.txt` with game-equivalent seconds per step. Target: under 3:30 total.

## "What don't players know?": finding out

There is no way to know from the inside. So the tutorial measures itself.

- **Step log.** Each run writes `Documents/.LightrealmData/tutorial_log.txt`: seconds per step, hints fired, clicks that hit nothing, right-clicks vs left-clicks on the target, and where the player quit. The log is local only and nothing is sent anywhere.
- **Blind playtests.** Give it to 2 or 3 people who've never played. Say nothing. Read their logs. Any step where a hint fired for most of them needs a better pulse or a different line. Any step over 30 s is a hidden mechanic.
- **The input audit.** Inputs a new player can't guess, each needing either a step, a pulse, or a companion line:

| Input | Covered by |
|---|---|
| Right-click opens the interaction wheel | Step 3 |
| Strikes are dragged onto a body part, not clicked | Step 11 (hint: "Drag, don't click.") |
| Carried isn't held; holding is in the menu | Step 7 |
| Walking off the district edge opens the world map | Step 12 |
| "Path to Exit" | Step 8 |
| The energy orb is health, and clicking it rests | Orb line in the fight; `companion.rest` |
| `?` explains reactions | Pulse on the reaction screen only |
| TAB holds the character screen | Companion (`first.clothing` says "Open the menu") |
| Typing commands in the prompt (and Up for history) | **Nobody.** Decide whether it needs a companion Note. |
| ESC menu (companion settings, save) | `companion.menu.idle` |
| CTRL-click to pin | Nobody, on purpose |

## Order of work

1. `Tutorial.cs` step machine and `CompanionPanel` (no content yet); delete the old step code and all `ProgressTutorial` calls. Build.
2. `TutorialWorld.cs` camp; steps 1 to 9.
3. Combat protection, the bandit, faltering, steps 10 to 11, the surrender choice.
4. Entry card, main-menu button, the end and the Drift handoff.
5. Language rows, removing the old ones.
6. Companion gap lines.
7. Unit tests, `tutorialrun`, step log.
8. Blind playtest, then tune lines and pulses from the logs.

## Decisions

| Question | Recommendation | Why |
|---|---|---|
| After the tutorial, Drift in **the same world** or a **fresh one**? | Same world | The player has already waited for one world gen. Going back to generate again breaks the "thrown straight into Drift" feel. Risk: tutorial leftovers in the world (entities, names, history line); the cleanup test covers it. Fallback: fresh gen with Drift preselected. |
| Auto-hold the first weapon picked up? | No, keep step 7 | Holding is a "stupid mechanic" players won't guess, and the companion only covers it in markets. |
| Damage scale and floor | x0.35, floor 30% | The player loses energy, sees the orb drop, and can't lose. Tune from the logs. |
| Keep the shiba secret? | Yes | Costs nothing and is the only exploration reward in 3 minutes. |
| Teach typed commands? | No, a companion Note | It's an alternative input, not a basic one. |
| Multiplayer | Single player only, as now | A first-time player isn't hosting. |

## Risks

- **Old step calls in `Architect.cs`, `CommandProcessor.cs` and `PathScreen.cs`** (non-Game1 `ProgressTutorial` / `TutorialPhase ==` checks). Removing them must not change normal play; each one is checked by reading it before removal.
- **`TutorialSickness` and `PlayingTutorial`** also gate morale, NPC chatter, association joining (`Association.cs`) and tips (`Game1` around `SeenTips`). Removing them needs the same gates kept for tutorial NPCs through `Tutorial.Active` checks.
- **Reusing the world for Drift:** `UniqueNameCatalogue`, `HistoricalEvents`, `LoadedArchitects` and the tutorial location must be cleaned, or Drift can pick the camp head or the bandit as a faction member or job target.
- **Damage protection** has to be on the single path every damage source uses (strikes, thrown objects, spells, fire), or something leaks past the floor. The 200-fight test checks strikes only; fire and thrown objects are kept out of the camp.
