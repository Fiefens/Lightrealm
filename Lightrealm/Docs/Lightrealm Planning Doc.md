# Lightrealm Planning Doc

*Compiled from playtest notes. Wording preserved; only punctuation, capitalization, and spelling cleaned up. Items sorted by category.*

*Status: every section marked DONE is implemented (uncommitted, rounds 1-7 + Drift, 2026-12-04/05). Drift is built (single player and multiplayer, text in the language file) and Ascendant recruiting is fixed. Leftovers: mercenary gang-up balance (your call), "map ding for a bastion" (no repro), shadow fountain GUI (list now refreshes; no new screen).*

## Standing Instructions — DONE

* First, a key important thing: Add any new dialogue to the END of the language file.
* Check this first before determinism is broken: I just played a full run and leveled up absolutely zero times. I thought it might be because my character was a high level, so I checked the code and they were only level 4? Anyways, fought off a construct at a fortress and it didn't level me up, and I haven't got a single level this whole game, so I'm assuming my character was naturally level 4 (makes sense, they were armored). It is Havocique Preiner in seed 1122703004.
* BEFORE YOU MAKE DRIFT though, reach out to me with concepts and ideas. Given that it's a "segue" into the main free open world game.

## Crashes, Softlocks, and Performance — DONE

* Crash 4 in the crashes folder is one where I arrived at a keep and an entity was not found in the dict. It was the same issue as one of the other crashes: architectswhosurrenderedtome had a deleted architect in it.
* I entered a new location and got this report: C:\\Users\\maxpi\\OneDrive\\Desktop\\Random Folders\\True Lightrealm\\Lightrealm\\Docs\\crashestoread. Has to do with architects who surrendered to me; one got deleted. I'm assuming this is because the concatenator for an abandoned structure purged an architect that was in my surrendered architects list, and the companion freaked out.
* I commented out the surrender companion message to prevent a crash. Fix that.
* The new "deletion so that saves aren't as big" concatenation-y thing is causing a lot of crashes. Seriously stress test that system with a lot of new tests.
* I got into a weird softlock I'm not sure how I got into. I was leveling up paths, then I went to imbuement managing, but I don't know how I did this tbh. I clicked return on imbuements and got back to paths, then clicking X on paths brought me back to imbuements. Weird. Idk, eventually it stopped.
* This is probably fixed already, but I saw the "all your characters are dead, you have fallen, you can keep watching the others."
* Still took hella long to load a saved game. Do some experiments with how stuff is saved and how to concatenate worlds that have been loaded a bunch of districts a bunch of times, but also, remember that last time this was tried it led to a bunch of crashes.

## History Generation and World Simulation — DONE

### General History Issues — DONE

* There's a lot of issues in history that have popped up with the new features and old ones alike.
* There's some events with only a year and no month (made X their home, rivals, apprentices), and some of those events are stupidly formatted (one said 1/0 (year 24)), which makes no sense. Make sure all historical events are formatted the correct way.
* A lot of duplicate same-month lines. A group can completely fail in an attempt to free X; up to 3 copies of that I saw at a time.
* The same battle report reached one town 8 times in years 31-32.
* One of the six inheritances, one is from Miragens Xartwell, who was a character with no recorded death.
* Old age deaths range from 52 to 151.

### Dead People Acting — DONE

* Dead people keep acting in some instances. I had someone die of old age and then be targeted by a kidnap plan, get captured, declared an enemy, and then begin studying at a library. This... shouldn't happen. Do a pass over all the actions and make sure dead and bound are blocked where it makes sense. One guy was killed by a beast and then married and had a child. 15 couples in one of the worlds had a dead spouse. A guy died in 74 and then founded a group, purchased a legendary shield, and declared enemies on some people. His corpse was also carried to a tomb 31 times over his "death." Dead people often appear as squad commanders or soldiers, and lots of kidnap, capture, corrupting, and other actions in worldactioninitiator target the dead.

### Captives and Rescues — DONE

* A lot of people are freed heroically or fail to be freed without any historical mention of their capturing.
* Captives are still able to do a lot of things. I had a captive found a mercenary group and buy a home and command troops in battle and enroll at a library without ever being freed.
* Rescue loops are a problem. People try to free people in their "faction" or "group," but if they fail a certain number of times they might have a chance to abandon that person. Right now Chronosyn Dallard was a guy held 101 years with 18 failed rescues by the same group.
* In one of the worlds, of the 1595 devised plans, 1239 of them were foiled and 353 actually happened. 1136 of those foils are executor imprisonment, which may be tied to this world's kidnapper, or could be tied to the fact that maybe plan generation doesn't check its faction members are bound before deciding which faction members go.

