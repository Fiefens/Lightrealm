# Lightrealm onboarding: an over-analysis

*2026-12-06. A review of every system that brings a new player in, checked against what writing on complex games says about teaching players and keeping them. Based on the code and docs as they are on the `realmwalker` branch (uncommitted work included). No new playtest was run for this report, so every judgement about "how it feels" is a prediction. The one sure way to test it is the blind playtest in section 7.*

---

## 0. The short version

Lightrealm's onboarding has improved a lot in two weeks. The pieces built since 11-28 (the companion rework, clearings, threat tiers, the death recap, the 3-minute tutorial, Drift with role cards, journeys) line up closely with what the research recommends. Several of them are better than what most indie games in this genre ship with.

**The single biggest problem is not in any one of those pieces. It is what's missing between them.** Lightrealm teaches in three ways: a 3-minute script, nudges when you are stuck, and a lesson when you die. It has **no place a player can go to look something up.** The Notes/Guide screen and the Idea chip were both removed. Meanwhile the game has about 170,000 lines of C#, 16 paths, about 200 recognised command phrases, 13,000 text rows and its own vocabulary (fragments, prisms, vitalium, souls, channelling, exposure, Intrigue, Nearby Sentients, vessels). Every complex game that succeeded with a wide audience (Crusader Kings III, Victoria 3, Dwarf Fortress on Steam, Caves of Qud 1.0) has a reference layer: an encyclopedia, nested tooltips, a wiki it can point to. Lightrealm has none.

