# Spire Codex Exporter

The public tool that generates every image on
[spire-codex.com](https://spire-codex.com): a Slay the Spire 2 mod that renders the
game's art straight out of the running engine and exports it to disk, free for
anyone to use. Released on the Steam Workshop as "Spire Codex Exporter" (item
3776092288; see `workshop/README.md` for the release flow). Internal id stays
`SpireExtractor`: the mods folder, config path, and namespaces keep that name.

What it extracts, per checkbox on the in-game screen:

- **Cards**: full in-game renders (frame + art + cost + text) for every library card at
  every upgrade level, 734x916. Plus beta art variants where they exist. Wither gets all
  three of its looks, and Mad Science gets every type and rider combination.
- **Characters + monsters**: rendered from the game's own Spine visuals, frozen on their
  idle pose. Bosses are monsters, so they're included.
  - **Skin variants**: every named Spine skin gets its own render (Byrdpip's four pet
    colors, phobia-mode alternates, random per-encounter recolors), as flat
    `monsters-skins/<id>_<skin>.png` and `characters-skins/<id>_<skin>.png` files.
  - **Animation frames** (off by default, huge): every Spine animation of every creature
    as a PNG frame sequence at 20fps under `animations/<kind>/<ID>/<anim>/`, with a
    `manifest.json` per creature recording fps, durations and frame counts, ready to be
    assembled into GIFs/webp elsewhere.
- **Relics**: big icons at 200x200. The game resolves relic art official -> beta ->
  missing placeholder; relics that have both official and beta art also get a forced
  beta render in `relics/beta/`. Every relic's art status (plus which cards have beta
  portraits) is recorded in `beta-art-manifest.json`. The inspect screen's rarity
  frame renders per rarity through the game's real HSV shader into `relics/frames/`
  (base plus common/uncommon/rare/shop/event/ancient), with the shader values
  documented in `relics/frames/shader-values.txt`.
- **Potions**: rendered at 64x64.
- **Powers**: every buff/debuff. Big art at native size to `powers/<id>.png` (resolved
  official -> beta -> missing, like relics; forced beta copies in `powers/beta/`) plus
  the small in-combat atlas icon to `powers/icons/<id>.png`. Art status is recorded in
  `beta-art-manifest.json`. No more running the full texture dump just for power icons.
- **Backgrounds**: composited character-select, menu, combat, boss, and event scenes
  rendered in-engine at 1920x1080. Layered rooms are assembled through the game's
  `NCombatBackground` path rather than exported as disconnected textures. Output uses
  flat names under `backgrounds/`.
- **Misc**: odds and ends that fit no other category. The treasure room chest, once
  per distinct chest rig in three states: closed, open, and looted (open with the
  glow faded out, the post-pick look): `misc/treasure_chest_act1.png`, `_open.png`,
  `_looted.png`. (The game has three chest rigs for its four acts; Underdocks
  currently reuses act 1's chest.)
  Plus the Sovereign Blade summon at three damage stages, staged the way the game's
  own forge logic does it: `misc/sovereign_blade.png` (fresh), `_big.png` (60+
  damage hilt), `_max.png` (200 damage), and matching `sovereign_blade_sword*`
  versions with just the weapon (no particles, glow, or fire overlay). And the map's
  boss node icons under `misc/boss_nodes/<encounter_id>_icon.png`: static ones with
  their `_outline` sibling, Spine-animated ones (Queen, Ceremonial Beast, The
  Insatiable) as untinted stills through the game's own map-point rig.
- **Mock/debug stuff** (off by default): the game's joke placeholder beta art (the
  identical stand-in images reused across many cards/relics) and debug monsters
  (Big Dummy, the MOCK_* family). Excluded from exports unless ticked; placeholder
  art is always flagged in `beta-art-manifest.json` either way.
- **Full texture dump**: every standalone texture under `res://` plus every sprite
  unpacked from the texture atlases. Slow, off by default. This covers everything else:
  maps, icons, UI, powers, orbs, event art, compendium art. Output is a tidy `assets/`
  tree keeping the game's own category names (`assets/map/`, `assets/ui/combat/`,
  `assets/powers/`, ...), with atlas sprites under `assets/atlas-sprites/<atlas>/` and
  non-image-tree textures quarantined under `assets/other/`.

