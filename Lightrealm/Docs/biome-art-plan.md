# Biome art plan (theory, nothing built)

2026-12-07. How to give outdoor blocks Starbound-level scenes: biomes, procedural trees/rocks/foliage, a better
platform, background and foreground layers, light and weather, nicer building placement, and a slide transition
between blocks, without breaking pixel-art rules or changing any menu or interaction.

## 0. What exists today

| Piece | Where | Notes |
|---|---|---|
| Sky + scenery | `Backdrop.cs` `Draw` / `BuildScene` / `Build<Biome>` / `Ambient` | Hollow diamonds on black at 2560x1440, orbiting/bobbing anchors, hashed per biome (not per block) |
| Platform | `Game1.DrawPlatform` -> `Content/playarea/platforms/<biome>.png` (640x360, drawn x4) | One image per biome; `Backdrop.DrawPlatform` (diamond field) is the old version |
| Structures | `StructureArt` (80x80 cells x4 = 320), `DrawPositions` 1-6 on the rim | Rim ellipse `RimCenter 1280,1054 / Radius 484x176` |
| Depth sort | `Game1.DrawFieldScene`: objects, architects, structures sorted by hitbox `Bottom` | Hitboxes go to `InteractionWheel.SceneHitboxes` |
| Transition | `SceneFade.cs` | 0.45 s crossfade of the field when the block/room key changes |
| Pixel scale | `Content/playarea/pixel size is 4x4.txt`, `StructureArt.PixelScale = 4` | Art space is **640x360** |
| Sampler | `SamplerState.LinearClamp` when back buffer height >= 1440 | Blurs pixel art at any non-1x scale (see 1.1) |
| Biomes | plains, forest, lightforest, desert, mountain, snowpeak, taiga, tundra, ocean, water, ethereal, void | `World.cs` worldgen ~2054, `RealmValidator.cs:46` |

