# Character packs

Everything about how the assistant looks lives in this folder. Each subfolder is
one character. To install a character, drop its folder in here; to use it,
right-click the assistant in game and step through the list with `<` and `>`.

Nothing in here is declared in `Mod.xml` — the mod reads these files at runtime, so
adding a character never means editing the manifest.

**Two formats are supported**, detected automatically by what a folder contains:

| Folder contains | Format |
| --- | --- |
| `character.txt` | This mod's own format — see below |
| `agent.js` (or `agent.json`) + `map.png` | [clippy.js](https://github.com/clippyjs/clippy.js) agent — see [Using a clippy.js agent](#using-a-clippyjs-agent) |

```
Characters/
  Clippo/            <- the bundled pack, shown as "Clippo" in the selector, from tools/generate_character_art.py
    character.txt    <- the only required file
    idle.png  talk.png  greet.png ...   <- sprite sheets
    bubble.png  tail.png  button.png  button_hover.png  panel.png
    preview.png
  your-character/
    ...
```

## character.txt

Plain text, `key = value`, `#` starts a comment. Keys are case-insensitive.

```ini
name        = Clip                     # shown in the options panel
author      = You
description = A helpful bent-wire office assistant.

cell_width  = 128                      # size of one frame inside a sheet, in pixels
cell_height = 128
draw_width  = 112                      # on-screen size at UI scale 1
draw_height = 112

bubble        = bubble.png             # 9-sliced speech bubble
bubble_border = 22                     # slice inset in pixels: keeps corners un-stretched
tail          = tail.png               # points from the bubble at the character
button        = button.png
button_hover  = button_hover.png
button_border = 10
panel         = panel.png              # options panel background
panel_border  = 10
preview       = preview.png

text_colour     = 34, 38, 46           # r,g,b or r,g,b,a  (0-255)
dim_text_colour = 108, 114, 126

# Options panel, styled after Besiege's block mapper.
panel_colour        = 18, 20, 26, 160  # the dark slab (alpha = transparency)
panel_text_colour   = 236, 239, 244    # labels and values
panel_row_colour    = 92, 99, 112, 190 # slider troughs, inactive toggles, rules
panel_accent_colour = 226, 232, 240    # slider fill, active toggles
panel_danger_colour = 168, 62, 56, 220 # the button that turns the assistant off

anim idle = idle.png, frames=24, cols=6, fps=12, loop=true
anim talk = talk.png, frames=12, cols=6, fps=14, loop=true
```

### Animation lines

```
anim <state> = <file>, frames=<n>, cols=<n>, fps=<n>, loop=<true|false>
```

| attribute | meaning |
| --- | --- |
| `frames` | total number of frames in the sheet |
| `cols`   | frames per row. Omit for a single horizontal strip |
| `fps`    | playback rate |
| `loop`   | `true` to repeat, `false` to play once and settle back to idle |

Frames are read left-to-right, top-to-bottom, starting at the sheet's top-left.
Cells must be a uniform grid with no padding: sheet width is `cols * cell_width`,
height is `ceil(frames / cols) * cell_height`. Transparent PNG.

### States

| state | when it plays |
| --- | --- |
| `idle` | **required** — the resting animation, and the fallback for every missing state |
| `talk` | while a speech bubble is on screen |
| `greet` | arriving — switched back on, and the first thing said in a session |
| `idea` | tips offering a suggestion |
| `alert` | warnings |
| `celebrate` | good news |
| `sad` | the machine was destroyed |
| `think` | reflective tips |
| `leave` | leaving — the bin in the options window, or `Ctrl+J` |

Any state you leave out falls back to `idle`, so a one-animation pack is valid.
`greet` and `leave` are the exceptions: rather than stand there idling on the way
out, a pack without them is simply switched off and on, as it was before.

The state name is also the animation's name in the options panel's **Animation**
selector, where any of them can be picked and held on repeat — or frozen on one
frame — instead of letting the mood decide. Handy while drawing: pick the
animation you are working on, step the frame slider through it, and reload.

## Making your own

Two routes:

**Hand-drawn.** Export sheets that follow the grid rules above, write a
`character.txt`, done. Nothing else is required — the mod does not care how the
art was produced.

**Procedural.** Copy `tools/generate_character_art.py` and rewrite the drawing
routines. It builds every sheet, the bubble skin, the icons and the
`character.txt` in one pass, which makes iterating on poses much faster than
redrawing frames by hand.

While iterating, use the **reload arrow** in the options window's top bar — it
re-reads this folder without restarting the game.

## Using a clippy.js agent

The mod can load characters in the format used by
[clippy.js](https://github.com/clippyjs/clippy.js). Drop a folder in here
containing that project's two files:

```
Characters/
  Merlin/
    agent.js       (or agent.json)   animation data
    map.png                          sprite sheet
    sounds/1.ogg, 2.ogg, ...         one file per sound key
    mapping.txt                      optional, see below
```

The easiest way to get them is the installer, which fetches all ten agents by
default:

```sh
./tools/install.sh                        # installs the mod and every agent
./tools/install.sh --no-agents            # mod only
python3 tools/fetch_agents.py --list      # see what is available
python3 tools/fetch_agents.py Clippy Rover  # just these two
```

Nearly every animation these agents have ends on an **empty frame of zero
duration** — an end marker, not a picture. Peedy has one in 59 of his 85
animations, Bonzi in 20 of 73. Two rules keep that from making the character
vanish, both taken from how clippy.js itself steps its animator: an animation
waiting on its last frame goes on drawing the frame before it, and a frame with
no images at all never replaces what is on screen. Rover, alone among the ten,
has no empty frames and so never showed the problem.

Those sprite sheets are colour-keyed: their see-through pixels are magenta with
zero alpha. Zero alpha hides a pixel but not its colour, and bilinear filtering
mixes the texels around each sample — so the magenta blends into the character's
outline and shows up as a pink fringe. Every texture a pack loads therefore gets
its transparent pixels repainted to match the visible ones beside them, which
leaves nothing wrong to blend towards. Alpha is untouched, so nothing new is
drawn; it costs about 85 ms for a sheet the size of Clippy's, once, at load.

clippy.js stores its sounds as base64 data URIs inside `sounds-ogg.js`, which
Unity cannot load. `fetch_agents.py` decodes them into real `.ogg` files under
`sounds/`, which the mod then hands to Besiege's own resource loader
(`ModResource.CreateAudioClipResource`) — the route that works given
`UnityEngine.WWW` is blacklisted for mods.

The data file works either as raw JSON or in the JavaScript form clippy.js ships
(`clippy.ready('Name', { ... });`) — the wrapper is stripped on load.

**No agent files are included with this mod, and it will not download any.** The
Office Assistant artwork and sounds are Microsoft's; only the clippy.js library
code is MIT licensed, and that project obtained the character assets by unpacking
Microsoft Agent files. What is implemented here is support for the *format*, so
that anyone who already has those files can use them. Supply your own.

### What is supported

Everything that affects how an agent moves:

- **per-frame durations** rather than a fixed frame rate;
- **overlay layers** (`overlayCount`) composited per frame, with layers a frame
  omits hidden — the mod stacks that many images on the character;
- **weighted branching**, so an animation can wander between behaviours instead of
  looping;
- **exit branches** and `useExitBranching`, so an animation that has been asked to
  stop plays its designed way out rather than cutting.

The frame-stepping rules follow clippy.js's animator: exit branch first if
exiting, then weighted branches (roll 0–100, take the first branch whose weight
covers the roll, subtracting as you go), otherwise advance one frame, clamped to
the last frame. An animation with `useExitBranching` holds on its last frame until
something asks it to exit. Those rules are covered by `tools/run-tests.sh`.

- **frame sounds**, played as each frame comes up, exactly as clippy.js triggers
  them. Toggle them and set the volume in the options panel.

### Choosing which animation plays when

The mod has nine moods; an agent has dozens of animations. The defaults map them
by the classic Microsoft Agent names:

| Mood | Tried in order |
| --- | --- |
| `idle` | `Idle*`, `RestPose`, `Show` |
| `talk` | `Explain`, `GestureRight`, `Processing`, `Idle*` |
| `greet` | `Greeting`, `Show`, `Wave`, `Explain` |
| `idea` | `GetAttention`, `Alert`, `Congratulate`, `Explain` |
| `alert` | `Alert`, `GetAttention`, `Surprised` |
| `celebrate` | `Congratulate`, `Pleased`, `Wave`, `GetArtsy` |
| `sad` | `Sad`, `GetTechy`, `Alert` |
| `think` | `Thinking`, `Processing`, `Searching`, `CheckingSomething` |
| `leave` | `GoodBye`, `Hide`, `Wave` |

A name ending in `*` matches by prefix and contributes **every** match, so an
agent's several `Idle…` animations all get used and one is picked at random each
time the assistant settles — which is what makes the classic agents feel alive.

The mapping is a *selection*: an agent with eighty animations might have twenty
of them spoken for. All of them, mapped or not, are offered by name in the
options panel's **Animation** selector, which is the quickest way to find out
what an agent can actually do.

To override, add `mapping.txt` next to `agent.js`:

```ini
idle  = IdleRopePile, IdleAtom
think = Searching
leave = GoodBye
```

The first entry that matches anything wins. Unmapped moods fall back to `idle`.

Agents bring no speech-bubble or button art, so those are borrowed from the
`Clippo/` pack in this folder. Keep that folder installed, or add your own
`bubble.png` / `button.png` / `panel.png` to the agent's folder to override.

`Clippo/` is also where a missing character lands. An assistant asks for `Clippy`
by default, and the mod does not ship him, so on an install where the agents have
not been fetched that name resolves to nothing — and rather than show an empty
corner it falls back here, and writes the name it settled on back to the settings
file.