| Area | Grade | One line |
|---|---|---|
| Death and failure (recap, one lesson, Drift Again) | **A-** | Close to best practice. Failure explains itself and the world goes on |
| Threat and danger readability (tiers, rings, "Enter anyway?") | **B+** | The right idea. The "Deadly" tier is miscalibrated, and it's single-player only in places |
| Drift as the first real mode | **B+** | A clear goal, a faction and diegetic help levels. The weak spot is what happens when no story binds |
| Tutorial (12 steps, 3 min) | **B** | Short, done by acting, safe fight. Teaches a few frictions instead of removing them |
| Companion (stuck nudges, firsts, fight help) | **B** | Smart pacing and rules. It tells you *how*, rarely *why*, and only fires when something goes wrong |
| First 2 hours of difficulty (clearings, potions, surrender) | **B-** | Much better than before. Permadeath plus a steep combat model is still a cliff |
| Vocabulary and interface friction | **D+** | Jargon everywhere, and a few mechanics no one would guess (carried isn't held, drag to strike) |
| Reference layer (look it up yourself) | **F** | Doesn't exist since Notes/Guide went |
| Measuring what new players do | **C** | The tutorial step log exists. Nothing covers the first two hours, and there's no sign it's been used on strangers |
| Multiplayer newcomers | **D** | The tutorial is single-player only, and a friend's invite is a common way in |

---

## 1. What the research says makes complex games stick

These are the principles the rest of the report measures against. Sources are at the end. Where a claim is my own reading of a source rather than the source's words, I say so.

### 1.1 The player only plays the game in their head
Tynan Sylvester (RimWorld) calls this the **Player Model Principle**: "The whole value of a game is in the mental model of itself." Any simulation that never reaches the player's mental model is wasted work. Big connected systems turn into a "hairball" whose interesting results nobody notices. His measure is **story-richness**: the share of interactions the player finds interesting, not how much is simulated.

*For Lightrealm:* the history sim, factions, relations, provenance and plans are the game's big strength, and also its biggest risk. They matter only to the degree that the player *sees* them.

### 1.2 Clarity beats cleverness
Subset Games (Into the Breach): "sacrifice cool ideas for the sake of clarity every time." They cut weapons that playtesters couldn't understand. Three sentences of tooltip text failed where a small animation of the effect worked. Damage indicators that the developers found clear confused new players. **Telegraphing enemy intent** is the core of the game's readability.

### 1.3 Teach by doing, in short pieces, in the order the player needs things
- Josh Bycer (*Tutorial Design for Multi-System Games*): multi-system games should teach **by importance, not by complexity**. Explain each key mechanic's **what, how and why**. Most open-ended games skip the *why*. Hold back systems early, and space the lessons out until the player needs them.
- GDevelop's summary of cognitive load theory: people read about 20–28% of the words on a page (a Nielsen Norman figure they cite). Keep instructions short. Show the prompt at the moment it's needed (the "Space = Jump at the first gap" example).
- Celia Hodent (*The Gamer's Brain*, GDC 2016): onboarding is UX. Cut extraneous load (interface, jargon) so players can spend their attention on the real thinking (germane load).
- Daniel Cook (Lost Garden, skill atoms): each skill is a loop of **action → simulation → feedback → model update**. Skills chain, so if one atom fails ("I didn't know I had to hold it"), everything after it in the chain fails too.

### 1.4 The tutorial matters, but it isn't the whole first session
Paradox's 2024 CK3 tutorial rework (Martins & Zetterman):
- Telemetry showed the tutorial affected retention, but *finishing* it was not a big factor in whether people kept playing.
- The old tutorial had 67 text boxes. The new one kept about a third.
- **Progressive disclosure:** only part of the interface is shown at first.
- After the linear part, a few **narrative events** introduced common mechanics, with tooltips explaining them in context.
- They fought the "curse of knowledge" by playtesting on staff from *other* teams.
- They kept the old tutorial in the game to compare the two by telemetry.
- Their key line: "This isn't something we do by making our game mechanics simpler or easier."

CK3 and Victoria 3 are praised above all for **nested tooltips** that work as a glossary (hover a term, get its explanation, hover a term in that).

### 1.5 Failure has to teach, and the world has to go on
- **Hades:** every death moves the story forward, and NPCs comment on what just happened. Failure becomes something players *want* to come back from.
- **Darkest Dungeon:** a wiped party is a story beat, not a reset (PopMatters).
- **Slay the Spire:** reviewers repeatedly say a loss still leaves you with something learned, and it rarely feels unfair.
- **Kenshi:** brutal on purpose. Its developer says too many games let players win. Players who die fast often cite that as what hooked them, but guides steer new players to the gentlest start. *The lesson I draw:* harshness sticks when the player can see why they lost and the world keeps the story.

### 1.6 Stories players retell are why these games last
Sylvester again: **apophenia**. Players read more story into events than the simulation contains, especially with named characters and stakes of life, death and relationships. RimWorld's best-known stories are player write-ups: forum posts, screenshots, diaries. Dwarf Fortress is the same. *For Lightrealm:* the game already writes history lines about the player. That is the raw material for this.

### 1.7 Knowledge as progress
Outer Wilds: the only progression is what the player understands, and each discovery feels earned because nothing hands it to you. *For Lightrealm:* the shiba secret and hidden journey ways are in this spirit.

### 1.8 Fun is learning
Raph Koster, after Chris Crawford: fun is the feeling of the brain absorbing patterns. Once the pattern is learned, boredom follows unless new patterns arrive. *For Lightrealm:* the depth is a strength **as long as each new layer arrives once the previous one is learned.**

### 1.9 Where players drop off
- Bycer (*Achievement Analytics*): even acclaimed games lose players early. Hollow Knight lost 26% before the first charm and 32% by the first boss. Dark Souls 3 lost 18% at the first boss. Spikes in drop-off point to pain points in the design.
- Darkest Dungeon: about 57% of players earned the tutorial-completion achievement (GameSkinny, an old figure).
- Steam's **2-hour refund window** means the first two hours are effectively the demo. (The coverage found is about short games being refunded. It has no data on retention.)
- Dwarf Fortress (2022), Caves of Qud (2024) and CK3 all added or rebuilt tutorials late, after years of being "for the dedicated." Reviews of DF's tutorial were mixed ("covers the basics of basics"). Qud's was credited with getting players "to the good stuff" faster without cutting depth, and it came alongside a 20-minute intro video from a known YouTuber.

---

## 2. The systems, one by one

### 2.1 The first-Play intro card
**What it is:** On the first Play, a card says "Lightrealm is a complex game with hundreds of commands and systems. A brief 3 minute simulation is advised to assist with the absolute basics." It offers Play / Skip, and the tutorial can be replayed from the main menu.

**Strengths**
- It's *on the path*. Before, the tutorial was hidden behind a world-gen screen button.
- It's honest about length (3 min), and the time cost is low enough that most people will click it.
- Being replayable from the menu is the right safety net.

**Weaknesses**
- **The first sentence the game says to a new player is a warning.** "Hundreds of commands and systems" frames the game as a burden before the player has touched it. CK3's stated aim is the reverse: make it learnable without making it simpler. Something like "Lightrealm is a big world. Three minutes here will get you walking, talking and fighting" sells the same thing as a promise.
- "Simulation", "advised" and "assist with the absolute basics" are stiff, formal words in what is otherwise a warm companion voice.
- "Skip, I know what I'm doing" is aimed at returning players, but a genuinely new player who skips (many do by habit) gets **no** basics at all. Nothing later catches a player who skipped. See 2.3: the companion intro line doesn't fire in Drift.

### 2.2 The tutorial (12 steps, ~3 min)
**What it is:** A camp. Walk, right-click the head, Ask for work through the real Drift dialog, enter the storehouse, take a weapon, hold it, Path to Exit, walk to the shrine, react, strike (drag), the bandit falters, you choose surrender or a kill, then walk off the edge into Drift's role cards. Damage taken x0.35, energy floor 30%. Each step is finished by world state, not by a Continue button, with a hint after 12 s and a log per step.

**Strengths (a lot of them)**
- **Almost every recommended practice is here.** It's short (CK3 cut to a third; this went from 40 steps to 12). You learn by doing (Hodent, GDevelop). It shows rather than tells (Into the Breach): one line, and the thing pulses. Lessons come in the order of need (Bycer): move, talk, gear, fight, leave.
- **It's a Drift job in miniature.** The first thing the player does in Drift is something they have already done. That's skill chaining as Cook means it.
- **Real combat that can't be lost.** Unlike the old fake fight (5 max energy, always "sustain"), the player sees the real reaction screen, real exposure and real energy loss.
- **The one real decision is a moral one:** spare or kill the bandit. That gives the player a small story right away, and stories are what stick (1.6).
- **The shiba secret** is exactly the Outer Wilds lesson: the world holds more than the steps.
- **Finishing by state rather than input** makes it robust (the old one had 60 `ProgressTutorial` calls).
- **`StepLog` measures itself.** This is what the CK3 team did with telemetry, done locally.

**Weaknesses**
- **It teaches frictions instead of removing them.** Three of the 12 steps exist because of interface rules a new player can't guess:
  - Step 7 "Carried isn't held": the plan itself calls it a "stupid mechanic" and still keeps it. Into the Breach's rule says cut it: auto-hold the first weapon picked up when the hands are empty. If someone wants to carry without holding, that's the advanced case.
  - Step 11 "Drag, don't click": fine for strikes, since aiming at a body part is the game. But a single click on a strike button should still do *something* readable, such as striking the most exposed part or showing "drag onto a body part", rather than nothing.
  - Step 8 "Path to Exit" and the hint "Top right." are needed because leaving a building isn't obvious. That's worth fixing at the source too.
  - Each friction is a broken skill atom (Cook). If the player misses it once, everything after it fails, and in the real game nobody will rig the fight for them.
- **Nothing in it explains *why*.** Bycer's what/how/why: the tutorial covers how (right-click, drag) but never why: why exposure matters, why rest, why the reaction choice matters. The bandit fight is safe, so the player never *feels* why it matters. Fine for 3 minutes, but then something else has to teach the why, and right now only the death recap does.
- **It costs a world gen first.** The plan's own risk list says the tutorial waits on a full history gen. Worldgen is about 12 s after the speedups, but that's still 12+ s of waiting before the first click of the first session. A fixed seed, or a small pre-baked world just for the camp, would cut time-to-first-input to almost zero. The history can generate behind it, since the tutorial already fades into Drift.
- **The intro step and Got it.** Step 1 is the only one with "Got it". That's fine, but it's also the moment the player's attention is highest, and it's spent on "I'm the flame that follows you." I'd lead with the hook (the job) and let the flame introduce itself in passing.
- **It's single-player only.** A friend bringing a newcomer into multiplayer is one of the most common ways in, and that newcomer gets nothing (see 2.9).
- **Blind tests haven't happened yet** (as far as the docs show). The plan says "Blind playtests ... Read their logs." Until that happens, every step's wording is the developer's guess, and the developer has said they can't tell what new players don't know. That is the curse of knowledge the CK3 team named.

### 2.3 The companion (CompanionDirector)
**What it is:** A flame that speaks in a popup. It gives **stuck nudges** on a real-seconds stuck clock per context, which escalate from text to exact text to a pulse. It notes **firsts** (first kill, soul, potion, captive...), gives **fight help** in the first fights (two wordings, then silence) and **danger lines**. Settings: Guide me / Only when stuck / Off. About 80 `companion.*` text rows. The Idea chip and the Notes/Guide screen were **removed** in later rounds.

**Strengths**
- **The rules are better than most commercial games':** every line concrete ("The lead battle axe is the cheapest weapon here: 61 fragments"), silent once the thing is discovered, never the same text twice, at least 8 s between popups, and backing off after 3 ignored nudges. That's careful attention management in Hodent's sense.
- **The stuck clock is the right trigger.** It speaks when the player stops making progress, not on a timer.
- **Firsts open one door at a time.** "You took a soul ... press Paths" is progressive disclosure tied to the moment. Bycer's "teach it when they need it" is met almost perfectly.
- **Fight help** with two wordings and then silence respects the player.
- **It never pushes the calamity.** The player's goals stay their own.
- **"You can always walk back off the edge"** is the most important sentence in a permadeath game, and it's said at the right moment.

**Weaknesses**
- **It only teaches when something goes wrong or something new happens.** With the Idea chip gone, there is no "here's something you could do now" layer. Drift's journeys supply a goal, but within a scene the player has no prompt for curiosity, and curiosity is how complex sandboxes keep people.
- **There's nowhere to re-read anything.** A line seen once and dismissed is gone. Escalation partly covers this, but a player who saw "Your Intrigue keeps track of what they asked" 40 minutes ago and has forgotten what Intrigue is has nothing to look up.
- **It teaches *how*, almost never *why*.** "Click your energy orb to rest" is how. Why: energy is your life, and every fight starts from what you walk in with. The death recap is the one place the game says why.
- **Drift's opening seems to skip the companion's introduction.** `CompanionDirector.IntroLine` is only sent from the Chronicle character-creation path (`Game1.cs` around line 18039, after the inspirations). Drift gives the character a companion (`DriftSetup.cs:95`) but I found no intro call. So a player who skips the tutorial meets the flame for the first time as a nudge with no introduction. Also, the intro line itself talks about "these merchants", which only fits Chronicle's market start. **This needs checking in the game.**
- **The fight help ends after two fights.** That's a good rule for annoyance, but combat is where permadeath bites. The death recap now picks up there, which is the right handoff.

### 2.4 Drift (the default mode) and journeys
**What it is:** You are a new recruit of a real faction from the generated world. Pick 3 of 5 role presets, read a short synopsis (faction, agenda, rival, a plan that worked), wake in the faction's house with gear on the floor, ask the leader for work. Since 12-05 the work is **journeys**: multi-leg, D&D-one-shot-style adventures (53 written) built from world data, with rewards at each step, hidden ways and reveals.

**Strengths**
- **It solves the sandbox's blank-page problem.** "You are X, newest brawler of Y. They want Z. Their rivals are W." That's a goal, a group and an enemy in four lines, which Chronicle's open sandbox can't give on minute one.
- **Role cards instead of character creation.** Removing stat-allocation paralysis from the first minute is huge: 3 preset roles, with green/grey/red stat lines.
- **The three-level job dialog is brilliant onboarding design.** "Say no more" / "What?" / "Huh?" lets the *player* choose how much help they get, inside the fiction. Experts skip, novices ask, nobody is talked down to, and the "I'm sorry?" attack is a joke players will retell. It's a better difficulty selector than a menu.
- **Journeys built from real world data** are the RimWorld/DF story engine pointed at the player. Every leg is something that *really* happened in this world, with named people. That's exactly the apophenia setup Sylvester describes (named people, life and death stakes).
- **Rewards at every step** (gear with a story, souls, knowledge) keep the Koster learning loop fed.
- **Gentle first journeys and a radius that widens** is spacing the difficulty, as Bycer recommends.
- **Death → "Drift again: a new recruit, another faction, the same world. It remembers what you did."** is the Hades / Darkest Dungeon idea: the world carries the story past death.

**Weaknesses**
- **When nothing binds, the game falls back to the old board.** The docs record journey 3 falling back on some seeds, and that some homes have no places within 10 tiles. A new player hitting the board fallback on journey 2 or 3 sees the game's seams right in the refund window.
- **The synopsis is the second wall of text** (after the intro card and the tutorial). Five or so sentences of faction history with coloured names is fine for a returning player, but a new one hasn't met a single one of these names yet. I'd show it in two beats: the one-line hook now, and the history in the leader's mouth when you first talk to them.
- **The mode screen comes before the player knows what the modes mean.** Drift is marked "Start here", which helps. Chronicle and Ascendant are a choice nobody new can make well. I'd consider hiding them on the very first run, or labelling them "after your first Drift".
- **Wake up, then "your gear is on the floor".** Picking it up is your first act, which is good. But together with the hold rule, a skipped-tutorial player can walk into journey 1 holding nothing. The "weapon in a bag" nudge only fires in keeps and camps and worse.

### 2.5 Threat tiers (Threat.cs)
**What it is:** Places get Easy / Even / Risky / Deadly / Beyond you / Unknown, with rings on the map, a panel, "Enter anyway?", tiers on job cards, and coloured names in turn order.

**Strengths**
- **This is Into the Breach's telegraphing applied to a whole world.** Before you commit, you know roughly what's waiting. In a permadeath game, that's the difference between "unfair" and "my mistake."
- Hearsay ("Threat unknown: a keep is usually Risky") lets knowledge spread without spoiling.

**Weaknesses**
- **Calibration:** the Deadly band wins about 11% against a 15–35% target, and it's still waiting on a decision. If "Deadly" means "you'll lose 9 in 10", the word is fine, but then "Risky" has to carry the "you might win" meaning, and players have to trust it.
- "Enter anyway?" and the quest tier lines are single-player only.
- It's still numbers and labels. Into the Breach shows the actual consequence. A version of that here: on hover, "the strongest here is a level 7 warlock; you are level 3." The data is already in `threat.reason.strongest`.

### 2.6 The death recap (FightLog.cs)
**What it is:** The death screen says what killed you, gives **one lesson** (pain knock-out with a salve in the bag, potion not drunk, exposure, an ability never used, a place beyond you), with two wordings each, plus a "Show fight" timeline.

**Strengths**
- **It's the best single onboarding piece in the game.** It teaches **why** (the thing the rest of the system misses) at the moment the player is most motivated to learn. "You passed out from pain with a salve in your bag" is the kind of line that turns "this game is unfair" into "oh, next time." That's the Slay the Spire / Hades effect.
- **One lesson, never a list.** Exactly right (cognitive load).
- **"This fight was beyond you ... the map marks places like this red"** connects failure to the threat system, so two systems teach each other.

**Weaknesses**
- It only teaches the people who die. Players who quit *before* dying (bored, lost, confused) never see it. Those are probably the bigger group in hour 1.
- The lesson set covers combat only. A player who dies after walking somewhere stupid because they didn't understand the map gets lesson E at best.
- Not tied to "come back": the new vessel doesn't remember the lesson. A tiny "Last time: drink potions at the door" chip on the next start would close the loop.

### 2.7 First-two-hours difficulty (clearings, potions, surrender, permadeath)
**What it is:** Every first settlement gets a nearby clearing camp: a weak beast or a mercenary who yields, a chest with a potion, and claiming it gives level 1. Potions. Wandering event units cut to 1/5. Surrender both ways (you can yield and live).

**Strengths**
- **Clearings are a textbook "first boss".** A visible tent on the map, a beatable fight, a reward, a level. That's Hollow Knight's "first charm" moment, which is exactly where its 26% drop-off happened.
- **Yielding instead of dying** is a superb pressure valve in a permadeath game. You lose your gear, not the run. Few games in this genre do it.

**Weaknesses**
- **Permadeath plus a deep combat model (pain, bleeding, exposure, limbs, blindness) is still a cliff.** Kenshi is the model for "harsh on purpose", and even Kenshi guides send new players to the gentlest start. Lightrealm has no "gentle start" knob outside the tutorial. I'd consider a first-life rule: in a player's first Drift ever, a death in the first journey is turned into a yield (with a line from the companion), once. It costs nothing for veterans and saves the refund.
- **Clearings depend on placement.** "One per settlement within 2–4 tiles", but in Drift the player starts at the faction house, not necessarily a first settlement. Worth checking that a Drift start has a clearing within reach.

### 2.8 Vocabulary and interface friction
This is the extraneous load Hodent warns about, and it's the area where Lightrealm is weakest.

| Term or rule | Why it costs a new player |
|---|---|
| Nearby Sentients | Unusual word for "people here". It's the label of a key panel the companion names in fight help |
| Intrigue | The quest journal. The name doesn't say journal |
| Fragments, prisms, vitalium | Three currencies, none named like money |
| Souls, channel, Paths (16) | Levelling under three new words at once |
| Vessel | You, after death; also a boat |
| Energy is health, the orb rests | Needed a dedicated line in the tutorial |
| Carried isn't held | Needed a whole tutorial step |
| Strikes are dragged | Needed a hint |
| Path to Exit, Sweep Structure Loot | Long button names for basic acts |
| Right-click = wheel, CTRL-click = pin, TAB = sheet, typed prompt, Up = history | No one teaches the prompt or pinning, on purpose |

**Strengths:** flavour. These names give the world its identity, and lore-heavy games often keep players by their strangeness.

**Weaknesses:** each strange word costs attention, and they all arrive in the same hour. My rule of thumb: **keep the flavour word, but put the plain word next to it the first few times** ("12 fragments (coins)", "Intrigue (your quests)"), or give it a hover. CK3's nested tooltips exist exactly so a game can keep its own jargon.

### 2.9 The reference layer (missing)
**What there is:** the reaction "?" help, a conditions guide, ability hover lists, item cards, path descriptions. **What there isn't:** any way to ask "what is X?" Notes/Guide was removed. There's no `help` command and no glossary rows.

**Why this matters most:** the companion and the tutorial *push* knowledge. A reference *pulls*: the player asks when they're curious. In a game with this many systems, curiosity is what drives the second hour (Koster, Outer Wilds). Every complex game that broke out has one: CK3's encyclopedia and tooltips, Victoria 3's glossary links, DF's and Qud's wikis.

**What I'd do (smallest first):**
1. **Hover = explain** on the jargon words in the interface (the terms in 2.8). It's one line each, from the language file.
2. **A `help <thing>` / "What is this?" wheel entry** that prints the existing descriptions (items, abilities, conditions, paths) into the log. Most of the text already exists.
3. **Bring back Guide (or Notes) as a passive codex.** It unlocks entries silently as the companion's firsts fire, so anything the companion said can be re-read. The firsts already know what was discovered.
4. Later: a public wiki seeded from the language file.

### 2.10 Multiplayer newcomers
The tutorial is single-player only. The companion runs per player, and MP Drift works. In co-op games the most common way a beginner arrives is being invited by a friend who already plays. That newcomer skips the tutorial (the host is waiting), so they meet friction mechanics with no teacher. A cheap fix: let the host offer "a newcomer is here: play the 3-minute camp together", or at least make sure the companion's firsts and fight help run for each newcomer in MP.

### 2.11 Measurement
- **Built:** `tutorial_log.txt` (seconds per step, hints, misclicks, quit point). The companion's `SentCompanionMessages` already records which lines fired.
- **Missing:** anything for the first two hours after the tutorial. Bycer's drop-off-spike method only works with data. A local "first session log" could record the time to each milestone: first journey accepted, first kill, first soul channelled, first clearing claimed, first death (and cause), first yield, journey 1 done, and the session-end point. That's the Hollow Knight first-charm measurement, done privately. It's the same pattern as StepLog, which already exists.
- **Steam achievements** for those same milestones would give public drop-off curves after release, for free.

---

## 3. What Lightrealm is doing well

1. **It knows its weak spot and keeps working on it.** In about ten days: the companion rework, clearings, potions, threat tiers, the death recap, a rebuilt tutorial, Drift, and journeys. Most indie games in this genre never do one of these.
2. **The death recap.** One lesson, why not just what, at the moment of highest motivation.
3. **Drift's diegetic help levels** ("Say no more" / "What?" / "Huh?" / "I'm sorry?"). Player-chosen help inside the fiction, with a joke as the floor.
4. **A goal from minute one** (faction, agenda, rival), with stories built from real world history and named people. That's the RimWorld/DF engine aimed at the player.
5. **Surrender both ways.** A non-lethal fail state in a permadeath game.
6. **Telegraphing danger** before commitment (threat tiers, rings, Enter anyway?).
7. **A tutorial that is short, done by acting, and safe but real**, and that measures itself.
8. **Companion discipline:** concrete, never repeated, paced, quiet once you know, and it stays out of the calamity.
9. **Readability over spectacle when the user noticed it** (text effects stripped after the playtest). That's the Into the Breach instinct.

## 4. What Lightrealm is doing badly

1. **No reference layer at all.** It was removed (Notes/Guide, Idea chip) and nothing replaced it. This is the single biggest gap.
2. **Friction is taught instead of removed** (carried vs held, drag-only strikes, exit buttons). Into the Breach's rule says cut it.
3. **Jargon density in hour one** (Sentients, Intrigue, fragments, prisms, vitalium, souls, channel, vessel), with no plain-word gloss.
4. **The first words are a warning** ("hundreds of commands and systems").
5. **No *why*, except at death.** The tutorial and companion teach how. Only the recap teaches why, and only to those who die.
6. **The permadeath cliff with no first-life safety net** outside the tutorial.
7. **Seams show in the refund window:** journeys falling back to the board, an empty map near some homes, the companion intro probably not firing in Drift.
8. **No evidence yet of a blind playtest**, and no measurement past minute three.
9. **Multiplayer newcomers get nothing.**
10. **Up-front choices before context** (the mode screen with three modes).

---

## 5. The hairball question (Sylvester)

Lightrealm's real risk isn't that it's complex. It's that most of its complexity happens **where the player can't see it**: history years, faction plans, relations, provenance, wars. The story-richness test is: *of the things that happen near the player, how many do they notice and find interesting?*

Things that already pull the hidden sim into view: the Drift synopsis, journeys built from deeds, "X brings word", the Chronicle's abridged view, history lines that name the player, the "Grievance" sentences.

Things I'd add, all cheap:
- **"Because of you" lines.** When a journey's result changes the world (a plan foiled, a captive freed), the next visit to that place says so through an NPC. This is Hades's "every NPC knows what just happened."
- **A shareable life story at death or retirement.** The history already has the lines. A one-page "The life of [name]" (faction, journeys, who they spared, how they died) is the RimWorld screenshot: something players post, which is the free marketing complex games live on.
- **Name the stakes.** Apophenia works on named people with relationships. Journeys already have a cast. Make sure at least one cast member *recurs* (survives, remembers, comes back) across journeys.

---

## 6. Ranked recommendations

Ordered by impact on the first two hours per unit of work. None are built. Each is a suggestion for the user to decide on.

| # | Change | Why (source) | Size |
|---|---|---|---|
| 1 | **Check the companion intro in Drift** (it seems to be sent only from Chronicle creation, and it mentions merchants) | Players who skip the tutorial meet the flame with no introduction | Tiny |
| 2 | **Rewrite the intro card as a promise, not a warning** | First impression; CK3 "not simpler, learnable" | Tiny |
| 3 | **Auto-hold the first weapon taken when hands are empty**; drop tutorial step 7 | Into the Breach: cut friction; Cook: broken atom | Small |
| 4 | **Plain-word gloss on jargon** (hover or brackets the first few times) | Hodent: extraneous load | Small |
| 5 | **"What is this?" on the wheel / a `help` command** using existing descriptions | CK3/Vic3 reference layer | Small–medium |
| 6 | **Bring back a silent codex** that unlocks as the companion's firsts fire | Re-readable knowledge; pull, not push | Medium |
| 7 | **First-life safety net:** first Drift ever, a death in journey 1 becomes a yield, once | Kenshi's gentle start; refund window | Small |
| 8 | **First-session milestone log** (like StepLog) and then **3 blind testers** | CK3 curse of knowledge; Bycer drop-off spikes | Small, then time |
| 9 | **Teach one *why* per companion first** (half a sentence) | Bycer what/how/why | Small |
| 10 | **Make sure journeys 1–3 always bind**, or give an authored fallback that isn't the old board | Seams in the refund window | Medium |
| 11 | **"Last time" chip** on the next vessel, from the recap's lesson | Closes the failure loop (Hades) | Small |
| 12 | **Life-story page** at death/retirement | Apophenia, shareable stories (RimWorld) | Medium |
| 13 | **MP newcomer path** (camp together, or companion firsts per newcomer) | Friends are the common way in | Medium |
| 14 | **Pre-baked tutorial world**, with the real history generating behind it | Time to first input | Medium |
| 15 | **Decide the Deadly tier calibration** | Trust in the telegraph | Decision |

---

## 7. How to find out if any of this is right

Every grade above is a prediction. The data that would replace it:

1. **Three blind testers** who have never seen the game: someone who plays roguelikes, someone who plays CK3/RimWorld-type games, and someone who plays neither. Say nothing. Collect `tutorial_log.txt` and the new first-session log (recommendation 8). Watch for:
   - any tutorial step over 30 s, or where most testers needed the hint;
   - the time to the first journey accepted and the first kill;
   - whether they ever read the synopsis (the time spent on it);
   - the first point where they say "what is X?" out loud. That's where the missing reference layer bites;
   - where they stop, if they stop before 2 hours.
2. **Keep the old version to compare**, as Paradox did. Every change in section 6 can be toggled, and the logs say which one helped.
3. **After release:** Steam achievements on the same milestones give the drop-off curve Bycer describes. Watch for the spike.

---

## Sources

**Studios and designers**
- Valeska Martins & Ellinor Zetterman (Paradox), *Deep Dive: Refreshing the Crusader Kings III tutorial mode through optimized UX*, Game Developer, 2024. [gamedeveloper.com](https://gamedeveloper.com/design/deep-dive-refreshing-the-crusader-kings-iii-tutorial-mode-through-optimized-ux)
- Alex Wawro, *Into the Breach dev on UI design: 'Sacrifice cool ideas for the sake of clarity every time'*, Game Developer, 2018. [gamedeveloper.com](https://gamedeveloper.com/design/-i-into-the-breach-i-dev-on-ui-design-sacrifice-cool-ideas-for-the-sake-of-clarity-every-time-)
- Tynan Sylvester, *The Simulation Dream*, Game Developer, 2013. [gamedeveloper.com](https://gamedeveloper.com/design/the-simulation-dream)
- *How RimWorld Generates Great Stories*, Rock Paper Shotgun, 2016. [mirror](https://hn.jakechampion.name/reader/https://www.rockpapershotgun.com/2016/08/12/how-rimworld-generates-great-stories)
- *RimWorld, Dwarf Fortress, and procedurally generated storytelling*, Game Developer. [gamedeveloper.com](https://gamedeveloper.com/design/rimworld-dwarf-fortress-and-procedurally-generated-story-telling)
- *How Supergiant weaves narrative rewards into Hades' cycle of perpetual death*, Game Developer. [gamedeveloper.com](https://gamedeveloper.com/design/how-supergiant-weaves-narrative-rewards-into-i-hades-i-cycle-of-perpetual-death)
- *Hades exclusive: Supergiant explains why we love (and hate) roguelikes*, Tom's Guide. [tomsguide.com](https://www.tomsguide.com/features/hades-exclusive-interview-supergiant)
- *How Hades Makes The Case For Failure*, A.V. Club. [avclub.com](https://www.avclub.com/hades-and-failure)
- *Too many games let their players succeed, says developer of Kenshi*, PC Gamer. [pcgamer.com](https://www.pcgamer.com/games/survival-crafting/too-many-games-let-their-players-succeed-says-developer-of-notoriously-tough-survival-rpg-kenshi-and-thats-mind-numbingly-boring-to-me)

**Design theory**
- Josh Bycer, *Tutorial Design for Multi-System Games*, Game Developer, 2014. [gamedeveloper.com](https://www.gamedeveloper.com/design/tutorial-design-for-multi-system-games)
- Josh Bycer, *How to Judge Game Design With Achievement Analytics*, Game Developer, 2020. [gamedeveloper.com](https://www.gamedeveloper.com/design/how-to-judge-game-design-with-achievement-analytics)
- Daniel Cook, *The Princess Rescuing Application* (skill atoms), via Raph Koster's blog. [raphkoster.com](https://www.raphkoster.com/?p=2162)
- Raph Koster, *A Theory of Fun*, and *Theory of Fun 10 Years Later*. [O'Reilly](https://oreilly.com/library/view/theory-of-fun/9781449363208) · [PDF](https://www.raphkoster.com/wp-content/uploads/2026/07/Theory-of-Fun-10-Years-Later.pdf)
- Celia Hodent, *The Gamer's Brain, Part 2: UX of Onboarding and Player Engagement*, GDC 2016. [Class Central listing](https://classcentral.com/classroom/youtube-the-gamer-s-brain-part-2-ux-of-onboarding-and-player-engagement-158058/642ff5042be47)
- Evaluz Luna, *Why Game Tutorials Fail*, GDevelop blog, 2025 (secondhand figures). [gdevelop.io](https://gdevelop.io/blog/improve-game-tutorials)
- *Minimizing Cognitive Load in Game UX*, Medium. [medium.com](https://medium.com/@coreyhobson/minimizing-cognitive-load-strategies-for-simplifying-complex-systems-in-game-ux-fcc72544c8e3)
- *Design 101: Complexity vs. Depth*, Game Developer. [gamedeveloper.com](https://www.gamedeveloper.com/design/design-101-complexity-vs-depth)
- *Learning Design Insights from Outer Wilds*. [rigdern.github.io](https://rigdern.github.io/a/learning-about-learning/learning-design-insights-from-outer-wilds/)
- *Live, die, repeat: How Outer Wilds piques curiosity*, Game Developer. [gamedeveloper.com](https://www.gamedeveloper.com/design/live-die-repeat-how-i-outer-wilds-i-piques-curiosity-in-an-ambivalent-solar-system)

**Case studies and press**
- *The PC's most infamously complex game gets a tutorial after 16 years*, PC Gamer. [pcgamer.com](https://www.pcgamer.com/the-pcs-most-infamously-complex-game-gets-a-tutorial-after-16-years)
- *Dwarf Fortress review*, PC Gamer. [pcgamer.com](https://pcgamer.com/dwarf-fortress-review) · Cubed3 review [cubed3.com](https://www.cubed3.com/games/reviews/pc/dwarf-fortress) · launch numbers, NME [nme.com](https://www.nme.com/news/game-developers-congratulate-legendary-dwarf-fortress-for-steam-launch-3362439)
- *Epic roguelike Caves of Qud now has a proper tutorial*, GamingOnLinux, 2024. [gamingonlinux.com](https://www.gamingonlinux.com/2024/10/epic-roguelike-caves-of-qud-now-has-a-proper-tutorial) · Destructoid [destructoid.com](https://www.destructoid.com/fan-favorite-roguelike-caves-of-qud-mercifully-receives-tutorial-ahead-of-december-release/) · *I want to try Caves of Qud but I'm deeply intimidated by it*, VICE [vice.com](https://www.vice.com/en/article/i-want-to-try-caves-of-qud-but-im-deeply-intimidated-by-it)
- *Victoria 3's staggering complexity is only matched by its excellent accessibility*, NME. [nme.com](https://www.nme.com/features/victoria-3s-staggering-complexity-is-only-matched-by-its-excellent-accessibility-3300672)
- *Crusader Kings 3 tutorials, highlighted text, encyclopedia*, Gamewatcher. [gamewatcher.com](https://www.gamewatcher.com/crusader-kings-3-tutorials-highlighted-text-encyclopedia)
- *Darkest Dungeon may not be new player friendly* (tutorial achievement %), GameSkinny. [gameskinny.com](https://www.gameskinny.com/b8xqm/darkest-dungeon-may-not-be-new-player-friendly)
- *Dying is painful but also noble in Darkest Dungeon*, PopMatters. [popmatters.com](https://popmatters.com/dying-is-painful-but-also-noble-in-darkest-dungeon-2495444736.html)
- *Slay the Spire is the roguelike card game I never knew I wanted*, VICE. [vice.com](https://vice.com/en/article/slay-the-spire-is-the-roguelike-card-game-i-never-knew-i-wanted) · God is a Geek review [godisageek.com](https://godisageek.com/reviews/slay-the-spire-review)
- *Kenshi review*, PC Gamer [pcgamer.com](https://pcgamer.com/kenshi-review) · *The Deconstructed RPG*, Trip Harrison [substack](https://tripharrison.substack.com/p/the-deconstructed-rpg)
- Steam refunds and short games: PC Gamer [pcgamer.com](https://www.pcgamer.com/uk/what-the-creators-of-short-games-think-about-steams-refunds-policy) · TechRadar [techradar.com](https://www.techradar.com/news/how-steam-refunds-are-a-blessing-and-a-curse)

**Inside the project** (what was read for this report): `Docs/tutorial-rework-plan.md`, `Docs/companion-rework-plan.md`, `Docs/drift-plan.md`, `Docs/playtest-backlog-2026-11-29.md`, `Docs/code-map.md`, `Tutorial/Tutorial.cs`, `CompanionDirector.cs`, the `tutorial.*`, `companion.*`, `drift.*`, `threat.*` and `recap.*` rows of `Content/lang/English.xlsx`, plus the project memory notes on first-two-hours, combat feedback, Drift and journeys.
