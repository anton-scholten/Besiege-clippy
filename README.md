# Besiege Clippy

An always-on office assistant for [Besiege](https://store.steampowered.com/app/346010/Besiege/).
It hovers over the game and offers tips — on the main menu, while you're building,
and while your machine is busy falling apart mid-simulation.

The character is a swappable skin. The default one is an original bent-wire
paperclip, drawn procedurally; drop another folder into `Characters/` to replace
it entirely.

```
It looks like you're building a siege engine.
Would you like help with that?
```

## Install

```sh
./tools/install.sh              # symlink into Besiege_Data/Mods (best for editing)
./tools/install.sh --copy       # copy instead
./tools/install.sh --uninstall
```

Set `BESIEGE_DIR` if your install isn't found automatically. Then start Besiege
and enable **Clippy Assistant** in the mods menu. The assistant appears once you
enter a level — mods without `LoadInTitleScreen` are loaded at that point, not at
startup. No restart needed.

This mod deliberately does *not* use `LoadInTitleScreen`. It could, and that is
the only way to show the assistant on the title screen before you've played
anything, but it would mean Besiege runs this mod's code before you can reach the
mods menu — so any fatal error in it would lock you out of the game entirely. The
game always boots normally this way. Mods are never unloaded once loaded, so after
that first level the assistant is present on the main menu too.

## Using it

| Action | Control |
| --- | --- |
| Show / hide the assistant | `Ctrl+J` |
| Ask for a tip now | `Ctrl+L` |
| Next tip / dismiss | click the character, or the bubble's buttons |
| Options | right-click the character |
| Move it | drag it anywhere; the position is remembered |

Both hotkeys are registered through the mod loader's key system, so they're
rebindable in Besiege's own controls screen. `Ctrl+J` and `Ctrl+L` are unused by
the base game (`Ctrl+K` is the console, `Ctrl+H` is mod reload).

The options panel covers size, tip frequency, which character is active, and
whether the assistant appears in menus / the builder / simulation independently.
Settings are stored under `Besiege_Data/Mods/Data/ClippyAssistant_<mod-id>/config/settings.txt`.

## What it says, and when

Tips come from plain text files in `ClippyAssistant/Tips/`. There are two kinds:

**Idle tips**, drawn from a pool chosen by where you are — `mainmenu.txt`,
`levelselect.txt`, `builder.txt`, `simulation.txt` — on a timer you control. The
`mainmenu` pool is used whenever you're back on the title screen after the mod has
loaded, i.e. from your second visit onwards in a session.

**Event tips**, in `events.txt`, triggered by things the mod loader tells us
about: the simulation starting or stopping, the machine being destroyed, a machine
being loaded or saved, the first block placed in a level, players joining in
multiplayer. Each event is rate-limited to once every 30 seconds so it can't nag.

Every pool is a shuffle bag: you'll see all of it before anything repeats. The
content is written against Besiege's actual default keybindings and block names
(pulled from the game's `Controls.xml` and its English localisation file), so the
advice is accurate rather than generic.

Editing any of these files needs no rebuild — hit **Reload pack + tips** in the
options panel.

## Swapping the character

Everything visual lives in `ClippyAssistant/Characters/<name>/`: the sprite
sheets, the speech bubble skin, the buttons, the options panel background. A pack
is a folder plus a `character.txt` describing it. Install one by dropping the
folder in; select it from the options panel.

Character art is deliberately **not** declared in `Mod.xml`. The mod loader's
resource system needs every texture listed in the manifest up front, which would
mean editing the manifest to add a character; instead the mod reads packs at
runtime through `ModIO`, so adding a character is a pure drag-and-drop operation.

Two pack formats are supported, detected by what a folder contains:

- **`character.txt`** — this mod's own format: sprite sheets on a uniform grid at a
  fixed frame rate. Nine animation states (`idle`, `talk`, `greet`, `idea`,
  `alert`, `celebrate`, `sad`, `think`, `leave`); anything omitted falls back to
  `idle`, so a single-animation pack is valid.
- **`agent.js` + `map.png` + `sounds/`** — the
  [clippy.js](https://github.com/clippyjs/clippy.js) agent format: Clippy, Merlin,
  Rover, Bonzi, Genie, Genius, Links, Peedy, Rocky and F1. Per-frame durations,
  up to three overlay layers, weighted branching, exit branches and frame sounds.
  The stepping rules follow clippy.js's animator so agents behave as authored.

  `./tools/install.sh` downloads all ten by default (`--no-agents` to skip);
  `python3 tools/fetch_agents.py Clippy Rover` picks individual ones. Those assets
  are Microsoft's Office Assistant artwork and sounds — the installer fetches them
  from the public repository to your machine, and `.gitignore` keeps them out of
  the repo so a published build does not redistribute them.

See [`ClippyAssistant/Characters/README.md`](ClippyAssistant/Characters/README.md)
for both formats, including the mood-to-animation mapping and how to override it.

To regenerate the default pack:

```sh
python3 tools/generate_character_art.py     # needs Pillow
```

That script draws the paperclip as a deformable wire path and renders every frame
by posing it, which makes changing the character's design far easier than
redrawing 160 frames by hand. It also emits the bubble skin, the mod icons and the
`character.txt`.

## How it's built

```
ClippyAssistant/                  the folder Besiege loads
  Mod.xml                         manifest: script assembly, keys, icon resources
  ClippyAssistantScripts/*.cs     mod code, compiled by Besiege at load time
  Characters/clippy/              default character pack (art + character.txt)
  Tips/*.txt                      tip content
  Resources/                      mod list icon and workshop thumbnail
tools/                            art generator, install script
docs/MODDING-NOTES.md             notes on the Besiege modding API used here
```

Two decisions worth knowing about:

**It ships as source, not a DLL.** Besiege's mod loader supports `ScriptAssembly`,
where the game compiles the mod's `.cs` files itself at load time. That removes
the need for a C# toolchain to build or modify this mod — a text editor is enough.

The catch: that compiler is ancient and fragile, and a bad enough failure kills
the game during startup rather than reporting an error. So **run
`./tools/verify-build.sh` after editing any `.cs` file.** It compiles the mod with
Besiege's *own* compiler offline (by hosting the game's `libmono.so` and calling
into its `mcs.dll`), reproducing those failures on the command line in a second
instead of via a game launch. Two constructs to avoid are documented in
[docs/MODDING-NOTES.md](docs/MODDING-NOTES.md): **`enum` declarations crash it
outright**, and so does naming a member after its own type.

**It borrows Besiege's own UI style rather than inventing one.** The font is the
game's (`Berlin Sans FB Demi Bold`), labels are capitalised the way Besiege
capitalises its menus, and buttons use the game's own `ScaleOnMouseOverUI` and
`SoundOnClickUI` components — copied off real game buttons with the documented
`ModUtility.CopyComponent`, so they carry Besiege's exact hover scale, press dip
and click sound. Nothing is bundled or guessed; it is all read from the running
game, and every use falls back gracefully if a future update moves it.

**The overlay is uGUI, not `OnGUI`.** Besiege's own HUD and menus are Screen Space
Overlay canvases, and Unity draws those on top of all IMGUI output — an `OnGUI`
assistant would be hidden behind the main menu. A canvas with a high
`sortingOrder` sits above the game's UI instead, and it has a useful side effect:
because the assistant's graphics are raycast targets on a canvas with a
`GraphicRaycaster`, Besiege's existing "is the pointer over UI" checks see them,
so clicking the assistant doesn't also place a block behind it.

## Status

Built against Besiege's built-in mod loader (Unity 5.4.0f3), with the API surface
verified against the official documentation at
[mod.besiege.co.uk](http://mod.besiege.co.uk/articles/Introduction.html) and
against the game's own assemblies.

**The mod now compiles cleanly under Besiege's own compiler**, verified offline
with `./tools/verify-build.sh`. Getting there took three fixes, all found the hard
way and all written up in [docs/MODDING-NOTES.md](docs/MODDING-NOTES.md):

1. Besiege bundles the mod.io SDK, whose global `ModIO` namespace shadows the
   `Modding.ModIO` class. All `Modding` types are now fully qualified.
2. A member named after its own type (`Tip.Mood` of type `Mood`) — legal C#, but
   it sent the in-game compiler into infinite recursion and killed the game.
3. **Any `enum` declaration segfaults the in-game compiler.** `Mood` and `Context`
   are now int constants.

Also verified: every Unity and `Modding` API member used exists in the game's
assemblies; no blacklisted namespace is referenced; the character pack's sheet
geometry, all 14 tip pools, and `Mod.xml` all parse.

**Runtime behaviour has not been confirmed yet** — compiling is not the same as
working. Errors at runtime appear in `Player.log` and in the in-game console with
`show_logs true`.
