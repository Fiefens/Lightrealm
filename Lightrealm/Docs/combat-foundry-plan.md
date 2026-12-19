# Combat and Foundry plan

Status: proposal, 2026-12-12. Nothing here is built. Lines marked **(Max)** are your decisions or ideas, **(Claude)** are suggestions you haven't agreed to yet.

## 1. What we're after

- **(Max)** Less luck, without removing risk.
- **(Max)** A way to win that isn't "know every mechanic and execute it".
- **(Max)** Loops the player can build, and enemy loops the player can break.
- **(Max)** Putting pieces together should feel satisfying. "A slightly working engine you barely scraped together."
- **(Max)** The Foundry sells glue, not builds: the missing link between things you already found.
- **(Max)** Spending energy (your health) now for a bigger payoff later is the best part of the current system. Keep it.

Fixed rules: permadeath stays, no new resource bars, enemies and players follow the same rules, the good parts of combat (turns, aiming, reactions) stay as they are.

## 2. The problem underneath: small bonuses do nothing

You said stats barely affect your character. That's true, and it's a fault in the damage formula.

Attack power goes through `1 + power x 0.05`, and then the result is cut down to a whole number (`Object.TakeDamageFromObject`). An average fighter has about 2.8 power, so:

| Bonus | Real change to a hit, before rounding |
|---|---|
| +3% attack power | +0.4% |
| +10% attack power | +1.2% |
| +50% attack power | +6% |
| +1 Strength | +0.7% |
| +8 Strength | +5.6% |

A typical hit takes about 20 energy, so anything under about 5% usually rounds away. In 4,000 simulated duels, +3% attack power, +10% attack power, +1 Strength and +2 Strength all gave exactly the same results as no bonus.

This is also why conditional weapon imbuements feel worthless. "+50% against a wet enemy" really adds about 6%.

**Any imbuement or Foundry design fails until this is fixed.** Your example, 3% raised to 10% against wet enemies, would do nothing at all today.

### The fix (Claude)

1. A bonus multiplies the finished hit. +10% attack power means 10% more damage.
2. Fractions aren't thrown away. A hit worth 20.4 does 20, or 21 four times in ten.
3. Strength adds a flat 3% damage per point.

Win rates against an identical opponent (an even fight is about 50%):

| Bonus | Today | Fixed | Fixed, with 25% less damage |
|---|---|---|---|
| +3% attack power | 51% | 53% | 55% |
| +10% attack power | 51% | 56% | 63% |
| +25% attack power | 55% | 73% | 78% |
| +1 Strength | 51% | 53% | 55% |
| +4 Strength | 57% | 61% | 65% |
| +8 Strength | 57% | 76% | 81% |

### What this forces us to retune

Every bonus written against the broken formula becomes real at once. These need new numbers in the same change:

| Source | Now | Why it matters |
|---|---|---|
| Slashing invocation | adds 5 to the multiplier (x6) | Would become six times the damage. Must change. |
| Dropkick | x3 power | Would become triple damage |
| Strike imbuements | +40 to 60% | Finally real, possibly too strong |
| Potion of might / fervor | +25% / +50% | Finally real |
| Nightfell | +12% | The race was balanced around it doing very little |
| Undead servants | x0.55 / x0.8 | Would become much weaker |
| Lore, soulburn, temper, blessed, finale | 5 to 15% | Probably fine, check them |

## 3. Longer fights

**(Max)** Longer fights are worth it because they reduce luck. **(Claude)** Use one setting, not a rework.

- All damage x0.75: strikes, spells, fire, bleeding and path powers. If strikes shrink and spells don't, opening with fire wins 94% of duels.
- With section 2 fixed, an even duel goes from 5.7 to 8.5 seconds.
- **Stats matter more, not less.** Everyone's damage shrinks by the same share, so a 10% edge is still a 10% edge. It just applies over more hits, which is why win rates climb.
- **The stronger fighter wins more often.** That cuts luck, but it also means an outmatched player *loses* more reliably. Warnings and escape have to carry that.

### Tougher enemies should hold their ground (Max)

