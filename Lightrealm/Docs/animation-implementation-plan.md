# Rig animations: implementation plan

Source of truth for the motion: `Content/animations/Sprite rig lab.html` (the rig, every animation's keyframes, the
weapon art in `WART`, strike timing in `CT`/`WTEMPO`). This plan moves it into the game.

## Decisions (from the user, 2026-11-15)

- **Ship every lab animation except `turned`**, which won't be used.
- **Queued.** When a character acts, its animation joins that character's queue. The more animations are queued, the faster
  they play.
- **Idle stance only while engaged.** The lab's `idle` loop is the in-combat stance. Use it only while
  `CombatView.Engaged` is true. Out of combat, characters keep today's static idle sheet.
- **Everything else plays only when its action is used.**
- **Magic for now.** Invocations and any path-based ability use the lab's `spell` animation, with the magic tinted the
  ability's path colour (`PathScreen.Paths[*].Color`).
- **Attack and reaction play together.** While an attack waits for the defender's reaction, neither animation plays.
  Once the reaction is chosen, the strike and the reaction start at the same moment.
- **`ready` is never a resting pose.** It is only the in-between of a strike: idle → ready → strike → back. No
  character is ever left standing in `ready`.
- **Enemies get the animations too**, under the same attack/reaction rule.
- **Old overlays.** The fading pose "icons" drawn over characters for reactions, attacks, skills and spellcasting are
  removed wherever the rig replaces them. **Hit overlays stay for now** (they'll go later). See Step 3.
- **Prone** is included: prone characters lie on the rig in the field (see Step 3, Prone). The user approved the
  "rise, act, sink back" handling for prone characters who act.
- **Per-state sheets purged.** Only `character_sheet_idle.png` (plus `character_sheet_special.png`) is built. The
  prone/attack1/attack2/combat sheets were moved to `Content/character art/legacy/`, and `SetSheetState` was
  removed. Outside the field, prone characters now draw with the idle sheet.
- **All old things keep the old system:** non-humanoids, and every overlay the rig doesn't replace.
- **Field only.** Rig animations are drawn only in the field: the characters standing in the middle of the screen.
  Everything else that draws a character is untouched: mirrors/portraits, the F2 screen, the party row at the bottom,
  the reaction screen's two figures, the message screen, crafting, the character editor.

## What the game has today

- `Architect.Animate(id)` (Architect.cs:88) appends `(id, 0)` to `Architect.AnimationFrames`. That list is
  `[NonSerialized]` and display-only (each copy plays it at its own pace), so it can't cause a multiplayer desync.
  Callers already exist for nearly every action: reactions (Game1.cs:5844 onwards: `parry`, `duck`, `block`, ...),
  weapon attacks (Game1.cs:5508 `pierce`/`notpierce`, hit reactions at Game1.cs:6331), spells
  (Architect.cs:9464 `<spell>cast` / `<spell>hit`), skills (CommandProcessor.cs), prone (`goprone`/`getup`).
- The consumer (Game1.cs ~19604, inside the character draw) plays the head of the queue as a **static pose cell**
  from `CharacterRectsCombat/Skills/Spells/...` for 75 frames with fades. It only speeds up once 5 or more are queued
  (+10% per extra).
- `CharacterSheets` + `Architect.SetSheetState` pick the base sheet (`idle`, `prone`).

So the queue and the triggers are already in place. The work is (1) a C# port of the rig, and (2) swapping the static
cells for rig animations for the IDs the rig covers.

## Step 1: port the rig to C# (`Rig/` folder)

Port the lab code exactly rather than redrawing it with rotated SpriteBatch quads. The lab's look comes from its
nearest-neighbour `blit` (with the "thick" weapon sampling and dithered ghosts), its two-bone `ik`, and the part prep
(`healPart`, `backLegOutline`, hip caps). A GPU rotation would blur or shift those pixels.

- `RigParts.cs`: from a character's body cell, build the parts like `bodyParts()`/`itemParts()` (torso, head, legs +
  hip caps, arm upper/fore, dimmed back arm, clothing split per part). Cache per (race, sex, outfit, dye). Rebuild
  only when equipment changes. Part masks come from the lab's `MK` mask images (export them as PNGs into
  `Content/animations/`).
- `RigWeapons.cs`: `WART` → `Color[]` sprites, using the same pixel lists as `Tools/weapon_icons/dump_wart.js`
  (export them once to JSON, or translate the 20 functions by hand).