Constraints carried into every phase:
- **Menus, buttons, hitboxes, structure spots and the walkable ellipse do not move.** Everything here is drawing.
- Visual randomness uses its own hash/RNG, keyed on block id. Never `Game1.r` (that's the saved world dice).
- Old saves need not load ([[save-compat]]), so new block fields are fine.

## 1. The core answer: how to mix procgen, pixel art and diamonds without breaking the rules

The rules break when things are scaled, rotated, or placed off the pixel grid, and when procgen produces noise
instead of shapes. So:

### 1.1 One pixel grid: the 640x360 world canvas
- Add a `RenderTarget2D` at 640x360 (`WorldCanvas`). Every pixel-art piece (sky bands, far layers, platform,
  flora, rocks, props, structures, pixel particles) draws into it **at art-pixel coordinates, integer positions,
  scale 1, PointClamp**. Only horizontal flips are allowed, never rotation or scaling.
- Upscale the canvas to the screen once, by the largest whole multiple (360p->1080p x3, 1440p x4, 4K x6). For
  odd screen sizes, use one final "sharp bilinear" pass (integer upscale first, then a tiny linear step) so pixels
  stay square. This also fixes the current LinearClamp blur.
- Motion is in whole art pixels. Sway, parallax and the slide transition all round to the grid (sub-pixel
  positions shimmer).

### 1.2 Diamonds: split them into two kinds
- **World diamonds** (fireflies, pollen, petals, embers, sparkles on snow, stars) become **pixel diamonds**:
  pre-drawn tiny sprites (1 px dot, 3 px plus, 5x5 hollow, 7x7 hollow, 9x9 hollow with a lit corner), drawn
  into the canvas at whole-pixel positions. The game keeps its diamond identity, and the pixels stay clean.
- **Magic diamonds** (spell FX, `DiamondFx`, combat hits) stay smooth on the native-resolution layer **above**
  the canvas. That's a deliberate exception: they're light and magic, not line art, like a glow. Same for the
  light map's soft glow and the vignette.
- **Ethereal / void / Drift realm** keep the current all-diamond constellation backdrop. A mundane forest is
  pixel art; a place outside reality is diamonds. That contrast is a feature, and it reuses the existing work.

### 1.3 Procgen in shapes, not noise
Procedural art follows pixel rules if it is generated **as shapes, at art resolution, then cleaned**:
1. **Skeleton**: a trunk/branch skeleton (small L-system or space colonization, 3-6 branches), snapped to the
   grid with clean line rules (runs like 3-3-3 or 3-2-1, no lone stair steps).
2. **Clumps**: at branch tips, stamp canopy clumps. A clump is a union of 2-4 pixel discs/blobs, never single
   pixels.
3. **Shade by light direction, not by distance from the edge** (avoids pillow shading): one global light from
   the upper left. Each clump pixel's ramp index comes from its normal relative to the clump centre, quantised
   to 3-4 steps. Every clump gets a lit side and a shadow side.
4. **Cleanup pass** (automatic rules, testable): remove orphan pixels and 1-px holes, remove L-corners from
   outlines (pixel-perfect lines), merge 1-px ramp islands into a neighbour, and outline selectively (outline
   color = one ramp step darker than the fill, never black, and none on the lit top edge).
5. **Bake once** per (species, seed) into a small sprite, cached. Clumps stay separate sprites so they can sway.

Hand-drawn vs procedural: **trees, bushes and rocks are procedural** (shape-based, easy to rule-check).
**Flowers, small props, platform motifs and far silhouettes are hand-drawn** in a small kit, because tiny
details are where procgen looks bad. Hand-drawn pieces are authored in a **grayscale index ramp** (4-6
values) and recolored per biome (1.4), so one flower sprite serves every meadow.

### 1.4 Palettes with hue shifting
- `Ramp(baseColor, steps)` generator in OKLCH (or HSV): darker steps rotate hue toward blue/purple and lose a
  little saturation; lighter steps rotate toward yellow. About 15-25° total hue drift across a 5-step ramp.
- A **biome palette** = one dominant ramp family (e.g. 2 greens), one accent ramp (flowers, lanterns), 2-3
  neutral ramps (soil, rock, bark), plus the sky color. 12-20 colors per biome in all. This replaces
  `Backdrop.BiomePalette`; the old struct can be derived from it.
- Index-sprite recoloring happens at bake time (CPU, cached) or with a palette-swap shader. Bake time is simpler.
- **Day/night and weather recolor through a LUT per time of day**, not a multiply: night pushes the ramp toward
  blue and low value, and dusk toward orange. This keeps the shift in hue, not only in darkness.

## 2. Layers (back to front)

| # | Layer | Parallax in the slide | Content |
|---|---|---|---|
| 0 | Sky | 0 | Banded gradient (hard bands, 4-6 colors, no noise dithering), sun/moon, pixel-diamond stars, aurora at tundra/snowpeak night |
| 1 | Far silhouettes | 0.15 | Mountains/mesa/dunes/sea horizon; flat shapes, 2 values, **mixed 60-75% toward sky color** |
| 2 | Mid band | 0.4 | Tree line / hills; 3 values, mixed 30-40% toward sky |
| 3 | Back decor | 1.0 | Flora behind the rim (taller trees can rise behind the structures) |
| 4 | Platform | 1.0 | See 3 |
| 5 | Gameplay | 1.0 | Structures, people, objects, ground flora, **depth-sorted with them** (existing sort) |
| 6 | Foreground framing | 1.3 | 0-2 large dark shapes at the screen edges (a trunk, overhanging leaves, a rock) |
| 7 | Weather + world particles | per particle | Rain, snow, petals, fireflies (pixel diamonds) |
| 8 | Light map | — | Low-res (320x180) light buffer, banded to 3-4 levels: darkness by multiply, glow by add |
| 9 | Vignette | — | Fixed darkened edges; stronger at night and in forests |
| 10 | Magic FX | — | `DiamondFx`, native resolution |
| 11 | UI | — | Unchanged |

Atmospheric perspective is one function, `Atmos(color, depth) = lerp(color, sky, depth) with contrast
compressed toward the layer's mean`, applied at bake time for layers 1-2. Because the sky changes with the
hour, re-bake the far layers at a few key hours (dawn/day/dusk/night) and crossfade between them. Never
re-bake every frame.

**Value check tool:** `LIGHTREALM_ART=gray` renders the canvas in grayscale. Add it to the existing
`LIGHTREALM_UIPREVIEW="biome,hour"` screenshot path so every biome x 4 hours can be dumped and squinted at.
Target: people and structures read as the brightest/most contrasted things; background is mid-low contrast.

## 3. Platform rework

Same walkable ellipse and same six structure spots. Only its look changes. It's generated per block (seeded
by block id) and baked into a 640x360 sprite:

- **Top face**: the rim ellipse, its edge perturbed by low-frequency noise **then re-snapped to clean line
  progressions** (no jaggies). Surface material by biome: grass, sand, snow, scree, mud, red clay, ash.