Partly in already. Bosses and calamity members never break. For everyone else, level hardly counts: a level 10 enemy gets less nerve from its level (+0.3) than any level 1 guard gets from being a guard (+0.4). In the simulator, about 95% of ordinary losers flee or surrender.

Proposal (Claude): compare the enemy's level with the strongest person it's fighting. An enemy above you holds much longer. An enemy below you breaks as it does now. `CombatBrain.Courage`.

### Text and documentation

Smaller than it looks. Of 13,593 lines in the language file, 73 mention a combat word and a fixed number. Most of those are costs, healing or percentages, which don't change. By my reading about 15 describe flat damage (body slam, severing strike, spectral bolt, thunderstrike, fire).

The Combat Lens already works its numbers out live, but from its own copy of the formula. Both should call one shared function, so they can't drift apart again.

Changed lines follow the usual rule: both language files, with New left empty.

## 4. Imbuements

**(Max)** Drop triggers and conditions from found imbuements. An imbuement is a plain bonus. Conditions are something you add at the Foundry.

**(Claude)** I agree. A found item becomes one short line that always works, and all the interesting choices happen in one place.

### Found in the world

| Bonus | Found | Notes |
|---|---|---|
| Attack power | +5% | |
| Ability power | +5% | New: spells and path powers |
| Reactions | +3% | Replaces the separate dodge and parry bonuses |
| Damage resistance | +5% | |
| Speed | +3% | New |
| Recovery | 1 energy every 3 seconds | |

### Where the first half of a loop comes from

With triggers gone, states come from what you do:

- **Anyone can cause:** bleeding, downed (broken legs, leg sweep), destabilized (body slam, dash), exposed.
- **Spells and paths cause:** wet, burning, blinded, held, destabilized.
- **About yourself:** just cast a spell, just dodged or parried, below half energy.

The first group matters most. A character with no magic needs loops too.

## 5. The Foundry

### The one thing it does

**You bring an imbuement. You pick a condition. The bonus gets much bigger, but only works when the condition is met.**

> Attack power +5%
> becomes
> Attack power **+25%** against **wet** enemies

This covers both of your ideas. Your example of "25% more ability power against wet enemies" for someone with water bolt and starsmite is an ability power imbuement with the wet condition added. Nothing gets taken apart, and there's only one rule to learn.

### The size of the jump

5% to 25% rather than 3% to 10%. In the simulator, for a fighter who opens with fire:

| With the damage fix | Win rate |
|---|---|
| Opens with fire, no imbuement | 64% |
| +3% always | 64% |
| +10% against burning | 66% |
| +25% against burning | 74% |
| +50% against burning | 80% |

+10% against burning is barely noticeable. +25% is a real reward without being a guaranteed win.

### What a condition turns each bonus into

Some become a bigger number. Others become a loop, where the payoff helps pay for the next setup:

| Found bonus | With a condition | What it solves |
|---|---|---|
| Attack power | +25% against them | Damage |
| Ability power | +25% against them | Damage |
| Speed | Striking them gives back half the strike's time | Tempo |
| Reactions | Striking them repositions you for free | Exposure |
| Recovery | Striking them gives you 5 energy | Energy |
| Resistance | +5% for each spell you've cast this fight, up to 25% | Scaling |

"Tempo" is the half-time refund and nothing to do with scaling. In the simulator, with today's damage, opening with fire won 65 of 100 duels against an identical fighter, and opening with fire plus the refund won 76. The refund itself was worth about 11 wins in 100.

Giving 5 energy added only about 5 wins in 100 and free repositioning about 4, so both need to be stronger or also do something else.

### What's on offer

- Three conditions per visit.
- At least one is something you can already cause with your spells, paths or weapon. Show it plainly: "Works with your Water Bolt".
- One is something you can't cause yet, so it starts a new direction.
- The third is random.
- The working one isn't always the best one. That's where the scraped-together feeling comes from.
- The offer stays the same until you've been in another fight, so you can't reroll by walking in and out.

### Limits