Rendering approach adapted from [OceanUwU/sts2-exporter](https://github.com/OceanUwU/sts2-exporter)
(MIT, see `third_party/sts2-exporter-LICENSE.txt`).

## Build and install

Needs the game installed (the csproj references `sts2.dll` straight from the Steam
install, publicized) and a .NET 9+ SDK. From Windows or WSL:

```
dotnet build            # WSL: "/mnt/c/Program Files/dotnet/dotnet.exe" build
```

The build auto-installs the mod into `<game>/mods/SpireExtractor/`. No BaseLib
dependency, no .pck. Rebuild after game patches; if the game renamed something the
compiler will tell you exactly where.

## Use

1. Launch the game, click **Spire Codex Exporter** on the main menu.
2. (Optional) set the **Output** folder: type/paste a path or use **Browse**. **Default**
   resets it to `<game>/extractor-out/`. The choice is remembered between launches.
3. Tick what you want, click **Extract!**.
4. Output lands in the chosen folder (see the layout below), with a copy of
   `release_info.json` recording the game version.
5. The output folder must be empty before extracting (a **Delete Folder** button is on the
   screen), so stale files from an older game version can't linger.

## Output layout

Flat, site-style: top-level categories with at most one variant subfolder (beta or
language), matching backend/static/images/ conventions. Lowercase snake_case ids.

```
extractor-out/
├── release_info.json                game version of this run
├── beta-art-manifest.json           beta vs official art status per card/relic
├── cards/                           abrasive.png, abrasive_plus.png, _plus2...
│   ├── beta/                        beta-art variants
│   └── eng/..zht/                   16 language sets
├── card-frames/                     site compositor template pieces, tinted through
│                                    the game's real materials (frame_*, banner_*,
│                                    border_*, plaque_*, energy_*, ancient_*)
├── enchantments/                    tab badges (language-free)
├── enchantments-cards/<ench>/       every card x every enchantment
│   └── <lang>/<ench>/               complete localized matrices
├── afflictions-cards/<affl>/        every card x every affliction
│   └── <lang>/<affl>/               complete localized matrices
├── relics/  (+ beta/)
├── potions/
├── powers/  (+ beta/)              big art; small combat icons in powers/icons/
├── characters/  monsters/           Spine idle renders, trimmed to content
├── characters-skins/  monsters-skins/   flat id_skin.png files
├── backgrounds/                     one flat folder: char_select_<id>,
│                                    <room>, main_menu_bg
├── misc/                            treasure_chest_act<n>(_open|_looted),
│                                    sovereign_blade(_big|_max)
├── animations/<kind>/<id>/(<skin>/)<anim>/NNN.png  + manifest.json per creature
├── animations/cards/(<lang>/)<name>/NNN.png   full ancient-card renders, one per
│                                    banner-flame frame (10fps loop, see manifest.json),
│                                    ready to combine into animated webp
├── characters-forms/<char>_<form>.png   characters with their form VFX active, plus
│   animations/characters-forms/<char>_<form>/NNN.png   live-captured aura sequences
│                                    (fps measured per machine, in manifest.json)
├── audio/<bank>/<stream_name>.wav   SFX + music, via tools/extract_audio.py
└── assets/                          full texture dump, tidy game-tree mirror
    ├── map/ ui/ packed/ powers/ ... atlases/ atlas-sprites/<atlas>/ other/
```

## Audio (SFX + music)

Audio never goes through the mod: the game ships FMOD `.bank` files, and the GDRE
step of the spire-codex pipeline extracts them. Pass that desktop banks folder explicitly:

```
python tools/extract_audio.py --banks /path/to/raw/banks/desktop
python tools/extract_audio.py --banks /path/to/raw/banks/desktop --only sfx
```

Needs `vgmstream-cli` from [vgmstream.org](https://vgmstream.org) unpacked into `tools/vgmstream/`. Streams keep their embedded names
(`sts2_sfx_VO_spectral_knight_hurt_v1_rr6.wav`).

The wavs are lossless masters (~4.5GB). For the site/R2, compress them:

```
python tools/compress_audio.py           # audio/ -> audio-ogg/, vorbis q4 (~128kbps)
python tools/compress_audio.py --quality 6 --only sfx
```

Incremental (re-runs only encode new/changed files); upload `audio-ogg/` to R2, not
`audio/`.

## Webp conversion

```
python tools/convert_webp.py                       # extractor-out/ -> extractor-out-webp/
python tools/convert_webp.py --root /path/to/export --only card-frames --lossless
```

Mirrors every PNG as webp (quality 90 by default; incremental re-runs skip what's
current). Skips `animations/`, since those merge into animated webps instead:

```
python tools/merge_animations.py                   # animations/ -> animations-webp/
python tools/merge_animations.py --only cards
```

One looping .webp per frame folder (`animations-webp/cards/apotheosis.webp`,
`animations-webp/monsters/vantom/idle_loop.webp`), frame rate read from the
exporter's manifest.json (cards 10fps, creatures 20fps). Needs Pillow.

## Upload to R2

```
python tools/upload_r2.py --dry-run
python tools/upload_r2.py
```

Reads `R2_ACCESS_KEY_ID` / `R2_SECRET_ACCESS_KEY` / `R2_ENDPOINT` and
`R2_IMAGES_BUCKET` (or `R2_BUCKET`) from the env, same style as the spire-codex
backend. Syncs into the `extracted/` prefix by default, skipping files whose size
already matches. `--force` re-uploads everything.

## License

MIT, see `LICENSE`. The rendering approach adapted from
[OceanUwU/sts2-exporter](https://github.com/OceanUwU/sts2-exporter) keeps its own
MIT notice in `third_party/sts2-exporter-LICENSE.txt`. The license covers this
tool's code only: everything the tool exports is Slay the Spire 2 art and belongs
to MegaCrit. Exports are for personal use, wikis, and community content.
