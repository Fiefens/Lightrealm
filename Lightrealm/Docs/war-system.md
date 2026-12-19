# Wars (2026-11-17)

## What the audit found (before)
These figures come from the old code, over three worlds (seeds 31337, 777 and 4242, age 220).

| Question | Answer |
|---|---|
| How many soldiers were recruited? | **Zero.** The recruiter only picked people *already* in a division (`Division != null`), so no division was ever raised. |
| How often did wars happen? | 11, 15 and 29 wars were declared per world, and **none ever ended**. They piled up for centuries. |
| Were there battles? | **None.** With no divisions, the battle loop never ran. |
| Did wars make sense? | Partly. Declarations came from outcast hatred, or an agitator's unrest. Style matchups never applied (lowercase vs capitalised names). The capital lookup matched any civilization of the same *type*. |
| Did they affect the world? | Only once: at declaration, unclaimed land between the two capitals was claimed. Nobody died, nothing burned, the winners got nothing, and there was no peace. |
| Were books written about them? | 0 (wars weren't writable subjects). |
| Did people talk about them? | Only the declaration (it happens in a capital). Battle lines would have had no people attached, and sat out on the frontline where nobody lives. |
| Could you join a side or fight in a battle? | No. |

## What wars do now (`WarSim.cs`, `Division.cs`, `War.cs`)
- **Declaring**
  - Outcast hatred and agitators declare wars, as before.
  - Settled civilizations now also go to war with a neighbour of another people (border tension). A side beaten in a war goes for revenge first.
  - Nobody fights more than two wars at once.
  - A war has a name ("the Uppemo-Noevdoe War") and a start year, and becomes something people write about.
- **Recruiting.** Towns at war raise divisions, about one per 250 people and at most three. They are real people (adults of the town's people, not traders and not the party), plus unnamed soldiers. Each division carries a standard: a banner in its civilization's cloth, held by its leader.
- **Battles**
  - Roughly every other month per war, the nearest divisions of each side meet on the frontline in a named battle ("the Battle of the taiga near Riauziaufaith").
  - Strength, the commander's level, style matchups (now applied), terrain and some fortune decide it.
  - The text reads plainly ("Showergaze routed Wealthwriting").
- **The fallen**
  - Named soldiers who fall really die ("fell at the Battle of X").
  - Their kin hold a grudge against the enemy commander, which feeds vengeance quests.
  - A fallen commander is replaced, or the division breaks up.
- **Aftermath**
  - A beaten division's standard is taken by the winner's commander.
  - After a rout, the winner falls on the loser's nearest town and does one of three things:
    - burns a building (its people blame the commander);
    - carries off its best treasure (which then has a provenance, and an owner with a grievance);
    - takes one of its people as a prisoner of war.
- **News.** Word of every battle reaches both capitals, where people tell you about it ("ask news").
- **Endings**
  - A war ends in victory once one side's lead in battles reaches 20 points (winning steps by the party count too), or when one side has no towns left.
  - It ends in exhaustion after 5 years with no battle.
  - A victor takes the frontline lands and the loser's lands next to them, plus a fifth of the loser's capital's wealth as tribute. The loser hates the winner for it.
  - Divisions stand down.
  - A chronicler in the capital writes the war's history: a real book, kept in the capital's library.

### Numbers after (seeds 31337, 777 and 4242, age 220)

| | 31337 | 777 | 4242 |
|---|---|---|---|
| Wars declared over 220 years | 39 | 54 | 45 |
| Won / exhausted | 10 / 25 | 27 / 24 | 12 / 29 |
| Running at the present day | 4 | 3 | 4 |
| Divisions raised | 405 | 592 | 487 |
| Battles | 1101 | 1532 | 1119 |
| Named soldiers fallen | 245 | 362 | 279 |
| Standards taken | 185 | 283 | 191 |
| Buildings burned | 45 | 51 | 41 |
| Treasures plundered | 35 | 49 | 47 |
| Prisoners of war | 33 | 69 | 45 |
| Battle news reaching capitals | 1342 | 1774 | 1298 |
| Histories written | 24 | 40 | 27 |

## Fighting in a war (`Quests/WarQuests.cs`)
- **The quests.** A town near the front of a running war asks the party for help (the `warfront` seed), with whichever of these can be done:
  - **hold** its hall against an enemy division's soldiers, who come in waves (a battle you're in);
  - **kill or capture** an enemy commander (captured ones are brought back tied);
  - **take back** a standard the enemy carried off.
- **Links:**
  - `war.officer`: the asker's side is still at war; go after another commander.
  - `war.standard`: a commander you dealt with still carries a captured standard.
  - `war.prisoners`: a commander you dealt with holds prisoners of war; free them.
- **The effect on the war.** Every war step done moves the war toward the side you fought for: +2, or +3 for a commander. A commander killed or captured leaves their division leaderless. Enough of your help ends the war in your side's favour, with the same lands, tribute and history.
- **What it leaves behind.** Battle deaths are killings: vengeance quests can grow from them. Plundered treasure, taken people and burned buildings feed possession, captive and raze quests.

## Tests
- **The war audit** (`LIGHTREALM_UT_ONLY="war audit"`, info only): the numbers above, plus whether a war quest can be made right now.
- **Unit tests:**
  - a battle kills real soldiers, the news reaches the capital, and the standard is in the leader's hands;
  - a victory takes land and tribute, is written down, and the divisions stand down;
  - a war step done moves the war, and tipping it ends it.
- **Real play** (`LIGHTREALM_QP_SEED=warfront`): three war quests on seed 4242, 48 checks passed, 0 failed. These include a hold against three waves, an enemy commander captured after fleeing to another town and brought back tied, and another commander killed.