### Children and Marriage — DONE

* Children are "spawned in." They should start at age 0. All 167 couples have children within 0-6 months of the wedding, usually 1 month, with up to 30 CHILDREN AT ONCE. Tune it down a bit, and make it so it's more likely that longer time passes. One of the children was born in 185, joined a group, then immediately got married in 186. I also had 33 child events with no marriage on record, and 33 marriages with no child event, which may be a logging mismatch.

### Wars and Battles — DONE

* Most battles have VERY small soldier counts. Squads should be bigger, but not too much bigger because not many historical architects are recorded. An 8v8 makes more sense than a 1v1 "battle."
* 74 of 165 wars had zero battles and zero dead, which was super weird.
* Wars are only named after the two civs, so two wars with the same civs against each other can be named the same thing. Name them The First, the Second, and name them about the conflict (i.e. in the generic hatred dictionary, you can see why each society would declare war on the others: druids vs shade because druids are all naturey and shade are a sludge of natural destruction, photonexuses are perfection and ordery and anarchists are not lololol; all the hatred dictionary entries have some story).
* A lot of the followed-suit declared enemies are repeats of the original. It's intended to have a lot of declarers, but "Spectris declared Shobenstein an enemy. Spectris followed suit" should never happen. Don't list the same guy in the list of followers.

### Other Simulation Behavior — DONE

* A lot of apprentices are apprenticed to an Indolent, who is someone without a job.
* Nebulonern Netts is stationed in a garrison 37 times, bouncing between Gaseyibosing and Icyediauwelcome every few months. Hold them up a bit.
* Stolen items, the whole "went missing, X took it" events, bounce back and forth, where something like a Sirvenifodi chalice goes from Mode to Nrooms to Mode to Nrooms and whatnot. This is honestly fine tbh, but make it make sense.
* Libraries are burned, and then people still study them. Add the ability for townspeople to repair structures, but structures should probably go unused in many places if burned.

## Boats — DONE