- One condition per imbuement, and it can't be undone.
- The active limit stays (Creativity + 3).
- A payoff never renews its own state, so every loop runs down.
- It doesn't replace Path of Forge, which moves and copies whole imbuements between items.

### Where it is

Towns already have forge buildings. Put a founder in some of them rather than adding a new kind of building.

### Feedback

When a conditioned imbuement fires, it needs its own sound, flash and a mark on the enemy's condition icon. Today it's a line in the log.

## 6. Enemy loops

Enemies can carry conditioned imbuements from the same pool. Each loop has two ways to break it:

- **Blunt:** disarm them or break the arm. Works when the imbuement is on the weapon.
- **Clever:** remove the state. Being wet already puts out fire.

The first lap is the warning. Win, and you can take the item, so a tough enemy shows you what a working loop looks like.

Needs AI work: casters pick attack spells at random, so one can put out its own fire with water bolt.

## 7. Fragments

**(Max)** Fragments pay for the Foundry, which gives them a use late in the game. They should be harder to come by.

- You're right that shops limit selling. A market room's till is topped up to 40 fragments and 2 prisms, about 140 fragments in all. I overstated that problem.
- Each condition costs more than your last: 30, 60, 100, 150 as a starting guess.
- **(Max)** Lower prices for common items.
- Loot piles hold 1 to 19 fragments. Trim these last, and keep healing cheap, because new players need fragments for that.

## 8. Build order

Each step is playable alone and can be stopped after.

### Step 1: Make damage honest
- One shared damage function used by the game, the Combat Lens and the simulator.
- Bonuses multiply the hit, fractions kept, Strength 3% per point.
- Retune the list in section 2.
- Fix reposition and retract, which take *longer* for faster characters (`CommandProcessor.cs`, both commands multiply by speed).
- Files: `Object.TakeDamageFromObject`, `Game1` (attack power and lens), `Architect` (bonuses), `CombatSimEngine`.
- **Done when:** +1 Strength and +5% attack power both show up in the simulator, and no race wins more than about 54% against another.

### Step 2: Longer fights
- One damage setting, starting at 0.75, covering every source.
- Enemy nerve by level difference.
- Check multiplayer: enemies there already get about 45% more energy per extra player (`EnemyScaling`), so group fights could get very long.
- Recheck armor, shields, danger warnings and escape. Steel armor already wins 75 to 80% of duels.
- Update the flat damage lines in both language files.
- **Done when:** you've played ten fights at 1.0 and ten at 0.75 and prefer one.

### Step 3: Imbuements and conditions, in the arena only
- New plain bonuses, the conditions, and the sound and flash.
- A temporary arena menu to add any condition for free.
- **Done when:** making a loop is fun with no shop around it. If it isn't, stop here and rethink.

### Step 4: The Foundry
- The founder, the offer rules, the screen, the prices.
- Multiplayer: buying a condition has to run as a shared turn action, like reforging does.
- **Done when:** a new character with one spell and two found items can get something that works.

### Step 5: Enemy loops
- Conditioned weapons on some tougher enemies, and casters that don't undo their own setup.
- **Done when:** you can spot the loop, and break it, without being told how.

### Step 6: Fragment economy
- Prices and loot piles, once there's something to buy.

Put a new player in front of it after steps 2 and 4.

## 9. Risks

- **Step 1 changes every fight in the game.** It's the most important step and the most likely to throw balance off.
- **Enemies on paths haven't been balance-tested yet** either. Judge that before step 2, or you won't know which change made things harder.
- **The simulator is limited.** One on one, ordinary people, simple fire, a computer making the choices. It shows direction. It can't tell you what's fun.
- **Deleting trigger imbuements** removes "on hit, set them alight", one of the few setups for characters without magic.
- **Old saves** with trigger imbuements won't carry over. You've said that's fine.

## 10. Your call

1. Is one rule for the Foundry (add a condition, get a bigger bonus) the version you want?
2. Drop trigger imbuements entirely, or keep a few rare weapons that cause a state on hit? (Claude: keep a few.)
3. Can a condition be removed for a price, or is it permanent? (Claude: permanent.)
4. Is 3% damage per Strength point about right?
