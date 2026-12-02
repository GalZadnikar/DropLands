# DropLands (Unity port of the HTML prototype)

Open **Assets/DropLands/Scenes/DropLands.unity** and press Play. Set the Game view to a portrait phone size
(the "DropLands Portrait" 1080x2340 entry is already added). Mouse = finger.

## How it is built
The HTML prototype's own code is the source of truth. `Tools/HtmlExport/export.mjs` runs it in Node and writes JSON
(world layout, every model's parts and colours, balance tables). **DropLands > Import HTML Export** turns that into
meshes, placeholder prefabs, materials and ScriptableObjects. **DropLands > Validate Balance Against HTML** checks the
C# formulas and terrain against the original (all 1223 checks match).

The game simulates in the HTML game's coordinates, so its code reads like `app/src/main.js` (same function names in
comments). Only the views convert to Unity space.

## Where to change things (all ScriptableObjects, under Data/)
Everything hangs off **Data/GameConfig.asset**.

| You want to change | Edit |
| --- | --- |
| How a tree / rock / ruin / fox / sheep / cow / hero / slingshot / loot piece looks | `Data/Visuals/<Name>.asset`: drag your prefab into **Prefab** (and optionally per-variant prefabs). The "Variant key meaning" box says what variant / tier / look mean for that thing. |
| A weapon's look | `Data/Visuals/Sword.asset` (variant = weapon evolution 0-3). The hero rig holds it at the `Hand_R` pivot. |
| Sun, ambient, fog, toon shading, shadows, rim, outlines, ground zone colours, water, effect colours | The theme in **GameConfig > Theme**: `Data/Art/VisualTheme_Mobile.asset` (the polished look, in use) or `VisualTheme_HTML.asset` (the exact prototype). Applies live, in edit mode too. |
| Bloom, contrast, saturation, vignette | `Data/Art/PostProcess_Mobile.asset` (the "Post Processing" volume in the scene) |
| HUD colours, font, icons | `Data/Art/UIStyle.asset`, and the Sprite on each `Data/ResourceTypes`, `Data/Upgrades`, `Data/Weapons` asset |
| Sounds | `Data/Art/AudioLibrary.asset`: add an entry per event. Events with no clip play a synthesized placeholder. |
| HP, drops, regrow time, hit/break chunks of a kind of thing | `Data/Entities/<Name>.asset` |
| Upgrade costs, slingshot range, Body HP, weapon damage, zone danger | `Data/Config/Progression.asset` and `Data/Upgrades/*.asset` |
| Hero speed, reach, heavy attacks, foxes, water, death drop | `Data/Config/Combat.asset` |
| Aiming (pull curve, angles) and flight | `Data/Config/AimFlight.asset` |
| Camera shots | `Data/Config/CameraShots.asset` |
| Valley bounds, loot magnet, going home, starting kit | `Data/Config/WorldRules.asset` |
| Where things are in the valley | `Data/WorldLayout.asset` (then **DropLands > Rebuild Terrain From Layout** if lakes or plateaus moved) |

## Art rules of thumb
- Any material works. **DropLands/FlatLit** reproduces the HTML look exactly. For your own meshes: turn off "Use vertex
  colours" if the mesh has none, use Tint / Texture, and turn on "Faceted" for the flat low-poly shading.
- Characters: either keep the placeholder's named pivots (procedural animation, like the HTML), or add an **Animator**
  with parameters `Speed` (float), `Attack` / `Hit` (triggers), `Sit` / `Windup` (bools).
- Re-importing never overwrites your work: an art slot that points at your own prefab is left alone, and existing
  ScriptableObjects keep their values. Only `Art/Generated` and `WorldLayout` are rebuilt.
- The project uses **Gamma colour space** on purpose: the browser blends see-through colours (craters, shadows, HUD
  panels) in gamma, so this matches the prototype. Player Settings > Color Space switches it back if you prefer Linear.

## The mobile look
**DropLands > Apply Mobile Look** sets it all up (safe to run again; it keeps your tuned values):
- **VisualTheme_Mobile**: a soft cel ramp, real-time sun shadows (cool tinted, not grey), a little extra saturation in
  shade, a warm rim light and dark outlines on weapons and loot (material `DL_Opaque_Outline`). The hero and animals have
  no outline for now (`OutlineCharacters` in HtmlImporter.cs, then re-import).
  To go back to the prototype look, set **GameConfig > Theme** to `VisualTheme_HTML`.
- **URP**: 4x MSAA, soft sun shadows (phones: one cascade, 1024 px, 60 m; PC/editor: two cascades, 2048 px, 80 m),
  HDR so only real glows bloom. Phones use the "Mobile" quality level. SSAO is off on the PC renderer so the editor
  shows what a phone shows.
- **Post-processing**: gentle bloom on glows only (threshold 1.25), +6 contrast, +6 saturation, a soft blue vignette,
  no tonemapping (keeps the palette exact). Turn the "Post Processing" volume off to compare.