- **Lip / overhang**: grass or snow hanging 1-4 px over the front edge in clumps (odd counts, irregular spacing).
  Sand gets a soft slumped lip. Rock gets a hard ledge with one highlight row.
- **Front face (cliff)**: 30-60 px deep. Horizontal strata bands from the soil/rock ramps, with motif stamps
  pressed in: roots, stones, bones, fossils, ore flecks, frost veins. A few repeated motifs with variation,
  never noise. The face's bottom edge tapers into 2-4 hanging chunks (floating-island look) that fade into a
  shadow below.
- **Surface variation**: 3-7 patches per block (a darker grass patch, gravel, a rock outcrop, flower drift,
  puddle), placed with odd counts and asymmetry, and avoiding structure footprints.
- **Structure footprints**: under each occupied spot, a trodden patch (dirt/flagstone by race or structure
  type) plus a 1-2 px contact shadow along the base. Optional worn paths from each door toward the centre: a
  1-2 px trail in the soil ramp, curved, broken in places. This is what makes buildings look placed, not pasted.
- **Water blocks / rivers**: see 6.

Generator rule tests (unit-testable on the baked image): no orphan pixels; outline L-corners = 0; colors used
are all from the biome palette; the walkable ellipse is fully covered by top-face pixels; footprints are clear
of flora.

## 4. Foliage, rocks, props: placement and interaction

### 4.1 Placement
- Blue-noise (Poisson) scatter with exclusion zones: structure footprints, the walkable centre (lighter
  density, only low ground cover), and door paths.
- Density and species come from the block's biome **variant** (5) and a smooth noise over world coords, so
  neighboring blocks look related (a forest thins toward the plains instead of switching on/off).
- Composition rules: one "hero" element per block (a giant tree, standing stone, big flowering bush), placed off
  centre. Everything else is supporting. Clusters of 3/5/7, not even rows.

### 4.2 Depth
- Ground flora and rocks inside the rim join the existing `entitiesToDraw` sort by their base `Bottom`, so
  people walk in front of and behind them naturally.
- Tall flora on the back rim goes in layer 3. **Flora never draws over a hitbox:** if a flora sprite overlaps a
  character, object or structure in front of it in depth order, it's fine (it's behind). If a foreground-layer
  (6) shape overlaps a hitbox or the mouse, it fades to ~25% alpha.

### 4.3 Interactable, menus unchanged
- Decorative flora and rocks are **not** added to `InteractionWheel.SceneHitboxes`. Clicks go through to
  whatever is behind, so nothing that's clickable today stops being clickable.
- Where a prop stands for something the game already has, its hitbox routes to the **existing** action:
  a berry bush or herb patch -> the existing gather action (`GatherScreen` already reads the biome), a
  woodpile/log -> the existing gather/wood path, the clearing camp -> what it opens today. No new menus; the wheel
  just gains a picture to click.
- Props that would be new game objects (ruins, signposts, wells, shrines in the wild) are phase 7 and need game
  data; they're listed there, not assumed here.

## 5. Biomes

Keep gameplay biome strings as they are (425 references, impassable checks, validator). Add two layers:

1. **New gameplay biomes**, only where play should differ, added to worldgen (`World.cs` ~2054) with a new
   **moisture** axis next to height/temperature/trees:
   - `swamp` (warm, wet, low): mud platform, puddles, mangrove/cypress, fog, frogs/fireflies
   - `jungle` (hot, wet, tree-heavy): broadleaf, vines, layered canopy, dense foreground framing
   - `savanna` (hot, mid-dry, sparse trees): flat-topped acacias, tall gold grass, heat shimmer
   - `mesa` (hot, dry, high): red/orange strata cliffs, buttes in the far layer, sparse scrub
   Each needs entries in `RealmValidator` biome list, `Backdrop`/palette, gather tables, `Threat`/travel-map tile art,
   and platform/structure tint. That's a per-biome checklist in the build doc.
2. **Visual variants** (`Block.BiomeVariant`, picked by seeded noise at district load; no gameplay effect):
   - forest: oak, birch, old-growth (huge trunks, dark), autumn, blossom grove (rare)
   - lightforest: copse, orchard-like, birch scatter
   - plains: meadow, flower field (color varies by region), steppe/dry grass, rolling hills
   - desert: dunes, rocky desert, salt flat, oasis (rare, near water)
   - taiga: spruce, burnt (rare); tundra: open snow, frozen lake, stone fields
   - mountain: scree, pine ledge; snowpeak: glacier, wind-carved
   - ocean/water: coast (when next to land), open sea, reef shallows

