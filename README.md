# Besiege Clippy

<img src="Clippy/Resources/thumb.png" alt="Besiege Clippy mod logo" width="200" align="right">

Your favorite assistant, as a mod for [Besiege](https://store.steampowered.com/app/346010/Besiege/)!

**Requires [UI Factory](https://steamcommunity.com/sharedfiles/filedetails/?id=2913469777)**
(another Besiege mod which enables the nice UI, see workshop item `2913469777`) or the mod won't load.

**[Subscribe on the Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3781139308)**

<br clear="right">

## Install

Either subscribe to the mod on Steam, or if you don't use Steam you can clone the repo then:

```sh
./tools/install.sh              # symlink into Besiege_Data/Mods
./tools/install.sh --copy       # copy instead
./tools/install.sh --uninstall
```

Set `BESIEGE_DIR` if your install isn't found automatically. Start Besiege, enable **Clippy** in the mods menu, and enter any level. The assistant will show up and stick around in all menus, no restart needed.

## Controls

| Action | Control |
| --- | --- |
| Show / hide | `Ctrl+J` |
| Tips | `Ctrl+L` |
| Next/dismiss tip | click assistant |
| Move assistant | mouse drag |

![Clippy offering help in Besiege](Promo_4.jpg)

## Dialogues

![An island tip in the builder](Promo_1.jpg)

**Idle tips** using a timer. Tips taken from pool depending on location: main menu, level select, build, or during simulation.

**Island-related tips** related to the island in the campaign or expansions. Talks about something specific to the island (ex: weather).

**Event tips** when something happens (simulation start/stop, machine loaded/saved/damaged, first block placed, player joining multiplayer).

**Building related tips** (ex: place a flamethrower, machine catches fire, enabling god tool, slow motion).

## Options

![The options panel](Promo_2.jpg)

Right-click the assistant to change size, tip frequency, volume, character. Top bar allows reloading the mod, resetting the assistant, making all setting random, adding another assistant, or removing this/all assistants.

**Set specific animation.** Default is *Auto* but you can select from every animation the character has and even stop the animation on a specific keyframe (a new slider shows up). Tips still work with a specific animation selected.

**Say something of your own.** Type a message to appear in the dialogue bubble.

Sliders are clipped but out-of-range values can be typed.
| Setting | Slider | Typed |
| --- | --- | --- |
| Tip interval | 15–600 s | 1 s – 24 h |
| Assistant size | 0.5–2.5× | 0.1–10× |
| Dialogue size | 0.5–2.5× | 0.1–10× |
| Volume | 0–100% | 0–200% (amplified) |

## As many as you like

![Sixty assistants at once](Promo_3.jpg)

Use **+** in option window to add another assistant. It will copy that assistant's settings and place it somewhere far from all other assistants.

The **trash** removes the assistant. A red **trash** removes all except the original assistant.

## Characters

- **Clippy, Merlin, Rover, Bonzi, Genie, Genius, Links, Peedy, Rocky and F1** using [clippy.js](https://github.com/clippyjs/clippy.js) format. By default the Steam mod has them, but to re-download just use the command `./tools/install.sh`
- **Sheep** and **Peasant** assistants built from Besiege assets.
- **Clippo** custom version of Clippy made from scratch.

See [Clippy/Characters/README.md](Clippy/Characters/README.md) for custom characters.

## Editing the tips

Tips are plain text in [`Clippy/Tips/`](Clippy/Tips/README.md). One file per tip pool and one tip per line. Mod supports hot-reload so you can edit them and hit the reload arrow in the options window. Syntax for keybinds block names and topics is in
[Clippy/Tips/README.md](Clippy/Tips/README.md).

Settings saved in `Besiege_Data/Mods/Data/Clippy_<mod-id>/config/`, one file per
assistant.

## Notes

Runtime behaviour hasn't been fully confirmed yet — if something misbehaves, the
details land in `Player.log` and in the in-game console with `show_logs true`.

AI agent? see [AGENTS.md](AGENTS.md) for layout, build, and any relevant info. [docs/MODDING-NOTES.md](docs/MODDING-NOTES.md) has some info on Besiege's modding API.

## Credits

The Office Assistant artwork and sounds are Microsoft's, in
[clippy.js](https://github.com/clippyjs/clippy.js) format. They are downloaded to
your machine rather than shipped with the mod. The Sheep and Peasant are built
from Besiege's own files, on your own install, for the same reason.

## Licence

GPL-3.0. Besiege is Spiderling Studios'; nothing of theirs is redistributed here.
