# Diamond particle effects: plan

Every magical-ish action gets a particle effect built only from diamonds, like the backdrops. Effects **respect
positions**: they start at the caster's hand (the rig knows where it is), travel to where the target actually stands
in the field (a person, or an object on the floor), and land there. Inspiration comes from each thing's own text in
the game: its description (`Game1.SkillSpellDescriptions`, `GiftDescriptions`, `PathScreen` level texts) and the
lines it prints when used.

Tiers (how loud an effect is):
- **T1 small**: a few dozen diamonds around the caster or target.
- **T2 normal**: a projectile or beam between two people, with a hit burst.
- **T3 dramatic**: fills a good part of the play area, lingers, layers several motions.
- **T4 screen**: the five ancient spells. Covers the whole screen, a few seconds long, with its own phases.

## Engine (`Fx/DiamondFx.cs`)

- **Display only, field only.** Nothing touches the world, it uses its own random numbers (never the world's, so
  multiplayer copies can't drift), and it only draws in the field scene, on top of the characters, inside the same
  scene fade. Other views don't show it.
- **Particles:** position, velocity, gravity/drag, life, size curve, colour curve, spin. Each is drawn as a
  `UITheme.Diamond` (filled or ring), squashed for motion streaks. Pooled, with a cap of about 4000.
- **Anchors (where things are):** each field draw records where every character and object is on screen, plus the
  rig's real hand position for rigged characters. Effects ask for `Hand(a)`, `Chest(a)`, `Head(a)`, `Feet(a)` or
  `Spot(object)` every frame, so they follow people who move or get pushed aside by the combat layout.
- **Building blocks:** emitter, projectile (straight, arced, homing, wobbling), beam, ring/shockwave, spiral/helix,
  vortex (pull-in), portal, screen wash (T4), and "rain" (from the top of the play area).
- **Triggers:**
  1. **At the cast**, where the game already knows caster and targets: `Architect.CastSpell` (Architect.cs ~9441,
     next to the existing `<spell>cast`/`<spell>hit`), each path/invocation branch in `CommandProcessor`, construct
     abilities (Architect.cs ~8370), skills (`use_skill`), `HandleGrenadeEffects` (Game1.cs ~9541), the shock mine.
  2. **Projectiles in flight**: thrown items, stars, flames, spectral bolts and force-thrown things are real
     airborne objects (`Object.AirborneTarget` / `AirborneCyclesToHitTarget`) that land later, which is why deflect
     and intercept work. Each frame the engine finds airborne objects in the field and draws their projectile between
     launch point and target, as far along as their remaining cycles say. When one lands it plays the impact. So
     deflected or intercepted projectiles visibly turn around or shatter.
- **Timing with the rig:** a cast waits for the caster's spell animation to reach its release (the palm push) before
  the bolt leaves the hand. Throws release at the strike's contact frame.
- **Tests:** `LIGHTREALM_UITEST=engage LIGHTREALM_FX=<effect>` screenshots mid-effect.

## Catalogue

### Spells (`cast ~`, Architect.CastSpell)
| Spell | Its text | Effect | Tier |
|---|---|---|---|
| water bolt | "Fire a bolt of water at the target, damaging and extinguishing them." | Deep-blue diamonds stream from the hand into a fat bolt with a dripping trail; hits with a splash fan and droplets falling to the feet; puts out any flame motes on the target. | T2 |
| chaos flare | "Fire a bolt of light and darkness at the target, causing destabilization, burning, and damage." | Two spheres, one white-gold and one near-black, orbit each other on the way; at the target they collide into an uneven explosion with light and dark shards and ember flecks. | T2+ |
| ice shock | "Expose a target to an unrelenting swirl of frost." | Pale cyan diamonds spiral around the target in a tightening vortex, then frost crystals cling and fade. | T2 |
| flash flame | "Concentrate heat energy at the target, igniting them." | Orange motes converge from all around onto one point on the target, then flash into a flame burst rising upward. | T2 |
| tremor | "Destabilizes all architects and objects in the area except for the TARGETS." | Grey-brown diamonds ripple outward along the floor in rings from the caster; everyone but the targets gets dust kicked at their feet. | T2 |
| truthfulness | "Permanently forces someone to always tell the truth to the caster." | A thin white thread from the caster's mouth to the target's head; a small ring locks around the target's head. | T1 |
| rise | "Fling an object or weakened architect into the air." | An updraft column of white diamonds under the target, then a launch puff. | T2 |
| hold | "Cause an architect to freeze in place, or an airborne object to fall out of the sky." | Four diamond rings snap shut around the target; frozen motes hang still. If it's a projectile, it breaks and drops. | T2 |
| force throw | "Throw all subsequent targets of this spell at the first target." | A violet tether from the caster to each thrown thing; each flies (the airborne projectile) leaving a violet streak. | T2 |
| shatter | "Destabilize an architect significantly, or break an unwielded, unworn object into millions of pieces." | On objects, the object bursts into hundreds of tiny diamonds in its own colour. On people, a crack burst of glassy shards. | T2/T3 for objects |
| intercept | "Instantly fractallize an airborne projectile." | The projectile splits into a fractal: diamonds dividing into smaller diamonds, recursively, then gone. | T2 |
| expel | "Banish an object or a weakened creature to the fractal plane." | A diamond-shaped rift opens behind the target, the target's silhouette folds in as shrinking diamonds, then the rift snaps shut. | T3 |
| extract | "Return a creature or object from the fractal plane, exactly where it left." | The same rift in reverse: diamonds unfold outward into the thing. | T3 |
| revive / resurrect | "Bring a creature back from the dead and grant them immortality." (resurrect also restores all parts) | Warm white motes rise from the body, a halo ring descends; resurrect adds a green-gold mending wave over the whole body. | T2/T3 |
| animate | "Raise a corpse as a shade. It joins your party." | The caster passes a spark (one bright diamond arcs to the corpse), then dark-grey helix tendrils coil up and wrap the risen. | T2 |
| emergent growth | "Cover a target in combat-diminishing plants." | Green diamonds sprout from the floor around the target's feet and climb in vines up the body. | T2 |
| immortalize | "Grant a creature immortality." | A magenta pillar of rising diamonds; a slow crown ring stays a moment. | T2 |

### Ancient spells (artifacts): T4, screen-covering
| Spell | Its text | Effect |
|---|---|---|
| ethereal rupture | "Tear apart the land with a catastrophic ethereal rupture." | The whole screen cracks along diamond fault lines; light pours out of the cracks; the play area shakes; a white-out blast. |
| emergence | "Return a creature from the dead, give them a new body, and teleport them in front of you." | Every particle on screen rushes to one point in front of the caster, forming a body of diamonds that solidifies with a radial flash. |
| eternal bind | "Enslave a creature to your will, shattering all past opinions, relations, and prejudices." | Huge chains of linked diamonds sweep across the screen and lock around the target; old "relations" shown as faint threads to others snap. |
| expunge | "Blot a person, place, thing, or idea from existence." | A black diamond void blooms over the target and spreads across the screen, eating the colour; then it collapses to a point and vanishes. |
| echo | "Conjure an exact clone of an object or person." | A mirror plane of diamonds sweeps across the screen; the target is "printed" twice as diamond outlines; the copy fills in. |

### Paths
| Ability | Its text / line | Effect | Tier |
|---|---|---|---|
| Life: pacify / tame | "Pacify/Tame animals" | Soft green petal-diamonds float from the caster to the creature and circle it calmly. | T1 |
| Life: augment | "Buff/augment your animals" | Green-gold rings climb the creature, ending in a sparkle. | T1 |
| Death: raise dead | "You conjure a spark of dark energy, and speak the name of..." | A dark spark forms in the hand, flies to the body; black-red smoke diamonds rise as it gets up. | T2 |
| Death: spectral bolt | "You fire a spectral bolt at...", "The spirit you pulled from..." | A pale ghostly bolt with a long wispy wavering tail, drawn out of the caster's chest. | T2 |
| Death LVL 8: revive on death | "Revive on death with 30 energy once a day." | Dark diamonds pull back into the body, then a grey burst. | T2 |
| Stars: starstrike | "Fire stars from your hands", "Stars fly from your hands!" | A volley of gold star-diamonds fans out of the hand and curves onto the target (the airborne stars); each hit sparkles. | T2 |
| Stars: starsmite | "Open a portal to a star and fire a laser", "A swirling vortex appears, and a cosmic energy beam strikes..." | A swirling diamond portal opens high in the "sky" of the play area, charges for a beat, then fires a thick white-gold beam down onto the target, with an impact crater flash, lingering embers and a shockwave ring. | **T3** |
| Stars LVL 2: falling star on strike | "Summon a falling star on strike." | A small star streaks down from the top of the play area onto the struck target. | T2 (extra, see below) |
| Heat: flamestrike | "Conjure and throw waves of heat", "A large flame emanates from your hand!" | A rolling wave of orange-red diamonds travels low toward the target and breaks over it (bigger at LVL 6). | T2 |
| Heat: sear / heat object | "The ... in your hand heats up intensely!" | The held weapon glows: red-orange diamonds shimmer along the blade on the rig. | T1 |
| Heat: inflame | "Set self on fire at will", "Your flame burns brighter!" | An eruption of fire around the caster, a ring of flame on the floor, then the caster keeps burning (a looping flame aura) until unflame. | **T3** |
| Light: conjure spark | "You hold your hand out, collecting light... A radiant spark appears!" | Light motes gather into the palm and pop into a spark. | T1 |
| Light: evoke strike | "A heavenly beam pierces through..." | A narrow pure-white beam straight down from the top of the play area onto the target. | T2 |
| Light: evoke blindness | "consume a spark and blind nearby hostiles" | The spark bursts into a blinding white flash ring that washes over the hostiles. | T2 |
| Light: evoke healing | "fully heal all nearby friendlies" | Gentle gold diamonds drift up from each friendly. | T2 |
| Light: evoke nexus | "A photonexus appears!" | A spinning lattice of white diamonds assembles where the nexus appears. | T2 |
| Reality: increase/decrease integrity, temperature, aerodynamics, weight | "Increase/Decrease ... of objects once" | A small rune-ring around the object: up arrows of diamonds for increase, down for decrease, colour per property (grey integrity, red/blue temperature, white aerodynamics, brown weight). | T1 |
| Reality: liquify | "Liquify objects and structures" | Objects: the object melts into a puddle of dripping diamonds. **Structures:** the whole building ripples, then pours down in a cascade of its own colour onto the floor and spreads. | T2 / **T3** |
| Reality: split | "You manifest spatial particles..." | The object is outlined in diamonds that peel apart into two copies. | T2 |
| Reality: blip | "You tear a rift in reality...", "...and blip X from reality!" | Each try opens a jagged rift that flickers around the target; on success the target is torn into diamonds that get sucked into the rift. | T2 tries / **T3** success |
| Shadow: become shadow / exit | "You enter the darkness." / "You exit the shadows." | Dark diamonds wrap inward / unwrap outward. | T1 |

### Invocations (gifts)
| Invocation | Its text | Effect | Tier |
|---|---|---|---|
| wind: toggle flight / boost | "You take flight", "You boost airborne." | Swirl of pale wind diamonds under the feet; boost = a downward burst. | T1 |
| mindreaving | "Confuse someone", "You tear a rift in the mind of..." | A purple spiral sinks into the target's head; stray diamonds orbit it dizzily. | T2 |
| detection: peer | "see through doors or into structures" | A ring of eye-diamonds expands from the caster toward the door/structure. | T1 |
| transformation: shapeshift | "You quietly transmorph into..." | A diamond cocoon wraps the caster and pops. | T2 |
| swiftness: degravitate | "Grant +1 Dexterity" | Light-blue diamonds lift off the target as if gravity let go. | T1 |
| blight: curse | "You shout a word...", "random permanent effect" | A sickly green-black word-burst flies to the target and stains it. | T2 |
| lightning | "Enemies who attack you get shocked" | A jagged cyan arc jumps from the defender to the attacker. | T1 (extra) |
| siphoning | "Heal energy when targeted by magic." | Green motes pulled into the target when magic hits. | T1 (extra) |
| invoke crystal | "You invoke the crystal... acquire the gift of..." | The crystal shatters into diamonds that spiral into the caster. | T2 |

### Construct abilities (non-humanoids keep their old overlays; particles are added on top)
| Ability | Its line | Effect | Tier |
|---|---|---|---|
| energy bolts | "fires a bolt at..." | Magenta bolts. | T2 |
| cloaking | "partially phases out of reality!" | Flickering dithered diamonds over the construct. | T1 |
| magnetic field | "radiates magnetic energy!", "...falls to the ground!" | Concentric pulsing rings; airborne objects get yanked down. | T2 |
| shockwave | "radiates an explosive shockwave!" | One big expanding ring that knocks dust off everyone. | T3 |
| slow ray | "fires an array of brilliant white beams!" | Several white beams fanning out to each frozen target. | T2 |
| pulse bash | "charges up a devastating energy bash!" | A charge-up glow, then an impact burst at the target. | T2 |

### Skills without a rig move
Strike skills (double / quick / severing) keep their overlays, as you said. That leaves **deflect, escape, finale,
concentration**:
| Skill | Its text | Effect |
|---|---|---|
| deflect | "Reverse the thrower and target of the nearest projectile that targets you." | A ring flashes as the incoming projectile visibly turns around. |
| escape | "Immediately travel through a random adjacent door, or to an adjacent block." | A dash streak of diamonds toward the exit. |
| finale | "If your next attack is fatal, critically damage all nearby hostiles." | Readying: a slow red glow on the weapon. If it triggers: a red shock ring hits every hostile. |
| concentration | "Increase focus by 1 for 30 seconds." | A calm violet ring narrowing onto the head. |

### Throwing and grenades
- **Throw at a person or an object:** the rig plays a strike with whatever's in the hand, and at the contact frame a
  single diamond in the thrown item's colour leaves the hand and flies to the target's body part, or to the object's
  spot on the floor. It follows the real airborne object, so deflect and intercept show. Close range gets a higher arc
  so it still visibly travels. **Throw (no target):** an arc out to where it lands.
- **Lightning grenade:** "explodes into a swarm of lightning, striking everything around!": a cyan flash, then
  jagged diamond bolts jump to every person in the area. T3.
- **Spatial grenade:** "explodes into a massive violet vortex, pulling everything in!": a violet vortex opens, and
  every person and object is pulled in as streaks of diamonds before it collapses. T3.
- **Shock mine:** a crackle ring under the victim. T2.

## Extras to confirm (not in the request, asked before doing)
- Stars LVL 2 falling star on strike; Body LVL 6 radiant unarmed strikes; lightning invocation shocks; siphoning
  heals; Death LVL 8 revive; Shadows invocation after being hit.
- Imbuement triggers (`ActivatePower` "onjump" etc.).
- Status auras: burning, wet, blind, destabilized, radiant, cloaked, fractal.
- Sparks and photonexus idling (a slow twinkle), undead/shade idle wisps.
- Healing items (salve, bandage), consoles toggling, level up.
- Replacing the existing full-screen `Game1.Flash` colour flashes with these particles, or keeping both.

## Order of work
1. Engine + anchors + airborne tracking, plus: water bolt, chaos flare, animate, throwing, grenades (the examples).
2. All spells, then paths (with starsmite, inflame, liquify-structure and blip as the T3 set).
3. Invocations, constructs, skills.
4. The five ancient spells (T4).
5. Whatever extras you okay.

## Status (2026-11-15, second pass)
- Built: every spell, all five ancient spells (drawn over the whole GUI: `RunTop` / `DrawTop`), path abilities,
  invocations, construct abilities, the four remaining skills plus a swoosh for the three strike skills, passives
  (falling star, radiant strike, lightning, siphoning, Death LVL 8 revitalize, abjuration), very light imbuement glints
  (`Architect.ActivatePower`), small status particles (fire, wet, destabilized, radiant, cloaked, fractal, plants,
  held, unconscious, blind), and level ups.
- Hook: `Architect.Animate` forwards every id to `DiamondFx.OnAnimate`; `CommandProcessor.CurrentCommandId` /
  `CurrentSubjects` say which command and targets it was for.
- Full-screen colour flashes removed (`Game1.Flash` is now a no-op).
- Test: `LIGHTREALM_UITEST=fight LIGHTREALM_FX=<spell:NAME | anim:ID | levelup | status | throw | waterbolt ...>,<frames>`.
- Not seen yet: liquifying a structure (the arena has none), effects in a real fight's timing.
- Also built (user okayed): conjured sparks twinkle while lying in the field (`Ambient`), and undead (`IsUndead` or a shade race) trail faint pale-violet wisps (in `StatusAura`). Test: `LIGHTREALM_FX=ambient,<frames>`.