Biome identity = **silhouette + props + palette** (one check per biome in the doc):
| Biome | Silhouette | Signature props | Palette mood (3 words) |
|---|---|---|---|
| forest (oak) | round broad canopies | mushrooms, fallen log, ferns | deep, green, sheltered |
| birch | thin white trunks, airy | tall grass, small flowers | pale, airy, bright |
| taiga | spruce cones | snow-capped stumps, lichen rocks | cold, teal, still |
| plains | low bushes, single tree | flower clusters, stones, wheat | open, warm, gentle |
| savanna | flat-topped acacias | termite mound, bones, tall grass | gold, dry, wide |
| desert | dunes / cacti / rock arches | bleached bones, cracked earth | dusty, pink-brown, quiet |
| mesa | buttes, strata | scrub, cliff ledges | red, layered, harsh |
| swamp | drooping trees, roots | reeds, lily pads, logs in water | murky, foggy, green-brown |
| jungle | layered broadleaf | vines, giant leaves, bright flowers | humid, saturated, dense |
| tundra | flat, few shapes | rocks, frost grass, ice | white-blue, empty, windy |
| mountain/snowpeak | jagged peaks | boulders, cairns, ice | grey, crisp, high |

Each biome's palette is chosen around its 3 mood words (dominant family + 1 accent + neutrals).

## 6. Rivers and water (optional, needs world data)

- Worldgen: rivers as downhill paths from high/wet cells to ocean (classic flow accumulation on the height map),
  stored per world cell. At district level, a river crosses certain blocks; store `Block.River = (entryEdge,
  exitEdge, width)`.
- Gameplay: decide whether a river blocks movement or needs a bridge/boat (`Pirates` already sails over
  `water`). **Open call**; the art can come first, with the river drawn behind the rim at the back edge so it
  never cuts the walkable area.
- Art: water is 3-4 ramp steps, with 1-px highlight dashes moving horizontally in whole pixels (2-4 frames
  cycled), a foam/bank edge, and reflections of the bank as a darker band. Ocean blocks get the same treatment.

## 7. Motion, weather, light

- **Wind**: one global `Wind(t)` (base strength by biome + weather, plus slow gusts). Canopy clumps offset by
  0/1/2 whole pixels with per-clump phase delay (gusts visibly travel across the scene). Grass tufts swap
  between 2-3 lean frames. Trunks never move. All in whole pixels.
- **Rain**: 1-px wide streaks 3-6 px long at the wind angle (straight pixel lines from a short table of allowed
  slopes: 1:2, 1:3, 1:4), 2-3 depth layers with different speed and value, splash pixels on the platform top,
  and darker wet ground tint plus puddle sparkles during and after rain. **Snow**: 1-2 px flakes, sine sway.
  **Fog** (swamp/taiga mornings): 2-3 horizontal bands in the sky color, banded alpha, drifting.
  **Heat shimmer** (desert/savanna): 1-px row offsets on the far layer only.
- **Weather changes**: today `WeatherChance` picks per day. Add a transition state (clear -> overcast -> rain ->
  clearing) over in-world hours, so it changes while you play, not just at day change.
