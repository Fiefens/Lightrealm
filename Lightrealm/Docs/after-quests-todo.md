# After the quest system: the next list (2026-11-17)

Start this once the quest system is definitely working and tested, and everything in quest-redesign-ideas.md is built.

## Calamity spread and keeps
- **Calamity spreads too slowly to finish.** With the early-calamity fix, keeps don't get placed by year 200. At year 250 towers and keeps did get placed, but only 1-2 keeps, and there are more towers than keeps. That makes no sense: the keep is the introductory dungeon, easy to find, and it leads deeper into the campaign. Speed up how fast the calamity branches out.
- **Recruiting, not a cap.** `MaxKeeps` is not the way to limit keeps. Restore the old recruiting system (the `switch (Calamitizer.Level - 2)` counts), but normalise it:
  - Keep the variance in who recruits how many, but have it even out, so there are roughly X people at level 6, X at level 4 and X at level 2.
  - The average number of keeps was fine before. The problem was the swing: level 8s recruiting a huge number vs a few, and the big one recruiting many monuments vs few.
  - If a high-level recruits only two people below them, those people work harder, so the world still gets enough keeps.
  - The keep and the initial maps are the only entrance into the calamity line and progression, so this matters.

## Combat and visuals
- **Off-hand shield.** When blocking with a shield in the off hand, the shield (and the block) isn't visible; the off hand isn't drawn. With a one-handed battle axe overhead, the shield in the other hand doesn't show.
- **Heal button indicator:**
  - It draws under the nearby sentients' text, so you can't see it.
  - It should appear only if you hover the orb first and then move onto the menu, and then stay. Hovering where the menu would be, without the orb first, should show nothing.
- **Tarnished armour** didn't show up as dark metal when worn. Check whether this is undyed items not showing their material colour.
- **Dragging an attack onto a leg.** On a many-legged creature, dropping the attack icon on the rightmost legs doesn't hit (legs 9 and 10 fail; leg 8 works). Letting go of the mouse on the leg does nothing.
- **Skill animations:**
  - Some skills should play their custom animation only when the actual attack happens ("the attack is a devastating body slam"): body slam, leg sweep, and the like.
  - The flash ones (severing strike etc.) can still play when the skill is used.
- **Body slam icon.** Add a torso attack icon and diamond that shows only while "body slam ready" is set (you just used the skill).

## Items and loot
- **Discarded clothes pile up.** Locations don't need to store every dropped item; 79 left shoes, right shoes, etc. were found in one place. Stop keeping that clutter.
- **Tools as weapons.** Wield should work with tools. Tools shouldn't attack worse than weapons (a scythe should be just as strong a piercing weapon), and a scythe is two-handed.

## Status and rest
- **Say why you're blind.** Every "you are blind" should say what did it ("you were blinded by X": a water bolt, both eyes lost...). Maybe a small panel that explains it.
- **Resting stunlock.** "Wait until fully healed" locked the game. If you've rested 30 seconds and time doesn't advance (or health doesn't go up), stop resting and say why in a normal message.

## Abilities
- **Path of Reality, ninth ability:** raise the integrity of everything on your person (all body parts and items) at once.
- **Imbuement wording.** "Seven seconds in one block or room" is too long for that imbuement ability; make it 5 seconds.