- `RigAnim.cs`: `K(...)` keyframes, `ANIM`, `GUARD`/`READY`, `seqFor`/`curSeq`/`sampleSeq`, easing,
  `CT`/`WTEMPO`/`UNIT`. Hold this data in C#, and add a short script that pulls the ANIM table out of the lab so
  later tweaks there can be re-synced.
- `RigRenderer.cs`: `render()` → a 100x88 `Color[]`, uploaded with `SetData` to one small `Texture2D` per visible
  character, then drawn upscaled with `SamplerState.PointClamp` in place of the body cell. Include the spell motes,
  legsweep dust and hit flash. Cost: a few thousand pixels × ~10 parts per character per frame, which is fine for a
  room's worth of characters. Only re-render when the pose changes, so the idle loop can render at ~12 fps.
- Hair and eyes: reuse the existing hair frames and blink timing (`CharacterSheets.HairTicksPerFrame`, `BlinkFrames`).

## Step 2: animation queue → rig

Add `Rig/RigQueue.cs` (display-only, never saved, keyed by Architect like `_animAdvancedOn`):

- `Architect.Animate(id)` stays the single entry point. In the consumer, map the id (table below). When it maps to a
  rig animation, play it on the rig; when it doesn't (`read`, `pickup`, `flatter`, conversation poses, ...), keep
  today's static-cell path unchanged.
- **Playback rate** = `1 + 0.35 × (queued − 1)`, capped at 3×, applied to the whole queue instead of only from 5
  up. Tune the constant in playtest.
- **Chaining:** every lab animation starts and ends on the weapon's guard/REST pose, so back-to-back items chain
  without fades. When a strike follows a strike, start it "from ready" (no windup), exactly as the lab's
  "strike starts from: ready" option does.
- **Base pose when the queue is empty:** if `CombatView.Engaged`, the `idle` loop (weapon guard). Otherwise the
  existing static idle sheet. `OnGround` keeps the prone sheet. The lab's `prone` animation plays on
  `goprone`/`getup`.
- **Strikes:** always the lab's strike sequence (idle → ready → strike → follow-through → back to idle). A strike
  queued right behind another strike may start from `ready` to skip the windup, but `ready` is never a pose the
  queue rests in.

### Attack ↔ reaction sync

How it works today: when an enemy attacks a party member, `UpdateSelfActionsAndSuch` returns the attack. Game1.cs
(~15823) stores it in `StoredAttack` and switches to the `reaction` screen. Only after the reaction is picked does
`CalculateAttack` (Game1.cs:5488) run. That call queues `attacker.Animate(pierce/notpierce)` (5508) and the defender's
reaction (`TargetArchitect.Animate("parry")` 5939, `"duck"` 6054, ...) in the same call. Attacks the party makes, and
enemy-on-enemy attacks (`"decideforme"`), go through the same call. So the game already holds the attack until the
reaction is known. Nothing should be queued for it while the reaction screen is up; keep it that way.

The gap: the two animations land on **different characters' queues**. If either character already has animations
queued, the strike and the reaction drift apart. Fix:

- `Animate(id, syncGroup)`: `CalculateAttack` creates one sync id per attack and passes it to the strike, the
  reaction, and the target's hit overlay if the blow lands. The hit is still the kept old overlay for now; it waits
  with the group and appears at the strike's contact frame.
- A queue item that has a sync id starts only when every item in its group has reached the head of its own queue.
  The character that gets there first waits in its base pose (combat idle), never in `ready`.
- Once all are at the head, they start on the same frame, at the same playback rate (the fastest of their queues'
  rates, so they finish together). The reaction's key moment (dodge low point, parry contact, block brace) lines up
  with the strike's contact frame: the reaction starts late by (strike contact time − reaction key time), clamped at
  0. Contact time is the end of the strike segment in `seqFor`. Reaction key times come from each reaction's keyframe
  weights.
- If one side can't play (character left the room/block, died, or isn't in the field), drop it from the group so the
  other doesn't wait forever. Also add a safety timeout of about 2 s.
- Display-only, like the queue itself: it never changes world state, so multiplayer copies can't desync. Each copy
  syncs its own drawing.

### Field only

