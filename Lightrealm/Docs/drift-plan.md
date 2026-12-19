# Drift: design and implementation plan

*Revision 2 (2026-12-05), with the user's changes. Revision 1's handler roles, beats and support-level menu are replaced by the rules below.*

---

## 1. What Drift is

Drift ties you to a **faction** that already exists in the generated world. You are its newest recruit. It has a clear **agenda**, real **enemies**, and real **plans** (some of which worked). Its people give you jobs that push that agenda: foil a rival's plan, punish someone who wronged a member, free a captured member, take something back, bring someone into the fold, burn an enemy's building. How you do each job is up to you. Ask too many questions and you get spelled-out instructions (and, eventually, a beating).

The world isn't scripted. Every job is built from what is really there: real plans, grievances, captives and enemies.

## 2. Rules (from the user)

### Factions in the world
- **Unorganized factions buy a building in their base town** (an unowned house) and always **return to that base** after a plan, exploring, or anything else. Their members live there (HomeLocation = base, HomeStructure = the house).
- **Local AI:** when their district loads, members spawn **in their house** and **stay there** (like debtshibas in front of a market).
- **Organized factions** keep their bastion (room 1 of its first structure is the faction core).
- **Factions are stable.** They take losses but keep recruiting (much faster when short-handed), the leader is replaced when they die, and they don't fade away. Rarely, one dies out (every member dead at once, a catastrophe): a "dissolved" event is logged, and a new faction may emerge in its place.
- **Agendas.** Each faction has one clear agenda it pursues, stated in the introduction. Old values (order / resistance / enlightenment / rogue) map to agendas, and there are new ones (vengeance, dominion, restoration). Plans prefer targets that serve the agenda. Each faction also has a **rival**.

### Starting a Drift
1. Mode select: three stacked buttons (**Drift**, **Chronicle**, **Ascendant**); hovering one shows its description on the left.
2. Drift: pick one of **3 roles out of 5 presets** (kit + stat spread). The faction is chosen for you.
3. **Synopsis:** the faction's name, agenda and rival, and a short history, giving its most interesting and successful plans.
4. You enter **room 1** of the faction's house (or bastion). Your character is **purged**: all equipment, faction gear and loot, everything that isn't plain clothing, is laid on the floor of that room. The role's kit is laid there too. Picking it up is your first act.
5. The faction's **leader** (or the senior member present) is the one who gives jobs. Talking to them opens the job board.

### Jobs
- The board offers **2-4 jobs** at a time, each from a different problem the faction has.
- Each job starts with a **vague prompt** (one or two lines, in the giver's voice, with names). The map is marked to a last known location.
  - **"Say no more, {giver}, it will be done."** accepts it with only that much.
  - **"What?"** gives **more context and some direction** (where to go, who to ask, what counts as done). Then:
    - **"Say no more, {giver}."** accepts it.
    - **"Huh?"** gives **annoyed step-by-step instructions**. Then:
      - **"I've got it this time, {giver}."** accepts it.
      - **"I'm sorry?"**: **the giver attacks you.**
  - **"What else can I do..."** goes back to the list.
- An accepted job is a normal quest underneath (steps, obstacles, journal, map leads). The last step is always **"return to {giver}"**, and doing that finishes it.
- **Radius:** the first jobs are **within 8 tiles** of the faction core. After 4-6 jobs done the radius grows (8 → 14 → 22 → anywhere).
- **Danger:** the first 3 jobs have light obstacles (few guards, no gatekeepers or pylons, no lairs). It ramps up after that.
- **Help** is more at first (the full text of all three levels is written for early jobs) and less later (later "What?" says less), but "Huh?" is always available.
- Finishing a job writes a real history event ("{you}, of {faction}, foiled ..."). The giver comments on it. Foiling a rival's plan really foils it.
- **Faction members disagree** now and then, mentioned in passing (a line from a member when you come back). Never forced.

### Death
"Drift Again": a new Drift in the same world, in a different faction if one is available.

## 3. Job kinds

| Kind | Built from | Steps (quest objectives) | Agenda fit |
|---|---|---|---|
| **foil** | a rival faction's `CurrentPlan` | kill or capture an executor → return | all |
| **grudge** | a member's grievance (`Grievances`: who wronged them) | capture/kill the offender (+ recover the item if named and findable) → return | all |
| **rescue** | a member held captive | free → return | all |
| **reclaim** | an item stolen from a member / the faction (`StolenFromId`, provenance) | recover → return | restoration, rogue |
| **recruit** | a notable near the base not in any faction | persuade (join) → return | all |
| **raze** | a rival's house / outpost structure | raze → return | dominion, vengeance, resistance (after job 3) |
| **scout** | a rival's base or a plan's target location | reach → talk to someone there → return | first job fallback |
| **outlaw** | a bandit / low-reputation person near the base | capture → return | order |

Every target is checked when the board is made and when shown: alive, reachable (`QuestLocate.Reachable`), not part of another quest, within the radius.

## 4. Plan foiling (expanded)

Plans already fail when all executors are dead or held. Added:
- **Sabotage:** `Plan.Sabotage(by, how)`: a Drift foil job (or any code) foils the plan with a reason and credits whoever did it.
- **Executors yielded:** an executor who surrendered to someone counts as out of the plan.
- **Target gone:** a kidnap target who is dead or already held; a building to raze that's already burned; an item to steal that's gone.
- **Lost its head:** the group's leader is dead and fewer than two executors remain.
- Foiled plans are typed events (`plan_foiled`, actor = who foiled), and the faction counts `PlansFoiled`.
- Tests: each foil path on a built plan (`LIGHTREALM_UT_ONLY=drift`).

## 5. Code layout

| File | What |
|---|---|
| `Drift/FactionLife.cs` | houses for unorganized factions, members home, recruiting floor, leader succession, dissolution, agendas, rivals (called from `ManageFactions`) |
| `Plan.cs` | expanded `Foiled()`, `Sabotage()` |
| `Drift/DriftState.cs` | `World.Drift`: faction, giver, jobs offered/accepted/done, radius, history |
| `Drift/DriftSetup.cs` | choose faction, start building, presets, character, purge, synopsis, placement |
| `Drift/DriftJobs.cs` | job board: the kinds above → quest plans + the three text levels |
| `Drift/DriftDirector.cs` | tick, talking to the giver, completion events, "drift again" |
| `Drift/DriftScreen.cs` | the overlay: role cards, synopsis, job list, What?/Huh?/I'm sorry? dialog |
| `Game1.cs` | mode select rework, Drift states, first placement, dead button |
| `District.cs` | faction-house members spawn in their house and stay |
| `Architect.cs` | a Drift recruit is never an intruder to their own faction |
| `UnitTestsDrift.cs` | factions audit, foil paths, setup, board, dialog, completion |

## 6. Open (later)
- MP Drift: built. The host picks Drift on the mode screen; everyone joins the same faction as recruits (MultiplayerGame "driftprep"/"driftbegin"); job-screen choices are a shared "drift" action (TurnActions). Drift Again isn't offered in multiplayer (as Resume the Cycle).
- Calamity is never an agenda.
- Ascendant recruiting bug: fixed (WorldActionInitiator "recruitment", AscendantOps.ElevateCommoner).