- **Light**: light sources (lit windows at night from structures, campfires at clearings, lanterns on props,
  fireflies, glowing fungus) write into the low-res light map. Night = dark multiply with these punched out,
  banded to 3-4 levels (pixel-y, not smooth gradients). Glows add a soft halo on the native layer (allowed:
  it's light). Rule from the reference: in dark scenes, keep **one** warm focal light near the party.
- **Life**: per-biome ambient pixel critters/particles: fireflies (pixel diamonds, night), petals (blossom),
  dust motes (desert), leaves (autumn), bubbles/frogs (swamp), birds as 3-px Vs in the far layer.
  `Fx/DiamondFxCritters.cs` is a natural home for the logic.

## 8. Block-to-block slide transition

Extend `SceneFade` into a directional transition:
- Direction from the block move (`Architect.Move` direction, or block coordinate delta): east = old scene slides
  left and new comes in from the right; west the reverse; north/south = a short vertical shift (no scaling, it'd
  break pixels).
- Distance is short, not a full screen: platform layer ~10% of the width (64 art px), with parallax per the
  layer table (sky 0, far 0.15, mid 0.4, platform 1.0, foreground 1.3). Opacity crossfades at the same time.
  Ease-out, 0.35 s. Positions round to whole art pixels.
- **Fast movement**:
  - A move during a transition doesn't queue. The current mix becomes the new "old" frame and a new transition
    starts from there.
  - Duration scales with move rate: `dur = clamp(0.35 * secondsSinceLastMove / 0.5, 0.12, 0.35)`.
  - Above ~3 moves/s, drop the offset and use a pure 0.12 s crossfade. Above that, cut straight. Rapid travel
    then reads as a gentle flicker, not a carousel.
- It only affects the picture. Input, hitboxes and turns act on the new block from the first frame, as today.
  Hitboxes are taken from the final positions, so clicking mid-transition hits what you'll see.
- Room/structure entry keeps the plain crossfade (no direction to slide in).
- MP: purely local; each client animates its own view.
- Accessibility: setting "Scene transitions: slide / fade / off".

## 9. Performance

- Bake per block on block entry (or ahead, for the 4 neighbours, when idle): platform, back decor, far/mid
  layers per key hour. A few ms each at 640x360; cache the last ~9 blocks.
- Per frame: a few hundred small sprite draws into a 640x360 target (sway clumps, particles) plus one upscale.
  That's cheaper than today's 2560x1440 diamond field.
- Watch: `SceneFade` uses full-resolution `PreserveContents` targets; the slide would add parallax layers. Do the
  slide **in canvas space** (640x360 layers composed with offsets) before the upscale, then hand the final picture to
  SceneFade-like logic, to avoid more full-resolution targets.

## 10. Phases

| Phase | Scope | Done when |
|---|---|---|
| 0 Spike | WorldCanvas + integer upscale; one biome (forest/oak) with sky bands, far/mid layers, existing platform PNG, 1 procedural tree species; behind `LIGHTREALM_PIXELBIOME=1` | Screenshots at 4 hours; gray check; **decide the character question (11)** |
| 1 Palette | Ramp generator, biome palettes, time-of-day LUTs, index-sprite recolor, atmos function | All current biomes' sky + far layers on the canvas |
| 2 Platform | Generator (top, lip, cliff, motifs, patches, footprints, paths) for all biomes; rule tests | Replaces `platforms/*.png`; hitboxes and spots identical (test) |
| 3 Flora | Tree/bush/rock procgen + cleanup; hand-drawn flower/prop kit; placement; depth sort; foreground framing | 3+ species per wooded biome, unit rule tests pass |
| 4 Atmosphere | Wind sway, weather states + rain/snow/fog, light map, vignette, world pixel diamonds, critters | Night scenes have a focal light; weather changes mid-session |
| 5 Transition | Directional slide with parallax and fast-move rules; setting | Rapid key-mashing travel doesn't stutter or carousel |
| 6 Biomes | Moisture in worldgen; swamp/jungle/savanna/mesa end to end; visual variants | New biomes appear in gen, validator, gather, map tiles |
| 7 World data | Rivers; new wild props that are real objects (ruins, wells, signposts) mapped to existing actions | Open calls in 6 decided |

Ethereal/void keep the diamond backdrop throughout. Interiors (`BackdropInterior.cs`) are out of scope.

## 11. Open calls (user)

1. **Characters on the grid?** The rig rotates limbs at native resolution, which is "mixed pixel sizes" by the
   rules above. Options: (a) leave characters as they are (the one exception; simplest); (b) render each rig
   into the 640x360 canvas, so rotated parts snap to art pixels (chunky but consistent, a RotSprite-style
   look; animation may shimmer); (c) render the rig at 2x art resolution (1280x720) as a middle ground.
   Recommend: try (b) and (c) in the phase 0 spike and pick from screenshots.
2. Structures already are 80x80 art at 4x, so they fit the canvas. Do they get biome weathering (snow on roofs,
   sand drift at the base) as an overlay layer? Cheap and very effective. Recommended.
3. Rivers: blocking, bridges, or just art?
4. New biomes: all four, or fewer? Gameplay hooks (swamp slows movement? jungle reduces sight?) or visual only?
5. Who draws the hand-drawn kit (flowers, motifs, far silhouettes)? The plan needs roughly 40-60 small sprites.
   The procgen side (trees/bushes/rocks/platform) needs none.