`DrawCharacter(a, x, y, scale, inverted, mirror)` is used for the field and for several other views, and
`mirror == false` is **not** enough to tell them apart. The reaction screen (Game1.cs:22521-22522), the message
screen (22813/22816) and 24734 also pass `false`. So:

- Add a `field` parameter (default `false`), and pass `true` only from the scene's entity loop (Game1.cs:21674, the
  `entitiesToDraw` loop that also fills `InteractionWheel.SceneHitboxes`).
- Only a `field` draw renders the rig and advances or consumes rig queue items. Every other view draws the plain
  character and leaves rig items in the queue for the field.
- Old overlays that are kept (see Step 3: hits, conversation, `read`, `pickup`, ...) behave as they do today
  everywhere. The ones being removed are gone from every view.

## Step 3: mapping, and retiring the old overlays

Today's "animations" are single pose cells that fade in and out over the character, drawn by the queue consumer
(Game1.cs ~19604) from `CharacterRectsCombat/Skills/Abilities/Social/Constructabilities/Variety` (loaded around
Game1.cs:8617–8800). For every id the rig now covers, **remove the old overlay**: the id becomes a rig item and its
cell is never drawn again. Delete those `CharacterRects*` entries so nothing can fall back to them. **Every `*hit`
overlay stays for now**, as do the overlays with no rig equivalent.

| Old overlay id(s) | Becomes | Old overlay |
|---|---|---|
| `pierce`, `notpierce` (Game1.cs:5508) | rig `strike`, using the wielded weapon's class (`WC`: slash, overhead, smash, stab, sweep, crack, bash); unarmed = stab | removed |
| skills `doublestrike`, `quickstrike`, `severingstrike` | no rig version (user: these stay) | kept |
| `block`, `parry`, `roll`, `redirect`, `duck`, `jump`, `disarm` | the rig reaction of the same name | removed |
| `sustain` | nothing: the defender stays in guard and the kept hit overlay shows the blow | removed |
| skills `backflip`, `bodyslam`, `dropkick`, `legsweep` (CommandProcessor.cs ~7128–7290) | the rig attack of the same name (add an `Animate(...)` where a skill has none) | removed |
| every `*cast` (spells via Architect.cs:9464, invocations, path abilities: `starstrikecast`, `flamestrikecast`, `waterboltcast`, `blipcast`, ...), `evoke`, `inflame` | rig `spell`, magic tinted with the path colour | removed |
| `goprone`, `getup` | rig `prone` (see below) | removed |
| every `*hit` (`piercehit`, `notpiercehit`, `<spell>hit`, `tamecreaturehitPOSITIVE/NEGATIVE`, `pulsebashhit`, ...) | not yet: the rig's own `hit` stays unused | **kept** (to be removed later) |
| `blipL1-3`, `flightboost`, `hide` | no rig version yet (movement/visibility effects rather than casts) | kept; decide in playtest |
| skills `concentration`, `escape`, `finale` | no rig version | kept |
| conversation (`generalresponse`, `inquiry`, `flatter`, `anger`, ...), `read`, `pickup`, `drop`, `consume`, `talk`, `walk`, `sneak`, `sprint`, `reposition`, `retract` | no rig version | kept |
| constructs' abilities (`energybolts`, `shockwave`, `cloaking`, ...) | none: the rig is for humanoid bodies only | kept |

The rig only drives humanoid characters that have body art (the three races). Beasts, constructs and realm
`CustomTexture` characters keep the old path untouched.

### Prone

Prone characters lie down on the rig too, in the field, both in and out of combat. The lab's `prone` animation is
one loop of 8 keys: down (keys 0→3), lying (3→5, a slight breathing shift), up (5→7). Split it into three parts:

- `goprone`: play the down part, then hold the lying loop.
- While `Architect.OnGround`: the lying loop is the base pose, in place of combat idle or the static idle sheet. A
  character who is already prone when the field first draws them starts straight in the lying loop, with no down part.
