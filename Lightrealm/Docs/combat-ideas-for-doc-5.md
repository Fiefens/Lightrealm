# Candidates for document 5

2026-12-13. Pulled from documents 1 to 5 and the Claude log. Your document 5 hasn't been touched: copy over what you want.

**(Max)** is something you said. **(Henry)** is his. **(Claude)** is a suggestion you haven't agreed to. Simulator numbers come from the earlier Claude tests: one-on-one, computer players, so they show direction and not fun.

---

## 1. What you were after all along

These came up again and again, in nearly every document. They could be the first lines of document 5, because every other idea can be checked against them.

1. **(Max)** Fewer fights decided by luck, without removing risk.
2. **(Max)** Warn about the danger, don't nerf it. "Walking into a fight and not knowing that it's dangerous isn't fun."
3. **(Max)** No option should always be the best one. "I don't want those to be 'bests'. That's boring."
4. **(Max)** Learning an enemy shouldn't use it up. This is the Eater of Worlds problem, and you called it your biggest point.
5. **(Max)** A half-working engine that barely wins beats a perfect one that steamrolls.
6. **(Max)** Make the numbers you have matter before adding any.

**Already ruled out, so you can stop reopening them:** light/dark energy, new resource bars, respawning or coming back weaker, the orb shell, different rules for players and enemies, a full combat rework, blocking the player from dangerous places, selling kits in shops.

---

## 2. What's in document 5, made specific

### Exposure
- **What you said:** a strong move should give the opponent something. "Can I fit in another strike instead of repositioning, when I know I'm giving my opponent an edge." Arms get too exposed. The current version is "too simple".
- **What's true in the code now:**
  - Exposure only does one thing once you're the target: it lowers your chance to react.
  - A one-handed strike opens the hand and the arm, and each one spreads to the other. The sword arm ends up with three times what was intended. You were right about arms.
  - Repositioning takes about 0.3 seconds, against about 2 for a strike. It takes *longer* for faster characters, which is backwards.
  - Even at that price, fighters who repositioned won only 42 to 49% against ones who never did.
- **The catch:** you want repositioning to take more time. It already loses fights while nearly free, so a higher cost needs a bigger benefit in the same change.
- **Line for document 5 (Claude):** "Hitting an open part does more damage. A strike opens the arm once, not three times. Repositioning costs real time and closes a lot more."
- **"Almost every ability interacts with exposure":** give each ability exactly one of four jobs: opens you, closes you, opens them, or cashes in an opening. Try it on six to eight abilities first, not all of them.
- **Done when:** repositioning at the right moment beats never doing it, and doing it after every swing loses.

### Hiding enemy exposure
Right now the strike screen colours each enemy part and shows its percentage when you hover.

| | For | Against |
|---|---|---|
| Hide it | Rewards reading the enemy. Less "click the brightest part". | You tried it and it was too hard for new players. |
| Show it | Document 3 says exposure should be "more front and center". | The colour map plays the fight for you. |

One thing you may not have considered: enemies read your exact exposure when they choose where to aim. Hiding theirs from you would break your same-rules principle.

**Middle option (Claude):** drop the percentage and the colour map. Show only parts that are *wide open*, through a line or a pose: "His sword arm hangs out after the swing." You still have to notice it and act, but nothing is secret. Blindness already removes this information for both sides, so hiding it can stay a blindness effect.

### Damage down 25%
- You gave two different targets: "damage down about 25%" and "combats at least 25% longer". Use the second, because that's what you'll feel.
- Damage x0.75 made ordinary fights about 37 to 51% longer, but veterans' fights only 21%. If open parts also take extra damage, you'd need about x0.6 to get the same result.
- Everything has to shrink together: strikes, spells, fire, bleeding and path powers. With only strikes halved, opening with fire won 94% of duels.
- **Done when:** you play ten fights at each setting and prefer one.

### Stats should matter
- This is mostly a fault, not a balance problem. Strength and attack power go through `1 + power x 0.05` and then get rounded down. +1 Strength, +2 Strength and +10% attack power all changed nothing in 4,000 duels.
- **It has to come before the Foundry**, or every Foundry bonus will do nothing too.
- The slashing invocation and dropkick are written around the fault and would become far too strong, so they change in the same step.
- **Missing from document 5:** how *much* they should matter. Henry's fear is "whoever has the bigger number wins". Pick a target, such as "+2 in every stat wins about 65 to 70% of even duels".

### Foundry
- **What you said:** "It sells you glue for the pieces you found in the world." Limited choices, a real spend, something that always connects to what you have.
- **Your version of the rule:** found imbuements are plain bonuses, and the Foundry adds a condition that makes one much bigger. "+5% attack power" becomes "+25% against wet enemies".
- **Your newest worry, which no plan answers yet:** "how do I make payoffs that don't end up steamrolly". Three limits that could go in document 5 (Claude):
  - A payoff never renews its own setup, so every loop runs down.
  - Each condition costs more than the last.
  - Enemies can break it: disarm you and the weapon's combo stops.
- One +25% condition moved a fire opener from 64% to 74% wins, which is fine. Nobody has tested three or four stacked. That's where the steamrolling would come from.
- **Done when:** it's fun in the arena with no shop or prices. If it isn't, stop there.

### Warnings
- They're built, but start too late. Just below the "risky" line your party wins only about 24% of fights and sees nothing.
- **Line for document 5:** "Risky" from 1.0x your party's power instead of 1.5x, "You'd likely die here" from 1.5x instead of 2.5x.
- You want it to explain *what's here*, not only how strong it is. Places already hint at enemies on paths. Named people are the gap: you killed Sarapus without knowing it was him.

