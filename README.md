# Besiege Clippy

An always-on office assistant for [Besiege](https://store.steampowered.com/app/346010/Besiege/).
It hovers over the game and offers tips — on the main menu, while you're building,
and while your machine is busy falling apart mid-simulation.

The character is a swappable skin. The only one that ships with the mod is
**Clippo**, an original bent-wire paperclip drawn procedurally — no relation to
the real Clippy, which you can install separately along with nine other Office
Assistants (see [Swapping the character](#swapping-the-character)). Drop another
folder into `Characters/` to replace it entirely.

An assistant asks for **Clippy** by default and gets him if you have fetched him;
until then it falls back to Clippo, which is why a fresh install shows a paperclip
of its own drawing.

Two more come from Besiege itself: a **Sheep** and a **Peasant**, cut out of the
level editor's own entity thumbnails and animated entirely by squashing, tilting
and spinning the still about the character's feet — the sheep breathes by getting
fatter, hops when it has good news, and screws itself into the floor when you
dismiss it. `tools/install.sh` builds them from your own copy of the game; see
[The Sheep and the Peasant](ClippyAssistant/Characters/README.md#the-sheep-and-the-peasant).

```
It looks like you're building a siege engine.
Would you like help with that?
```

## Install

**Requires [UI Factory](https://steamcommunity.com/sharedfiles/filedetails/?id=2913469777)**
(Workshop item `2913469777`). The assistant's window, buttons, toggles, selector
and sliders *are* Besiege's — instantiated from the prefab bundle that mod ships.
Subscribe to it first; the installer warns if it's missing. Without it this mod's
code won't compile and the assistant won't appear, but the game is unaffected.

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

It is there wherever you are — the menus, the builder, mid-simulation — until you
send it away. It does not blink out when you do: the bubble closes, it plays its
own goodbye — Clippy's `GoodBye`, and whatever the others were drawn with — and
only then leaves. Switching it back on it waves first and says nothing until it
has finished. The one place it does not appear is a loading screen, where there
is nothing to stand in front of.

The options panel covers size, tip frequency, volume, which character is active
and which animation it plays.

Its top bar carries the actions, each with a tooltip: on the left the **reload
arrow** (re-reads characters and tips from disk), the **four inward arrows** and
the **die**; on the right the **+**, which adds another assistant, and the
**bin**.

The **four inward arrows** put this assistant back the way it started: its
corner, its character, its size, its volume, its tip interval, and no pinned
animation or message of its own. It is the way out of a set of settings you have
made a mess of, and it acts on that one assistant, not on the others.

The **die** rolls every assistant at once — character, size, dialogue size,
volume, tip interval, and where each one stands, scattered so they land clear of
each other. It leaves alone any message you have typed, which is yours rather
than chance's. Roughly one assistant in four also comes out with an animation
pinned.

## More than one of them

The **+** in any assistant's options window adds another, copying everything set
in *that* window — character, size, tip interval, volume, the lot — and standing
it somewhere else on screen. It looks for a spot clear of the assistants already
out; if the screen is full it will overlap, because somewhere is better than
nowhere.

From then on the two are strangers. Each has its own character, its own settings,
its own tips and its own timing, and each is configured from its own options
window (numbered in the title bar, and cascaded so they do not open on top of
each other). Up to twelve at once, and they all come back after a restart. Any of
them can add another — an added assistant has the same **+** as the original, and
uses it the same way — and when there is no room for another, the **+** says so in
red above itself rather than leaving you clicking a button that has stopped doing
anything.

While a numbered window is open, that assistant wears its number on its top-right
corner, so it is obvious across a crowded screen which one the window in front of
you is about to change. The original has no number and so wears nothing — it is
the one left over when the others have owned up.

The **bin** means the obvious thing in both cases, which is not quite the same
thing:

| | bin |
| --- | --- |
| the original | switches it off — `Ctrl+J` brings it back |
| one you added | removes it, for good |

Once there is more than one, a **red bin** appears beside it — that one clears out
every assistant you have added and leaves the original. The other icons shuffle
along a place to make room for it, and it goes away again with the last copy.
Red because, unlike its white neighbour on the original, it is not a keypress
away from being undone.

An added assistant is undone by binning it, so it deletes its settings rather
than hiding and quietly returning next launch. The original can always be
recovered, which is why it is the one that cannot be deleted — there has to be a
way back to an assistant.

`Ctrl+J` and `Ctrl+L` act on all of them: the toggle makes them agree (all on
unless any is on, then all off) rather than flipping each, since with some
showing and some not there is no obvious answer to "toggle".

The character and its speech bubble are sized separately, and neither multiplies
the other — a large character with ordinary-sized text, or a small one with text
you can read across the room, are both a single slider away.

Each slider has an editable box beside it. The slider spans the range worth
having fine control over; the box accepts anything up to the setting's real
limits, which are wider:

| Setting | Slider | Typed |
| --- | --- | --- |
| Tip interval | 15–600 s | 1 s – 24 h |
| Assistant size | 0.5–2.5× | 0.1–10× |
| Dialogue size | 0.5–2.5× | 0.1–10× |
| Volume | 0–100% | 0–200% (amplified) |

Type past the slider's reach and it simply parks at its end while the real value
is kept.

**Pick an animation yourself.** The **Animation** row is on *Auto* by default,
which is the assistant choosing for itself as it always has. Click the middle for
a scrollable list of every animation the character has — the mod's own packs name
theirs after the moods, the classic agents bring dozens — or step through them one
at a time with the arrows either side. **Character** works the same way. A
**Frame** slider appears underneath it: leave it at `0` to watch the animation
run, or pick a frame to stand the assistant still on it. Back to *Auto* and the
slider goes away along with the pose.

Tips still arrive and the bubble still opens while an animation is pinned; only
the pictures are taken over. The choice belongs to the character it was made
for, so switching character returns you to *Auto* rather than hunting for a name
the new one has never heard of.

**Say something of your own.** There's a text box in the options panel: type a
message and the assistant holds it up and keeps the bubble open indefinitely —
no tips, no events, and *Got it* won't dismiss it. It's a sticky note with a
paperclip attached to it. Clear the box and the assistant goes straight back to
normal. `\n` gives you a line break, and the message survives a restart.

Settings are stored under
`Besiege_Data/Mods/Data/ClippyAssistant_<mod-id>/config/settings.txt`, and the
same limits apply when editing that file by hand. Each assistant you add writes a
`settings-2.txt`, `settings-3.txt` and so on beside it — those files *are* the
record of which assistants exist, so deleting one removes that assistant and
there is no separate list to get out of step with them.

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
content is written against Besiege's actual block names, pulled from the game's
English localisation file, so the advice is accurate rather than generic.

Blocks and features are named in the same green Besiege titles a block's tooltip
with, so a tip reads like part of the game rather than like a wiki page. Tips
mark them by writing them in capitals, which is what they did anyway.

**Keys are read from your controls, not hardcoded.** A tip writes
`[key:Building/Flip]`, and the assistant asks Besiege what is bound to it at the
moment it speaks — rebind flip to `G` and the tip says `G`. Each key is drawn in
a box, the way Besiege boxes the key in a block's tooltip. Bindings you've
cleared are reported as *unbound* rather than quoted from the defaults, and mod
keys work the same way, including this mod's own. See
[ClippyAssistant/Tips/README.md](ClippyAssistant/Tips/README.md) for the syntax.

**Tips follow what you're doing.** Things that happen raise a *topic*, and a tip
matching a live topic usually jumps the queue — place a flamethrower and the next
tip is likely to be about flamethrowers; set your machine alight and it will have
something to say about fire. Interest decays with a 50-second half-life, so it
fades rather than sticking.

| Topic | Raised by |
| --- | --- |
| `block:<name>` | placing that block |
| `fire` | your machine, or something in the level, catching fire |
| `damage` | shedding blocks mid-run |
| `destruction` | your machine or a level object destroyed |
| `npc` | a villager, animal or soldier killed |
| `godtools` | switching on a god tool — each tool has its own topic too |
| `slowmotion` | pulling the time slider below normal speed |

Block topics match a tip that merely *names* the block, so the tips written
before this existed became context-aware without being retagged. Fire, casualties
and damage have no mod-loader events behind them — they're polled off
`Block.IsBurning` and `Entity.IsDestroyed` twice a second while simulating.

**It notices what you reach for.** Switch on a god tool and it has something to
say about that specific tool; drop into slow motion and it will tell you what to
watch for; spend another ten minutes stuck on the same campaign level and it will
suggest you start over rather than keep fiddling. Those three are deliberate acts
rather than things that happen to you, so it only comments about 60% of the time,
and slow motion is ignored when the time slider is in auto mode — that is the
game slowing itself down, not you.

The bias is deliberately not absolute (about three times in four): an assistant
that comments on everything you do is worse than one that sometimes does.

Editing any of these files needs no rebuild — hit the **reload arrow** in the
options window's top bar. Format and the full topic list:
[`ClippyAssistant/Tips/README.md`](ClippyAssistant/Tips/README.md).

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

Two of the packs are built rather than shipped or downloaded: the **Sheep** and
the **Peasant** are read out of Besiege's own asset files, off this machine's
install. The game renders a thumbnail of every level-editor entity, so a picture
of each already exists, cut out against transparency and with a drop shadow that
the script strips. Every animation frame is that one still under an affine
transform about the character's feet — squash, stretch, tilt, spin — which is all
the animation a sheep really needs.

```sh
python3 tools/extract_besiege_art.py        # needs numpy and Pillow
```

`./tools/install.sh` runs it by default (`--no-game-art` to skip). The art is
Spiderling's, so `.gitignore` keeps it out of the repo on the same principle as
the agents: everyone running this mod owns Besiege, and building the packs from
their own copy also means the art matches the version they are playing.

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
  Mod.xml                         manifest: assembly, keys, icon resources
  ClippyAssistantScripts.dll      built by tools/build.sh (not in git)
  ClippyAssistantScripts/*.cs     mod source
    UIFactory.cs                  the only file that talks to UI Factory 3
    AssistantView.cs              character, speech bubble, options window
    Assistants.cs                 the only file that knows there are several
  Characters/Clippo/              the bundled character pack (art + character.txt)
  Characters/Sheep|Peasant/       built from your own Besiege install, not shipped
  Tips/*.txt                      tip content
  Resources/                      mod list icon and workshop thumbnail
tools/build.sh                    compiles the mod with Besiege's own compiler
tools/                            art generator, asset extractor, agent fetcher, installer
docs/MODDING-NOTES.md             notes on the Besiege modding API used here
```

Two decisions worth knowing about:

**It builds with no C# toolchain, but it does build.** `tools/build.sh` compiles
the sources by hosting the game's own `libmono.so` and calling into its `mcs.dll`
— the same compiler Besiege uses for `ScriptAssembly` mods, driven from the
command line. `tools/install.sh` runs it for you, so installing is one step.

It *was* a `ScriptAssembly`, where the game compiles the `.cs` files itself at
load time and no build step exists at all. That had to go when the UI moved onto
UI Factory: a ScriptAssembly cannot reference another mod, which cost a
`The type or namespace name 'UI' does not exist` to find out. The
[notes](docs/MODDING-NOTES.md) have the details, including the surprise that a
ScriptAssembly is compiled *once, ever*, and the cached build reused forever
after — so if you go back to that route, know that editing the sources does
nothing until `Besiege_Data/Mods/.CompiledAssemblies` is cleared.

**Run `./tools/verify-build.sh` after editing any `.cs` file.** That compiler is
ancient and fragile, and a bad enough failure kills the game on startup rather
than reporting an error. The script reproduces those failures on the command line
in a second instead of via a game launch. Two constructs to avoid are documented
in [docs/MODDING-NOTES.md](docs/MODDING-NOTES.md): **`enum` declarations crash it
outright**, and so does naming a member after its own type.

**The interface is Besiege's, not an imitation of it.** Every widget — the window
frame, its draggable title bar and close button, the buttons, the toggles, the
`< value >` selector, the sliders — is instantiated from
[UI Factory 3](https://gitlab.com/dagriefaa/ui-factory-3)'s prefab bundle, which
is Besiege's own UI exported from Unity. They arrive carrying the game's font,
colours, blur and hover/press animations, so this mod sets no colours and picks
no sprites. Only the character is drawn by this mod, because only the character
belongs to it.

Earlier versions reproduced the style by hand and it never quite landed — the
panel was the wrong shade and not transparent enough. That wasn't for lack of
trying: Besiege's UI materials live behind `SelectorMaterials`, whose constructor
takes a type from the blacklisted `InternalModding` namespace, so a mod cannot
read the real colours at all. Borrowing the actual prefabs is the only way to
match them.

Depending on another mod means the assembly has to be built ahead of time rather
than compiled by the game at load — every UI Factory dependent on the Workshop
does the same, and `docs/MODDING-NOTES.md` explains why the alternative doesn't
work. `tools/build.sh` handles it, and still needs no C# toolchain: it drives
Besiege's own compiler.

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
geometry, all 14 tip pools, and `Mod.xml` all parse. The built assembly has also
been loaded the way Besiege loads it — `Assembly.LoadFrom` then `GetTypes()` —
both with UI Factory present (28 types, one entry point, the UI Factory types
bind) and without it (a clean `ReflectionTypeLoadException`, which is the mod
declining to load rather than anything worse). The UI Factory prefab,
sprite and component names used here were read out of the shipped asset bundle
and the compiled `Besiege.UI` assemblies rather than taken from documentation.

**Runtime behaviour has not been confirmed yet** — compiling is not the same as
working. Errors at runtime appear in `Player.log` and in the in-game console with
`show_logs true`.
