# Working on this repository

Notes for anyone — human or AI — changing this mod. The [README](README.md) is for
people who just want to use it; nothing here needs to be repeated there.

Deeper API notes live in [docs/MODDING-NOTES.md](docs/MODDING-NOTES.md), which is
the record of how Besiege's mod loader actually behaves. Add to it when you learn
something the hard way.

The general lessons — the ones that are about Besiege rather than about this mod —
are also kept in a shared repository, `Besiege-Modding-AI-notes`, alongside the
findings from the author's other mods. Read that first when starting a new mod:
the loader and blacklist, UI Factory, building an overlay, and publishing are all
covered there, and this file only covers what is specific to Clippy.

## Layout

```
Clippy/                     the folder Besiege loads
  Mod.xml                   manifest: assembly, keys, icon resources
  ClippyScripts.dll         built by tools/build.sh (not in git)
  ClippyScripts/*.cs        mod source
    UIFactory.cs            the only file that talks to UI Factory 3
    AssistantView.cs        character, speech bubble, options window
    Assistants.cs           the only file that knows there are several
    GameContext.cs          where the player is: scene, context, island
    TipLibrary.cs           pools, shuffle bags, topic bias
  Characters/Clippo/        the bundled pack (art + character.txt)
  Characters/<agent>/       fetched clippy.js agents, gitignored
  Characters/Sheep|Peasant/ built from your Besiege install, gitignored
  Tips/*.txt                tip content
  Resources/                mod icons and the animated Workshop preview
tools/build.sh              compiles with Besiege's own compiler
tools/verify-build.sh       the check to run after editing any .cs
tools/run-tests.sh          offline tests (tools/tests/)
tools/install.sh            builds, fetches art, installs into the game
docs/MODDING-NOTES.md       Besiege modding API notes
```

## Hard rules

**Never change `<ID>` in `Mod.xml`.** It is auto-generated, and changing it breaks
every saved machine and level that references the mod.

**Never commit fetched or extracted art.** `Clippy/Characters/<agent>/` (Microsoft's
Office Assistant artwork and sounds) and `Characters/Sheep|Peasant/` (Spiderling's)
are downloaded or built per machine and are gitignored. The one deliberate
exception is `Clippy/Resources/{icon,thumb}.png` and `workshop.gif`, which are
derived from Clippy's sprite sheet and ship with the mod by the owner's explicit
decision.

**Respect the mod loader's blacklist.** `System.Reflection`, `System.IO` (bar the
carve-outs), `System.Xml`, `System.Net`, `Mono.*`, `InternalModding` and
`UnityEngine.WWW` are all refused at load. `verify-build.sh` checks this.

**Run `./tools/verify-build.sh` after editing any `.cs` file.** Besiege's compiler
is ancient and fragile, and a bad enough failure kills the game on startup rather
than reporting an error. The script reproduces those failures on the command line
in about a second.

## Things that will bite you

Three compiler faults, all found the hard way, all written up in the notes:

1. **Any `enum` declaration segfaults the in-game compiler.** `Mood` and `Context`
   are int constants for this reason.
2. **A member named after its own type** (`Tip.Mood` of type `Mood`) is legal C#
   and sends that compiler into infinite recursion.
3. **Besiege bundles the mod.io SDK**, whose global `ModIO` namespace shadows
   `Modding.ModIO`. All `Modding` types are fully qualified.

Besiege also defines its own global `Island`, which shadows ours — fully qualify
`Clippy.Island` outside the namespace or you get a baffling `CS0266`.

Unity's rich text tags are lowercase-only, and `BesiegeSkin.Caption()` upper-cases
its input, so apply markup *after* captioning, never before.

Two transparent uGUI `Image`s that overlap composite to `1-(1-a)²`, not `a` —
a `CanvasGroup` will not flatten them. The speech bubble and its tail are one
9-sliced sprite plus a notched dart for this reason.

Driving `monohost` by hand: the **target assembly is the first CLI argument** and
the exe goes in `TARGET_ASM`. It also needs `LIBMONO`, `MANAGED` and `MONOETC`.
Get the argument order wrong and it silently produces nothing.

## Why it's built this way

**It builds with no C# toolchain.** `tools/build.sh` hosts the game's own
`libmono.so` and calls into its `mcs.dll` — the same compiler Besiege uses for
`ScriptAssembly` mods, driven from the command line.

**It is a precompiled `<Assembly>`, not a `ScriptAssembly`.** A ScriptAssembly is
compiled during the loader's *load* phase, against
`AppDomain.CurrentDomain.GetAssemblies()`, while mod assemblies are only
`LoadFrom`-ed later, in the *activate* phase — so no other mod's types exist yet
and every `Besiege.UI` reference fails to resolve. A pre-built assembly binds
those lazily, by which point UI Factory is loaded. Every UI Factory dependent on
the Workshop ships a `.dll` for the same reason. Note also that the compile is
cached on `File.Exists` alone, with no timestamp check — so a ScriptAssembly is
compiled *once, ever*, and editing the sources does nothing until
`Besiege_Data/Mods/.CompiledAssemblies` is cleared.