### Escape
- You say you hate it, but nowhere in any document do you say why. Write that sentence first, or the next version will miss too.
- Ideas you liked and never followed up:
  - **(Max)** "Some escapes needing a plan. Slash a leg or throw down a flashbang."
  - **(Henry)** Throw away something the enemy wants and run while they chase it.
  - **(Max)** In your playtest you ran up the spire so pursuers would exhaust themselves.
- **Possible direction (Claude):** keep the odds, but let legs, blindness and bait move them a lot. Then running is something you do, not something you roll.

### "Weaknesses suck"
You did work out why. A weakness with one right answer makes your build meaningless. Find it early and it's an errand, find it mid-fight and the fight is over.

- **Drop:** keys. "They use fire, so bring water bolt."
- **Keep, maybe:** things that change which of your options are good. The test is whether three different builds could each use it differently.
- **Best survivor (Max):** a named person's old injury. It starts one part damaged, it's different every time, and any build can use it.

---

## 3. Things you wanted that aren't in document 5

Ordered by how strongly you said it.

1. **Show what actions cost in time, without the Combat Lens.** You called this "one of the single best fixes I can make straight away". It's the biggest thing missing.
2. **Better enemy variety.** You wrote "I have better ideas for that" and "I have other plans for enemy variety in the future". Those ideas are never written down anywhere in these files. If you remember them, write them down first. What is recorded:
   - Each one needs "a different way to kill" it.
   - Factions with one fighting style each.
   - Learnable enemies against obstacle enemies.
3. **Tougher enemies hold their ground longer.** You thought this already existed. It barely does: level adds less nerve than simply being a guard.
4. **Bosses with phases, and power-up turns.** You and Henry both agreed. Your condition: each phase is a different challenge, not another bag of hitpoints. Wait until fight length is settled.
5. **Losing without dying.** You said "yeah" to being captured and "probably" to more yielding. The line you drew: "Kill me or don't." A loss can leave you a new problem, never a worse character.
6. **Less clutter in a fight.** Show only what you need this turn, and put the rest on hover or behind a key.
7. **Reminders of what you can do.** From your playtest: "often in this game you just forget what you can do." You also couldn't tell whether backflip was still running.
8. **Scarcer fragments, cheaper common items**, so the Foundry's price means something.

### Small changes
- Split clothing from armor (already on your list).
- Take Expel out of the starting spell pool. You said it "probably needs to be purged".
- Check rolling. You wondered if it's overpowered, because it repositions you as well.
- Say what killed someone, such as "bled to death".
- Use one word for exposure everywhere.

---

## 4. Henry's point you haven't answered

> "Nothing is capable of effectively interfering with your feedback loop other than you running out of HP."

This is his strongest argument, and it doesn't depend on his light/dark meter. The Foundry makes it more important, because it gives both sides more loops and no new way to stop one.

**A possible answer (Claude):** big moves take a wind-up that opens a body part, and a solid hit there cancels the move. It uses exposure and time, adds no new number, and works the same for both sides. It would also give power-up turns a purpose.

Try it on two or three moves. If you don't like it, document 5 still needs some answer here.

---

## 5. Your statements, sorted

| What you said | Verdict |
|---|---|
| "Same rules, different resources" | Good. Your clearest principle. |
| "Warn about the danger rather than nerf it" | Good. Your best line in the whole discussion. |
| "It can't be a big deciding factor" (weaknesses) | Good, for the reason in section 2 |
| "Arms are too exposed" | Good, and the code proves it |
| "A new resource only after the others are fixed" | Good |
| "Theres already a trade economy with exposure" | Half true. It costs you, but barely pays the enemy. |
| "Clicking on high vulnerability body parts is the combat in the first 3 rooms" | True, but those rooms are where people quit |
| "It's poorly explained" | Often true, but you admitted using it as a shield. Ask: if it were explained perfectly, would it be good? |
| "You don't have to trade with your enemies to destroy them" | Weak. Your own exposure idea is a trade. |
| "He doesn't understand the resource pools" | Weak. If he can't tell them apart after all this, a new player won't. |

---

## 6. A format that stops the vagueness

Nearly everything that went nowhere was "X needs to be more Y". Four lines per idea fixes that:

> **Problem:** what happens now, in one sentence.
> **Change:** what will be different, with a number if there is one.
> **Cost:** what it could break, or what it takes from the player.
> **Done when:** something you can see or count.

If you can't fill in "Done when", it isn't ready for the plan. Put it in a "Not yet" list so it doesn't get lost.

**Example**
> **Problem:** the sword arm opens three times as much as intended, so it's always the best target.
> **Change:** a strike opens the arm once.
> **Cost:** disarming gets harder, and it's one of the best decisions in the game right now.
> **Done when:** aiming at the weapon arm wins about as often as aiming elsewhere.

---

## 7. Order

1. Commit what you have. The last commit is far behind the files on disk.
2. Warning numbers. Two values, and they protect every playtest after.
3. Damage formula, so bonuses do something.
4. Exposure.
5. Fight length, tuned after exposure because they affect each other. Recheck the warnings here.
6. Time costs on screen. This can go in at any point.
7. **A new player tries it.**
8. Foundry, arena first.
9. Enemy variety, interrupts, bosses.

`Docs/combat-foundry-plan.md` already covers steps 3, 5 and 8 in detail. It says nothing about exposure.

---

## 8. Only you can answer these

1. Enemy exposure: shown, hidden, or only when wide open?
2. What exactly do you hate about escape?
3. What were your other ideas for enemy variety?
4. How much should a better-statted fighter win by?
5. How complete should a build be by the end of a run? You like barely scraping by. Henry likes it coming together perfectly.
6. Does Henry's interruption point get an answer, and is it the wind-up?