- `getup`: play the up part, then return to the usual base pose.
- Outside the field, prone characters keep today's `CharacterSheets.Prone` sheet.
- The game does **not** stop a prone character from attacking, casting or reacting: nothing checks `OnGround` for
  those (it's only set and cleared at CommandProcessor.cs:393/402, and shown in the HUD). So a prone character can
  get a strike or a duck queued. Proposed: chain it as a quick rise (the up part at double speed), the action, then
  sink back (the down part at double speed) into the lying loop, all counted as one queue item. The kept hit
  overlays just draw over the lying pose. Check this in playtest; if it reads badly, the alternative is to play
  those from the lab's kneeling key (prone key 1) instead.

Path colour: add a `Spell/ability → path` lookup (most ids are named in `PathScreen`'s level texts; invocations map
to the path that grants them) and pass `PathScreen.Paths[path].Color` into the renderer, which tints the white/grey
motes, core and burst. Unknown → white.

Weapon mapping: the item names already match `WN`, except `"battle axe"` → battleaxe and `"war hammer"` → warhammer
(the same two that `Tools/weapon_icons/make_icons.py` maps). A held item that isn't a weapon is drawn unarmed.

## Step 4: testing

- A rig preview screen (reuse `UIPreview` / `LIGHTREALM_UITEST`) that renders every animation × weapon to PNG strips,
  to compare against the lab side by side.
- A pixel-diff test for a few fixed poses: lab export vs C# render. Export from the lab with the same frame-grab
  helper used to tune these animations.
- Multiplayer: the rig only reads world state and never writes it; confirm with an `rwmprun` pass (actions identical).
- Sync: in the combat arena, queue extra animations on the attacker (and separately on the defender), then attack.
  Check that the strike and the reaction still start on the same frame, and that a defender who leaves mid-wait
  doesn't stall the attacker.
- Field only: open F2, the reaction screen and a message screen mid-animation. They must look as they do today, and
  the field must pick the animation back up afterwards.

## Rig lab changes made today

- **duck**: now a backward bend. Hips push forward, the torso arches back (roll −12…−15 plus torso −40…−48), the head
  is thrown back, the weapon trails behind, and the feet stay planted.
- **legsweep artifact**: it wasn't the back arm. Each leg carried a "hip cap" (waist pixels above its pivot) baked into
  the leg image. On legsweep's ~80° kick the cap rotated with the leg and stuck out behind the hips. The caps are now
  separate parts (`fcap`/`bcap`, also for clothing) that follow the leg by at most ±0.35 rad (`CAPMAX`). This also
  tidies the other big leg swings (dropkick, roll, backflip). The previous file is at
  `Content/animations/Sprite rig lab.backup-before-duck-legsweep.html`.

## Settled questions

- `ready`: only the in-between of a strike, never held (see Decisions).
- Enemies: yes. `Animate` already queues for any character in the same room/block as a party member, and the
  attack/reaction sync covers enemy attacks the same way.

## Status (2026-11-15): steps 1-3 implemented, not yet playtested

- `Rig/RigData.g.cs` is generated by `python Tools/rig/export_rig.py` (keyframes, guards, timing, weapon pixels,
  part masks, all read from the lab). Re-run it after changing the lab.
- `Rig/RigCore.cs` (sequencing), `Rig/RigParts.cs` (cutting the sheet into parts), `Rig/RigRenderer.cs` (the lab's
  render), `Rig/RigPlayer.cs` (queue, speed-up, attack/reaction sync, prone, colours, field drawing).
- Fidelity check: the C# render matches the lab **pixel for pixel** on 17 of 18 test frames. The 18th is the spell
  exactly on a phase boundary (float rounding).
- Hooks: `Architect.Animate` routes ids (`RigPlayer.Takes`); `Game1.CalculateAttack` wraps the attack in a sync group;
  `DrawCharacter(..., field: true)` only from the scene loop; `DrawRigCharacter` builds the look with the old layer
  rules; the old overlay consumer holds a hit overlay until its attack starts.
- Old overlay cells were kept in `CharacterRects*` (beasts and constructs still use the old path). For humanoids,
  the replaced ids simply never reach them.
- Test aids: `LIGHTREALM_RIGDUMP=<dir>` renders every animation through the C# rig (`Tools/rig/rigdump.py` makes PNG
  strips). `LIGHTREALM_UITEST=engage LIGHTREALM_RIGANIM=<id>[,frames]` takes a field screenshot mid-animation.
- Known gaps:
  - Only one held weapon is drawn on the rig (the front hand's, else the back hand's). A second weapon in the other
    hand isn't shown while the rig draws.
  - Tuning is the lab's defaults. Any per-weapon slider tuning saved in the browser isn't included; copy it from the
    lab's "show my tuning values" to bake it in.
  - Invocations without a path cast white; spells use their `SpellTemplate` colour.