**The interface is Besiege's, not an imitation.** Every widget is instantiated
from [UI Factory 3](https://gitlab.com/dagriefaa/ui-factory-3)'s prefab bundle,
which is Besiege's own UI exported from Unity, so this mod sets no colours and
picks no sprites. Reproducing the style by hand never landed: Besiege's UI
materials sit behind `SelectorMaterials`, whose constructor takes a type from the
blacklisted `InternalModding` namespace, so a mod cannot read the real colours.

**The overlay is uGUI, not `OnGUI`.** Besiege's HUD and menus are Screen Space
Overlay canvases, and Unity draws those over all IMGUI output, so an `OnGUI`
assistant would hide behind the main menu. A high `sortingOrder` canvas sits above
the game's UI, and because its graphics are raycast targets, Besiege's own "is the
pointer over UI" checks see them — clicking the assistant doesn't place a block
behind it.

**No `<LoadInTitleScreen />`.** With it, Besiege runs this mod's code before you
can reach the mods menu, so a fatal error locks you out of the game. Without it
the game always boots, the mod loads on entering a level, and since mods are never
unloaded the assistant is on the main menu from then on anyway.

**Character art is not declared in `Mod.xml`.** The resource system needs every
texture listed up front, which would mean editing the manifest to add a character.
Packs are read at runtime through `ModIO` instead, so installing one is a folder
drop.

## Character art generation

`tools/generate_character_art.py` draws Clippo as a deformable wire path and
renders every frame by posing it. It sizes itself: every frame is rendered on a
roomy canvas, the box holding all of them is measured, and the scale and centre
are rewritten so that box sits in the cell with a margin. (Three constants picked
by eye used to run 128 of the 160 frames off the edge of their cell.) It also
emits the bubble skin, the pack preview and `character.txt`.

`tools/extract_besiege_art.py` builds the Sheep and Peasant from the game's own
files. The level editor renders a thumbnail of every entity, so a picture already
exists; every animation frame is that still under an affine transform about the
character's feet. Which voice clips belong to which character is read off the
entity prefab's components rather than chosen by ear, and Unity's one-sample FMOD
banks are unwrapped to `.wav`, trimmed and levelled (the game's own mix is 21 dB
wide).

## The Workshop logo

```sh
python3 tools/fetch_agents.py Clippy       # once: downloads the sprite sheet
python3 tools/make_logo.py                 # icon.png, thumb.png, workshop.gif
```

`make_logo.py` cuts Clippy's **Get Attention** animation out of the sheet and
writes the 256px mods-menu icon, the 512px Workshop thumbnail, and a 256×256
animated `workshop.gif` over `Background_for_gif.jpg`.

The GIF is 256×256 because that is what fits: 24 opaque frames quantise to about
500 KB and Steam stops at 1 MB. Clippy is drawn at his own size whatever the
canvas is; the canvas only sets how much background surrounds him. One shared
palette and no dithering, because per-frame palettes shift colour and dithering
crawls. `--background none` gives a transparent GIF, `--size` changes the square.

The GIF cannot be the `<WorkshopThumbnail>`: that resolves to a `<Texture>`, and
Unity decodes PNG and JPG only. Steam does accept an animated preview, so:

```sh
python3 tools/set_workshop_preview.py <published-file-id>
```

**Run this after every upload.** `SteamWorkshopManager.UploadItem` calls
`SteamUGC.SetItemPreview` whenever the upload carries a thumbnail, and
`ModListUI.GetThumbnailPath` supplies one as `WorkshopThumbnail ?? Icon ?? null` —
so any mod with either declared replaces its animated preview with the still on
every publish *and* every update. Dropping `<WorkshopThumbnail>` does not help;
it falls back to `<Icon>`. Publish from Besiege first, run this second. Steam must
be running and logged in as an account that can edit the item.

It does the same job as
[SteamChangePreview](https://github.com/TechnologicNick/SteamChangePreview), a
Windows executable, but as ctypes against the `libsteam_api` Besiege already
ships, so there is no SDK to install and it runs anywhere the game does.

## Verification status

Built against Besiege's built-in mod loader (Unity 5.4.0f3), with the API surface
checked against [mod.besiege.co.uk](http://mod.besiege.co.uk/articles/Introduction.html)
and against the game's own assemblies.

Verified offline: the mod compiles under Besiege's own compiler; every Unity and
`Modding` member used exists in the game's assemblies; no blacklisted namespace is
referenced; the character pack geometry, all tip pools and `Mod.xml` parse. The
built assembly has been loaded the way Besiege loads it (`Assembly.LoadFrom` then
`GetTypes()`) both with UI Factory present — 28 types, one entry point, UI Factory
types bind — and without it, where it fails as a clean
`ReflectionTypeLoadException`, which is the mod declining to load rather than
anything worse. UI Factory prefab, sprite and component names were read out of the
shipped asset bundle and the compiled `Besiege.UI` assemblies, not documentation.

**Runtime behaviour has not been fully confirmed.** Compiling is not working.
Errors appear in `Player.log` and in the in-game console with `show_logs true`.