- Sun shadows' darkness is **Shadow Strength** on the theme; **Blob Shadow Strength** is the round contact shadow
  under things. Turn **Realtime Shadows** off on low-end phones: the blob shadows still ground everything.

### Toony Colors Pro 2
- Generated placeholders (vertex-coloured, with glow and hit flash) stay on **DropLands/FlatLit**, which now has the
  toon features built in and follows the theme. TCP2's Hybrid Shader 2 has no vertex colours, glow or hit flash.
- For **textured** artist assets, use TCP2: start from `Art/Materials/TCP2/TCP2_Mobile_Props.mat` or
  `TCP2_Mobile_Characters_Outline.mat` (made by **DropLands > Create Toony Colors Pro 2 presets**). They are
  tuned to sit next to the theme (warm lit side, cool shade, same rim and outline). TCP2 is lit by the Unity Sun and
  ambient and Unity fog, which the theme drives, so they follow theme changes too.
- TCP2's outline needs the "TCP2 Outline" Render Objects feature on the URP renderers; the preset menu adds it.

## Version 2: a second art set (Scenes/DropLands_Version2)
The same game and the same numbers with asset-pack art, for a mid-core mobile look. **DropLands > Version 2 > Build
Version 2** makes it (and only fills in what is missing, so your changes stay).

| What | Where |
| --- | --- |
| The scene | `Scenes/DropLands_Version2.unity` (the original `DropLands.unity` is untouched) |
| Its config | `Data/V2/GameConfig_V2.asset`. It points at the **same** balance assets as GameConfig (progression, combat, entities...), so tuning numbers changes both versions. Only the art differs. |
| Which look each thing gets | GameConfig_V2 > **Visual Overrides**: one row per Entity / Weapon / Resource with the V2 art slot for it (`Data/V2/Visuals/*_V2.asset`). No row = the base look (ruins, altar, loot pieces, slingshot, camp are still the base set). |
| Hero | `Hero_V2`: KayKit Knight. `Art/V2/Prefabs/Hero` has the other adventurers ready with the same animator; drop one in, or add a Variant per Body evolution. **Seated Offset** places the hero in the slingshot pouch. |
| Animals | `Sheep_V2`, `Cow_V2` (cow, buffalo, ox by zone), `Fox_V2` (fox, wolf from zone 4): Quirky Series |
| Trees, rocks | `Tree_V2`, `Rock_V2`: EmaceArt Tiny Forest (green near the camp, red and orange farther out, crystals from zone 3) |
| Ground | `Art/V2/Materials/V2_Ground` (shader **DropLands/Ground**): hand-painted grass on top, a second grass in soft patches, the dirt texture on cliffs. The zone colours of `VisualTheme_V2` tint it. |
| Grass tufts, pebbles | `Dressing_V2`: scattered by the builder and baked into a few meshes (GameConfig > Dressing) |
| Effects | `Data/V2/FxSet_V2.asset` (landing, hurt, loot, upgrade...) and **Hit Fx / Break Fx / Fx Scale** on each V2 art slot: Epic Toon FX. **Built-in Chunks** turns the prototype's flying blocks down. |
| Lighting, colours | `Data/V2/VisualTheme_V2.asset` and `Data/V2/PostProcess_V2.asset` |

- Pack assets are never edited. Every V2 prefab (`Art/V2/Prefabs`) is a wrapper: an empty root the game moves, with
  the pack prefab inside as "Model" (resized, re-centred) using DropLands/FlatLit materials (`Art/V2/Materials`), so
  the theme's shading, sun shadows, fog and the hit flash all work on them.
- Animated characters are driven by Animator parameters (only the ones a controller has are set): `Speed` (0 still,
  1 walk, 2 run), `Attack`, `Hit`, `Sit`, `Air` for the hero; `Speed`, `Graze`, `Hit`, and for foxes `Windup`,
  `Attack`, `Howl`. The V2 controllers are in `Art/V2/Animation`.
- **Rebuild V2 prefabs, materials and animators** regenerates the wrappers (overwrites them). **Reset V2 look data**
  puts the theme, effects, post-processing and art slots back to the builder's defaults.
- Epic Toon FX was switched to its URP materials (the pack's own "ETFX URP Upgrade" package was imported).

## Ported so far
Core loop: curved slingshot pull with the same aim feel, flight, meteor landing (blast damage, rings, hitstop, shake,
craters, water landings), breaking trees / rocks / ruins, loot that flies in, walking with the floating joystick,
auto-attack with heavy every 3rd hit, sheep and cows, roaming foxes (defend their ground, bite telegraph, pack call),
water, death with the beacon pile, walking home or calling home, the three upgrades with evolutions (visual swaps),
regrowth, saving.

Not yet: chests and weapon loot, Bow / Staff, encounters, dungeons, monsters / storm shrines, Eagly and the cage,
the camp building moment, the living valley's hunts, the first-time onboarding.

Placeholder icons: Twemoji (CC-BY 4.0), see Art/Icons/ICONS_README.txt.