* Draw the boat OVER the hexagon that's in the middle of the screen, like the boat should be drawn on the player hex in travel mode if the player is in the boat.
* Run a lot of tests on boats: what happens when you load a district with them, what happens when you unload, what happens when you load one with a boat and leave the district with the boat destroyed, stuff like that. If I am in a district and I have my boat and I enter a structure, do I step off my boat? Can the boat move on district tiles that are not land (it shouldn't be able to)? Can I dismount from my boat? There's a lot of brokenness that's inevitable to happen.
* I also had a boat loaded into a district and immediately crashed.

## Quests and Commissions — DONE

### General Quest Feedback — DONE

* Finally, finally, finally got a quest in normal gameplay. The mining quest is a bit much though; commissioning in general feels like house chore work. I went ahead and did an analysis of all the seeds, and I have a few problems: Claim should be a bit more interesting, definitely have guards there to stop the claim. Cultists should probably be more in-depth; retrieving something dangerous from an isofractal place would be cool. Anarchist quest is good. Shade should not give quests; they are too primitive. Make it slightly less hand-holdy (the ore quest, for instance, felt like a player tutorial rather than a task for a semi-experienced player).
* Despite the fact that it's getting removed, I totally completed the lady's bar quest and she did not care. Make the quests far more in line with actual history generation and important things in the world and less about small tasks. The goal is to engross the player in the world.
* All in all, I think quests are making good progress. It just seems like a lot of them feel pretty pointless.
* The next step of the quests needs to come from a sensical source. I picked up standard of mousenation and I got a text immediately after: "I only did what miragyn iahan told me. Eldyorda. They're in confuzeslip." This dialogue makes no sense, and I also got it from a banner.
* "Deal With XYZ" is vague. Am I meant to capture them, kill them, force them to surrender? Weird.
* "Offer your assistance" for quests should be a suggestion, not a "OFFER THEM YOUR ASSISTANCE RIGHT NOW. DO IT NOW."

### Quest Givers — DONE

* For people who give objectives, make sure they're ALWAYS standing outside, and make it so they don't move. Also give them a spawning block that isn't random so the player can go back to them always. Once their quest fizzles, they can be normal again.
* The architects who offer quests still have move A.I. when they're supposed to be stationary. One went inside and I lost them. It also said "Paragonoth Juigley," using the name, when the architect hasn't been met yet, so there's no way I could know who that is. Use the first referred-to name.
* Have the person introduce themselves such that now I know the person's name, both literally and my character adds them to known archs.
* "Word around X is that Y is asking for help" is fine. I've noticed a lot of them wait at the well where a thousand people are; don't let quest people go to the well. Also don't send off a million quest messages ("Word around the X is that X is asking for help"); that's a bit much. Just do a small "The pink marking on the map indicates someone is requesting help with a specific task" or something.
* Killed a mercenary; I think he was in charge of guarding the quest? Not sure. He attacked me close to the quest district.
* I killed someone and they like... had... a forge... on them? Why was this allowed lol. Ohhhh, I checked the item and it says it was made by someone and sold to the guy. If they make something huge and sell it to someone, put it in a structure lololololol. This guy was also the guy who was offering the quest... tried... to kill me lol.

### Quest Dialogue and Hints — DONE

* The "would you tell me where I can find" says "yes they're in the structure X." Don't say that. Instead say they're in the forge X or they're in the house X or say the actual structure.
* Three guards all said "you're here for it, I know you are," and they all said the same line at the same time. Weird. Maybe only one should.

### Quest Markers — DONE

* You also gave me a location marker that flashes on a mountain, which would be impossible to get rid of by visiting.
* I got a map ding for a bastion though. Which was strange.

### Pirate Cove Quest Playtest Notes — DONE

* I was in a pirate cove. Someone had an ancient standard I needed to steal. I got to the place and asked around; they kept saying east, even when I was against the eastern wall. Couldn't find him to save my life until... yeah, it's a dead body. No wonder I didn't see him. I checked the loot around him though and it was just outfit stuff. No item.
* Then I asked where the standard was. A pirate said it was in the cove. Sure, it probably ended up there when he died. Then FOUR WHOLE GUARDS, four guards, were at the cove entrance to protect it. Seemed like a lot for a low level quest, but I fought them off. I tried my best, but four guards, no matter what level, were too much, let alone four of them. I left and returned, but for some reason only one guard was left. I killed them, the other guards showed up, I picked up the key, and ran inside. I desperately dashed in, the razed building, and searched for the standard. It was piled in with a bunch of other junk. Honestly was pretty fun to run from the guards while trying to find it desperately.
* I couldn't find the standard in the building, and everyone said it was there so I left. Then I came back. It totally ended up spawning in there this time.
* I successfully planted the banner though and got an invocation crystal.

## NPC and Architect Behavior — DONE

* A lot of people... just... try to kill you? THIS IS GOOD. I love that there's probably a good reason they have. I just want them to say it. When they immediately form their first opinion of you and want you dead, that code, do a voice line. It can be a simple "Intruder!" or "Invader!" or "Interloper!" I like one of those three. Make a few more simple ones for others. But other lines for other reasons, i.e. someone just randomly attacked me in town square and I had no idea. If it was quest related.
* Another sorcerer I encountered who didn't immediately try to murder me.
* Make people try to uhhhh... flee a burning building lol.
* Mercenaries do that thing when outside where they call for their friends. So you have the 7x7 district and there's 4 mercenaries outside the outpost. One is attacked by the player, and the other two come a-running because they're in the same group and they get the same task. Cool feature. But they're also REALLY strong together... idk, not sure how to balance that because I want them all to be there; I think the intelligent behavior is good, but if there's only one the fight is easy, and they're really challenging right now. Even a 2v1 is challenging; a 3v1 is impossible at that level. Also... sometimes they gang up, and sometimes they don't?? The last game I played they all attacked. This game I played, I killed them all one at a time, and NONE of them leveled me up. If that has to do with repopulation or something, let me know.

## Combat and Balance — DONE

* How long does entering a building, entering a door, or moving to another block take on 1 speed? I feel like when I enter a room the enemy can just hit me 3 times before I have a chance to do anything. That's a huge reason the early game is so difficult: combat is designed to be "balanced," and yet the player enters a room and they're at a disadvantage to someone who is already defensive.
* Too many creatures are fleeing. I need to be able to secure SOME kills so that I can get levels.
* The beasts that spawn in starter rooms strip away all their natural armor.
* I surrendered but was still able to pick up my weapons without any confrontation. If I pick up my weapons or anything on the ground. Furthermore, I was able to pick up my weapon and bash his head in with no reaction. Something is wrong with the FF system.
* Convincing someone is too easy, and also the top bar starts auto-failed for some reason.
* Rework the "energy flux" thing where you absorb their essence and it heals you. If you were the last person to do a blow, throw a thing, use an ability on them, etc., then YOU are the only person healed by the schwoosh. It should be a bigger heal too. The goal is to make it more possible to win 1v2s. Make a particle effect where sparks fly up from the deceased and enter you. Shade them so that it's darker for nightfell and brighter for luminarch and in between for anything else.
* Then I fought a titan. It seemed like a good time. It felt really balanced later now in the game.
* Fortify everything shouldn't fortify held objects, just armor and body parts.

### Healing and Resting — DONE

* I got in a fight at a tavern in a town. My autoheal kicked in. But it took like a minute before it was like "you stop resting because your health didn't go up for 30 seconds." Waiting 30 seconds in this room took a hella long time.
* I literally almost died trying to heal after combat with the autoheal because of path of storms.
* "You're fading, you don't have to win this one, 'Path to Exit' gets you out." No it doesn't?????? It actually has a pretty good chance of getting you killed if your evade sucks. Don't suggest that as a tip.

### Paths and Skills — DONE

* Give path of forgers an imbuement "storage" of sorts, letting them store up to 5 imbuements on their person, allowing them to then move those to other items.
* Rework finale: "Your next attack has 15% more power. If lethal, gain 12 x XP from that strike."
* Add a new skill, Dash. It immediately sets your distance to 0 for a target, and destabilizes them for half a second.

## Items, Imbuements, and Inventory — DONE

### Imbuements — DONE

* "Regenerate 1 energy every 3 seconds" has got to be the worst imbuement I've ever seen.
* The payoff weapon imbuements are so bad. Why would I want a "destabilize ONLY wet enemies" when I might have a necklace that makes ALL attacks at ALL enemies cause destabilization?
* I probably already mentioned this, but the fact that conditional weapon imbuements are so much harder to trigger and their bonuses are so little, it feels really worthless to go after triggering them.
* When I take something from a chest with imbuements, I don't get the imbuements popup.

### Inventory and Containers — DONE

* The pages for your inventory could easily be way longer. Do some experimenting with that; I think they could at least fit a little less than double the current items before paginating to another page. Also add buttons for that lul.
* Shadow fountains need some work. When I take something out of them, the display doesn't update properly. Make sure it's always updating and that I can click items inside the shadow fountain to remove them. Tbh a shadow fountain GUI is probably more useful.
* If you try to drink more than 2 potions per location, you get sick and can't drink a third. It does not consume the potion. You are not warned until you try to drink the third ("player is too sick to drink any more potions").
* Don't name crafting materials after crafting them; just name the finished products.

### Sweeping Structure Loot — DONE

* Sweep structure loot should take items from pedestals.
* I was sweeping structure loot and again I ran into a room with a creature hostile while holding 4 pots. Speed was hella low, couldn't react, and immediately died. I should not be able to enter a NEW room with ANY items got from this structure during sweepage in my inventory.

## Structures, Buildings, and Calamity — DONE

* I razed the building and everyone inside died. I think you should give an indicator after it's burnt, like, make the house draw a VERY dark gray. Or all razed buildings like that.
* Houses' names aren't visible right now. It just says 1 house, etc. That's to not make things too complicated. BUT IF A HOUSE IS IN ONE OF YOUR QUESTS, draw the name of the house instead; still draw the others in the concatenated list, but yeah.
* I liquefied a structure in a district. The items that are on the ground are supposed to go into the first building when you leave the district; automatically they go there. But with no structure I came back and my item was gone.
* The "rings" that calamity structures make need to be tighter and closer, i.e. the tower ring should still look like a ring even if sporadic, and same with the other rings. The towers spawn too far from the stronghold as well. The keeps should stay sporadic though; they are meant to be quickly accessed.

## UI, UX, and Companion Messages — DONE

### Buttons and Controls — DONE

* The Receive Payment In Fragments button shouldn't be a "new button." It should be a button that's on top of the Pay Debts in Fragments button. The button that is visible is either NO button (if you and the market have no unsettled debts), the Receive Payment in Fragments button (if the market owes you something and has available fragments/prisms), or Pay Debts in Fragments (if you owe the market something and you have available fragments/prisms). Only see the Receive Payment in Fragments if they owe you more than 9.
* Remove the "items carried between realms" button.
* Flash the menu button when the character can spend a level. Then flash the path button when they can spend a level. A swift flashing at first, and then slow it down.

### Commands and Text Input — DONE

* Typing "open void" doesn't do anything because void is a subject. Do a pass over commands that were intentionally changed because of the subject getter system.
* When I type "wait five cycles," I can't redo the command because it's treated differently. Put it back in the redo commands and make it the thing it can UP arrow to. Allow me to up arrow more than 1 command as well.

### Indicators and Warnings — DONE

* The "convince me to stay away" indicator needs to be changed, i.e. it says an outpost is beyond me when I'm level 1, which is not remotely the case.
* I got a "this place Is BEYOND you" thing at a... town? No, really.

### Companion Messages and Tutorial Hints — DONE

* Remind the player that they can click the orb to heal and that they can auto heal after fights somehow in companion. Tell them they can click it to heal after their first fight. I get that it already does that after a few secs, but probably make that one a bit quicker because they can get into another fight fast.
* Why is "orb" in healing?
* Let the player know if they picked up something huge and it's weighing them down with a companion message. But only if it's something huge.

## Visuals, Textures, and Animation — DONE

* Modify the body slam torso texture so that it's fuller and is a full body part with borders. Right now it looks super fuzzy and weird, probably because the texture is improperly sized.
* The animation system is amazing. It's nearly perfect. But I noticed that when I was holding two iron shortswords, there's a giant crack in my arm and the second sword is held all awkwardly. Check out what went wrong there.
* The Vine outfit is supposed to be a new texture of tendrilous vines that don't cover much but are modest. Right now it doesn't draw on me, and right now the druids still have their old outfits (which aren't much, but yeah). The vine outfit should be a new texture for both male and female versions and a special item. Retain the same rules: don't draw undergarments when worn, and ALL druids wear them. They're also always dyed green, lime green.
* Skirts, robes, kilts, and other dress-ish items split apart when walking. Is there a way to make them filled out?
* Fix the robe texture; it's terrible.
* I was fighting a lot of people, and a lot of people have a boot that is one color and another boot that is uncolored. Boot pairs, shoe pairs, and glove pairs should all be the same color if dyed.
* It bothers me that the monarch punch icon has fingers when they canonically don't have fingers.

## Realm Data and Writing — SKIPPED (the shipped realms are test realms; realm designer GUI wording set aside)

* Do a massive textual overhaul of realmwalker data. I really want to emphasize that realms are WORLDS, not single adventures. I.e. a level 1 realm is supposed to be an experience with one to many stories, fragments of lore, not necessarily a fully directed path. The player is supposed to explore the handcrafted world and see its dialogue and notes left behind and other features and discover the story of the world for themselves, while also completing some quests around that may give them direction or their level up.

## Game Modes and Drift — DONE

### Quick Start / Game Mode Select Rework

We are not implementing drift yet. So let me know when you get here and we'll theorize a biton opossible ways to implement this mode because its going to be the whole "get the player into the game" mode.

* A quick start button, calkled Drift. After the world generates, there's 3 options instead of 2 (stacked vertically, the buttons). When one is hovered over, you see the description of it to the left. (This is a rework of the game mode select screen.)
* The first option is Drift. You are thrown straight into the world and given a general direction to go in. The next is Chronicle. That's the current main mode where you select everything. The last is Ascendant, which is the convoluted association manager. How each mode should be described:

  * Drift: Immediately get a character, decide their starting kit and stats and want to from 3 of 5 random presets, and get thrown into the world with a general direction and long-term task to complete that's actually interesting.
  * Chronicle: Raw, unscripted, unfiltered access to the world of Lightrealm. Find a character in the world, build out their skillset for combat, and shape the next part of their story.
  * Ascendant: Inherit a network of people, places, and resources, and deploy parties... the whole shebang. Read the current desc.
* Recruiting in Ascendant never works. (Fixed: the whole town is searched, not only one district; a random free person is asked; with nobody named free, one of the town's ordinary folk steps up; player squads are a bit more persuasive.)

### Drift Ideas



* Open with a pressing situation and some visible leads, and make it easier to find information about where to go. That's the main goal of Drift: to feel like there's depth but your player is already in the situation and isn't a nobody. They know everything they have to do, but the player does it.
* Drift isn't a totally scripted playthrough. It's a launchpad. It's designed to give you a direction that you could follow as long as you want before you rail off.
* Somehow tie it all into the actual gameplay. Drift is a launchpad also for realizing the story depth of the game. Somehow, the player needs to be given information about the world from something. Not too much so they can get into the action, but enough so that they know what's going on in this scenario, this part of the world, this gameplay.
* Somehow optimized for 2-hour "ohhh I understand" moments.
* If you die, the button doesn't say "resume the cycle." It says "drift again" or something similar, and you start a new Drift game in the world with a different scenario.
* The key with Drift is that the WORLD won't be scripted, but a clear path is made for you to follow based on things happening in the world and what some architect's desires might be.

