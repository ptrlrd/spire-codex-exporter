<p align="center">
  <a href="https://spire-codex.com">
    <img src="https://spire-codex.com/spire-codex-white-silent-black-background.png" alt="Spire Codex" width="200" />
  </a>
</p>

# Spire Codex Exporter - Slay the Spire 2 mod

The tool that generates every image on **[spire-codex.com](https://spire-codex.com)**, free for
anyone to use. It renders the game's art straight out of the running engine and saves it to a
folder you pick: composited cards, posed Spine renders, assembled scenes. Part of the same
ecosystem as the [website](https://github.com/ptrlrd/spire-codex) and the
[Spire Codex mod](https://github.com/ptrlrd/spire-codex-mod).

- **Cards** - full in-game renders (frame, art, cost, text) of every library card at every
  upgrade level, 734x916. Plus beta art variants, card text in any of the game's languages, the
  enchanted and afflicted versions of every card, and the frame template pieces. Wither gets
  all three of its looks and Mad Science gets every type and rider combination.
- **Characters and monsters** - rendered from the game's own Spine visuals, frozen on their idle
  pose. Every named skin gets its own render (Byrdpip's pet colors, phobia mode alternates,
  per-encounter recolors), and characters get their form VFX.
- **Animation frames** - every Spine animation of every creature as a PNG frame sequence at
  20fps, with a `manifest.json` per creature recording fps, durations and frame counts. Off by
  default, it is huge.
- **Relics** - big icons at 200x200, with a forced beta render where a relic has both official
  and beta art, and the inspect screen's rarity frames rendered through the game's HSV shader.
- **Potions** - rendered at 64x64.
- **Powers** - every buff and debuff: the big art at native size plus the small combat icon.
- **Backgrounds** - character select, menu, combat, boss and event scenes composited in-engine
  at 1920x1080.
- **Misc** - the treasure chests (closed, open, looted), the Sovereign Blade at three damage
  stages, and the map's boss node icons.
- **Mock/debug stuff** - the game's joke placeholder beta art and its debug monsters. Off by
  default.
- **Full texture dump** - every standalone texture under `res://` plus every sprite unpacked
  from the atlases, as a tidy `assets/` tree. Slow, off by default.

Which cards and relics have beta art, and which of that art is placeholder, is recorded in
`beta-art-manifest.json` on every run.

## Install

The easiest way is to subscribe on the **[Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3776092288)**.
It has no dependencies and does not change gameplay.

To install by hand instead:

1. Download the latest release from the
   [releases page](https://github.com/ptrlrd/spire-codex-extractor/releases) and extract it
   into the game's `mods/` folder (paths below), so you end up with `mods/SpireExtractor/`.
2. Launch the game and click **Spire Codex Exporter** on the main menu.

The `mods/` folder lives inside your Slay the Spire 2 install:

| OS | `mods/` folder |
|----|----------------|
| Windows | `C:\Program Files (x86)\Steam\steamapps\common\Slay the Spire 2\mods\` |
| Linux | `~/.steam/steam/steamapps/common/Slay the Spire 2/mods/` |
| macOS | `~/Library/"Application Support"/Steam/steamapps/common/"Slay the Spire 2"/SlayTheSpire2.app/Contents/MacOS/mods/`|

If the `mods/` folder isn't there, create it. On macOS the game is an app bundle, so right-click
`SlayTheSpire2.app` and choose Show Package Contents to get inside. Not sure where Steam put the
game? Right-click it in your Steam library, choose Manage, then Browse local files.

## Use

1. Launch the game and click **Spire Codex Exporter** on the main menu.
2. Set the **Output** folder if you want: type or paste a path, or use **Browse**. **Default**
   resets it to `<game>/extractor-out/`. The choice is remembered between launches.
3. Tick what you want and click **Extract!**.
4. Output lands in the chosen folder (layout below), with a copy of `release_info.json`
   recording the game version.

The output folder must be empty before extracting, so stale files from an older game version
can't linger. There is a **Delete Folder** button on the screen for that.

## Output layout

Flat, site-style: top-level categories with at most one variant subfolder (beta or
language), matching the site's image folder conventions. Lowercase snake_case ids.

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
├── relics/  (+ beta/)               frames/ holds the inspect frame per rarity
│                                    plus shader-values.txt
├── potions/
├── powers/  (+ beta/)              big art; small combat icons in powers/icons/
├── characters/  monsters/           Spine idle renders, trimmed to content
├── characters-skins/  monsters-skins/   flat id_skin.png files
├── backgrounds/                     one flat folder: char_select_<id>,
│                                    <room>, main_menu_bg
├── misc/                            treasure_chest_act<n>(_open|_looted),
│                                    sovereign_blade(_big|_max),
│                                    boss_nodes/<encounter>_icon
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

## Tools

The Python scripts under `tools/` process an export for the site.

### Audio (SFX + music)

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

### Webp conversion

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

### Upload to R2

```
python tools/upload_r2.py --dry-run
python tools/upload_r2.py
```

Reads `R2_ACCESS_KEY_ID` / `R2_SECRET_ACCESS_KEY` / `R2_ENDPOINT` and
`R2_IMAGES_BUCKET` (or `R2_BUCKET`) from the env, same style as the spire-codex
backend. Syncs into the `extracted/` prefix by default, skipping files whose size
already matches. `--force` re-uploads everything.

## Links

- Website: **[spire-codex.com](https://spire-codex.com)**
- Main project & API: **[github.com/ptrlrd/spire-codex](https://github.com/ptrlrd/spire-codex)**
- Spire Codex mod: [github.com/ptrlrd/spire-codex-mod](https://github.com/ptrlrd/spire-codex-mod)
- Discord: [discord.gg/uged4qFufK](https://discord.gg/uged4qFufK)
- Support: [Patreon](https://www.patreon.com/cw/SpireCodex)

## Credits

The rendering approach is adapted from
[OceanUwU/sts2-exporter](https://github.com/OceanUwU/sts2-exporter) (MIT), which keeps its own
notice in `third_party/sts2-exporter-LICENSE.txt`.

## Building

Needs a .NET 9+ SDK. With the game installed, the csproj references `sts2.dll` straight from
the Steam install, publicized. Without it (CI, for example) it compiles against the
[Book.StS2.RefLib](https://www.nuget.org/packages/Book.StS2.RefLib) reference assemblies
instead. No BaseLib, no `.pck`.

- Build (installs into the game's mods folder): `dotnet build`
- Package a release zip (dll + manifest): `bash tools/package.sh`
- Stage the Workshop upload: `bash tools/workshop-pack.sh`, then see `workshop/README.md`

Pushing a `v*` tag runs the package script on GitHub Actions, attaches the zip to a GitHub
release and uploads it to NexusMods.

Rebuild after game patches. If the game renamed something, the compiler points at it. The
internal id stays `SpireExtractor`, so the mods folder, config path and namespaces keep that name.

## License

MIT, see `LICENSE`. The license covers this tool's code only: everything the tool exports is
Slay the Spire 2 art and belongs to MegaCrit. Exports are for personal use, wikis, and
community content.
